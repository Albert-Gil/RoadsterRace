import { angleDelta } from '../core/geometry';
import { PoseCorrection } from './car-pose';
import { sampleRoute } from '../core/route';
import type { CompiledRoute, TrackDefinition } from '../core/types';
import type { CarView } from './protocol';

/** Your own car is shown at most this far ahead of the newest server frame. */
export const OWN_AHEAD_CAP_MS = 200;
/** How far behind / ahead of the last known route distance the car may be found (one section of the line). */
export const SEARCH_BEHIND = 30, SEARCH_AHEAD = 60;
/**
 * SYNC-01.1c: a car this far from its own line or farther leads in world space along its direction of travel; from
 * OFF_LINE_BLEND_M up to there the line and world leads are blended, so there is no step between them.
 */
export const OFF_LINE_BLEND_M = 2, OFF_LINE_WORLD_M = 4;
export interface OwnPose { x: number; z: number; y: number; heading: number }

/**
 * Route distance of the point nearest `p`, projected onto a segment. With `near`, only segments within
 * [near - SEARCH_BEHIND, near + SEARCH_AHEAD] (wrapping at the lap) are considered, so a neighbouring part
 * of the line (a parallel deck, a hairpin's other side) can never be picked.
 */
export function routeDistanceNear(route: CompiledRoute, p: { x: number; z: number }, near?: number) {
  const points = route.points;
  let best = near ?? 0, gap = Infinity;
  const scan = (start: number, end: number) => {
    // Find the first segment whose end reaches the search window.
    let lo = 1, hi = points.length;
    while (lo < hi) {
      const mid = (lo + hi) >>> 1;
      if (points[mid].distance < start) lo = mid + 1;
      else hi = mid;
    }
    for (let i = lo - 1; i < points.length - 1 && points[i].distance <= end; i++) {
      const a = points[i], b = points[i + 1];
      const dx = b.x - a.x, dz = b.z - a.z, length2 = dx * dx + dz * dz || 1;
      const t = Math.min(1, Math.max(0, ((p.x - a.x) * dx + (p.z - a.z) * dz) / length2));
      const x = a.x + dx * t, z = a.z + dz * t, d = (p.x - x) ** 2 + (p.z - z) ** 2;
      if (d < gap) { gap = d; best = a.distance + (b.distance - a.distance) * t; }
    }
  };
  const length = route.length;
  if (near === undefined || length <= 2 * SEARCH_AHEAD) scan(0, length);
  else {
    const center = ((near % length) + length) % length;
    const start = center - SEARCH_BEHIND, end = center + SEARCH_AHEAD;
    if (end >= length) scan(0, end - length);
    scan(Math.max(0, start), Math.min(length, end));
    if (start < 0) scan(start + length, length);
  }
  return best;
}

/** Route distances of every takeoff lip on this line: the end of an automatic ramp, or a manual Hop gap's edge. */
export function lipDistances(route: CompiledRoute, track: TrackDefinition) {
  return (route.crossings ?? []).map(c => c.entryDistance + (track.jumps?.find(j => j.id === c.id)?.rampLength ?? 0)).sort((a, b) => a - b);
}

/**
 * The lead pose: the server pose moved `aheadMs` along your own line at its current speed, keeping its offset
 * from the line, but never past the next takeoff lip (only the room decides a takeoff). Null in flight, during
 * a recovery, after the finish or with no lead.
 */
export function ownCarAhead(route: CompiledRoute, car: CarView, aheadMs: number, height?: (p: { x: number; z: number }) => number | undefined,
  near?: number, lips: readonly number[] = []): OwnPose | null {
  const ahead = Math.min(OWN_AHEAD_CAP_MS, aheadMs);
  if (!(ahead > 0) || car.finished || car.movement !== 'grounded' || car.recoveryWaiting || car.time < car.recoveringUntil) return null;
  return leadFromDistance(route, car, ahead, height, routeDistanceNear(route, car.position, near), lips);
}

type GroundHeight = (position: { x: number; z: number }) => number | undefined;

/**
 * `p` moved from line point `a` to line point `b`, keeping its offset from the line: the offset turns with the
 * line, so a car wide of a bend stays beside the same point of its line instead of drifting along it.
 */
function carryOffset(a: { x: number; z: number; heading: number }, b: { x: number; z: number; heading: number }, p: { x: number; z: number }) {
  let turn = b.heading - a.heading; turn = Math.atan2(Math.sin(turn), Math.cos(turn));
  const ox = p.x - a.x, oz = p.z - a.z, c = Math.cos(turn), s = Math.sin(turn);
  return { x: b.x + ox * c + oz * s, z: b.z - ox * s + oz * c, turn };
}

/**
 * SYNC-01.1b: how fast the car advances along its line, from the geometry at this moment rather than frame-to-frame
 * projection. Its velocity along the line's direction, divided by 1 − κ·n (κ the line's signed turn rate, n the
 * car's signed offset towards the inside): wide of a bend a car covers less of its line than its speed, inside it
 * more. On a straight, aligned with the line, this is exactly the car's speed. Also returns the distance from the line.
 */
export function lineProgress(route: CompiledRoute, car: Pick<CarView, 'position' | 'heading' | 'speed' | 'slipAngle'>, d0: number) {
  const here = sampleRoute(route, d0);
  const turnRate = angleDelta(sampleRoute(route, d0 - 2).heading, sampleRoute(route, d0 + 2).heading) / 4;
  const ox = car.position.x - here.x, oz = car.position.z - here.z;
  // Direction is (sin h, cos h); a growing heading turns it towards (cos h, −sin h), the inside of a bend with κ > 0.
  const inside = ox * Math.cos(here.heading) - oz * Math.sin(here.heading);
  const travel = car.heading - (car.slipAngle ?? 0);
  const along = car.speed * Math.cos(angleDelta(here.heading, travel));
  const rate = along / Math.max(0.25, 1 - turnRate * inside);
  return { rate: Math.min(2 * car.speed, Math.max(0, rate)), offLine: Math.hypot(ox, oz), travel };
}

/** 0 on or near the line, 1 at OFF_LINE_WORLD_M or farther (SYNC-01.1c). */
export const offLineWeight = (offLine: number) => Math.min(1, Math.max(0, (offLine - OFF_LINE_BLEND_M) / (OFF_LINE_WORLD_M - OFF_LINE_BLEND_M)));

function leadFromDistance(route: CompiledRoute, car: CarView, ahead: number, height: GroundHeight | undefined, d0: number, lips: readonly number[]): OwnPose {
  const { rate, offLine, travel } = lineProgress(route, car, d0);
  const free = d0 + rate * ahead / 1000;
  let d1 = free;
  // At or just past a lip while still grounded, the room has not confirmed a takeoff yet: hold the car there.
  for (const lip of lips) for (const at of [lip, lip + route.length]) if (at > d0 - 2 && at < d1) d1 = Math.max(d0, at);
  const from = sampleRoute(route, d0), to = sampleRoute(route, d1);
  const line = carryOffset(from, to, car.position);
  let x = line.x, z = line.z, heading = car.heading + line.turn;
  const k = offLineWeight(offLine);
  if (k > 0) {
    // SYNC-01.1c: far from its line, move the car straight along its direction of travel (a lip hold still shortens it).
    const share = free > d0 ? (d1 - d0) / (free - d0) : 1, reach = car.speed * ahead / 1000 * share;
    const wx = car.position.x + Math.sin(travel) * reach, wz = car.position.z + Math.cos(travel) * reach;
    x += (wx - x) * k; z += (wz - z) * k; heading -= line.turn * k;
  }
  return { x, z, y: height?.({ x, z }) ?? car.elevation, heading };
}

type Mode = 'lead' | 'flight' | 'buffer';
/**
 * Where your own car is drawn online, frame by frame. Grounded: the lead pose (stopping at lips). In flight:
 * sample the recent authoritative path. Blend landing into the grounded lead.
 * Ease longitudinal corrections while moving and settle to the confirmed pose after a stop.
 * Recovery starts from the authoritative pose.
 */
export class OwnCarDisplay {
  private serverDistance?: number;
  private serverCar?: CarView;
  private correction = new PoseCorrection();
  private visible?: { at: number; pose: OwnPose };
  private recoveries = -1;
  private shown?: { pose: OwnPose; distance: number; mode: Mode };
  private handoff?: { offset: { x: number; z: number; y: number }; start: number; duration: number };
  /** Previous grounded-lead target, so a new pose can be eased instead of snapped. */
  private leadSample?: { now: number; distance: number };
  /** SYNC-01.1c: off-line weight and direction of travel of the newest room car. */
  private offLine = { weight: 0, travel: 0 };
  private readonly lips: number[];
  /** Diagnostics for the last frame (the latency spec reports it with each press). */
  state: { mode?: Mode; catchingUp: boolean; serverDistance?: number; shownDistance?: number; leadMs: number } = { catchingUp: false, leadMs: 0 };
  constructor(readonly route: CompiledRoute, readonly track: TrackDefinition) { this.lips = lipDistances(route, track); }

  /** The room's car on the line, searched near its last distance; a clearly closer point elsewhere wins (a lost track). */
  private locate(p: { x: number; z: number }, near?: number) {
    const windowed = routeDistanceNear(this.route, p, near);
    if (near === undefined) return windowed;
    const gap = (d: number) => { const q = sampleRoute(this.route, d); return Math.hypot(q.x - p.x, q.z - p.z); };
    const localGap = gap(windowed);
    if (localGap <= 4) return windowed;
    const global = routeDistanceNear(this.route, p);
    return gap(global) + 4 < localGap ? global : windowed;
  }

  private wrap(delta: number) {
    if (delta > this.route.length / 2) return delta - this.route.length;
    if (delta < -this.route.length / 2) return delta + this.route.length;
    return delta;
  }

  /** Keep a grounded lead from crossing the next takeoff lip before the room does. */
  private beforeLip(fromDistance: number, distance: number) {
    let d1 = distance;
    for (const lip of this.lips) for (const at of [lip, lip + this.route.length]) if (at > fromDistance - 2 && at < d1) d1 = Math.max(fromDistance, at);
    return d1;
  }

  /** `from` moved along the line to `distance`, keeping its offset from the line. */
  private along(from: OwnPose, fromDistance: number, distance: number, y: number): OwnPose {
    const { x, z, turn } = carryOffset(sampleRoute(this.route, fromDistance), sampleRoute(this.route, distance), from);
    return { x, z, y, heading: from.heading + turn };
  }

  /**
   * GAME-06.1: far from the line a route distance is not a usable clock: it can jump more than a metre while the car
   * moves 0.16 m, and easing by it left the drawn car metres behind. There the line-eased pose `onLine` gives way to
   * `world`, a pose that follows the car itself, by the off-line weight.
   */
  private offLinePose(onLine: OwnPose, world: OwnPose): OwnPose {
    const k = this.offLine.weight;
    if (k <= 0) return onLine;
    if (k >= 1) return world;
    return { x: onLine.x + (world.x - onLine.x) * k, z: onLine.z + (world.z - onLine.z) * k, y: onLine.y + (world.y - onLine.y) * k,
      heading: onLine.heading + angleDelta(onLine.heading, world.heading) * k };
  }

  update(now: number, car: CarView, leadMs: number, buffered: OwnPose | undefined, height?: GroundHeight, flight?: OwnPose): OwnPose {
    const recovered = car.recoveryCount !== this.recoveries;
    const newPose = car !== this.serverCar;
    if (recovered) {
      this.recoveries = car.recoveryCount; this.serverDistance = undefined; this.shown = undefined; this.handoff = undefined; this.leadSample = undefined;
    }
    if (newPose || this.serverDistance === undefined) this.serverDistance = this.locate(car.position, this.serverDistance);
    this.serverCar = car;
    const progress = lineProgress(this.route, car, this.serverDistance);
    this.offLine = { weight: offLineWeight(progress.offLine), travel: progress.travel };
    const recovering = car.recoveryWaiting || car.time < car.recoveringUntil;
    /** Metres the car travels during this drawn frame. */
    const advance = this.visible ? car.speed * Math.min(250, Math.max(0, now - this.visible.at)) / 1000 : 0;
    // SYNC-01.1: when the lead reaches zero (a frame arriving exactly on time), a grounded car already on its lead stays
    // there at the newest confirmed pose instead of dropping to the buffered pose for a frame. The countdown (never
    // on the lead), flight, recovery and the finish keep their own paths.
    const holdLead = leadMs === 0 && this.shown?.mode === 'lead' && !recovered;
    const lead = (leadMs > 0 || holdLead) && !car.finished && car.movement === 'grounded' && !recovering
      ? leadFromDistance(this.route, car, Math.min(OWN_AHEAD_CAP_MS, leadMs), height, this.serverDistance, this.lips) : null;
    const latest: OwnPose = { x: car.position.x, z: car.position.z, y: car.elevation, heading: car.heading };
    const mode: Mode = lead ? 'lead' : car.movement === 'airborne' && !car.finished ? 'flight' : 'buffer';
    const target = lead ?? (mode === 'flight' ? flight ?? latest : recovered || recovering ? latest : buffered ?? latest);
    const previous = this.shown;
    let pose: OwnPose, distance: number, catchingUp = false;
    // Ease longitudinal corrections on consecutive lead frames.
    if (this.shown?.mode === 'lead' && mode === 'lead') {
      const targetDistance = routeDistanceNear(this.route, target, this.shown.distance);
      const gap = this.wrap(targetDistance - this.shown.distance);
      // Ordinary travel uses the full frame interval, even when software rendering stalls.
      const dt = this.leadSample ? Math.max(0, now - this.leadSample.now) : 0;
      const correctionDt = Math.min(250, dt);
      const moved = this.leadSample ? this.wrap(targetDistance - this.leadSample.distance) : 0;
      const forward = dt > 0 ? Math.max(0, moved / (dt / 1000)) : 0;
      if (gap >= -0.05) {
        const natural = car.speed * Math.max(dt, 16) / 1000 + 0.2;
        let step = gap;
        if (dt > 0 && gap > natural) {
          const drive = Math.min(car.speed, forward) * dt / 1000;
          const correction = Math.max(0, gap - drive);
          const duration = Math.max(200, 1500 * correction / Math.max(5, car.speed));
          step = Math.min(gap, drive + correction * (1 - Math.exp(-correctionDt / (duration / 3))));
        }
        distance = this.beforeLip(this.shown.distance, this.shown.distance + Math.max(0, step));
        const travel = distance - this.shown.distance;
        if (travel >= gap - 0.02) { pose = target; distance = targetDistance; }
        else {
          const y = this.shown.pose.y + (target.y - this.shown.pose.y) * (gap > 0 ? travel / gap : 0);
          pose = this.offLinePose(this.along(this.shown.pose, this.shown.distance, distance, y), target);
        }
      } else {
        const back = -gap, duration = Math.max(200, 1500 * back / Math.max(5, car.speed)), closeRate = back / (duration / 1000);
        const shownRate = forward <= 0 ? 0 : Math.min(forward, Math.max(forward * 0.25, forward - closeRate));
        // A low-FPS frame can cover several updates. Keep the stopped-car correction small per draw.
        const step = forward <= 0 && car.speed <= 1
          ? -Math.min(back * (1 - Math.exp(-correctionDt / 150)), 0.012 * correctionDt, 1)
          : Math.min(shownRate * dt / 1000, Math.max(0, car.speed) * dt / 1000 + 0.02);
        distance = this.beforeLip(this.shown.distance, this.shown.distance + step);
        pose = this.offLinePose(this.along(target, targetDistance, distance, target.y), target);
        catchingUp = true;
      }
      distance += this.wrap(targetDistance - distance) * this.offLine.weight;
      this.leadSample = { now, distance: targetDistance };
      this.handoff = undefined;
    } else {
      const blendFrom = (from: OwnPose) => {
        const offset = { x: from.x - target.x, z: from.z - target.z, y: from.y - target.y };
        this.handoff = { offset, start: now, duration: Math.max(200, 1500 * Math.hypot(offset.x, offset.z) / Math.max(5, car.speed)) };
      };
      // Preserve continuity when the flight or buffered pose is behind the lead.
      const blended = () => {
        if (this.handoff && now - this.handoff.start >= this.handoff.duration) this.handoff = undefined;
        const k = this.handoff ? 1 - (now - this.handoff.start) / this.handoff.duration : 0;
        return this.handoff ? { x: target.x + this.handoff.offset.x * k, z: target.z + this.handoff.offset.z * k, y: target.y + this.handoff.offset.y * k, heading: target.heading } : target;
      };
      pose = blended(); distance = routeDistanceNear(this.route, pose, this.shown?.distance ?? this.serverDistance);
      if (this.shown) {
        let back = this.shown.distance - distance;
        if (back > this.route.length / 2) back -= this.route.length; else if (back < -this.route.length / 2) back += this.route.length;
        if (back > 0.05 && back < 25) {
          // GAME-06.1: a confirmed takeoff keeps the car moving through this frame; holding it froze every takeoff once.
          const carry = mode === 'flight' ? advance : 0, held = this.shown.pose;
          const from = { ...held, x: held.x + Math.sin(this.offLine.travel) * carry, z: held.z + Math.cos(this.offLine.travel) * carry };
          blendFrom(from); pose = from; distance = this.shown.distance + carry; catchingUp = true;
        }
      }
      this.leadSample = mode === 'lead'
        ? { now, distance: routeDistanceNear(this.route, target, this.shown?.distance ?? this.serverDistance) }
        : undefined;
    }
    this.state = { mode, catchingUp, serverDistance: this.serverDistance, shownDistance: distance, leadMs };
    this.shown = { pose, distance, mode };
    const reset = !previous || recovered || car.finished || recovering;
    const enteringLead = previous?.mode !== mode && mode === 'lead';
    // Preserve forward travel along the line while absorbing lateral, elevation and heading corrections.
    const expected = mode === 'lead' && previous?.mode === 'lead' && newPose
      ? this.offLinePose(this.along(previous.pose, previous.distance, distance, previous.pose.y), { ...previous.pose,
        x: previous.pose.x + Math.sin(this.offLine.travel) * advance, z: previous.pose.z + Math.cos(this.offLine.travel) * advance }) : undefined;
    const revised = !!expected && (Math.hypot(expected.x - pose.x, expected.z - pose.z) > 0.10 ||
      Math.abs(expected.y - pose.y) > 0.15 || Math.abs(angleDelta(expected.heading, pose.heading)) > 0.08);
    let visible = this.correction.sample(pose, now, enteringLead || revised, reset, expected);
    if (!reset && this.visible && now - this.visible.at <= 500 && car.movement === 'grounded' && car.speed > 1) {
      // The correction offset can decay faster than the car moves. Keep that decay from pulling
      // the visible car backwards down its line, while letting lateral and height corrections settle.
      // Far from the line (GAME-06.1) it may not step back along the line's direction at all: the car can be sliding
      // at an angle there, so its heading does not say which way is back.
      const before = this.visible.pose, off = this.offLine.weight;
      const along = off > 0 ? sampleRoute(this.route, distance).heading : before.heading;
      const dx = Math.sin(along), dz = Math.cos(along);
      const reverse = (before.x - visible.x) * dx + (before.z - visible.z) * dz;
      const correction = Math.max(0, reverse - 0.25 * (1 - off));
      if (correction > 0) visible = { ...visible, x: visible.x + dx * correction, z: visible.z + dz * correction };
    }
    this.visible = { at: now, pose: visible };
    return visible;
  }
}
