import { describe, expect, it } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { LocalRace, startingGrid } from '../../src/core/local-race';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { startGate } from '../../src/core/start-finish';
import { vehicleContact } from '../../src/core/vehicle-contact';
import { barrierContact } from '../../src/core/barriers';
import { GRID_ROW_SIZE } from '../../src/core/seat-limits';
import type { CompiledRoute } from '../../src/core/types';

/** B07 (plan §13 item 1.3, owner decision Q1): two rows of up to four for five to eight cars, back row rotating. */
describe('starting grid for 2–8 cars (B07)', () => {
  for (const { track } of circuits) it(`${track.id}: clear, separate rows at equal depth; the back row rotates`, () => {
    const compiled = compileRoute(createPracticeSamples(track), track);
    if (!compiled.ok) throw Error(compiled.message);
    const gate = startGate(track), right = { x: gate.forward.z, z: -gate.forward.x };
    // Unequal anchors: each player's first point moves across the gate, so lateral order differs from player order.
    const route = (player: number): CompiledRoute => {
      const shift = ((player * 5) % 7 - 3) * 0.9, [first, ...rest] = compiled.route.points;
      return { ...compiled.route, points: [{ ...first, x: first.x + right.x * shift, z: first.z + right.z * shift }, ...rest] };
    };
    const depth = (p: { x: number; z: number }) => Math.round(((gate.center.x - p.x) * gate.forward.x + (gate.center.z - p.z) * gate.forward.z) * 20) / 20; // 5 cm bins
    for (let n = 2; n <= 8; n++) {
      const routes = Array.from({ length: n }, (_, p) => route(p)), backCount = new Array(n).fill(0);
      for (let rotation = 0; rotation < n; rotation++) {
        const poses = startingGrid(track, routes, rotation), depths = [...new Set(poses.map(depth))].sort((a, b) => a - b);
        expect(depths, `${n} cars, rotation ${rotation}`).toHaveLength(n <= GRID_ROW_SIZE ? 1 : 2);
        if (n > GRID_ROW_SIZE) {
          const back = poses.map((p, player) => depth(p) === depths[1] ? player : -1).filter(p => p >= 0);
          expect(back).toHaveLength(n - GRID_ROW_SIZE); back.forEach(p => backCount[p]++);
        }
        poses.forEach((p, i) => {
          expect(barrierContact(p, p.heading, track, 0.15)).toBeFalsy();
          poses.slice(i + 1).forEach(q => expect(vehicleContact({ position: p, velocity: { x: 0, z: 0 }, heading: p.heading }, { position: q, velocity: { x: 0, z: 0 }, heading: q.heading }, { ...track, carWidth: track.carWidth + 0.25 })).toBeNull());
        });
      }
      // Over n rotations every driver starts in the back row equally often.
      if (n > GRID_ROW_SIZE) expect(new Set(backCount)).toEqual(new Set([n - GRID_ROW_SIZE]));
    }
    expect(new LocalRace(Array.from({ length: 8 }, (_, p) => route(p)), track, 1, 3).racers).toHaveLength(8);
    // Intentional (Q1, review 2026-11-30 B07 finding 2): online rotation changes each round, so tied anchors swap sides
    // on a two-car rematch; distinct anchors keep their sides.
    const tie = startingGrid(track, [compiled.route, compiled.route], 0), swapped = startingGrid(track, [compiled.route, compiled.route], 1);
    expect([swapped[0], swapped[1]]).toEqual([tie[1], tie[0]]);
  });
});
