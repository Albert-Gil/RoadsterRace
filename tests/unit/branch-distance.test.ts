import { describe, expect, it } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { projectToPolylineNear } from '../../src/core/nearest';
import { branchDistanceBelow, branchProjection } from '../../src/core/support';
import { RULES, sampleSurface } from '../../src/core/simulation';
import type { Point, TrackDefinition } from '../../src/core/types';

/**
 * B05 change 1 (plan §9 O1): `sampleSurface` bounds the jump/Hop branch search by the road distance it already has.
 * It must give exactly the road distance the full scan (`branchProjection`, unchanged and still used by the route
 * compiler) gave: near authored jump and Hop corridors, at forks, on exact ties and far off the road.
 */
function referenceDistance(p: Point, track: TrackDefinition) {
  const road = projectToPolylineNear(p, track.centerline, track.distances);
  const branch = branchProjection(p, track);
  return branch && branch.distance < road.distance ? branch.distance : road.distance;
}
function rng(seed: number) { return () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 2 ** 32); }
const branched = circuits.map(c => c.track).filter(t => !t.sections && [...(t.decks ? [] : t.jumps ?? []), ...(t.hopShortcuts ?? [])].length);

function probes(track: TrackDefinition) {
  const random = rng(track.id.length * 7919 + track.centerline.length), points: Point[] = [];
  const xs = track.centerline.map(p => p.x), zs = track.centerline.map(p => p.z);
  const [minX, maxX, minZ, maxZ] = [Math.min(...xs) - 60, Math.max(...xs) + 60, Math.min(...zs) - 60, Math.max(...zs) + 60];
  for (let i = 0; i < 1500; i++) points.push({ x: minX + random() * (maxX - minX), z: minZ + random() * (maxZ - minZ) });
  // Far off the road.
  for (const [dx, dz] of [[-600, 0], [600, 0], [0, -600], [0, 600], [900, 900]]) points.push({ x: (minX + maxX) / 2 + dx, z: (minZ + maxZ) / 2 + dz });
  for (const j of [...(track.decks ? [] : track.jumps ?? []), ...(track.hopShortcuts ?? [])]) {
    j.branch.forEach((a, k) => {
      // Exact vertices (distance 0 ties at forks, where branches meet the centre line), midpoints and offsets across
      // the corridor out to beyond the road edge.
      points.push({ ...a });
      const b = j.branch[k + 1]; if (!b) return;
      const len = Math.hypot(b.x - a.x, b.z - a.z) || 1, nx = -(b.z - a.z) / len, nz = (b.x - a.x) / len;
      for (const t of [0.25, 0.5, 0.75]) for (const off of [0, 0.5, track.roadWidth / 2, track.roadWidth / 2 + 3, 12, 30]) for (const side of [-1, 1])
        points.push({ x: a.x + (b.x - a.x) * t + nx * off * side, z: a.z + (b.z - a.z) * t + nz * off * side });
    });
    // The centre line around each fork (entry and exit).
    for (const d of [j.entryProgress, j.exitProgress]) for (const delta of [-20, -5, 0, 5, 20]) {
      const target = ((d + delta) % track.length + track.length) % track.length, i = Math.max(1, track.distances.findIndex(x => x >= target));
      points.push({ ...track.centerline[i] }, { ...track.centerline[i - 1] });
    }
  }
  return points;
}

describe('branch distance bounded by the road (B05)', () => {
  it('covers every circuit with authored jump or Hop branches', () => {
    expect(branched.map(t => t.id)).toEqual(expect.arrayContaining(['la-nights']));
  });
  for (const track of branched) {
    it(`${track.id}: the bounded search gives exactly the full scan's road distance and surface`, () => {
      let skippedAll = 0;
      for (const p of probes(track)) {
        const road = projectToPolylineNear(p, track.centerline, track.distances);
        const bounded = branchDistanceBelow(p, track, road.distance);
        const expected = referenceDistance(p, track);
        expect(bounded === undefined ? road.distance : bounded).toBe(expected);
        if (bounded === undefined) skippedAll++;
        // A tie with the road keeps the road, as before.
        const full = branchProjection(p, track);
        if (full) expect(branchDistanceBelow(p, track, full.distance)).toBeUndefined();
      }
      expect(skippedAll).toBeGreaterThan(0);
    });
    it(`${track.id}: sampleSurface gives the surface of the full scan's road distance`, () => {
      const edge = (track.roadWidth - track.carWidth) / 2;
      for (const p of probes(track)) {
        // Working decks and paved areas return before any branch query; elsewhere sand follows the road distance.
        if (track.decks || track.pavedAreas?.length) continue;
        const expected = Math.min(1, Math.max(0, (referenceDistance(p, track) - edge) / RULES.surfaceTransition));
        expect(sampleSurface(p, track).sandAmount).toBe(expected);
      }
    });
  }
});
