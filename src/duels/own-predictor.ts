import { angleDelta } from '../core/geometry';
import { RULES } from '../core/rules';
import { RaceSimulation, CHECKPOINT_VERSION, type RacerCheckpoint } from '../core/simulation';
import { createContactLog, stepRacers } from '../core/stepping';
import { CONTACT_RULES, contactImpulse, separateBody, vehicleContact } from '../core/vehicle-contact';
import type { Ability, CompiledRoute, RaceState, TrackDefinition } from '../core/types';
import type { OwnPose } from './own-car';
import type { CarView } from './protocol';

/** One clock for the own-car mesh, body effects and motion trace. The room frame still drives the HUD. */
export function predictedCarView(room: CarView, predicted: Readonly<RaceState>): CarView {
  const { time, movement, flightOrigin, flightStartedAt, speed, verticalVelocity, drifting, surface,
    sandAmount, slipAngle, steeringRate, acceleration, thrustUntil, hopCount } = predicted;
  return { ...room, time, movement, flightOrigin, flightStartedAt, speed, verticalVelocity, drifting, surface,
    sandAmount, slipAngle, steeringRate, acceleration, thrustUntil, hopCount };
}

/** SYNC-01: the join option a predicting client sends; the room then adds an owner-only checkpoint every OWN_CHECKPOINT_FRAMES frames. */
export const OWN_CHECKPOINT_VERSION = CHECKPOINT_VERSION;
/**
 * Room frames per owner checkpoint: every 3rd frame (about 6.7 Hz). The matched replay measured every 1st, 2nd and 3rd
 * frame the same; a local four-seat run measured 47 → 121 kbps per seat with a checkpoint every 2nd frame (SYNC-04.4).
 */
export const OWN_CHECKPOINT_FRAMES = 3;
/** GAME-06.1: after a contact the owner checkpoint comes with every room frame for this long (s). */
export const CONTACT_CHECKPOINT_SECONDS = 0.25;
/** How long after a contact the simulation keeps `collisionNearbyUntil` set (RaceSimulation.markContact). */
const CONTACT_MARK_SECONDS = 3;
/**
 * Whether the room frame at `tick` carries this seat's checkpoint: every OWN_CHECKPOINT_FRAMES-th frame, and every frame
 * just after the car touched a car or barrier. The prediction cannot know a contact before the room reports it, so a
 * prompt, short correction replaces up to 150 ms more of driving on the wrong path.
 */
export function ownCheckpointDue(tick: number, checkpoint: Pick<RacerCheckpoint, 'collisionNearbyUntil' | 'state'>, every = OWN_CHECKPOINT_FRAMES) {
  return tick % (3 * every) === 0 || checkpoint.collisionNearbyUntil - checkpoint.state.time > CONTACT_MARK_SECONDS - CONTACT_CHECKPOINT_SECONDS;
}
/** The room's owner-only message: this seat's checkpoint after `tick` steps of round `round`. */
export interface OwnCheckpointMessage { round: number; tick: number; checkpoint: RacerCheckpoint }
const TICK_MS = 1000 / 60;
/**
 * Prediction never runs further than this ahead of the newest checkpoint (ticks; 2.5 s): beyond it, fall back. The
 * drawn fallback trails the prediction, so switching to it steps the car back; 0.75 s was reached during slow frames
 * with a long measured round trip (CI run #325), so only a frozen connection falls back now.
 */
export const MAX_PREDICTION_TICKS = 150;
/** Visible corrections up to this size (m) blend away; larger ones snap (a respawn or a big contact). */
const BLEND_LIMIT_M = 3;
const BLEND_TAU_MS = 80;

/** SYNC-01.7: a rival as drawn on this device, for predicted contact with your car (the room still decides). */
export interface RivalBody { position: { x: number; z: number }; velocity: { x: number; z: number }; heading: number; elevation: number; movement?: 'grounded' | 'airborne' }
/** How far a drawn rival is carried along its motion to the tick being stepped (ticks, 0.3 s). */
const RIVAL_EXTRAPOLATE_TICKS = 18;
/** A predicted contact or one the room reports keeps the disagreement check quiet for this long (ticks, 1 s). */
const CONTACT_QUIET_TICKS = 60;
/**
 * SYNC-01.7: the drawn rival as a contact body. Its velocity follows its drawn motion since the last frame (its heading
 * when it did not move) at the room's speed.
 */
export function rivalBody(state: { speed: number; movement?: 'grounded' | 'airborne' }, pose: OwnPose, previous?: { x: number; z: number }): RivalBody {
  const dx = previous ? pose.x - previous.x : 0, dz = previous ? pose.z - previous.z : 0, moved = Math.hypot(dx, dz);
  const dir = moved > 0.01 ? { x: dx / moved, z: dz / moved } : { x: Math.cos(pose.heading), z: -Math.sin(pose.heading) };
  return { position: { x: pose.x, z: pose.z }, velocity: { x: dir.x * state.speed, z: dir.z * state.speed }, heading: pose.heading, elevation: pose.y, movement: state.movement };
}

interface Press { ability: Ability; sequence: number; /** Step that applies it (the state after it is `tick`). */ tick: number; confirmed: boolean; /** Its sound already played (once, whatever the replays). */ cued?: boolean }

/**
 * SYNC-01.3–01.5: your own car simulated on this device with the shared 60 Hz rules, from the room's newest owner
 * checkpoint, with your presses applied at the predicted tick and replayed once on each new checkpoint. The room
 * stays authoritative: rivals, contacts, recoveries, standings and the finish come from it, and its next checkpoint
 * replaces the prediction (small visible differences blend away). The car steps beside a finished stand-in so it uses
 * the multi-car rules (P1). SYNC-01.7 (off by default since 2026-12-09, `?ownContact=1` on): contact with the nearest drawn rival is resolved locally too.
 */
export class OwnPredictor {
  private readonly car: RaceSimulation;
  private readonly racers: RaceSimulation[];
  private log = createContactLog();
  private base?: { tick: number; checkpoint: RacerCheckpoint };
  private presses: Press[] = [];
  /** Smoothed room-clock target (ticks) and when it was last read. */
  private clockTick?: number;
  private clockAt = 0;
  private tick = -1;
  private previous?: Pick<RaceState, 'position' | 'elevation' | 'heading'>;
  private dirty = false;
  /** Predicted positions by tick (recent), to notice a line this device compiled differently from the room. */
  private history = new Map<number, { x: number; z: number }>();
  private mismatches = 0;
  /** SYNC-01.6: predicted Hop/Thrust sounds to play now, and those still waiting for the room's own event (ms). */
  private cues: Ability[] = [];
  private awaitingRoom: { ability: Ability; at: number }[] = [];
  /** Set when predictions keep disagreeing with the room by more than contacts explain: the caller falls back. */
  disabled = false;
  private offset?: { x: number; z: number; y: number; heading: number; at: number };
  /** SYNC-01.7: the nearest drawn rival and the (fractional) tick it was drawn beside your car. */
  private rival?: { body: RivalBody; tick: number };
  /** The rival overlapped your car when contacts began (ghost start): no contact until they separate, as in the room. */
  private ghosted = false;
  private contactTick = -Infinity;
  /** Predicted contacts so far (diagnostics). */
  contacts = 0;
  constructor(readonly route: CompiledRoute, readonly track: TrackDefinition, readonly laps: number, readonly round: number) {
    this.car = new RaceSimulation(route, track, laps);
    const standIn = new RaceSimulation(route, track, laps); standIn.state.finished = true;
    this.racers = [this.car, standIn];
  }
  /** The newest authoritative tick this prediction is based on (undefined before the first checkpoint). */
  get baseTick() { return this.base?.tick; }
  /** The predicted state (read-only use: effects, audio, HUD). */
  get state(): Readonly<RaceState> { return this.car.state; }

  accept(message: OwnCheckpointMessage) {
    if (message.round !== this.round || message.checkpoint?.v !== CHECKPOINT_VERSION) return false;
    if (this.base && message.tick <= this.base.tick) return false;
    const predicted = this.history.get(message.tick), truth = message.checkpoint.state.position;
    const quiet = message.checkpoint.collisionNearbyUntil > message.checkpoint.state.time || message.tick - this.contactTick < CONTACT_QUIET_TICKS;
    if (predicted && quiet) this.mismatches = 0;
    else if (predicted) { this.mismatches = Math.hypot(predicted.x - truth.x, predicted.z - truth.z) > 0.5 ? this.mismatches + 1 : 0; if (this.mismatches >= 6) this.disabled = true; }
    this.base = { tick: message.tick, checkpoint: message.checkpoint };
    // A confirmed press the checkpoint already contains is history; an unconfirmed one is kept until the room answers.
    this.presses = this.presses.filter(p => !p.confirmed || p.tick > message.tick);
    this.dirty = true;
    return true;
  }
  /** A press made now: it applies at the next predicted step (the room applies it at the step after it arrives). */
  press(ability: Ability, sequence: number, targetTick: number) {
    if (!this.base || this.presses.some(p => p.sequence === sequence)) return false;
    this.presses.push({ ability, sequence, tick: Math.floor(targetTick) + 1, confirmed: false });
    if (this.presses.length > 16) this.presses.shift();
    this.dirty = true;
    return true;
  }
  /** The room's answer: `fired`/`recharging` at `tick` (the state after that step), or anything else (drop it). */
  confirm(sequence: number, applied: boolean, tick: number) {
    const press = this.presses.find(p => p.sequence === sequence);
    if (!press) return;
    if (!applied) this.presses = this.presses.filter(p => p !== press);
    else { press.tick = tick; press.confirmed = true; }
    this.dirty = true;
  }
  /**
   * The tick to draw at `now`, smoothed from the measured `desired` one: it never runs backwards and moves at 0.5–2×
   * real time, so a new round-trip measurement (which can shrink the lead by many ticks at once) slows the car briefly
   * instead of pulling it back. A target more than 30 ticks ahead of the smoothed clock is taken at once (forwards only).
   */
  target(desired: number, now: number) {
    if (this.clockTick === undefined || !(now > this.clockAt)) {
      this.clockTick = Math.max(this.clockTick ?? -Infinity, desired);
    } else {
      const step = (now - this.clockAt) / TICK_MS, nominal = this.clockTick + step;
      const next = desired - nominal > 30 ? desired : Math.min(nominal + step, Math.max(nominal - step * 0.5, desired));
      this.clockTick = Math.max(this.clockTick, next);
    }
    this.clockAt = now;
    return this.clockTick;
  }
  /** SYNC-01.6: Hop/Thrust sounds the prediction started since the last call (play each once). */
  takeCues() { return this.cues.splice(0); }
  /**
   * SYNC-01.6: the room's own Hop/Thrust event for this car arrived. True when its sound already played from the
   * prediction (skip it); false when it did not (play it, e.g. a press made before prediction could draw).
   */
  heardFromRoom(ability: Ability, now = performance.now()) {
    this.awaitingRoom = this.awaitingRoom.filter(c => now - c.at < 2000);
    const i = this.awaitingRoom.findIndex(c => c.ability === ability);
    if (i < 0) return false;
    this.awaitingRoom.splice(i, 1);
    return true;
  }
  /**
   * SYNC-01.7: the nearest rival as drawn now, beside your car at `atTick` (the target passed to pose), or undefined.
   * Each predicted step meets it there (carried along its motion), so a bump happens where you see the cars touch.
   */
  contactRival(body: RivalBody | undefined, atTick: number) { this.rival = body && { body, tick: atTick }; }
  /** Whether the prediction can draw the car at `target` (fractional ticks on the room's clock). */
  usable(target: number) {
    return !this.disabled && !!this.base && target >= this.base.tick && target - this.base.tick <= MAX_PREDICTION_TICKS;
  }
  /**
   * Your car at fractional tick `target` (room clock): steps the prediction to ceil(target) and interpolates from the
   * tick before, like the local game. Undefined when unusable, finished or recovering (the caller falls back).
   */
  pose(target: number, now: number): OwnPose | undefined {
    if (!this.usable(target)) return undefined;
    const end = Math.ceil(target);
    if (this.dirty || end < this.tick) {
      // Blend the change a new checkpoint makes at this very tick, not the car's own motion since the last frame.
      let old: OwnPose | undefined;
      if (this.tick >= 0 && end >= this.tick) { while (this.tick < end) this.step(); old = this.raw(target, end); }
      const carried = this.currentOffset(now);
      this.replay(end); this.dirty = false;
      const fresh = this.raw(target, end);
      if (old && fresh) {
        const x = carried.x + old.x - fresh.x, z = carried.z + old.z - fresh.z;
        this.offset = Math.hypot(x, z) > BLEND_LIMIT_M ? undefined
          : { x, z, y: carried.y + old.y - fresh.y, heading: carried.heading + angleDelta(fresh.heading, old.heading), at: now };
      }
    } else while (this.tick < end) this.step();
    const raw = this.raw(target, end);
    if (!raw) return undefined;
    const o = this.currentOffset(now);
    return { x: raw.x + o.x, z: raw.z + o.z, y: raw.y + o.y, heading: raw.heading + o.heading };
  }

  private raw(target: number, end: number): OwnPose | undefined {
    const s = this.car.state;
    // A predicted finish holds the car at the line until the room confirms it (the room's car stops there too);
    // falling back here would step the car back to the trailing drawn display (CI run #325).
    if (s.recoveryWaiting || s.time < s.recoveringUntil) return undefined;
    const a = s.finished ? s : this.previous ?? s, alpha = Math.max(0, Math.min(1, target - (end - 1)));
    return { x: a.position.x + (s.position.x - a.position.x) * alpha, z: a.position.z + (s.position.z - a.position.z) * alpha,
      y: a.elevation + (s.elevation - a.elevation) * alpha, heading: a.heading + angleDelta(a.heading, s.heading) * alpha };
  }
  private currentOffset(now: number) {
    const o = this.offset;
    if (!o) return { x: 0, z: 0, y: 0, heading: 0 };
    const k = Math.exp(-Math.max(0, now - o.at) / BLEND_TAU_MS);
    if (k < 0.01) { this.offset = undefined; return { x: 0, z: 0, y: 0, heading: 0 }; }
    return { x: o.x * k, z: o.z * k, y: o.y * k, heading: o.heading * k };
  }

  private replay(end: number) {
    this.car.restore(this.base!.checkpoint);
    this.log = createContactLog();
    this.tick = this.base!.tick; this.previous = undefined;
    // An unconfirmed press older than the checkpoint still applies at the first replayed step (the room has not seen it yet).
    for (const p of this.presses) if (!p.confirmed && p.tick <= this.tick) p.tick = this.tick + 1;
    while (this.tick < end) this.step();
  }
  private step() {
    const next = this.tick + 1;
    for (const p of this.presses) if (p.tick === next) p.ability === 'hop' ? this.car.pressHop() : this.car.pressThrust();
    const s = this.car.state;
    this.previous = { position: { ...s.position }, elevation: s.elevation, heading: s.heading };
    stepRacers(this.racers, this.track, this.tick * RULES.dt, this.log);
    this.meetRival(next);
    for (const event of this.car.drainEvents()) if (event.type === 'hop' || event.type === 'thrust') {
      const press = this.presses.find(p => p.tick === next && p.ability === event.type && !p.cued);
      if (press) { press.cued = true; this.cues.push(press.ability); this.awaitingRoom.push({ ability: press.ability, at: performance.now() }); }
    }
    this.car.takeOutcome('hop'); this.car.takeOutcome('thrust');
    this.tick = next;
    this.history.set(next, { x: s.position.x, z: s.position.z });
    if (this.history.size > 120) this.history.delete(this.history.keys().next().value!);
  }
  /**
   * SYNC-01.7: resolve contact with the drawn rival after the step, with the room's rules for your half of the pair
   * (half the overlap, the shared impulse, the barrier sweep and the speed limit). The rival itself is not moved.
   */
  private meetRival(next: number) {
    const r = this.rival, s = this.car.state;
    if (!r || s.finished || s.recoveryWaiting || s.time < s.recoveringUntil || this.tick * RULES.dt < CONTACT_RULES.ghostStartSeconds) return;
    const ahead = Math.max(-RIVAL_EXTRAPOLATE_TICKS, Math.min(RIVAL_EXTRAPOLATE_TICKS, next - r.tick)) * RULES.dt;
    const b = { ...r.body, position: { x: r.body.position.x + r.body.velocity.x * ahead, z: r.body.position.z + r.body.velocity.z * ahead }, velocity: { ...r.body.velocity } };
    const a = { position: { ...s.position }, velocity: { ...s.velocity }, heading: s.heading, elevation: s.elevation, movement: s.movement };
    const contact = vehicleContact(a, b, this.track);
    const starting = (this.tick - 1) * RULES.dt < CONTACT_RULES.ghostStartSeconds;
    if (starting && contact) this.ghosted = true;
    if (this.ghosted) { if (!contact) this.ghosted = false; return; }
    if (!contact) return;
    contactImpulse(a, b, contact.normal);
    const depth = Math.min(contact.depth + 0.002, this.track.carWidth) / 2, delta = { x: -contact.normal.x * depth, z: -contact.normal.z * depth };
    s.velocity.x = a.velocity.x; s.velocity.z = a.velocity.z;
    separateBody(s, delta, this.track, this.car.allowedHopBarriers({ x: s.position.x + delta.x, z: s.position.z + delta.z }));
    const speed = Math.hypot(s.velocity.x, s.velocity.z);
    if (speed > RULES.maxSpeed) { s.velocity.x *= RULES.maxSpeed / speed; s.velocity.z *= RULES.maxSpeed / speed; }
    s.speed = Math.hypot(s.velocity.x, s.velocity.z);
    this.car.markContact(this.tick * RULES.dt);
    this.contactTick = next; this.contacts++;
  }
}
