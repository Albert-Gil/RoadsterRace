import { spawnSync } from 'node:child_process';
import { readdirSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import index from '../../fixtures/net/corpus-u2/index.json';
import historical from '../../fixtures/net/corpus/index.json';
import trackIndex from '../../fixtures/reference/tracks/index.json';
import { runDeterministicTask } from '../../tools/determinism/harness';
import type { CorpusRace } from '../../tools/duel-audit/net-corpus';

const directory = new URL('../../fixtures/net/corpus-u2/', import.meta.url);

// U2.R.4 recorded the ten single-car races; NET-02.2b.4 added the 36 multi-car races at contact v3 (Q173 A), the same
// scenarios as the historical native-math corpus.
describe('Q146 corpus-2', () => {
  it('indexes every corpus scenario, finished, with matching metadata and coverage', () => {
    const files = readdirSync(directory).filter(file => file.endsWith('.json.gz')).sort();
    expect(files).toEqual(index.list.map(entry => entry.file));
    expect(index.races).toBe(46);
    expect(index.list.filter(entry => entry.seats === 1).map(entry => entry.circuit).sort()).toEqual(trackIndex.circuits.map(track => track.id).sort());
    const scenario = (entry: { id: string; circuit: string; seats: number; laps: number; gridRotation: number }) =>
      ({ id: entry.id, circuit: entry.circuit, seats: entry.seats, laps: entry.laps, gridRotation: entry.gridRotation });
    expect(index.list.map(scenario)).toEqual(historical.list.map(scenario));
    const total = index.list.reduce((sum, entry) => sum + entry.bytes, 0);
    expect(index.totalBytes).toBe(total);
    expect(total).toBeLessThanOrEqual(5 * 1024 * 1024);
    expect(index.math).toEqual({ set: 'Q146', version: 1, functions: ['atan2', 'cos', 'exp', 'hypot', 'max', 'min', 'round', 'sin'] });
    for (const count of Object.values(index.coverage)) expect(count).toBeGreaterThan(0);
    expect(index.list.filter(entry => entry.seats === 1).every(entry => entry.summary.contacts === 0)).toBe(true);
    for (const [key, count] of Object.entries(index.coverage)) {
      expect(count).toBe(index.list.reduce((sum, entry) => sum + entry.summary[key as keyof typeof index.coverage], 0));
    }
    for (const { id, file, bytes, circuit, seats, laps, gridRotation, ticks, versions, summary } of index.list) {
      const data = readFileSync(new URL(file, directory));
      const race: CorpusRace = JSON.parse(gunzipSync(data).toString('utf8'));
      expect(data.length).toBe(bytes);
      expect(file).toBe(`${id}.json.gz`);
      expect(id.startsWith(`${circuit}-${seats}p-${laps}l`)).toBe(true);
      expect(versions.contact).toBe(3);
      expect(race.lines).toHaveLength(seats);
      expect(race).toMatchObject({ id, circuit, laps, gridRotation, ticks, versions, summary });
      expect(race.versions.stateHash).toBe(index.stateHash);
      expect(race.versions.track).toEqual({ id: circuit, version: trackIndex.circuits.find(track => track.id === circuit)?.version });
      expect(race.summary.finished).toBe(true);
      expect(race.summary.finishTimes).toHaveLength(seats);
      expect(race.hashes).toMatch(/^[0-9a-f]+$/);
      expect(race.hashes).toHaveLength((ticks + 1) * 16);
      expect(race.snapshots.map(snapshot => snapshot.tick)).toEqual(Array.from({ length: Math.floor(ticks / 300) + 1 }, (_, step) => step * 300));
    }
  });

  it('matches every tick and snapshot under Q146 and verifies canonical track checksums', async () => {
    const races = index.list.map(({ file }) => JSON.parse(gunzipSync(readFileSync(new URL(file, directory))).toString('utf8')));
    const task = new URL('./net-corpus-u2-task.ts', import.meta.url);
    const { result, trackChecksums } = await runDeterministicTask(task, races);
    expect(trackChecksums).toEqual(index.trackChecksums);
    expect(result).toEqual([]);
  }, 600_000);

  it.each(['fixtures/net/corpus', 'fixtures/reference/tracks/corpus-output', 'fixtures/net/corpus-u2'])(
    'rejects protected or existing output %s', output => {
      const cli = fileURLToPath(new URL('../../tools/duel-audit/record-net-corpus.mjs', import.meta.url));
      const loader = new URL('../../tools/duel-audit/register-source.mjs', import.meta.url).href;
      const run = spawnSync(process.execPath, ['--experimental-transform-types', '--import', loader, cli, '--output', output],
        { cwd: fileURLToPath(new URL('../../', import.meta.url)), encoding: 'utf8' });
      expect(run.status).toBe(1);
      expect(run.stderr).toContain('--output must be a new directory');
    },
  );
});
