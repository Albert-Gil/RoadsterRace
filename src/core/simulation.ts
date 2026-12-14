import{deckAt,deckVehicleSupported}from'./decks';
import { angleDelta, clamp, distance, lerp, modulo } from './geometry';
import { polylineDistanceNear, type PolylineHint } from './nearest';
import { sampleRoute, COMPILER_VERSION } from './route';
import { barrierContact, blockedRouteSection, insidePolygon, sweepVehicle } from './barriers';
import { DEFAULT_LAPS, validateLapCount } from './race-options';
import { RULES } from './rules';
import { createContactLog, stepRacers } from './stepping';
import type { Ability, CompiledRoute, Point, RaceEvent, RaceState, RuleOutcome, TrackDefinition } from './types';
import { branchDistanceBelow, flightGravity, FLIGHT_RULES, groundHeight, jumpCoordinates, rampAt, supported, takeoffCrossing,terrainTakeoffCrossing, vehicleSupported } from './support';
import { locateRoad, roadPoint } from './elevation';
import { permittedHopBarriers } from './hop-shortcuts';
import { trackSurface } from './surfaces';

export { RULES };

/** Excess steering demand, normalized from peak grip to a fully saturated slide. */
function tireSaturation(grip: number, response: number, speed: number, slip: number) {
  const demand = Math.abs(slip) * response * speed;
  return clamp((demand / Math.max(1e-9, grip) - 1) / RULES.driftSaturationRange, 0, 1);
}
export function lateralGrip(grip: number, response: number, speed: number, slip: number) {
  return gripAtSaturation(grip, tireSaturation(grip, response, speed, slip));
}
function gripAtSaturation(grip: number, saturation: number) {
  return grip * (1 - RULES.driftGripLoss * saturation);
}

/** Surface comes from the physical car footprint, never from its planned line. */
export function sampleSurface(position: Point, track: TrackDefinition, hint?: PolylineHint) {
  const profile = trackSurface(track);
  // Whole working decks have uniform grip; skip an irrelevant centreline-distance query.
  if(track.decks&&deckAt(position,track)?.racingSurface||track.pavedAreas?.some(area=>insidePolygon(position,area)))return{sandAmount:0,grip:profile.grip,response:RULES.asphaltResponse,drag:profile.drag,surface:profile.road};
  // Only the distance to the road matters here: the centre-line query returns the exact minimum of the distances its
  // ring search scores (B05 change 3), and that distance bounds the branch search (B05 change 1).
  let roadDistance = track.sections ? locateRoad(position,track).distance : polylineDistanceNear(position, track.centerline, hint);
  const branch = track.sections ? undefined : branchDistanceBelow(position, track, roadDistance); if (branch !== undefined) roadDistance = branch;
  const edge = (track.roadWidth - track.carWidth) / 2;
  const sandAmount = clamp((roadDistance - edge) / RULES.surfaceTransition, 0, 1);
  return { sandAmount, grip: lerp(profile.grip, profile.looseGrip, sandAmount), response: lerp(RULES.asphaltResponse, RULES.sandResponse, sandAmount), drag: profile.drag, surface: sandAmount > .25 ? profile.loose : profile.road };
}

/** SYNC-01.2: version of `RacerCheckpoint`; bump when its fields or their meaning change. */
export const CHECKPOINT_VERSION = 1;
export interface RacerCheckpoint {
  v: number; state: RaceState; queuedThrust: boolean; queuedHop: boolean; lastSafeDistance: number; stuckTicks: number;
  lastCollisionTick: number; collisionNearbyUntil: number; progressAnchor: number; invalidFlight: boolean;
  lastRecoveryDistance: number | null; gridPending: boolean; lapIncidents: { barrierContacts: number; carContacts: number; recoveries: number };
}
export class RaceSimulation {
  readonly state: RaceState;
  readonly events: RaceEvent[] = [];
  private lapIncidents={barrierContacts:0,carContacts:0,recoveries:0};
  markLapIncident(kind:'barrierContacts'|'carContacts'|'recoveries'){this.lapIncidents[kind]++;}
  private queuedThrust = false;
  private queuedHop = false;
  /** Outcome of the last evaluated press per ability, until taken (Private Race acknowledgments). */
  private outcomes: Partial<Record<Ability, RuleOutcome>> = {};
  private lastSafeDistance = 0;
  /** This car's last nearest centre-line segment (a seed for the surface query; never changes its result). */
  private readonly surfaceHint: PolylineHint = { segment: -1 };
  private stuckTicks = 0;
  private lastCollisionTick = -1000;
  private collisionNearbyUntil = -1;
  private progressAnchor = 0;
  private invalidFlight = false;
  private paceLimit = Infinity;
  /** A computer may lift/brake using the same pace controller; never raise its drawn target. */
  setPaceLimit(speed = Infinity) { this.paceLimit = Math.max(0, speed); }
  private lastRecoveryDistance = -Infinity;
  gridPending = false;
  markContact(now: number) { this.collisionNearbyUntil = now + 3; }
  constructor(readonly route: CompiledRoute, readonly track: TrackDefinition, readonly lapCount: number = DEFAULT_LAPS) {
    validateLapCount(lapCount);
    if (route.trackId !== track.id || route.trackVersion !== track.version || route.version !== COMPILER_VERSION) throw new Error('This route belongs to an older circuit or ruleset. Draw a new line.');
    const start = sampleRoute(route, 0);
    this.state = { tick: 0, time: 0, distance: 0, speed: 0, lap: 1, lapTimes: [], lapStartedAt: 0, thrustUntil: -1, thrustReadyAt: 0,
      hopReadyAt: 0, hopCount: 0, flightOrigin: null, flightStartedAt: -1,
      position: { x: start.x, z: start.z }, elevation: track.decks?groundHeight(start,track):0, ... (track.decks?{supportSurfaceId:deckAt(start,track)?.id}:{}), verticalVelocity: 0, movement: 'grounded', activeJump: null, velocity: { x: 0, z: 0 }, heading: start.heading, steeringRate: 0, acceleration: 0, desiredSpeed: start.desiredSpeed,
      slipAngle: 0, lineError: 0, drifting: false, driftCount: 0, sandAmount: 0, surface: 'asphalt', checkpoint: 1,
      thrustCount: 0, finished: false, finishTime: null, collisionCount: 0, recoveryCount: 0, recoveringUntil: -1, recoveryWaiting: false };
  }
  /** Queues a press for the next step; false when the car has finished and no press can apply. */
  pressThrust() { if (this.state.finished) return false; this.queuedThrust = true; return true; }
  pressHop() { if (this.state.finished) return false; this.queuedHop = true; return true; }
  /** The outcome of the last evaluated press of this ability, once; undefined while none is settled. */
  takeOutcome(ability: Ability) { const outcome = this.outcomes[ability]; delete this.outcomes[ability]; return outcome; }
  /** Recovery and respawn drop queued presses: they could not fire. */
  private dropCommands() {
    if (this.queuedThrust) this.outcomes.thrust = 'unavailable';
    if (this.queuedHop) this.outcomes.hop = 'unavailable';
    this.clearCommands();
  }
  allowedHopBarriers(to = this.state.position) {
    const allowed=permittedHopBarriers(this.state,this.route,this.track,to);
    if(this.track.sections){const jump=this.track.jumps?.find(j=>j.kind==='crest'&&j.id===this.state.activeJump&&this.route.jumps?.includes(j.id));if(jump){const c=jumpCoordinates(to,jump);if(c.along>=-this.track.carLength&&c.along<=jump.corridorLength&&Math.abs(c.across)<=(jump.width-this.track.carWidth)/2)allowed.push(...this.track.barriers.filter(b=>b.kind==='cliff-face').map(b=>b.id));}}
    return allowed;
  }
  clearCommands() { this.queuedThrust = false; this.queuedHop = false; }
  drainEvents() { return this.events.splice(0); }
  /**
   * SYNC-01.2: everything this car needs to resume its own simulation (an owner-only checkpoint). The broadcast car
   * view is not enough: it lacks route distance, velocity, cooldowns, queued presses and the recovery and contact
   * history below. Doubles survive JSON and MessagePack exactly (±Infinity only in MessagePack), so restoring is
   * bit-exact; `surfaceHint` is only a search seed and is not part of the result. Outcomes and events are not carried:
   * the room answers presses itself.
   */
  checkpoint(): RacerCheckpoint {
    return { v: CHECKPOINT_VERSION, state: structuredClone(this.state), queuedThrust: this.queuedThrust, queuedHop: this.queuedHop,
      lastSafeDistance: this.lastSafeDistance, stuckTicks: this.stuckTicks, lastCollisionTick: this.lastCollisionTick,
      collisionNearbyUntil: this.collisionNearbyUntil, progressAnchor: this.progressAnchor, invalidFlight: this.invalidFlight,
      lastRecoveryDistance: Number.isFinite(this.lastRecoveryDistance) ? this.lastRecoveryDistance : null, gridPending: this.gridPending,
      lapIncidents: { ...this.lapIncidents } };
  }
  /** Restores a checkpoint taken from a simulation of the same route, circuit and laps. */
  restore(c: RacerCheckpoint) {
    if (c.v !== CHECKPOINT_VERSION) throw new Error('Unsupported car checkpoint.');
    const state = structuredClone(c.state) as unknown as Record<string, unknown>, own = this.state as unknown as Record<string, unknown>;
    for (const key of Object.keys(own)) if (!(key in state)) delete own[key];
    Object.assign(own, state);
    this.queuedThrust = c.queuedThrust; this.queuedHop = c.queuedHop; this.lastSafeDistance = c.lastSafeDistance; this.stuckTicks = c.stuckTicks;
    this.lastCollisionTick = c.lastCollisionTick; this.collisionNearbyUntil = c.collisionNearbyUntil; this.progressAnchor = c.progressAnchor;
    this.invalidFlight = c.invalidFlight; this.lastRecoveryDistance = c.lastRecoveryDistance ?? -Infinity; this.gridPending = c.gridPending;
    this.lapIncidents = { ...c.lapIncidents }; this.outcomes = {}; this.events.length = 0; this.surfaceHint.segment = -1;
  }
  /** A drawn hazard at or just ahead of this route distance, with its reset distance on the same lap. */
  private hazardAhead(distanceOnRoute: number) {
    const length = this.route.length, lap = Math.floor(distanceOnRoute / length) * length;
    for (const hazard of this.route.hazards ?? []) for (const shift of [lap - length, lap, lap + length]) {
      if (distanceOnRoute >= hazard.from + shift - RULES.hazardApproach && distanceOnRoute <= hazard.to + shift) return { reset: hazard.to + shift, penalty: hazard.course / RULES.hazardPenaltySpeed };
    }
    return null;
  }
  /** First route distance past `from` where the car fits on support, clear of barriers. */
  private clearAhead(from: number) {
    const window = this.track.carLength + 3;
    for (let d = from; d < from + this.route.length; d += 1) {
      let clear = true;
      for (let k = 0; k <= window && clear; k += 1) {
        const p = sampleRoute(this.route, d + k), at = this.track.sections ? roadPoint({ x: p.x, z: p.z }, this.track, p.courseProgress) : { x: p.x, z: p.z };
        clear = vehicleSupported(at, p.heading, this.track) && !barrierContact(at, p.heading, this.track, 0.3, this.track.sections ? at.y ?? 0 : 0);
      }
      if (clear) return d + window / 2;
    }
    return null;
  }
  /**
   * Crash and reset. A line drawn through a wall or off the road is accepted, so the car
   * crashes there; it is reset just past that stretch, held for a penalty matching the
   * circuit it skipped. A second failure at the same place also resets forward, so no line
   * can trap a car. Anywhere else the car returns to its last safe position.
   */
  private recover(now: number) {
    this.markLapIncident('recoveries');
    const s = this.state;
    const hazard = this.hazardAhead(s.distance);
    const repeated = !hazard && Math.abs(s.distance - this.lastRecoveryDistance) < RULES.repeatRecoveryWindow ? this.clearAhead(s.distance + 2) : null;
    this.lastRecoveryDistance = s.distance;
    if (hazard || repeated !== null) {
      const target = hazard ? hazard.reset : repeated!, penalty = hazard ? hazard.penalty : Math.max(0, target - s.distance) / RULES.hazardPenaltySpeed;
      const safe = sampleRoute(this.route, target);
      s.position = this.track.sections ? roadPoint({x:safe.x,z:safe.z},this.track,safe.courseProgress) : { x: safe.x, z: safe.z }; s.heading = safe.heading; s.distance = Math.max(s.distance, target);
      this.settleAfterRecovery(now, RULES.recoveryHold + penalty);
      s.checkpoint = Math.floor(s.distance / (this.route.length / 8)) + 1;
      this.lastSafeDistance = this.progressAnchor = s.distance;
      this.events.push({ type: 'recovery', time: now, penalty });
      return;
    }
      const back = Math.min(s.distance, this.lastSafeDistance), safe = sampleRoute(this.route, back);
      s.position = this.track.sections ? roadPoint({x:safe.x,z:safe.z},this.track,safe.courseProgress) : { x: safe.x, z: safe.z }; s.heading = safe.heading; s.distance = back;
      this.settleAfterRecovery(now, RULES.recoveryHold);
      s.checkpoint = Math.min(s.checkpoint, Math.floor(back / (this.route.length / 8)) + 1);
      this.progressAnchor = back;
      this.events.push({ type: 'recovery', time: now });
  }
  private settleAfterRecovery(now: number, hold: number) {
    const s = this.state;
    s.velocity = { x: 0, z: 0 }; s.speed = 0; s.acceleration = 0; s.steeringRate = 0;
    s.elevation = groundHeight(s.position, this.track); if(this.track.sections)s.supportSectionId=s.position.sectionId;if(this.track.decks)s.supportSurfaceId=deckAt(s.position,this.track)?.id; s.verticalVelocity = 0; s.movement = 'grounded'; s.activeJump = null;s.intendedLandingSurfaceId=undefined; s.flightOrigin = null; s.flightStartedAt = -1; this.invalidFlight = false; this.dropCommands();
    s.thrustUntil = now; s.recoveringUntil = now + hold; s.recoveryCount++; s.drifting = false;
    // A failed crossing must not strand a respawned car without the abilities needed to retry it.
    // Availability begins after the hold; occupied respawns remain blocked independently.
    s.thrustReadyAt = s.recoveringUntil; s.hopReadyAt = s.recoveringUntil;
    s.recoveryWaiting = false; this.stuckTicks = 0; this.gridPending = false;
  }
  /** Search only the next portion of the route, so a nearby hairpin cannot teleport progress. */
  private projectNear(position: Point) {
    const s = this.state, route = this.route, count = route.points.length - 1;
    const spacing = route.length / count, center = Math.floor(s.distance / spacing);
    let best = { gap: Infinity, progress: s.distance };
    for (let offset = -Math.ceil(8 / spacing); offset <= Math.ceil(Math.max(18, s.speed) / spacing); offset++) {
      const index = center + offset, a = route.points[modulo(index, count)], b = route.points[modulo(index + 1, count)];
      const dx = b.x - a.x, dz = b.z - a.z;
      const t = clamp(((position.x - a.x) * dx + (position.z - a.z) * dz) / (dx * dx + dz * dz || 1), 0, 1);
      const gap = Math.hypot(position.x - lerp(a.x, b.x, t), position.z - lerp(a.z, b.z, t));
      if (gap < best.gap) best = { gap, progress: (index + t) * spacing };
    }
    return best;
  }
  /** One car through the same fixed-step implementation as LocalRace (src/core/stepping.ts). */
  step() {
    if (this.state.finished) return;
    stepRacers([this], this.track, this.state.tick * RULES.dt, createContactLog());
  }
  finishTick() { this.state.tick++; if (!this.state.finished) this.state.time = this.state.tick * RULES.dt; }
  /** Predict forces and barrier-constrained movement; shared car contacts run before commitMotion. */
  integrate(dt: number, now: number): Point | null {
    const s = this.state;
    if (s.finished) return null;
    if (now < s.recoveringUntil || s.recoveryWaiting) { this.dropCommands(); return null; }
    if (this.queuedThrust && now + 1e-8 >= s.thrustReadyAt) {
      s.thrustUntil = now + RULES.thrustDuration;
      s.thrustReadyAt = now + RULES.thrustRecharge;
      s.thrustCount++;
      this.events.push({ type: 'thrust', time: now });
      this.outcomes.thrust = 'fired';
    } else if (this.queuedThrust) this.outcomes.thrust = 'recharging';
    this.queuedThrust = false;
    if(this.track.sections||this.track.terrain){s.position=roadPoint(s.position,this.track,sampleRoute(this.route,s.distance).courseProgress);s.supportSectionId=s.position.sectionId;}
    const hopRamp = this.queuedHop ? rampAt(s.position, this.track) : undefined;
    const groundedSupport = this.queuedHop && (vehicleSupported(s.position, s.heading, this.track) || !!hopRamp && supported(s.position, this.track)
      && Math.abs(jumpCoordinates(s.position, hopRamp).across) <= (hopRamp.width - this.track.carWidth) / 2);
    if (this.queuedHop && now + 1e-8 >= s.hopReadyAt && s.movement === 'grounded' && groundedSupport) {
      s.hopReadyAt = now + RULES.hopRecharge; s.hopCount++;
      s.movement = 'airborne'; s.flightOrigin = 'hop'; s.flightStartedAt = now;
      const ramp = hopRamp;
      s.activeJump = ramp && this.route.jumps?.includes(ramp.id) ? ramp.id : null;
      this.invalidFlight = false; s.elevation = groundHeight(s.position, this.track); s.verticalVelocity = RULES.hopLaunchSpeed;
      s.acceleration = 0; s.drifting = false; this.assistFlight(RULES.flightLaunchCorrection);
      this.events.push({ type: 'hop', time: now, point: { ...s.position } });
      this.outcomes.hop = 'fired';
    } else if (this.queuedHop) this.outcomes.hop = now + 1e-8 < s.hopReadyAt ? 'recharging' : 'unavailable';
    this.queuedHop = false;
    if (s.movement === 'airborne') return this.integrateFlight(dt, now);
    const surface = sampleSurface(s.position, this.track, this.surfaceHint);
    s.sandAmount = surface.sandAmount; s.surface = surface.surface;
    const guide = sampleRoute(this.route, s.distance);
    s.desiredSpeed += (Math.min(guide.desiredSpeed, this.paceLimit) - s.desiredSpeed) * (1 - Math.exp(-3 * dt));
    const error = s.desiredSpeed - s.speed;
    const requestedAcceleration = clamp(Math.abs(error) < RULES.paceDeadband ? 0 : error * RULES.paceResponse, -RULES.braking, RULES.acceleration);
    s.acceleration += clamp(requestedAcceleration - s.acceleration, -RULES.accelerationJerk * dt, RULES.accelerationJerk * dt);

    const gateDistance = s.checkpoint * this.route.length / 8;
    const blockedAtGate = s.distance >= gateDistance - 0.02 && distance(s.position, sampleRoute(this.route, gateDistance)) > this.track.roadWidth * 0.8;
    // Aim forward of the stripe from the grid; chasing the exact first point
    // makes an offset car turn sideways or circle as it reaches the gate.
    let target = sampleRoute(this.route, blockedAtGate && !this.gridPending ? gateDistance : s.distance + RULES.lookAhead + s.speed * RULES.lookAheadSeconds);
    if (now < this.collisionNearbyUntil && blockedRouteSection([s.position, target], this.track)) {
      // Seek the nearest reachable route point, never a target across an island.
      for (let ahead = 0; ahead <= 10; ahead += 2) {
        const candidate = sampleRoute(this.route, s.distance + ahead);
        if (!blockedRouteSection([s.position, candidate], this.track)) { target = candidate; break; }
      }
    }
    const wantedHeading = Math.atan2(target.x - s.position.x, target.z - s.position.z);
    const wantedRate = clamp(angleDelta(s.heading, wantedHeading) * RULES.steeringResponse, -RULES.steeringRate, RULES.steeringRate);
    s.steeringRate += (wantedRate - s.steeringRate) * (1 - Math.exp(-RULES.steeringSmoothing * dt));
    const oldHeading = s.heading;
    s.heading += s.steeringRate * dt;

    let travelHeading = s.speed > 0.05 ? Math.atan2(s.velocity.x, s.velocity.z) : s.heading;
    const slip = angleDelta(travelHeading, s.heading);
    // Tire force bends momentum toward the steered heading. At high speed it cannot turn fast enough.
    const saturation = tireSaturation(surface.grip, surface.response, s.speed, slip);
    const grip = gripAtSaturation(surface.grip, saturation);
    const turnRate = clamp(slip * surface.response, -grip / Math.max(2, s.speed), grip / Math.max(2, s.speed));
    travelHeading += turnRate * dt;
    const scrub = RULES.driftScrub * saturation * saturation;
    let speed = Math.max(0, s.speed + s.acceleration * dt) * Math.exp(-(surface.drag * surface.sandAmount + scrub) * dt);
    let vx = Math.sin(travelHeading) * speed, vz = Math.cos(travelHeading) * speed;
    if (now < s.thrustUntil) { vx += Math.sin(s.heading) * RULES.thrustAcceleration * dt; vz += Math.cos(s.heading) * RULES.thrustAcceleration * dt; }
    speed = Math.hypot(vx, vz);
    if (speed > RULES.maxSpeed) { vx *= RULES.maxSpeed / speed; vz *= RULES.maxSpeed / speed; speed = RULES.maxSpeed; }
    const oldPosition = s.position;
    const proposed = roadPoint({ x: oldPosition.x + (s.velocity.x + vx) / 2 * dt, z: oldPosition.z + (s.velocity.z + vz) / 2 * dt },this.track,s.position.courseProgress);
    const nextHeight = this.track.supports || this.track.sections ? groundHeight(proposed, this.track) : 0;
    const collision = sweepVehicle(oldPosition, proposed, oldHeading, s.heading, { x: vx, z: vz }, this.track, s.elevation, nextHeight);
    s.position = roadPoint(collision.position,this.track,proposed.courseProgress); s.velocity = collision.velocity; s.speed = speed = Math.hypot(s.velocity.x, s.velocity.z);
    vx = s.velocity.x; vz = s.velocity.z;
    if (collision.collided) {
      this.markLapIncident('barrierContacts');
      this.collisionNearbyUntil = now + 3;
      if (collision.impact > 1.5 && s.tick - this.lastCollisionTick > 24) {
        s.collisionCount++; this.lastCollisionTick = s.tick;
        this.events.push({ type: 'collision', time: now, point: collision.point, intensity: collision.impact });
      }
    }
    if (this.track.supports || this.track.sections) {
      const takeoff = takeoffCrossing(oldPosition, s.position, this.track);
      const ski=terrainTakeoffCrossing(oldPosition,s.position,this.track);
      if (takeoff) {
        s.activeJump = takeoff.jump.id;s.intendedLandingSurfaceId=takeoff.jump.landingSurfaceId; this.invalidFlight = !this.route.jumps?.includes(takeoff.jump.id);
        s.flightOrigin = takeoff.jump.kind==='crest'?'crest':'ramp'; s.flightStartedAt = now + dt * takeoff.t;
        this.assistFlight(RULES.flightLaunchCorrection);
        s.movement = 'airborne'; s.verticalVelocity = (takeoff.jump.launchBoost ?? FLIGHT_RULES.rampLaunchBoost) + Math.max(0, s.velocity.x * takeoff.jump.forward.x + s.velocity.z * takeoff.jump.forward.z) * (takeoff.jump.launchSlope ?? takeoff.jump.lipHeight / takeoff.jump.rampLength);
        const remaining = dt * (1 - takeoff.t);
        s.elevation = (this.track.decks?(takeoff.jump.takeoffElevation??0)+takeoff.jump.lipHeight:(takeoff.jump.takeoffElevation ?? takeoff.jump.lipHeight)) + s.verticalVelocity * remaining - FLIGHT_RULES.gravity * remaining * remaining / 2;
        s.verticalVelocity -= FLIGHT_RULES.gravity * remaining;
        s.acceleration = 0; s.drifting = false;
        this.events.push({ type: 'takeoff', time: now + dt * takeoff.t, point: { ...s.position } });
      } else if(ski&&s.velocity.x*ski.launch.forward.x+s.velocity.z*ski.launch.forward.z>=ski.launch.minimumSpeed){
        s.activeJump=null;this.invalidFlight=false;s.flightOrigin='ski';s.flightStartedAt=now+dt*ski.t;
        this.assistFlight(RULES.flightLaunchCorrection);
        s.movement='airborne';s.verticalVelocity=ski.launch.launchBoost+Math.max(0,s.velocity.x*ski.launch.forward.x+s.velocity.z*ski.launch.forward.z)*ski.launch.launchSlope;
        const remaining=dt*(1-ski.t);
        s.elevation=groundHeight(ski.point,this.track)+s.verticalVelocity*remaining-FLIGHT_RULES.gravity*remaining*remaining/2;
        s.verticalVelocity-=FLIGHT_RULES.gravity*remaining;s.acceleration=0;s.drifting=false;
        this.events.push({type:'takeoff',time:s.flightStartedAt,point:{...ski.point}});
      } else if (!supported(s.position, this.track)) {
        s.movement = 'airborne'; s.flightOrigin = 'fall'; s.flightStartedAt = now; s.activeJump = null; this.invalidFlight = true; s.verticalVelocity = 0; s.acceleration = 0;
      } else s.elevation = nextHeight;
    }
    return oldPosition;
  }
  /** Arcade flight guidance rotates momentum, never adding speed or rescuing reverse travel. */
  private flightHeading() {
    const s = this.state;
    const jump = this.track.jumps?.find(j => j.id === s.activeJump);
    const progress = this.projectNear(s.position).progress;
    const target = sampleRoute(this.route, progress + Math.max(8, s.speed * 0.45));
    return jump ? Math.atan2(jump.forward.x, jump.forward.z) : Math.atan2(target.x - s.position.x, target.z - s.position.z);
  }
  private assistFlight(maxTurn: number) {
    const s = this.state;
    if (s.flightOrigin === 'fall' || this.invalidFlight || s.speed < 0.05) return;
    const desired = this.flightHeading();
    const travel = Math.atan2(s.velocity.x, s.velocity.z), delta = angleDelta(travel, desired);
    if (Math.cos(delta) <= 0) return;
    const heading = travel + clamp(delta, -maxTurn, maxTurn), speed = Math.hypot(s.velocity.x, s.velocity.z);
    s.velocity = { x: Math.sin(heading) * speed, z: Math.cos(heading) * speed };
  }
  private integrateFlight(dt: number, now: number): Point | null {
    const s = this.state, old = { ...s.position }, oldHeight = s.elevation;
    this.assistFlight(RULES.flightTurnRate * dt);
    const oldHeading = s.heading, travelHeading = s.speed > 0.05 ? Math.atan2(s.velocity.x, s.velocity.z) : s.flightOrigin === 'hop' ? this.flightHeading() : s.heading;
    s.heading += clamp(angleDelta(s.heading, travelHeading), -RULES.steeringRate * dt, RULES.steeringRate * dt);
    let vx = s.velocity.x, vz = s.velocity.z;
    if (now < s.thrustUntil) { vx += Math.sin(travelHeading) * RULES.thrustAcceleration * dt; vz += Math.cos(travelHeading) * RULES.thrustAcceleration * dt; }
    const speed = Math.hypot(vx, vz); if (speed > RULES.maxSpeed) { vx *= RULES.maxSpeed / speed; vz *= RULES.maxSpeed / speed; }
    const proposed = roadPoint({ x: old.x + (s.velocity.x + vx) * dt / 2, z: old.z + (s.velocity.z + vz) * dt / 2 },this.track,old.courseProgress);
    // A manual hop may enter the existing authored ramp in flight, but never create a new water shortcut.
    if (!s.activeJump && s.flightOrigin === 'hop') {
      const entry = this.track.jumps?.find(j => this.route.jumps?.includes(j.id)
        && (j.kind!=='crest'||Math.abs((old.courseProgress??0)-j.entryProgress)<90)
        // Claim the natural-crest corridor before the airborne car's nose leaves
        // support. Waiting for its centre to cross the lip falsely invalidates
        // a manual hop made just before the crest. Ordinary ramps keep their gate.
        && jumpCoordinates(old, j).along <= 0 && jumpCoordinates(proposed, j).along > (j.kind==='crest'||j.activation==='hop' ? -this.track.carLength : 0)
        && Math.abs(jumpCoordinates(proposed, j).across) <= (j.width - this.track.carWidth) / 2);
      if (entry) {s.activeJump = entry.id;s.intendedLandingSurfaceId=entry.landingSurfaceId;}
    }
    const jump = this.track.jumps?.find(j => j.id === s.activeJump), corridor = jump ? jumpCoordinates(proposed, jump) : null;
    const normalApproved = !!jump && !!corridor && !!this.route.jumps?.includes(jump.id)
      && corridor.along >= (s.flightOrigin === 'hop' ? -this.track.carLength : jump.rampLength - 0.1)
      && corridor.along <= jump.corridorLength && Math.abs(corridor.across) <= (jump.width - this.track.carWidth) / 2;
    const approved=normalApproved||!!this.track.decks&&!!jump&&!!this.route.jumps?.includes(jump.id)&&deckVehicleSupported(proposed,s.heading,this.track,jump.landingSurfaceId);
    if (s.flightOrigin === 'fall' || jump && !approved || !vehicleSupported(proposed, s.heading, this.track) && !approved) this.invalidFlight = true;
    const gravity = flightGravity(s.flightOrigin);
    let height = oldHeight + s.verticalVelocity * dt - gravity * dt * dt / 2;
    // A heightfield crest lands on its actual local terrain. The canyon overpass
    // retains its explicit receiving level so it cannot land on the lower road.
    const fixedLanding=!!jump&&(!!this.track.decks||jump.kind==='crest'&&!this.track.terrain);
    const landingHeight = fixedLanding ? jump.landingElevation! : groundHeight(proposed, this.track);
    // Check the support at the actual crossing, not merely at the end of the step.
    const oldGround = fixedLanding ? jump.landingElevation! : groundHeight(old, this.track);
    const crossing = oldHeight >= oldGround && height <= landingHeight && (s.verticalVelocity - gravity * dt < 0 || landingHeight > oldGround);
    const fraction = crossing ? clamp((oldHeight - oldGround) / Math.max(1e-9, oldHeight - oldGround - height + landingHeight), 0, 1) : 1;
    const at = this.track.sections ? roadPoint({x:lerp(old.x,proposed.x,fraction),z:lerp(old.z,proposed.z,fraction)},this.track,proposed.courseProgress) : { x: lerp(old.x, proposed.x, fraction), z: lerp(old.z, proposed.z, fraction) };
    const lands = !this.invalidFlight && crossing && vehicleSupported(at, s.heading, this.track)&&(!this.track.decks||!jump?.landingSurfaceId||deckVehicleSupported(at,s.heading,this.track,jump.landingSurfaceId));
    if (lands) height = landingHeight;
    // Only a compiled manual-hop corridor can grant actual-height clearance of its authored obstacle.
    const collision = sweepVehicle(old, proposed, oldHeading, s.heading, { x: vx, z: vz }, this.track, oldHeight, height, true, this.allowedHopBarriers(proposed));
    s.position = roadPoint(collision.position,this.track,proposed.courseProgress); s.velocity = collision.velocity; s.elevation = height; s.verticalVelocity -= gravity * dt;
    s.speed = Math.hypot(s.velocity.x, s.velocity.z); s.drifting = false; s.sandAmount = 0; s.acceleration = 0; s.steeringRate = 0;
    if(collision.collided)this.markLapIncident('barrierContacts');
    if (collision.collided && collision.impact > 1.5 && s.tick - this.lastCollisionTick > 24) {
      this.lastCollisionTick = s.tick; s.collisionCount++; this.markContact(now);
      this.events.push({ type: 'collision', time: now, point: collision.point, intensity: collision.impact });
    }
    if (lands && vehicleSupported(s.position, s.heading, this.track)) {
      this.events.push({ type: 'landing', time: now + fraction * dt, point: { ...at }, intensity: Math.abs(s.verticalVelocity), crossingId: s.activeJump ?? undefined, flightOrigin: s.flightOrigin });
      s.movement = 'grounded'; s.activeJump = null; s.intendedLandingSurfaceId=undefined; s.flightOrigin = null; s.verticalVelocity = 0; s.elevation = groundHeight(s.position, this.track); if(this.track.decks)s.supportSurfaceId=deckAt(s.position,this.track)?.id; this.invalidFlight = false;
    }
    if(this.track.sections && !this.track.decks && !lands && (this.invalidFlight && now-s.flightStartedAt>.15 || jump?.kind==='crest'&&height<landingHeight&&s.verticalVelocity<0)){
      this.events.push({type:'collision',time:now+dt,point:{...s.position},intensity:8});this.recover(now+dt);return null;
    }
    if (this.invalidFlight && height <= 0 && vehicleSupported(s.position, s.heading, this.track)) {
      this.events.push({ type: 'collision', time: now + dt, point: { ...s.position }, intensity: Math.abs(s.verticalVelocity) }); this.recover(now + dt); return null;
    }
    if (s.elevation <= FLIGHT_RULES.waterHeight + 0.4) {
      this.events.push({ type: 'splash', time: now + dt, point: { ...s.position } }); this.recover(now + dt); return null;
    }
    return old;
  }
  /** Credit only final physical movement, after every contact has been resolved. */
  commitMotion(oldPosition: Point, dt: number, now: number, motionBudget = distance(oldPosition, this.state.position)) {
    const s = this.state; if(this.track.sections||this.track.terrain){s.position=roadPoint(s.position,this.track,sampleRoute(this.route,s.distance).courseProgress);s.supportSectionId=s.position.sectionId;if(this.track.decks&&s.movement==='grounded')s.supportSurfaceId=deckAt(s.position,this.track)?.id;} const surface = sampleSurface(s.position, this.track, this.surfaceHint);
    s.speed = Math.hypot(s.velocity.x, s.velocity.z);
    s.slipAngle = s.speed > 0.05 ? angleDelta(Math.atan2(s.velocity.x, s.velocity.z), s.heading) : 0;
    const wasDrifting = s.drifting;
    const tiresSaturated = Math.abs(s.slipAngle) * surface.response * s.speed > surface.grip * 0.95;
    s.drifting = s.movement === 'grounded' && s.speed > 6 && Math.abs(s.slipAngle) > (wasDrifting ? RULES.driftEndAngle : RULES.driftStartAngle) && (wasDrifting || tiresSaturated || s.lineError > 1.5);
    if (s.drifting && !wasDrifting) { s.driftCount++; this.events.push({ type: 'drift', time: now }); }

    // Illegal water/corridor travel cannot finish or collect checkpoints before recovery.
    if (s.movement === 'airborne' && this.invalidFlight) { s.time = now + dt; return; }

    if (this.gridPending) {
      const a = this.track.start, b = this.track.centerline[1], dx = b.x - a.x, dz = b.z - a.z;
      if ((s.position.x - a.x) * dx + (s.position.z - a.z) * dz < 0) {
        if (now < this.collisionNearbyUntil) this.stuckTicks += dt / RULES.dt;
        if (this.stuckTicks >= 120) this.recover(now);
        return;
      }
      this.gridPending = false;
    }
    const gateDistance = s.checkpoint * this.route.length / 8;
    const projection = this.projectNear(s.position), previous = s.distance;
    s.lineError = projection.gap;
    // Credit physical progress, not the distance a virtual car would have covered on the line.
    s.distance = Math.max(previous, Math.min(projection.progress, previous + Math.min(distance(oldPosition, s.position), motionBudget) * 1.5));
    if (s.distance >= gateDistance) {
      if (distance(s.position, sampleRoute(this.route, gateDistance)) <= this.track.roadWidth * 0.8) s.checkpoint++;
      else s.distance = Math.max(previous, gateDistance - 0.001);
    }
    const movement = s.distance - previous;
    const inHopBranch = this.route.hopShortcuts?.some(h => s.distance % this.route.length >= h.entryDistance - this.track.carLength && s.distance % this.route.length <= h.exitDistance + this.track.carLength);
    const inBranch = inHopBranch || this.track.jumps?.some(j => { const c = jumpCoordinates(s.position, j); return this.route.jumps?.includes(j.id) && c.along > jumpCoordinates(j.branch[0],j).along-this.track.carLength/2 && c.along < j.corridorLength && Math.abs(c.across) < j.width; });
    if (s.movement === 'grounded' && !inBranch && vehicleSupported(s.position, s.heading, this.track) && s.lineError < 1 && !barrierContact(s.position, s.heading, this.track, 0.4, this.track.sections?s.elevation:0)) this.lastSafeDistance = s.distance;
    if (s.distance - this.progressAnchor > 0.5) { this.progressAnchor = s.distance; this.stuckTicks = 0; }
    else if (now < this.collisionNearbyUntil) this.stuckTicks += dt / RULES.dt;
    else this.stuckTicks = 0;
    if (this.stuckTicks >= 120) {
      this.recover(now);
    }
    s.time = now + dt;
    const boundary = s.lap * this.route.length;
    if (s.distance >= boundary) {
      // A crash reset can carry the car past the line; the lap then counts when it drives on.
      const crossing = previous >= boundary ? now : now + (boundary - previous) / Math.max(1e-9, movement) * dt;
      const lapSummary={lap:s.lap,duration:crossing-s.lapStartedAt,...this.lapIncidents};
      this.lapIncidents={barrierContacts:0,carContacts:0,recoveries:0};
      s.lapTimes.push(crossing - s.lapStartedAt);
      s.lapStartedAt = crossing;
      if (s.lap === this.lapCount) {
        s.finished = true; s.finishTime = crossing; s.distance = boundary;
        this.events.push({ type: 'finish', time: crossing,lapSummary });
      } else { s.lap++; this.events.push({ type: 'lap', time: crossing,lapSummary }); }
    }
  }
}

/** Bounded fixed-step clock. Long interruptions are handled by the session's pause state. */
export class FixedStepClock {
  accumulator = 0;
  /** `rate` > 1 is the test-only speed-up and `catchUp` the test-only stall handling (src/app/test-clock.ts); same fixed steps. */
  constructor(readonly rate = 1, readonly catchUp = rate > 1) {}
  advance(seconds: number, step: () => void) {
    // Normal play drops time after a stall (at most 0.15 s per frame); the test clock catches up to one real second.
    const sped = this.catchUp;
    this.accumulator += clamp(seconds * this.rate, 0, sped ? this.rate : 0.15);
    let count = 0;
    while (this.accumulator + 1e-10 >= RULES.dt && count < (sped ? Math.ceil(this.rate / RULES.dt) : 10)) { step(); this.accumulator -= RULES.dt; count++; }
    return clamp(this.accumulator / RULES.dt, 0, 1);
  }
  reset() { this.accumulator = 0; }
}
