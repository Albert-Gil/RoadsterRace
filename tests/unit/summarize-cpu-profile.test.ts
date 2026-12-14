import { describe, expect, it } from 'vitest';
import { execFileSync } from 'node:child_process';
import { mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

/** Review docs/reviews/2026-11-30-codex-o6-car-pairs.md finding 4: wrapper shares count only samples under the wrapper. */
describe('summarize-cpu-profile.mjs denominators', () => {
  it('a mixed stack: 100 ms inside contactRace and 200 ms outside count 100 ms against the wrapper (100 %, not 300 %)', () => {
    const frame = (functionName: string) => ({ functionName, url: '', lineNumber: 0, columnNumber: 0, scriptId: '0' });
    const nodes = [
      { id: 1, callFrame: frame('(root)'), children: [2, 5] },
      { id: 2, callFrame: frame('contactRace'), children: [3] },
      { id: 3, callFrame: frame('stepRacersUsing'), children: [4] },
      { id: 4, callFrame: frame('vehicleContact'), children: [] },
      { id: 5, callFrame: frame('elsewhere'), children: [6] },
      { id: 6, callFrame: frame('vehicleContact'), children: [] },
    ];
    const file = join(mkdtempSync(join(tmpdir(), 'rr-prof-')), 'mixed.cpuprofile');
    writeFileSync(file, JSON.stringify({ nodes, samples: [4, 6], timeDeltas: [100_000, 200_000], startTime: 0, endTime: 300_000 }));
    const run = (...extra: string[]) => JSON.parse(execFileSync(process.execPath, ['tools/duel-audit/summarize-cpu-profile.mjs', file, '--inclusive', 'vehicleContact', '--json', ...extra], { encoding: 'utf8' }));
    const wrapped = run('--wrapper', 'contactRace');
    expect(wrapped.inclusive[0]).toMatchObject({ ms: 300, ofRace: 100, ofKept: 100 });
    expect(wrapped.split).toMatchObject({ wrapper: 'contactRace', raceMs: 100, stepRacersMs: 100 });
    // Absent wrapper: no share at all rather than a fallback denominator.
    expect(run().inclusive[0].ofRace).toBeNull();
    expect(run('--wrapper', 'contactRace', '--within', 'stepRacersUsing').inclusive[0]).toMatchObject({ ms: 100, ofRace: 100, ofKept: 100 });
  });
});
