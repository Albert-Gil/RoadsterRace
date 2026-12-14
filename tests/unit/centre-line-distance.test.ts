import { describe, expect, it } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { polylineDistanceNear, projectToPolylineNear, type PolylineHint } from '../../src/core/nearest';
import { projectToPolyline } from '../../src/core/geometry';
import type { Point, TrackDefinition } from '../../src/core/types';

/**
 * B05 change 3 (plan §9 O1): `sampleSurface` takes only the distance to the centre line. `polylineDistanceNear` must
 * give exactly `projectToPolylineNear(...).distance` (and the full scan's), with or without a per-car hint, at the lap
 * seam, on cell boundaries, near branches and forks, after a recovery jump in position and far off the course.
 */
function rng(seed: number) { return () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 2 ** 32); }
function probes(track: TrackDefinition) {
  const random = rng(track.id.length * 7907 + track.centerline.length), out: Point[] = [], c = track.centerline;
  for (let i = 0; i < c.length; i += 3) for (const off of [0, 1, track.roadWidth / 2, track.roadWidth / 2 + 2, 25]) {
    const a = c[i], b = c[(i + 1) % c.length], len = Math.hypot(b.x - a.x, b.z - a.z) || 1;
    for (const side of [-1, 1]) out.push({ x: a.x - (b.z - a.z) / len * off * side, z: a.z + (b.x - a.x) / len * off * side });
  }
  // The lap seam, exact vertices and points on 16 m cell lines.
  out.push({ ...c[0] }, { ...c[c.length - 1] }, { x: (c[0].x + c[c.length - 1].x) / 2, z: (c[0].z + c[c.length - 1].z) / 2 });
  const xs = c.map(p => p.x), zs = c.map(p => p.z), minX = Math.min(...xs), minZ = Math.min(...zs);
  for (let k = 0; k < 200; k++) out.push({ x: minX + 16 * Math.floor(random() * 30), z: minZ + random() * 300 }, { x: minX + random() * 300, z: minZ + 16 * Math.floor(random() * 30) });
  // Branch and fork points.
  for (const j of [...(track.jumps ?? []), ...(track.hopShortcuts ?? [])]) out.push(...j.branch.map(p => ({ ...p })));
  // Far off the course.
  for (const [dx, dz] of [[-700, 0], [0, 900], [1200, -1200]]) out.push({ x: c[0].x + dx, z: c[0].z + dz });
  return out;
}

describe('centre-line distance for the surface (B05 change 3)', () => {
  for (const { track } of circuits) {
    if (track.sections) continue;
    it(`${track.id}: exactly the projection's distance, with and without a per-car hint`, () => {
      const hint: PolylineHint = { segment: -1 }, points = probes(track);
      for (const [n, p] of points.entries()) {
        const expected = projectToPolylineNear(p, track.centerline, track.distances).distance;
        expect(polylineDistanceNear(p, track.centerline)).toBe(expected);
        // The hint carries over from a different point (a moving car, or a recovery that teleports it).
        expect(polylineDistanceNear(p, track.centerline, hint)).toBe(expected);
        if (n % 37 === 0) expect(expected).toBe(projectToPolyline(p, track.centerline, track.distances).distance);
        // A stale or out-of-range hint changes nothing.
        expect(polylineDistanceNear(p, track.centerline, { segment: track.centerline.length + 5 })).toBe(expected);
        // Only an integer in range seeds the search (review 2026-11-30, finding 3).
        for (const segment of [0.5, n % 3 + 0.25, NaN, Infinity, -Infinity, -1]) expect(polylineDistanceNear(p, track.centerline, { segment })).toBe(expected);
        expect(polylineDistanceNear(p, track.centerline, { segment: (n * 13) % (track.centerline.length - 1) })).toBe(expected);
      }
    });
  }
});
