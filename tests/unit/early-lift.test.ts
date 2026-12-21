import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { afterEach, describe, expect, test, vi } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { distance, samplePolyline } from '../../src/core/geometry';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { DRAWING_RULES } from '../../src/core/route-cleanup';
import { GATE_RULES, gateCoordinates, roadLeftToLine, trimDrawing } from '../../src/core/start-finish';
import type { DrawSample, TrackDefinition } from '../../src/core/types';
import { DrawingSession } from '../../src/drawing/session';
import { decodeEvents, replay, type DrawingFile } from '../../tools/drawing-traces';

// NET-02.2a.5.1 (OI-17, Q160 A): lifting with up to 40 m of road left before the line closes the lap onto the gate,
// even when that synthetic closing step is longer than the 32 m lost-contact limit. Recorded touch gaps stay rejected.
const track = (id: string) => circuits.find(c => c.track.id === id)!.track;
const MISSING = 'Part of your line is missing. Draw one continuous lap.';
const INCOMPLETE = 'Complete one lap and finish anywhere across the start/finish line.';
const limit = (t: TrackDefinition) => t.roadWidth * DRAWING_RULES.longestStepRoadWidths;

/** The compile request the U0.4 `clean` trace hands over on this circuit (the review's `clean#0`). */
function cleanInput(id: string): DrawSample[] {
  const file = JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/reference/drawing/${id}.json.gz`, import.meta.url))).toString('utf8')) as DrawingFile;
  const item = file.cases.find(c => c.id === 'clean')!, requests: DrawSample[][] = [];
  const end = DrawingSession.prototype.end;
  vi.spyOn(DrawingSession.prototype, 'end').mockImplementation(function (this: DrawingSession, ...args: Parameters<typeof end>) {
    const result = end.apply(this, args);
    if (result?.kind === 'compile') requests.push(result.request.samples);
    return result;
  });
  replay(track(id), file.settings, { sectors: item.sectors, events: decodeEvents(item.events) }, false);
  vi.restoreAllMocks();
  expect(requests).toHaveLength(1);
  return requests[0];
}

/** A centerline lap from the gate that lifts exactly `left` metres of road before the line. */
function liftAt(t: TrackDefinition, left: number): DrawSample[] {
  const lap = createPracticeSamples(t, 7), stop = t.length - left, keep = lap.filter((_, i) => t.distances[i] < stop);
  const i = keep.length - 1, end = samplePolyline(t.centerline, t.distances, stop);
  const time = keep[i].time + (stop - t.distances[i]) / (t.distances[i + 1] - t.distances[i]) * (lap[i + 1].time - keep[i].time);
  return [...keep, { ...end, time }];
}
const closingStep = (t: TrackDefinition, input: DrawSample[]) => {
  const trimmed = trimDrawing(input, t);
  if (!trimmed.ok || !trimmed.closing) return 0;
  return distance(trimmed.samples.at(-2)!, trimmed.samples.at(-1)!);
};

afterEach(() => { vi.restoreAllMocks(); });

describe('early-lift closure measured as road left (OI-17)', () => {
  test('Launchsite clean#0 prefixes from the NET-02.2a.5 review: 448 and 451 now close, 440 and 444 are incomplete', () => {
    const t = track('orbital-launchyard'), clean = cleanInput(t.id);
    const expected: [number, number, number, string | null][] = [
      // samples, road left, closing step, message (null: accepted)
      [440, 47.09, 40.225, INCOMPLETE], [444, 42.45, 39.192, INCOMPLETE], [448, 37.40, 36.460, null], [451, 33.30, 33.127, null], [452, 31.89, 31.818, null],
    ];
    for (const [count, left, step, message] of expected) {
      const input = clean.slice(0, count), trimmed = trimDrawing(input, t);
      expect(trimmed.ok && trimmed.closing).toBe(true);
      if (!trimmed.ok) continue;
      expect(roadLeftToLine(trimmed.samples.slice(0, -1), t)).toBeCloseTo(left, 2);
      expect(closingStep(t, input)).toBeCloseTo(step, 3);
      const result = compileRoute(input, t);
      if (message) expect(result.ok ? 'accepted' : result.message).toBe(message);
      else expect(result.ok ? 'accepted' : result.message).toBe('accepted');
    }
  });

  // LAX approaches the gate on a straight (closing step = road left); Launchsite and Santa Monica on a curve.
  for (const id of ['lax', 'orbital-launchyard', 'santa-monica']) test(`${id}: the 40 m boundary, with a closing step over 32 m`, () => {
    const t = track(id);
    for (const left of [35, 39.99, 40, 40.01, 41]) {
      const input = liftAt(t, left), trimmed = trimDrawing(input, t);
      const result = compileRoute(input, t), measured = trimmed.ok ? roadLeftToLine(trimmed.samples.slice(0, -1), t) : Infinity;
      const step = closingStep(t, input);
      if (left <= 35) expect(step).toBeGreaterThan(limit(t));
      if (step > limit(t)) expect(result.ok ? 'accepted' : result.message).toBe(measured <= GATE_RULES.closeDistance ? 'accepted' : INCOMPLETE);
      else expect(result.ok ? 'accepted' : result.message).toBe(INCOMPLETE); // beyond the gate axis window instead
      if (left <= 39.99) expect(result.ok).toBe(true);
      if (left >= 40.01) expect(result.ok).toBe(false);
    }
    // At exactly 40 m on the centerline the measurement is 40 m to within floating-point rounding.
    const trimmed = trimDrawing(liftAt(t, 40), t);
    expect(trimmed.ok && roadLeftToLine(trimmed.samples.slice(0, -1), t)).toBeCloseTo(40, 6);
  });

  test('a closing step within 32 m is unchanged whatever the road left (Golden Gate closes 41 m with a 29.8 m chord)', () => {
    const t = track('golden-gate'), input = liftAt(t, 41), trimmed = trimDrawing(input, t);
    expect(trimmed.ok && roadLeftToLine(trimmed.samples.slice(0, -1), t)).toBeGreaterThan(GATE_RULES.closeDistance);
    expect(closingStep(t, input)).toBeLessThanOrEqual(limit(t));
    expect(compileRoute(input, t).ok).toBe(true);
  });

  test('60 m early lifts stay incomplete on every circuit, including the three curved gates (PAR-072)', () => {
    for (const { track: t } of circuits) {
      const result = compileRoute(liftAt(t, 60), t);
      expect(result.ok ? 'accepted' : result.message, t.id).toBe(INCOMPLETE);
    }
  });

  test('a genuine 40 m mid-lap gap is still lost contact, also when the lap then lifts early', () => {
    for (const id of ['orbital-launchyard', 'lax']) {
      const t = track(id), clean = cleanInput(id);
      const from = clean.findIndex((p, i) => i > clean.length / 2), to = clean.findIndex((p, i) => i > from && distance(p, clean[from]) >= 40);
      const gap = [...clean.slice(0, from + 1), ...clean.slice(to)];
      expect(distance(clean[from], clean[to])).toBeGreaterThan(limit(t));
      expect(compileRoute(gap, t)).toMatchObject({ ok: false, message: MISSING });
      // Gap plus an early lift 33-40 m before the line that would otherwise close: the recorded gap decides.
      const approach = (p: DrawSample) => { const at = gateCoordinates(p, t); return at.along < -33 && at.along > -40 && Math.abs(at.across) <= t.roadWidth / 2; };
      let k = clean.length - 1; while (k > 0 && !approach(clean[k])) k--;
      const lifted = [...clean.slice(0, from + 1), ...clean.slice(to, k + 1)];
      expect(compileRoute(clean.slice(0, k + 1), t).ok).toBe(true);
      expect(closingStep(t, lifted)).toBeGreaterThan(limit(t));
      expect(compileRoute(lifted, t)).toMatchObject({ ok: false, message: MISSING });
    }
  });
});
