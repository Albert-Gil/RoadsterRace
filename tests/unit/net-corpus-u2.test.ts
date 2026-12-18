import { spawnSync } from 'node:child_process';
import { readdirSync, readFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import index from '../../fixtures/net/corpus-u2/index.json';
import trackIndex from '../../fixtures/reference/tracks/index.json';
import { runDeterministicTask } from '../../tools/determinism/harness';
import type { CorpusRace } from '../../tools/duel-audit/net-corpus';

const directory = new URL('../../fixtures/net/corpus-u2/', import.meta.url);

describe('Q146 single-car corpus', () => {
  it('indexes one finished race per canonical track with matching metadata and coverage', () => {
    const files = readdirSync(directory).filter(file => file.endsWith('.json.gz')).sort();
    expect(files).toEqual(index.list.map(entry => entry.file));
    expect(index.races).toBe(10);
    expect(index.list.map(entry => entry.circuit).sort()).toEqual(trackIndex.circuits.map(track => track.id).sort());
    const total = index.list.reduce((sum, entry) => sum + entry.bytes, 0);
    expect(index.totalBytes).toBe(total);
    expect(total).toBeLessThanOrEqual(5 * 1024 * 1024);
    expect(index.math).toEqual({ set: 'Q146', version: 1, functions: ['atan2', 'cos', 'exp', 'hypot', 'max', 'min', 'round', 'sin'] });
    expect(index.coverage.contacts).toBe(0);
    expect(index.coverage.hops).toBeGreaterThan(0);
    expect(index.coverage.thrusts).toBeGreaterThan(0);
    for (const [key, count] of Object.entries(index.coverage)) {
      expect(count).toBe(index.list.reduce((sum, entry) => sum + entry.summary[key as keyof typeof index.coverage], 0));
    }
    for (const { id, file, bytes, circuit, seats, laps, gridRotation, ticks, versions, summary } of index.list) {
      const data = readFileSync(new URL(file, directory));
      const race: CorpusRace = JSON.parse(gunzipSync(data).toString('utf8'));
      expect(data.length).toBe(bytes);
      expect(file).toBe(`${id}.json.gz`);
      expect(id).toBe(`${circuit}-1p-1l`);
      expect({ seats, laps, gridRotation }).toEqual({ seats: 1, laps: 1, gridRotation: 0 });
      expect(race.lines).toHaveLength(seats);
      expect(race).toMatchObject({ id, circuit, laps, gridRotation, ticks, versions, summary });
      expect(race.versions.stateHash).toBe(index.stateHash);
      expect(race.versions.track).toEqual({ id: circuit, version: trackIndex.circuits.find(track => track.id === circuit)?.version });
      expect(race.summary.finished).toBe(true);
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
  }, 60_000);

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
