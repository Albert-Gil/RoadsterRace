import { createHash } from 'node:crypto';
import { readFileSync, readdirSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { beforeAll, describe, expect, it } from 'vitest';
import { circuits } from '../../src/content/circuits';
import { COMPILER_VERSION } from '../../src/core/route';
import { COMPUTER_VERSION } from '../../src/core/computer';
import { RULES } from '../../src/core/rules';
import { CONTACT_RULES } from '../../src/core/vehicle-contact';
import { runDeterministicTask } from '../../tools/determinism/harness';
import type { DrawingFile } from '../../tools/drawing-traces';
import type { VectorFile, VectorIndex, VectorKind } from '../../tools/native-vectors';

const root = new URL('../../fixtures/', import.meta.url), directory = new URL('native/', root);
const unzip = (path: string) => gunzipSync(readFileSync(new URL(path, root))).toString('utf8');
const text = (module: string) => unzip(`native/${module}.json.gz`);
const index = JSON.parse(readFileSync(new URL('index.json', directory), 'utf8')) as VectorIndex;
/** U3.1.1: the offline logic with no other recorded reference. */
const MODULES = ['drawing-session', 'sectors', 'partial-line', 'ramp-warnings', 'lap-recorder', 'progression', 'challenges', 'tournament-resume', 'tutorial', 'race-camera', 'saves'];
const KINDS: VectorKind[] = ['normal', 'edge', 'rejected'];

/** Race-camera smoothing uses Math.log, which the Q146 twin does not cover: numbers within 1e-9, everything else exact. */
function expectClose(actual: unknown, expected: unknown, path: string) {
  if (typeof actual === 'number' && typeof expected === 'number') { expect(Math.abs(actual - expected), path).toBeLessThanOrEqual(1e-9); return; }
  if (typeof actual !== 'object' || typeof expected !== 'object' || !actual || !expected) { expect(actual, path).toBe(expected); return; }
  expect(Object.keys(actual), path).toEqual(Object.keys(expected));
  for (const key of Object.keys(expected)) expectClose((actual as Record<string, unknown>)[key], (expected as Record<string, unknown>)[key], `${path}.${key}`);
}

describe('U3.1.1 native reference vectors', () => {
  let fresh: Record<string, string>, checksums: Readonly<Record<string, string>>;
  beforeAll(async () => {
    const run = await runDeterministicTask<Record<string, string>>(new URL('../../tools/native-vectors.ts', import.meta.url));
    fresh = run.result; checksums = run.trackChecksums;
  }, 300_000);

  it('are listed in an index for the current rules, circuits and files', () => {
    expect(index.versions).toEqual({ rules: RULES.version, compiler: COMPILER_VERSION, contact: CONTACT_RULES.version, computer: COMPUTER_VERSION });
    expect(index.trackChecksums).toEqual(checksums);
    expect(index.files.map(f => f.file)).toEqual(MODULES.map(m => `${m}.json.gz`));
    expect(readdirSync(directory).sort()).toEqual([...MODULES.map(m => `${m}.json.gz`), 'README.md', 'index.json'].sort());
    for (const { file, sha256 } of index.files) expect(createHash('sha256').update(unzip(`native/${file}`)).digest('hex'), file).toBe(sha256);
  });

  it.each(MODULES)('%s has normal, edge and rejected cases', module => {
    const { cases } = JSON.parse(text(module)) as VectorFile, listed = index.files.find(f => f.file === `${module}.json.gz`)!;
    expect(new Set(cases.map(c => c.id)).size).toBe(cases.length);
    for (const kind of KINDS) { const count = cases.filter(c => c.kind === kind).length; expect(count, kind).toBeGreaterThan(0); expect(listed.cases[kind], kind).toBe(count); }
  });

  it.each(MODULES.filter(m => m !== 'race-camera'))('%s matches what the web game does now, bit for bit', module => {
    // Compared as a flag: a failing diff of these files would be unreadable. Run tools/native-vectors.ts to see which differ.
    expect(fresh[module] === text(module)).toBe(true);
  });

  it('race-camera matches what the web game does now within 1e-9', () => {
    expectClose(JSON.parse(fresh['race-camera']), JSON.parse(text('race-camera')), 'race-camera');
  });

  it('give every U0.4 drawing the outcome and message recorded there', () => {
    const { cases } = JSON.parse(text('drawing-session')) as VectorFile;
    type Step = { kind: string; outcome?: string; result?: { ok: boolean; message?: string }; compiled?: { ok: boolean; message?: string } };
    const outcome = (steps: Step[]) => steps.map(s => { const r = s.result ?? s.compiled; return [s.kind, s.outcome, r?.ok, r?.message]; });
    let drawings = 0;
    for (const { id } of circuits) for (const item of (JSON.parse(unzip(`reference/drawing/${id}.json.gz`)) as DrawingFile).cases) {
      const vector = cases.find(c => c.id === `u04/${id}/${item.id}`);
      expect(vector, `${id}/${item.id}`).toBeDefined();
      expect(outcome((vector!.expected as { steps: Step[] }).steps), vector!.id).toEqual(outcome(item.expected as Step[]));
      drawings++;
    }
    expect(cases.filter(c => c.fn === 'replayDrawing')).toHaveLength(drawings);
  });
});
