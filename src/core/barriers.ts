import { angleDelta, clamp, distance, mix } from './geometry';
import type { Point, TrackBarrier, TrackDefinition } from './types';
import { VEHICLE_DIMENSIONS } from './vehicle-size';

const dot = (a: Point, b: Point) => a.x * b.x + a.z * b.z;
const sub = (a: Point, b: Point): Point => ({ x: a.x - b.x, z: a.z - b.z });
// Track definitions are immutable during a race. Broad-phase bounds avoid distant polygon work.
const boundsCache = new WeakMap<TrackBarrier, { minX: number; maxX: number; minZ: number; maxZ: number; area: number }>();
function bounds(barrier: TrackBarrier) {
  let value = boundsCache.get(barrier);
  if (!value) {
    const v = barrier.footprint;
    value = { minX: Math.min(...v.map(p => p.x)), maxX: Math.max(...v.map(p => p.x)), minZ: Math.min(...v.map(p => p.z)), maxZ: Math.max(...v.map(p => p.z)), area: v.reduce((sum, p, i) => { const n = v[(i + 1) % v.length]; return sum + p.x * n.z - n.x * p.z; }, 0) };
    boundsCache.set(barrier, value);
  }
  return value;
}
function closest(p: Point, a: Point, b: Point) {
  const d = sub(b, a), t = clamp(dot(sub(p, a), d) / (dot(d, d) || 1), 0, 1);
  return mix(a, b, t);
}
export function insideBarrier(p: Point, barrier: TrackBarrier) {
  return insidePolygon(p, barrier.footprint);
}
export function insidePolygon(p: Point, v: readonly Point[]) {
  let inside = false;
  for (let i = 0, j = v.length - 1; i < v.length; j = i++) {
    const a = v[i], b = v[j];
    if ((a.z > p.z) !== (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside;
  }
  return inside;
}
function segmentPair(a: Point, b: Point, c: Point, d: Point) {
  const ab = sub(b, a), cd = sub(d, c), ac = sub(c, a), cross = ab.x * cd.z - ab.z * cd.x;
  if (Math.abs(cross) > 1e-9) {
    const t = (ac.x * cd.z - ac.z * cd.x) / cross, u = (ac.x * ab.z - ac.z * ab.x) / cross;
    if (t >= 0 && t <= 1 && u >= 0 && u <= 1) { const p = mix(a, b, t); return { p, q: p, gap: 0 }; }
  }
  const pairs = [[a, closest(a, c, d)], [b, closest(b, c, d)], [closest(c, a, b), c], [closest(d, a, b), d]];
  return pairs.map(([p, q]) => ({ p, q, gap: distance(p, q) })).sort((x, y) => x.gap - y.gap)[0];
}

/**
 * Planar bounds of every barrier in an array, packed [minX, maxX, minZ, maxZ] per barrier, cached per array identity.
 * Invariant: a published barrier array is never reordered or edited in place (`TrackDefinition.barriers` is readonly
 * and the registered circuits' arrays are frozen); to change barriers, publish a new array. Local filtered arrays built
 * by route checks are new arrays and get their own entry.
 */
const boxCache = new WeakMap<readonly TrackBarrier[], Float64Array>();
function barrierBoxes(barriers: readonly TrackBarrier[]) {
  let boxes = boxCache.get(barriers);
  if (!boxes) { boxes = new Float64Array(barriers.length * 4); barriers.forEach((barrier, k) => { const b = bounds(barrier); boxes!.set([b.minX, b.maxX, b.minZ, b.maxZ], k * 4); }); boxCache.set(barriers, boxes); }
  return boxes;
}
/** Full longitudinal capsule, independent of artwork. Positive depth means overlap. */
export function barrierContact(position: Point, heading: number, track: TrackDefinition, clearance = 0, elevation = 0, protectFlight = false, permitted: readonly string[] = []) {
  return barrierContactUsing('bounds', position, heading, track, clearance, elevation, protectFlight, permitted);
}
/**
 * `'bounds'` (used by the game since B05, plan §9 O1): each barrier is rejected on its cached planar box before any
 * other test; no other test depends on that one, so the result is exactly the original's. `'scan'` keeps the original
 * order of checks as the reference for equivalence tests (`tests/unit/barrier-lookup.test.ts`). Barriers are visited in
 * their authored order either way; ties keep the earlier barrier.
 */
export function barrierContactUsing(lookup: 'scan' | 'bounds', position: Point, heading: number, track: TrackDefinition, clearance = 0, elevation = 0, protectFlight = false, permitted: readonly string[] = []) {
  const radius = track.carWidth / 2 + clearance, half = (track.carLength - track.carWidth) / 2;
  const axis = { x: Math.sin(heading) * half, z: Math.cos(heading) * half };
  const a = sub(position, axis), b = { x: position.x + axis.x, z: position.z + axis.z };
  // The capsule's planar box (same arithmetic as the per-barrier test below, so rejecting on it first is exact).
  const hiX = Math.max(a.x, b.x) + radius, loX = Math.min(a.x, b.x) - radius, hiZ = Math.max(a.z, b.z) + radius, loZ = Math.min(a.z, b.z) - radius;
  let result: { depth: number; normal: Point; point: Point; barrier: TrackBarrier } | null = null;
  const barriers = track.barriers, boxes = lookup === 'bounds' ? barrierBoxes(barriers) : undefined;
  for (let k = 0; k < barriers.length; k++) {
    // Planar rejection first: no other test below depends on it, and it is the cheapest (B05).
    if (boxes && (hiX < boxes[k * 4] || loX > boxes[k * 4 + 1] || hiZ < boxes[k * 4 + 2] || loZ > boxes[k * 4 + 3])) continue;
    const barrier = barriers[k];
    // A hull top is walkable support, not a horizontal wall on a graded deck transfer.
    // Airborne queries retain its true vertical bounds for landing-edge impacts.
    if(barrier.deckSurfaceId&&!protectFlight&&track.decks)continue;
    // Above-road obstacles protect the infield/rails in this milestone. Submerged
    // landing faces retain their real height so an approved jump can pass above.
    if(barrier.kind==='cliff-face'&&barrier.sectionId===position.sectionId)continue;
    let top = (barrier.baseHeight ?? 0) + barrier.height;
    if (barrier.slopedFace) {
      const f = barrier.slopedFace, dx = f.lip.x - f.toe.x, dz = f.lip.z - f.toe.z, length = Math.hypot(dx, dz) || 1;
      // Highest point reached by the complete capsule, including its round ends.
      const reach = Math.abs(axis.x * dx + axis.z * dz) / length + radius;
      const p = { x: position.x + dx / length * reach, z: position.z + dz / length * reach };
      const t = clamp(((p.x - f.toe.x) * dx + (p.z - f.toe.z) * dz) / (length * length), 0, 1);
      top = f.toeHeight + (f.lipHeight - f.toeHeight) * t;
    }
    const crossingFace = barrier.kind==='cliff-face'&&permitted.includes(barrier.id);
    const jumpable = barrier.kind!=='cliff-face'&&permitted.includes(barrier.id);
    const protectedColumn = protectFlight && !jumpable && !crossingFace && top > (barrier.slopedFace ? position.y ?? 0 : 0) + 1e-6
      && (!track.sections || barrier.kind==='infield' || barrier.kind==='cliff-face' || barrier.sectionId===position.sectionId);
    if (!protectedColumn && (elevation >= top + (jumpable ? 0.15 : 0) - 1e-6 || elevation + VEHICLE_DIMENSIONS.height <= (barrier.baseHeight ?? 0))) continue;
    const box = bounds(barrier);
    if (!boxes && (hiX < box.minX || loX > box.maxX || hiZ < box.minZ || loZ > box.maxZ)) continue;
    const inside = insideBarrier(position, barrier), v = barrier.footprint;
    let nearest: ReturnType<typeof segmentPair> | null = null, outward: Point = { x: 0, z: 1 };
    const area = box.area;
    for (let i = 0; i < v.length; i++) {
      const c = v[i], d = v[(i + 1) % v.length], pair = segmentPair(a, b, c, d);
      if (!nearest || pair.gap < nearest.gap) {
        nearest = pair; const edge = sub(d, c), length = Math.hypot(edge.x, edge.z) || 1, sign = area >= 0 ? 1 : -1;
        outward = { x: edge.z / length * sign, z: -edge.x / length * sign };
      }
    }
    if (!nearest) continue;
    const depth = inside ? radius + nearest.gap : radius - nearest.gap;
    if (depth < -1e-7 || result && depth <= result.depth) continue;
    const normal = nearest.gap > 1e-7 && !inside ? { x: (nearest.p.x - nearest.q.x) / nearest.gap, z: (nearest.p.z - nearest.q.z) / nearest.gap } : outward;
    result = { depth, normal, point: nearest.q, barrier };
  }
  return result;
}

/** Bounded swept capsule: samples are closer than 1/5 of its radius, including rotational motion. */
export function sweepVehicle(from: Point, to: Point, oldHeading: number, heading: number, velocity: Point, track: TrackDefinition, fromHeight = 0, toHeight = fromHeight, protectFlight = false, permitted: readonly string[] = []) {
  const angle = angleDelta(oldHeading, heading), travel = distance(from, to) + Math.abs(angle) * track.carLength / 2;
  const steps = Math.max(1, Math.ceil(travel / 0.18));
  let position = { ...from }, motion = { x: (to.x - from.x) / steps, z: (to.z - from.z) / steps }, v = { ...velocity };
  let impact = 0, point: Point | undefined, collided = false;
  for (let i = 1; i <= steps; i++) {
    position = { ...position, x: position.x + motion.x, z: position.z + motion.z };
    for (let pass = 0; pass < 4; pass++) {
      const contact = barrierContact(position, oldHeading + angle * i / steps, track, 0, fromHeight + (toHeight - fromHeight) * i / steps, protectFlight, permitted);
      if (!contact) break;
      collided = true; const n = contact.normal, incoming = Math.min(0, dot(v, n));
      impact = Math.max(impact, -incoming); point = contact.point;
      position.x += n.x * (contact.depth + 0.002); position.z += n.z * (contact.depth + 0.002);
      const friction = 1 - Math.min(0.2, -incoming * 0.007);
      v = { x: (v.x - n.x * incoming) * friction, z: (v.z - n.z * incoming) * friction };
      const blocked = Math.min(0, dot(motion, n)); motion = { x: (motion.x - n.x * blocked) * friction, z: (motion.z - n.z * blocked) * friction };
    }
  }
  return { position, velocity: v, impact, point, collided };
}

export function blockedRouteSection(points: Point[], track: TrackDefinition, permitted: readonly string[] = []) {
  const physical = permitted.length ? { ...track, barriers: track.barriers.filter(b => !permitted.includes(b.id)) } : track;
  for (let i = 1; i < points.length; i++) {
    const a = points[i - 1], b = points[i];
    // The capsule at every sample fits inside this swept rectangle. After a
    // car contact most steering probes cross clear road for up to three seconds.
    const reach = track.carLength / 2 + 0.12 + 1e-8;
    const minX = Math.min(a.x, b.x) - reach, maxX = Math.max(a.x, b.x) + reach;
    const minZ = Math.min(a.z, b.z) - reach, maxZ = Math.max(a.z, b.z) + reach;
    const nearby = physical.barriers.filter(barrier => {
      const box = bounds(barrier);
      return box.maxX >= minX && box.minX <= maxX && box.maxZ >= minZ && box.minZ <= maxZ;
    });
    if (!nearby.length) continue;
    const local = { ...physical, barriers: nearby };
    const localCrossing = track.sections ? { ...local, barriers: nearby.filter(b => b.kind !== 'cliff-face') } : local;
    const heading = Math.atan2(b.x - a.x, b.z - a.z), count = Math.max(1, Math.ceil(distance(a, b) / 0.4));
    for (let j = 0; j <= count; j++) {
      const p = mix(a, b, j / count);
      const approvedCrossing=track.sections&&track.jumps?.some(j=>j.kind==='crest'&&p.courseProgress!==undefined&&p.courseProgress>=j.entryProgress&&p.courseProgress<=j.exitProgress&&Math.abs((p.x-j.from.x)*j.forward.z-(p.z-j.from.z)*j.forward.x)<=(j.width-track.carWidth)/2);
      if (barrierContact(p, heading, approvedCrossing?localCrossing:local, 0.12, (track.sections||track.terrain) ? p.y??0 : 0)) return { point: p, section: [a, b] };
    }
  }
  return null;
}

/**
 * Per-point vehicle contact along a drawn line (capsule at the point, heading along the line,
 * no extra clearance). Used to mark hazards; the line itself is never rejected for them.
 */
export function routeContacts(points: Point[], track: TrackDefinition, permitted: readonly string[] = []): boolean[] {
  const physical = permitted.length ? { ...track, barriers: track.barriers.filter(b => !permitted.includes(b.id)) } : track;
  const crossingPhysical = track.sections ? { ...physical, barriers: physical.barriers.filter(b => b.kind !== 'cliff-face') } : physical;
  return points.map((p, i) => {
    const a = points[Math.max(0, i - 1)], b = points[Math.min(points.length - 1, i + 1)], heading = Math.atan2(b.x - a.x, b.z - a.z);
    const approvedCrossing = track.sections && track.jumps?.some(j => j.kind === 'crest' && p.courseProgress !== undefined && p.courseProgress >= j.entryProgress && p.courseProgress <= j.exitProgress && Math.abs((p.x - j.from.x) * j.forward.z - (p.z - j.from.z) * j.forward.x) <= (j.width - track.carWidth) / 2);
    return !!barrierContact(p, heading, approvedCrossing ? crossingPhysical : physical, 0, (track.sections||track.terrain) ? p.y ?? 0 : 0);
  });
}
