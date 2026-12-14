import { clamp, distance, lerp, mix } from './geometry';
import type { Point } from './types';

/**
 * Exact nearest-segment search without scanning a whole course. Segments are listed in every cell
 * of a uniform x/z grid their bounding box overlaps. Rings of cells are searched outward until the
 * best distance found is below the ring radius: any segment not yet listed lies wholly outside the
 * searched block, at least that far away. Callers then score the candidates in their original order,
 * so the choice (ties included) is exactly the full scan's.
 */
const CELL = 16;
export interface SegmentGrid { minX: number; minZ: number; cols: number; rows: number; cells: number[][]; stamp: Int32Array; visit: number; ends: (index: number) => [Point, Point] }

export function segmentGrid(count: number, ends: (index: number) => [Point, Point]): SegmentGrid {
  let minX = Infinity, minZ = Infinity, maxX = -Infinity, maxZ = -Infinity;
  for (let i = 0; i < count; i++) for (const p of ends(i)) { minX = Math.min(minX, p.x); maxX = Math.max(maxX, p.x); minZ = Math.min(minZ, p.z); maxZ = Math.max(maxZ, p.z); }
  if (!count) minX = minZ = maxX = maxZ = 0;
  const cols = Math.floor((maxX - minX) / CELL) + 1, rows = Math.floor((maxZ - minZ) / CELL) + 1, cells = Array.from({ length: cols * rows }, () => [] as number[]);
  for (let i = 0; i < count; i++) {
    const [a, b] = ends(i), x0 = Math.floor((Math.min(a.x, b.x) - minX) / CELL), x1 = Math.floor((Math.max(a.x, b.x) - minX) / CELL);
    const z0 = Math.floor((Math.min(a.z, b.z) - minZ) / CELL), z1 = Math.floor((Math.max(a.z, b.z) - minZ) / CELL);
    for (let z = z0; z <= z1; z++) for (let x = x0; x <= x1; x++) cells[z * cols + x].push(i);
  }
  return { minX, minZ, cols, rows, cells, stamp: new Int32Array(count), visit: 0, ends };
}

/** Indices (ascending) of every segment that could be nearest to p. */
export function nearbySegments(p: Point, g: SegmentGrid): number[] {
  const ix = Math.floor((p.x - g.minX) / CELL), iz = Math.floor((p.z - g.minZ) / CELL), found: number[] = [], visit = ++g.visit;
  let best = Infinity;
  for (let r = 0; ; r++) {
    for (let z = iz - r; z <= iz + r; z++) {
      if (z < 0 || z >= g.rows) continue;
      const step = z === iz - r || z === iz + r ? 1 : 2 * r || 1;
      for (let x = ix - r; x <= ix + r; x += step) {
        if (x < 0 || x >= g.cols) continue;
        for (const index of g.cells[z * g.cols + x]) {
          if (g.stamp[index] === visit) continue;
          g.stamp[index] = visit; found.push(index);
          const [a, b] = g.ends(index), dx = b.x - a.x, dz = b.z - a.z, t = clamp(((p.x - a.x) * dx + (p.z - a.z) * dz) / (dx * dx + dz * dz || 1), 0, 1);
          best = Math.min(best, Math.hypot(p.x - lerp(a.x, b.x, t), p.z - lerp(a.z, b.z, t)));
        }
      }
    }
    if (best < r * CELL - 1e-6 || (ix - r <= 0 && iz - r <= 0 && ix + r >= g.cols - 1 && iz + r >= g.rows - 1)) break;
    // Far from the course the rings grow faster than the course: score every segment instead.
    if ((2 * r + 3) ** 2 > g.stamp.length) return Array.from(g.stamp, (_, index) => index);
  }
  return found.sort((a, b) => a - b);
}

const polylineGrids = new WeakMap<Point[], SegmentGrid>();
/** Same result as projectToPolyline(point, points, distances), searching only nearby segments. */
export function projectToPolylineNear(point: Point, points: Point[], distances: number[]) {
  let grid = polylineGrids.get(points);
  if (!grid) { grid = segmentGrid(Math.max(0, points.length - 1), i => [points[i], points[i + 1]]); polylineGrids.set(points, grid); }
  let best = { distance: Infinity, progress: 0, point: points[0] };
  for (const i of nearbySegments(point, grid)) {
    const a = points[i], b = points[i + 1], dx = b.x - a.x, dz = b.z - a.z;
    const t = clamp(((point.x - a.x) * dx + (point.z - a.z) * dz) / (dx * dx + dz * dz || 1), 0, 1);
    const candidate = mix(a, b, t), gap = distance(point, candidate);
    if (gap < best.distance) best = { distance: gap, progress: lerp(distances[i], distances[i + 1], t), point: candidate };
  }
  return best;
}

/** Exact distance from p to segment i (the same arithmetic as `nearbySegments` and `projectToPolylineNear`). */
function segmentDistance(p: Point, a: Point, b: Point) {
  const dx = b.x - a.x, dz = b.z - a.z, t = clamp(((p.x - a.x) * dx + (p.z - a.z) * dz) / (dx * dx + dz * dz || 1), 0, 1);
  return Math.hypot(p.x - lerp(a.x, b.x, t), p.z - lerp(a.z, b.z, t));
}
const segmentBoxes = new WeakMap<SegmentGrid, Float64Array>();
function boxesOf(g: SegmentGrid) {
  let boxes = segmentBoxes.get(g);
  if (!boxes) { boxes = new Float64Array(g.stamp.length * 4); for (let i = 0; i < g.stamp.length; i++) { const [a, b] = g.ends(i); boxes.set([Math.min(a.x, b.x), Math.max(a.x, b.x), Math.min(a.z, b.z), Math.max(a.z, b.z)], i * 4); } segmentBoxes.set(g, boxes); }
  return boxes;
}
/** Per-caller memory of the last winning segment (one per racer). */
export interface PolylineHint { segment: number }
/**
 * Exactly `projectToPolylineNear(point, points, distances).distance` (plan B05 change 3), for callers that need only the
 * distance (the surface). It visits the same rings and candidates and returns the minimum of the same exact distances,
 * which does not depend on their order, but it projects each candidate at most once, and with a `hint` it starts from
 * the caller's previous winning segment, measured from the **current** point, and skips projecting a candidate whose
 * planar box is already farther than the best so far (a box is never farther than its segment; 1e-6 m margin). The seed
 * cannot end the search earlier: a segment closer than the ring radius lies in a cell the ring has already visited.
 */
export function polylineDistanceNear(point: Point, points: Point[], hint?: PolylineHint) {
  let g = polylineGrids.get(points);
  if (!g) { g = segmentGrid(Math.max(0, points.length - 1), i => [points[i], points[i + 1]]); polylineGrids.set(points, g); }
  const count = g.stamp.length;
  if (!count) return Infinity;
  const seeded = !!hint && Number.isInteger(hint.segment) && hint.segment >= 0 && hint.segment < count, boxes = boxesOf(g);
  let best = Infinity, winner = -1;
  if (seeded) { best = segmentDistance(point, points[hint!.segment], points[hint!.segment + 1]); winner = hint!.segment; }
  const score = (i: number) => {
    if (best < Infinity) {
      // Lower bound: distance to the segment's box (never more than its true distance); skip when strictly worse.
      const ex = Math.max(boxes[i * 4] - point.x, 0, point.x - boxes[i * 4 + 1]), ez = Math.max(boxes[i * 4 + 2] - point.z, 0, point.z - boxes[i * 4 + 3]);
      if (ex * ex + ez * ez > (best + 1e-6) * (best + 1e-6)) return;
    }
    const d = segmentDistance(point, points[i], points[i + 1]);
    if (d < best || (d === best && i < winner)) { best = d; winner = i; }
  };
  const ix = Math.floor((point.x - g.minX) / CELL), iz = Math.floor((point.z - g.minZ) / CELL), visit = ++g.visit;
  for (let r = 0; ; r++) {
    for (let z = iz - r; z <= iz + r; z++) {
      if (z < 0 || z >= g.rows) continue;
      const step = z === iz - r || z === iz + r ? 1 : 2 * r || 1;
      for (let x = ix - r; x <= ix + r; x += step) {
        if (x < 0 || x >= g.cols) continue;
        for (const index of g.cells[z * g.cols + x]) { if (g.stamp[index] === visit) continue; g.stamp[index] = visit; score(index); }
      }
    }
    if (best < r * CELL - 1e-6 || (ix - r <= 0 && iz - r <= 0 && ix + r >= g.cols - 1 && iz + r >= g.rows - 1)) break;
    // Far from the course: score every segment not yet scored (as nearbySegments returns all of them).
    if ((2 * r + 3) ** 2 > count) { for (let i = 0; i < count; i++) if (g.stamp[i] !== visit) score(i); break; }
  }
  if (hint && winner >= 0) hint.segment = winner;
  return best;
}
