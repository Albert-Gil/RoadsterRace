import { spawnSync } from 'node:child_process';
import { readdirSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import index from '../../fixtures/net/solo-u2/index.json';
import corpus from '../../fixtures/net/corpus-u2/index.json';
import trackIndex from '../../fixtures/reference/tracks/index.json';
import { runDeterministicTask } from '../../tools/determinism/harness';
import { soloScenarios, type SoloRace } from '../../tools/duel-audit/net-solo';

const directory = new URL('../../fixtures/net/solo-u2/', import.meta.url);
const read = (file: string): SoloRace => JSON.parse(gunzipSync(readFileSync(new URL(file, directory))).toString('utf8'));

// NET-02.5.3: one human plus three CPU drivers on every circuit at easy, normal and hard, and four tournament rounds
// (Q179 A), recorded under the Q146 twin at contact v3 with the 3 s ghost (Q173 A).
describe('Q146 Solo Race corpus', () => {
  it('indexes every Solo scenario, finished, with matching metadata and coverage', () => {
    const files = readdirSync(directory).filter(file => file.endsWith('.json.gz')).sort();
    expect(files).toEqual(index.list.map(entry => entry.file));
    expect(index.races).toBe(34);
    const header = (s: { id: string; circuit: string; difficulty: string; seed: number; laps: number; gridRotation: number; round?: number }) =>
      ({ id: s.id, circuit: s.circuit, difficulty: s.difficulty, seed: s.seed, laps: s.laps, gridRotation: s.gridRotation, round: s.round });
    expect(index.list.map(header).sort((a, b) => a.id.localeCompare(b.id))).toEqual(soloScenarios().map(header).sort((a, b) => a.id.localeCompare(b.id)));
    expect(new Set(index.list.map(entry => entry.circuit))).toEqual(new Set(trackIndex.circuits.map(track => track.id)));
    const total = index.list.reduce((sum, entry) => sum + entry.bytes, 0);
    expect(index.totalBytes).toBe(total);
    expect(total).toBeLessThanOrEqual(5 * 1024 * 1024);
    expect(index.math).toEqual({ set: 'Q146', version: 1, functions: ['atan2', 'cos', 'exp', 'hypot', 'max', 'min', 'round', 'sin'] });
    expect(index.trackChecksums).toEqual(corpus.trackChecksums);
    for (const [key, count] of Object.entries(index.coverage)) {
      expect(count).toBe(index.list.reduce((sum, entry) => sum + entry.summary[key as keyof typeof index.coverage], 0));
    }
    for (const key of ['contacts', 'recoveries', 'hops', 'thrusts', 'computerPresses'] as const) expect(index.coverage[key]).toBeGreaterThan(0);
    for (const { id, file, bytes, circuit, ticks, versions, summary } of index.list) {
      const data = readFileSync(new URL(file, directory));
      const race = read(file);
      expect(data.length).toBe(bytes);
      expect(file).toBe(`${id}.json.gz`);
      expect(race).toMatchObject({ id, kind: 'solo-race', circuit, ticks, versions, summary });
      expect(versions).toMatchObject({ contact: 3, computer: 4, rules: 22, compiler: 21, stateHash: 1 });
      expect(race.versions.track).toEqual({ id: circuit, version: trackIndex.circuits.find(track => track.id === circuit)?.version });
      expect(race.routes.map(r => [r.seat, r.controller])).toEqual([[0, 'human'], [1, 'computer'], [2, 'computer'], [3, 'computer']]);
      for (const r of race.routes) expect(r.digest).toMatch(/^[0-9a-f]{64}$/);
      expect(race.summary.finished).toBe(true);
      expect(race.summary.finishTimes).toHaveLength(4);
      expect(race.presses.filter(p => p.source === 'computer')).toHaveLength(race.summary.computerPresses);
      expect(race.presses.every(p => (p.source === 'human') === (p.seat === 0))).toBe(true);
      expect(race.hashes).toMatch(/^[0-9a-f]+$/);
      expect(race.hashes).toHaveLength((ticks + 1) * 16);
      expect(race.snapshots.map(snapshot => snapshot.tick)).toEqual(Array.from({ length: Math.floor(ticks / 300) + 1 }, (_, step) => step * 300));
    }
  });

  it('matches every tick, snapshot, CPU press and route digest under Q146, and reports changed inputs', async () => {
    const races = index.list.map(({ file }) => read(file));
    // Negative controls: another CPU seed, another difficulty and one flipped hash digit must each be reported.
    const control = (id: string, change: (race: SoloRace) => void) => {
      const race = structuredClone(races.find(r => r.id === id)!);
      change(race);
      race.id = `${id}#control`;
      return race;
    };
    const controls = [
      control('solo-normal-coastal-launch-1l', race => { race.seed += 1; }),
      control('solo-hard-golden-gate-1l', race => { race.difficulty = 'easy'; }),
      control('solo-normal-snowy-tahoe-1l', race => { const at = 16 * 900; race.hashes = race.hashes.slice(0, at) + (race.hashes[at] === '0' ? '1' : '0') + race.hashes.slice(at + 1); }),
    ];
    const task = new URL('../../tools/duel-audit/verify-solo-u2.ts', import.meta.url);
    const { result, trackChecksums } = await runDeterministicTask(task, [...races, ...controls]);
    expect(trackChecksums).toEqual(index.trackChecksums);
    expect((result as { id: string }[]).map(r => r.id).sort()).toEqual(controls.map(r => r.id).sort());
  }, 600_000);

  it.each(['fixtures/net/corpus', 'fixtures/reference/tracks/solo-output', 'fixtures/net/solo-u2'])(
    'rejects protected or existing output %s', output => {
      const cli = fileURLToPath(new URL('../../tools/duel-audit/record-solo-u2.mjs', import.meta.url));
      const loader = new URL('../../tools/duel-audit/register-source.mjs', import.meta.url).href;
      const run = spawnSync(process.execPath, ['--experimental-transform-types', '--import', loader, cli, '--output', output],
        { cwd: fileURLToPath(new URL('../../', import.meta.url)), encoding: 'utf8' });
      expect(run.status).toBe(1);
      expect(run.stderr).toContain('--output must be a new directory');
    },
  );
});
