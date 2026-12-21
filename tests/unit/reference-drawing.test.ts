import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { describe, expect, test } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { sectorDrawingAppearance } from '../../src/presentation/themes';
import { COMPILER_VERSION } from '../../src/core/route';
import { RULES } from '../../src/core/rules';
import type { TrackDefinition } from '../../src/core/types';
import {
  canonical, coverage, decodeEvents, digest, DRAWING_TRACE_VERSION, encodeEvents, isFullCase, replay,
  type DrawingFile, type StoredCase,
} from '../../tools/drawing-traces';
import { contractToTrack, type TrackContract } from '../../tools/track-contract';

// U0.4: every drawing trace in fixtures/reference/drawing/ replays through DrawingSession and compiler v21 to exactly
// the stored result, on the registered tracks and on tracks loaded from the U0.5 contract. After a compiler, rules,
// track or drawing-session change, run `node tools/record-drawing-traces.mjs` and then `node tools/reference-manifest.mjs`.
const dir = new URL('../../fixtures/reference/drawing/', import.meta.url);
const index = JSON.parse(readFileSync(new URL('index.json', dir), 'utf8')) as {
  traceVersion: number; compilerVersion: number; rulesVersion: number; settings: DrawingFile['settings'];
  circuits: { id: string; version: number; file: string; bytes: number; cases: ReturnType<typeof coverage> }[];
};
const fileOf = (name: string) => JSON.parse(gunzipSync(readFileSync(new URL(name, dir))).toString('utf8')) as DrawingFile;
const contractTrack = (id: string) => contractToTrack(JSON.parse(readFileSync(new URL(`../../fixtures/reference/tracks/${id}.json`, import.meta.url), 'utf8')) as TrackContract);

/** The first case whose replay differs from the stored steps, or null (canonical text is exact to the bit). */
function firstMismatch(track: TrackDefinition, file: DrawingFile): string | null {
  for (const item of file.cases) {
    const steps = replay(track, file.settings, { sectors: item.sectors, events: decodeEvents(item.events) }, isFullCase(item.id));
    if (canonical(steps) !== canonical(item.expected)) return `${file.trackId}/${item.id}`;
  }
  return null;
}
const lastStep = (item: StoredCase) => item.expected.at(-1);

describe('U0.4 drawing traces', () => {
  test('index matches the current compiler, rules, registered circuits and sector settings', () => {
    expect(index.traceVersion).toBe(DRAWING_TRACE_VERSION);
    expect(index.compilerVersion).toBe(COMPILER_VERSION);
    expect(index.rulesVersion).toBe(RULES.version);
    expect(index.settings).toEqual({ zoomPerSector: { ...sectorDrawingAppearance.zoomPerSector }, retakeMetres: sectorDrawingAppearance.retakeMetres });
    expect(index.circuits.map(c => [c.id, c.version])).toEqual(circuits.map(c => [c.track.id, c.track.version]));
  });

  for (const circuit of circuits) {
    const entry = index.circuits.find(c => c.id === circuit.track.id);
    describe(circuit.track.id, () => {
      const file = entry ? fileOf(entry.file) : undefined;
      test('file header and coverage table are current', () => {
        expect(file).toBeDefined();
        expect([file!.traceVersion, file!.compilerVersion, file!.rulesVersion, file!.trackId, file!.trackVersion])
          .toEqual([DRAWING_TRACE_VERSION, COMPILER_VERSION, RULES.version, circuit.track.id, circuit.track.version]);
        expect(file!.settings).toEqual(index.settings);
        expect(entry!.cases).toEqual(coverage(file!));
      });
      test('notes that state a verdict agree with the stored outcome (NET-02.2a.5.1.2 F1)', () => {
        for (const row of coverage(file!)) {
          const verdict = file!.cases.find(c => c.id === row.case)!.note.match(/\((accepted|rejected)\b[^()]*\)\.$/)?.[1];
          if (verdict) expect(verdict === 'accepted', row.case).toBe(row.outcome === 'accepted');
        }
      });
      test('stored events decode and re-encode to the same columns', () => {
        for (const item of file!.cases) expect(canonical(encodeEvents(decodeEvents(item.events))), item.id).toBe(canonical(item.events));
      });
      test('rejections carry their expected message; the clean lap stores every route point', () => {
        for (const item of file!.cases) {
          const step = lastStep(item);
          expect(step, item.id).toBeDefined();
          if (step!.kind === 'compile' && !step!.result.ok) expect(step!.result.message.length, item.id).toBeGreaterThan(0);
          if (step!.kind === 'compile' && step!.result.ok && !Array.isArray(step!.result.route.points)) {
            const hashed = step!.result.route.points;
            expect(hashed.sampled.length, item.id).toBe(Math.ceil(hashed.count / hashed.every) + ((hashed.count - 1) % hashed.every ? 1 : 0));
          }
        }
        const clean = lastStep(file!.cases.find(c => c.id === 'clean')!);
        expect(clean?.kind === 'compile' && clean.result.ok && Array.isArray(clean.result.route.points)).toBe(true);
        if (clean?.kind === 'compile' && clean.result.ok && Array.isArray(clean.result.route.points)) {
          expect(digest(clean.result.route.points).count).toBe(clean.result.route.points.length);
        }
        expect(lastStep(file!.cases.find(c => c.id === 'start-outside')!)?.kind).toBe('begin-rejected');
      });
      test('compiler v21 reproduces every case on the registered track', () => {
        expect(firstMismatch(circuit.track, file!)).toBeNull();
      }, 120_000);
      test('compiler v21 reproduces every case on the U0.5 contract track', () => {
        expect(firstMismatch(contractTrack(circuit.track.id), file!)).toBeNull();
      }, 120_000);
    });
  }
});
