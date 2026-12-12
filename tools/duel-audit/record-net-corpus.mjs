// NET-01.3: records the native-port race corpus into fixtures/net/corpus/ (docs/NET_PROTOCOL_V1.md section 8).
// Usage (re-record after any rules, compiler, contact, checkpoint or track version change, ADR-0011):
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-net-corpus.mjs [race-id ...]
// With race ids, only those races are re-recorded; the index is rebuilt from every file on disk.
import { mkdirSync, readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { gunzipSync, gzipSync } from 'node:zlib';
import { corpusScenarios, recordRace } from './net-corpus.ts';

const out = new URL('../../fixtures/net/corpus/', import.meta.url);
const LIMIT_BYTES = 5 * 1024 * 1024; // Q-NET-8
mkdirSync(out, { recursive: true });

const only = new Set(process.argv.slice(2));
const scenarios = corpusScenarios().filter(s => !only.size || only.has(s.id));
if (only.size && scenarios.length !== only.size) throw new Error(`unknown race id among: ${[...only].join(', ')}`);
for (const scenario of scenarios) {
  const started = performance.now();
  const race = recordRace(scenario);
  writeFileSync(new URL(`${scenario.id}.json.gz`, out), gzipSync(JSON.stringify(race), { level: 9 }));
  console.log(`${scenario.id}: ${race.ticks} ticks, ${Math.round(performance.now() - started)} ms`, JSON.stringify(race.summary));
}

const files = readdirSync(out).filter(f => f.endsWith('.json.gz')).sort();
const expected = corpusScenarios().map(s => `${s.id}.json.gz`).sort();
if (JSON.stringify(files) !== JSON.stringify(expected)) throw new Error('corpus files do not match the scenario list; record every race');
const races = files.map(file => {
  const race = JSON.parse(gunzipSync(readFileSync(new URL(file, out))).toString('utf8'));
  return { id: race.id, file, bytes: statSync(new URL(file, out)).size, circuit: race.circuit, seats: race.lines.length, laps: race.laps,
    gridRotation: race.gridRotation, ticks: race.ticks, versions: race.versions, summary: race.summary };
});
const total = races.reduce((sum, r) => sum + r.bytes, 0);
const sum = key => races.reduce((n, r) => n + r.summary[key], 0);
const coverage = { contacts: sum('contacts'), recoveries: sum('recoveries'), hazardCrashes: sum('hazardCrashes'), hops: sum('hops'), thrusts: sum('thrusts') };
for (const [key, count] of Object.entries(coverage)) if (!count) throw new Error(`corpus has no ${key}`);
if (total > LIMIT_BYTES) throw new Error(`corpus is ${total} bytes, over the ${LIMIT_BYTES}-byte limit`);
writeFileSync(new URL('index.json', out), JSON.stringify({ stateHash: 1, races: races.length, totalBytes: total, coverage, list: races }, null, 2) + '\n');
console.log(`${races.length} races, ${(total / 1024 / 1024).toFixed(2)} MB`, JSON.stringify(coverage));
