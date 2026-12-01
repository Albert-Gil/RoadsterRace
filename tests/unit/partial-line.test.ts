import { describe, expect, it } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { completeWithReference, MIN_PARTIAL_SHARE } from '../../src/core/partial-line';
import { drawnProgress } from '../../src/core/drawing-sectors';

/** B15: a partial drawing keeps the player's path and only the undrawn remainder follows the reference line. */
describe('completing a partial drawing (B15)', () => {
  for (const { track } of circuits) it(`${track.id}: completed partials compile; too-short ones are not usable`, () => {
    // A player's own line: the practice line drawn over 9 s, cut at 35 % of its samples.
    const own = createPracticeSamples(track, 9), cut = own.slice(0, Math.ceil(own.length * 0.35));
    const done = completeWithReference(cut, track)!;
    expect(done.slice(0, cut.length)).toEqual(cut); // the drawn path is untouched
    expect(done.length).toBeGreaterThan(cut.length);
    for (let i = 1; i < done.length; i++) expect(done[i].time).toBeGreaterThanOrEqual(done[i - 1].time);
    const compiled = compileRoute(done, track);
    expect(compiled.ok, compiled.ok ? '' : compiled.message).toBe(true);
    expect(completeWithReference(own.slice(0, Math.max(2, Math.floor(own.length * MIN_PARTIAL_SHARE * 0.4))), track)).toBeUndefined();
    expect(completeWithReference(own.slice(0, 1), track)).toBeUndefined();
  });
  // Review 2026-11-30 (B15) finding 3: the exact threshold, an off-centre path and a jump branch.
  for (const id of ['coastal-launch', 'golden-gate', 'capitan-yosemite', 'santa-monica']) it(`${id}: threshold, off-centre and branch partials`, () => {
    const track = circuits.find(c => c.track.id === id)!.track, own = createPracticeSamples(track, 9);
    let n = 2; while (drawnProgress(own.slice(0, n), track) < track.length * MIN_PARTIAL_SHARE) n++;
    expect(completeWithReference(own.slice(0, n - 1), track)).toBeUndefined();   // just below 10 %
    expect(completeWithReference(own.slice(0, n), track)).toBeDefined();         // first prefix at or above it
    // Off-centre: the drawn part runs 3 m to one side; the join back to the reference still compiles, prefix untouched.
    const side = own.slice(0, Math.ceil(own.length * 0.4)).map((p, i, a) => { const q = a[Math.min(i + 1, a.length - 1)], r = a[Math.max(i - 1, 0)], dx = q.x - r.x, dz = q.z - r.z, l = Math.hypot(dx, dz) || 1; return { ...p, x: p.x - dz / l * 3, z: p.z + dx / l * 3 }; });
    const shifted = completeWithReference(side, track)!;
    expect(shifted.slice(0, side.length)).toEqual(side);
    expect(compileRoute(shifted, track).ok).toBe(true);
    // A jump branch drawn before the cut (circuits with a jump).
    if (track.jumps?.length) {
      const branch = createPracticeSamples(track, 9, true), cut = branch.slice(0, Math.ceil(branch.length * 0.6)), done = completeWithReference(cut, track);
      if (done) expect(compileRoute(done, track).ok).toBe(true);
    }
  });
});
