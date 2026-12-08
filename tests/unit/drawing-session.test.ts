import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { DrawingSession } from '../../src/drawing/session';

const track = findCircuit('coastal-launch').track, lap = createPracticeSamples(track, 7);
// The values the game uses today (src/presentation/themes.ts), passed in as the page does.
const settings = { zoomPerSector: { 2: 1.6, 3: 2, 4: 2.3 }, retakeMetres: 30 };
/** Feeds a lap as pointer events: down at the first sample, moves, up at the last (times in ms). */
function stroke(session: DrawingSession, samples = lap, pointer = 1, offset = 0) {
  expect(session.begin(pointer, samples[0], samples[0].time + offset)).toBe(true);
  for (const p of samples.slice(1, -1)) session.add(p, p.time + offset);
  return session.end(pointer, samples.at(-1)!, samples.at(-1)!.time + offset);
}

describe('drawing session (whole lap)', () => {
  it('records the stroke exactly and compiles it to the same route as the samples', () => {
    const session = new DrawingSession(track, 1, 0, settings), end = stroke(session);
    expect(end?.kind).toBe('compile');
    if (end?.kind !== 'compile') return;
    expect(end.request.samples.map(p => [p.x, p.z, p.time])).toEqual(lap.map(p => [p.x, p.z, p.time]));
    const result = compileRoute(end.request.samples, track), reference = compileRoute(lap, track);
    const outcome = session.accept(end.request, result, end.progress);
    expect(outcome.kind).toBe('preview');
    if (outcome.kind === 'preview' && reference.ok) expect(outcome.route).toEqual(reference.route);
  });
  it('refuses a start outside the start box', () => {
    const session = new DrawingSession(track, 1, 0, settings);
    expect(session.begin(1, { x: lap[40].x, z: lap[40].z }, 0)).toBe(false);
    expect(session.samples).toEqual([]);
  });
  it('continues a restored whole-lap draft without counting the interruption as drawing time', () => {
    const session = new DrawingSession(track, 1, 0, settings);
    const join = Math.floor(lap.length / 2);
    const paused = 20_000;
    session.restore(lap.slice(0, join + 1));
    expect(session.canContinue).toBe(true);
    expect(session.continueCandidates()[0]).toBe(join);
    session.continueFrom(join, 2, paused + lap[join].time, lap[join]);
    for (const p of lap.slice(join + 1, -1)) session.add(p, paused + p.time);
    const last = lap.at(-1)!;
    const end = session.end(2, last, paused + last.time);
    expect(end?.kind).toBe('compile');
    expect(session.samples.map(({ x, z }) => [x, z])).toEqual(lap.map(({ x, z }) => [x, z]));
    session.samples.forEach((sample, i) => expect(sample.time).toBeCloseTo(lap[i].time, 6));
    expect(compileRoute(session.samples, track).ok).toBe(true);

    expect(session.begin(3, lap[0], 40_000)).toBe(true);
    expect(session.canContinue).toBe(false);
    expect(session.last?.time).toBe(40_000);
  });
  it('drops a compiler reply for an older stroke, another turn or another venue', () => {
    const session = new DrawingSession(track, 1, 0, settings), first = stroke(session);
    if (first?.kind !== 'compile') throw new Error('no compile');
    const late = compileRoute(first.request.samples, track);
    stroke(session, lap, 2, 5000); // redraw before the first reply arrives
    expect(session.accept(first.request, late, first.progress).kind).toBe('stale');
    const next = new DrawingSession(track, 1, 1, settings);
    expect(next.accept(first.request, late, first.progress).kind).toBe('stale');
    const golden = findCircuit('golden-gate').track, elsewhere = new DrawingSession(golden, 1, 0, settings);
    expect(elsewhere.accept({ ...first.request, session: elsewhere, turn: 0, revision: elsewhere.revision }, late, first.progress).kind).toBe('stale');
  });
  it('clears an interrupted fresh lap', () => {
    const session = new DrawingSession(track, 1, 0, settings);
    session.begin(1, lap[0], 0); session.add(lap[1], 10);
    expect(session.cancel()).toBe('cleared');
    expect(session.samples).toEqual([]);
    expect(session.cancel()).toBe('none');
  });
});

describe('drawing session (phone sectors)', () => {
  const half = lap.slice(0, Math.floor(lap.length / 2));
  it('continues a lifted stroke in a sector, joining the clock without the pause', () => {
    const session = new DrawingSession(track, 3, 0, settings);
    expect(session.sectorMode).toBe(true);
    expect(session.chooseWhole()).toBe(true); expect(session.sectorMode).toBe(false);
    const phone = new DrawingSession(track, 3, 0, settings);
    phone.overview = false;
    const end = stroke(phone, half);
    expect(end?.kind).toBe('sector');
    const before = phone.samples.length, lastTime = phone.last!.time;
    const candidates = phone.continueCandidates();
    expect(candidates[0]).toBe(before - 1);
    // Ten seconds later the next touch continues at the glowing end.
    const rest = lap.slice(half.length);
    phone.continueFrom(candidates[0], 2, 20_000, rest[0]);
    expect(phone.strokeStarts.at(-1)).toBe(before);
    expect(phone.last!.time - lastTime).toBeLessThan(1000);
    for (const p of rest.slice(1, -1)) phone.add(p, 20_000 + p.time);
    const finish = phone.end(2, rest.at(-1)!, 20_000 + rest.at(-1)!.time);
    expect(finish?.kind).toBe('compile');
  });
  it('restores the cut-back line when a continuing touch is interrupted, and undoes touches', () => {
    const phone = new DrawingSession(track, 3, 0, settings);
    phone.overview = false;
    stroke(phone, half);
    const kept = phone.samples.length;
    phone.continueFrom(phone.continueCandidates()[3], 2, 30_000, lap[half.length]);
    expect(phone.cancel()).toBe('restored');
    expect(phone.samples.length).toBe(kept);
    phone.continueFrom(phone.continueCandidates()[0], 3, 40_000, lap[half.length]);
    phone.add(lap[half.length + 1], 40_100);
    phone.end(3, lap[half.length + 2], 40_200);
    expect(phone.undo()).toBe('continue');
    expect(phone.samples.length).toBe(kept);
    expect(phone.undo()).toBe('restart');
    expect(phone.restartSector(0)).toBe(true);
    expect(phone.samples).toEqual([]);
  });
});

describe('drawing rules stay independent of presentation', () => {
  it('imports nothing from src/presentation and takes its settings from the host', () => {
    expect(readFileSync('src/drawing/session.ts', 'utf8')).not.toMatch(/presentation/);
    const wide = new DrawingSession(track, 3, 0, { zoomPerSector: { 3: 5 }, retakeMetres: 1 });
    expect(wide.zoom).toBe(5);
  });
});

describe('phone sectors: a line that reached the finish moves on (owner report 2026-12-08)', () => {
  it('compiles a finished lap even where course progress under-counts a long shortcut (Launchsite utility-wing Hop)', () => {
    const launchsite = findCircuit('orbital-launchyard').track, shortcut = createPracticeSamples(launchsite, 7, 'utility-wing-hop');
    for (const sectors of [3, 4]) {
      const phone = new DrawingSession(launchsite, sectors, 0, settings); phone.overview = false;
      const end = stroke(phone, shortcut);
      expect(end?.kind).toBe('compile');
      if (end?.kind !== 'compile') continue;
      expect(end.progress).toBeLessThan(launchsite.length * 0.9); // the under-count that used to keep the sector open
      expect(phone.accept(end.request, compileRoute(end.request.samples, launchsite), end.progress).kind).toBe('preview');
    }
  });
  it('shows the reason when a line that crossed the finish does not compile, instead of waiting for more drawing', () => {
    const phone = new DrawingSession(track, 3, 0, settings); phone.overview = false;
    const end = stroke(phone);
    expect(end?.kind).toBe('compile');
    if (end?.kind !== 'compile') return;
    const outcome = phone.accept(end.request, { ok: false, message: 'Part of your line is missing. Draw one continuous lap.' }, track.length * 0.5);
    expect(outcome.kind).toBe('error');
  });
});
