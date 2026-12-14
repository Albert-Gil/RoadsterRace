import { describe, expect, it } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { barrierContactUsing, sweepVehicle } from '../../src/core/barriers';
import { angleDelta, distance } from '../../src/core/geometry';
import type { Point, TrackDefinition } from '../../src/core/types';

/**
 * B05 change 2 (plan §9 O1): `barrierContact` rejects barriers on their planar box before any other test. It must
 * return exactly what the original order of checks returned (`'scan'`): the same barrier, depth, normal and point,
 * for every barrier order, elevation, flight protection and permitted crossing; and the swept capsule built on it must
 * resolve collisions identically.
 */
function rng(seed: number) { return () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 2 ** 32); }
type Contact = ReturnType<typeof barrierContactUsing>;
const same = (a: Contact, b: Contact) => {
  expect(a === null).toBe(b === null);
  if (a && b) { expect(a.barrier).toBe(b.barrier); expect(a.depth).toBe(b.depth); expect(a.normal).toEqual(b.normal); expect(a.point).toEqual(b.point); }
};
/** Points on and around the course and next to every barrier (inside, on the edge, just outside). */
function probes(track: TrackDefinition, count: number) {
  const random = rng(track.id.length * 104729 + track.barriers.length), out: { p: Point; heading: number }[] = [];
  for (let i = 0; i < count; i++) {
    const c = track.centerline[Math.floor(random() * track.centerline.length)];
    out.push({ p: { x: c.x + (random() - 0.5) * (track.roadWidth + 30), z: c.z + (random() - 0.5) * (track.roadWidth + 30) }, heading: random() * Math.PI * 2 - Math.PI });
  }
  for (const barrier of track.barriers) {
    const v = barrier.footprint, cx = v.reduce((s, q) => s + q.x, 0) / v.length, cz = v.reduce((s, q) => s + q.z, 0) / v.length;
    for (const q of [v[0], v[Math.floor(v.length / 2)]]) for (const t of [0.5, 1, 1.05, 1.4]) out.push({ p: { x: cx + (q.x - cx) * t, z: cz + (q.z - cz) * t }, heading: random() * Math.PI * 2 - Math.PI });
  }
  return out;
}
/** The swept capsule as it was, on the original order of checks (reference for `sweepVehicle`). */
function referenceSweep(from: Point, to: Point, oldHeading: number, heading: number, velocity: Point, track: TrackDefinition, fromHeight = 0, toHeight = fromHeight, protectFlight = false, permitted: readonly string[] = []) {
  const dot = (a: Point, b: Point) => a.x * b.x + a.z * b.z;
  const angle = angleDelta(oldHeading, heading), travel = distance(from, to) + Math.abs(angle) * track.carLength / 2;
  const steps = Math.max(1, Math.ceil(travel / 0.18));
  let position = { ...from }, motion = { x: (to.x - from.x) / steps, z: (to.z - from.z) / steps }, v = { ...velocity };
  let impact = 0, point: Point | undefined, collided = false;
  for (let i = 1; i <= steps; i++) {
    position = { ...position, x: position.x + motion.x, z: position.z + motion.z };
    for (let pass = 0; pass < 4; pass++) {
      const contact = barrierContactUsing('scan', position, oldHeading + angle * i / steps, track, 0, fromHeight + (toHeight - fromHeight) * i / steps, protectFlight, permitted);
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

describe('barrier arrays and ties (review 2026-11-29-codex-b05-barriers.md, finding 2)', () => {
  const base = circuits[0].track;
  const square = (id: string, x: number, size = 4, height = 1) => ({ id, height, footprint: [{ x, z: -size }, { x: x + size * 2, z: -size }, { x: x + size * 2, z: size }, { x, z: size }] });
  it('registered circuits publish frozen barrier arrays, so an in-place reorder cannot desynchronize the cache', () => {
    for (const { track } of circuits) {
      expect(Object.isFrozen(track.barriers)).toBe(true);
      expect(() => (track.barriers as unknown as unknown[]).reverse()).toThrow();
    }
  });
  it('an exact tie keeps the earlier barrier in each independently ordered array, as the original checks do', () => {
    // Two identical boxes at the same place: equal depth from any probe.
    const a = square('tie-a', -2), b = square('tie-b', -2);
    for (const barriers of [[a, b], [b, a]]) {
      const track = { ...base, barriers };
      for (const p of [{ x: 0, z: 0 }, { x: -3.2, z: 0.4 }, { x: 6.5, z: -3.9 }]) for (const heading of [0, 1, -2.4]) {
        const bounds = barrierContactUsing('bounds', p, heading, track), scan = barrierContactUsing('scan', p, heading, track);
        same(bounds, scan); expect(bounds?.barrier).toBe(barriers[0]);
      }
    }
  });
  it('protected and permitted sweeps across changing heights match the original checks', () => {
    // A low rail that a jumping car may clear, a permitted (jumpable) block and a tall wall, crossed while rising and falling.
    const barriers = [square('low-rail', 2, 3, 0.6), square('jumpable', 10, 3, 1.2), square('wall', 18, 3, 6)];
    const track = { ...base, barriers };
    for (const permitted of [[], ['jumpable'], ['jumpable', 'low-rail']]) for (const [h0, h1] of [[0, 0], [0, 2], [2.2, 0.1], [0.7, 0.7]]) for (const protect of [false, true]) {
      const from = { x: -4, z: 0.3 }, to = { x: 26, z: -0.4 }, velocity = { x: 30, z: 0 };
      expect(sweepVehicle(from, to, Math.PI / 2, Math.PI / 2 + 0.05, velocity, track, h0, h1, protect, permitted))
        .toEqual(referenceSweep(from, to, Math.PI / 2, Math.PI / 2 + 0.05, velocity, track, h0, h1, protect, permitted));
    }
  });
});

describe('barrier lookup with planar rejection first (B05)', () => {
  for (const { track } of circuits) {
    const contactProbes = probes(track, 700);
    // LAX has the largest barrier set. Split its deterministic input without reducing coverage.
    const batchSize = track.id === 'lax' ? Math.ceil(contactProbes.length / 4) : contactProbes.length;
    for (let offset = 0; offset < contactProbes.length; offset += batchSize) {
      const batch = contactProbes.slice(offset, offset + batchSize);
      const label = track.id === 'lax' ? ` (batch ${offset / batchSize + 1})` : '';
      it(`${track.id}: contacts are identical to the original order of checks${label}`, () => {
        const permittedSets = [[], track.barriers.filter((_, k) => k % 3 === 0).map(b => b.id)];
        let hits = 0;
        for (const { p, heading } of batch) for (const clearance of [0, 0.12]) for (const elevation of [0, 0.4, 2.5]) for (const protectFlight of [false, true]) for (const permitted of permittedSets) {
          const reference = barrierContactUsing('scan', p, heading, track, clearance, elevation, protectFlight, permitted);
          same(barrierContactUsing('bounds', p, heading, track, clearance, elevation, protectFlight, permitted), reference);
          if (reference) hits++;
        }
        expect(hits).toBeGreaterThan(0);
      });
    }
    it(`${track.id}: the swept capsule resolves collisions identically`, () => {
      const random = rng(track.length | 0);
      for (const { p, heading } of probes(track, 150)) {
        const speed = 5 + random() * 40, turn = (random() - 0.5) * 0.6, dt = 1 / 120;
        const to = { x: p.x + Math.sin(heading) * speed * dt * 4, z: p.z + Math.cos(heading) * speed * dt * 4 };
        const velocity = { x: Math.sin(heading) * speed, z: Math.cos(heading) * speed };
        for (const [h0, h1, protect] of [[0, 0, false], [0, 1.5, true]] as const)
          expect(sweepVehicle(p, to, heading, heading + turn, velocity, track, h0, h1, protect)).toEqual(referenceSweep(p, to, heading, heading + turn, velocity, track, h0, h1, protect));
      }
    });
  }
});
