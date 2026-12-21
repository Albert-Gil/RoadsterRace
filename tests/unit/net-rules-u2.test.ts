import { readdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import corpus from '../../fixtures/net/corpus-u2/index.json';
import solo from '../../fixtures/net/solo-u2/index.json';
import { runDeterministicTask } from '../../tools/determinism/harness';
import type { RaceStandingsVector, StandingsCase } from '../../tools/duel-audit/net-rules';

const directory = new URL('../../fixtures/net/rules-u2/', import.meta.url);
const read = <T>(name: string): T => JSON.parse(gunzipSync(readFileSync(new URL(`${name}.json.gz`, directory))).toString('utf8'));
type Standings = { races: RaceStandingsVector[]; cases: StandingsCase[] };

// NET-02.2c: the vectors the C# Rules tests read must still be what the game's TypeScript rules produce under Q146.
describe('Q146 Rules vectors', () => {
  it('covers the 80 U2 races and matches a fresh generation', async () => {
    const standings = read<Standings>('standings');
    expect(standings.races.map(r => r.id).sort()).toEqual([...corpus.list, ...solo.list].map(r => r.id).sort());
    for (const race of standings.races) {
      expect(race.digest).toMatch(/^[0-9a-f]{16}$/);
      expect(race.final.every(s => s.finished)).toBe(true);
      expect(race.samples.at(-1)?.standings.every(s => s.finished)).toBe(true);
    }
    expect(standings.cases.some(c => new Set(c.standings.map(s => s.rank)).size < c.standings.length)).toBe(true);
    const task = new URL('../../tools/duel-audit/record-rules-u2.ts', import.meta.url);
    const { result, trackChecksums } = await runDeterministicTask<Record<string, unknown>>(task);
    expect(trackChecksums).toEqual(corpus.trackChecksums);
    expect(Object.keys(result).map(name => `${name}.json.gz`).sort()).toEqual(readdirSync(directory).sort());
    for (const [name, vectors] of Object.entries(result)) expect(JSON.stringify(vectors) === JSON.stringify(read(name)), name).toBe(true);
  }, 600_000);
});
