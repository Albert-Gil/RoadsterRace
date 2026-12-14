import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { corpusScenarios, currentVersions, fnv64Hex, replayRace, type CorpusRace } from '../../tools/duel-audit/net-corpus';

// NET-01.3: the recorded race corpus replays bit-exactly in the TypeScript simulation (state hash v1, every tick).
// The C# port (NET-02.2) must reproduce the same hashes. After a rules, compiler, contact, checkpoint or track version
// change, re-record it: see tools/duel-audit/record-net-corpus.mjs.
const dir = new URL('../../fixtures/net/corpus/', import.meta.url);
const index = JSON.parse(readFileSync(new URL('index.json', dir), 'utf8')) as {
  totalBytes: number; coverage: Record<string, number>; list: { id: string; file: string; bytes: number }[];
};
const load = (file: string) => JSON.parse(gunzipSync(readFileSync(new URL(file, dir))).toString('utf8')) as CorpusRace;

describe('native port race corpus', () => {
  it('uses FNV-1a 64 (standard test vectors)', () => {
    const bytes = (s: string) => new TextEncoder().encode(s);
    expect([fnv64Hex([]), fnv64Hex(bytes('a')), fnv64Hex(bytes('foobar'))]).toEqual(['cbf29ce484222325', 'af63dc4c8601ec8c', '85944171f73967e8']);
  });
  it('covers every scenario, stays within 5 MB and includes contacts, recoveries, hazard crashes and Hops', () => {
    expect(index.list.map(r => r.id).sort()).toEqual(corpusScenarios().map(s => s.id).sort());
    expect(index.totalBytes).toBe(index.list.reduce((sum, r) => sum + r.bytes, 0));
    expect(index.totalBytes).toBeLessThanOrEqual(5 * 1024 * 1024);
    for (const key of ['contacts', 'recoveries', 'hazardCrashes', 'hops', 'thrusts']) expect(index.coverage[key]).toBeGreaterThan(0);
  });
  it.each(index.list.map(r => [r.id, r.file] as const))('%s replays bit-exactly', (_id, file) => {
    const race = load(file);
    expect(race.versions, 'versions changed since recording: re-record the corpus (tools/duel-audit/record-net-corpus.mjs)')
      .toEqual(currentVersions(findCircuit(race.circuit).track));
    expect(race.hashes.length).toBe((race.ticks + 1) * 16);
    expect(replayRace(race)).toBeNull();
  }, 180_000);
});
