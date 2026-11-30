import { describe, expect, it } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { completeWithReference, MIN_PARTIAL_SHARE } from '../../src/core/partial-line';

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
});
