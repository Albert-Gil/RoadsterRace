// NET-01.3: records the native-port race corpus into fixtures/net/corpus/ (docs/NET_PROTOCOL_V1.md section 8).
// Usage (re-record after any rules, compiler, contact, checkpoint or track version change, ADR-0011):
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-net-corpus.mjs [race-id ...]
// With race ids, only those races are re-recorded; the index is rebuilt from every file on disk.
import { existsSync, mkdirSync, readdirSync, readFileSync, realpathSync, statSync, writeFileSync } from 'node:fs';
import { basename, dirname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../determinism/harness.ts';

const { values, positionals } = parseArgs({ options: { output: { type: 'string' } }, allowPositionals: true });
const isCorpus2 = values.output !== undefined;
let out = new URL('../../fixtures/net/corpus/', import.meta.url);
const LIMIT_BYTES = 5 * 1024 * 1024; // Q-NET-8

function separateOutput(path) {
  const resolved = resolve(path);
  const directory = join(realpathSync(dirname(resolved)), basename(resolved));
  const fixtures = realpathSync(fileURLToPath(new URL('../../fixtures/', import.meta.url)));
  const fromFixtures = relative(fixtures, directory);
  const outsideFixtures = isAbsolute(fromFixtures) || fromFixtures === '..' || fromFixtures.startsWith(`..${sep}`);
  if ((!outsideFixtures && fromFixtures !== join('net', 'corpus-u2')) || existsSync(directory)) {
    throw new Error('--output must be a new directory outside fixtures or fixtures/net/corpus-u2');
  }
  return pathToFileURL(`${directory}${sep}`);
}

function writeRace(race, elapsed) {
  writeFileSync(new URL(`${race.id}.json.gz`, out), gzipSync(JSON.stringify(race), { level: 9 }));
  console.log(`${race.id}: ${race.ticks} ticks, ${Math.round(elapsed)} ms`, JSON.stringify(race.summary));
}

let expected;
let provenance = {};
if (isCorpus2) {
  if (!values.output || positionals.length) throw new Error('--output requires a separate directory and records all single-car races');
  out = separateOutput(values.output);
  const task = new URL('./record-corpus-u2.ts', import.meta.url);
  const { result, trackChecksums } = await runDeterministicTask(task);
  provenance = { math: result.math, trackChecksums };
  expected = result.recordings.map(({ race }) => `${race.id}.json.gz`);
  mkdirSync(out);
  for (const { race, elapsed } of result.recordings) writeRace(race, elapsed);
} else {
  const { corpusScenarios, recordRace } = await import('./net-corpus.ts');
  const allScenarios = corpusScenarios();
  const only = new Set(positionals);
  const scenarios = allScenarios.filter(s => !only.size || only.has(s.id));
  if (only.size && scenarios.length !== only.size) throw new Error(`unknown race id among: ${[...only].join(', ')}`);
  expected = allScenarios.map(s => `${s.id}.json.gz`);
  mkdirSync(out, { recursive: true });
  for (const scenario of scenarios) {
    const started = performance.now();
    const race = recordRace(scenario);
    writeRace(race, performance.now() - started);
  }
}

const files = readdirSync(out).filter(f => f.endsWith('.json.gz')).sort();
if (JSON.stringify(files) !== JSON.stringify(expected.sort())) throw new Error('corpus files do not match the scenario list; record every race');
const races = files.map(file => {
  const race = JSON.parse(gunzipSync(readFileSync(new URL(file, out))).toString('utf8'));
  return { id: race.id, file, bytes: statSync(new URL(file, out)).size, circuit: race.circuit, seats: race.lines.length, laps: race.laps,
    gridRotation: race.gridRotation, ticks: race.ticks, versions: race.versions, summary: race.summary };
});
const total = races.reduce((sum, r) => sum + r.bytes, 0);
const sum = key => races.reduce((n, r) => n + r.summary[key], 0);
const coverage = { contacts: sum('contacts'), recoveries: sum('recoveries'), hazardCrashes: sum('hazardCrashes'), hops: sum('hops'), thrusts: sum('thrusts') };
for (const [key, count] of Object.entries(coverage)) {
  if (!isCorpus2 && !count) throw new Error(`corpus has no ${key}`);
}
if (isCorpus2 && (coverage.contacts || !coverage.hops || !coverage.thrusts)) throw new Error('unexpected single-car corpus coverage');
if (total > LIMIT_BYTES) throw new Error(`corpus is ${total} bytes, over the ${LIMIT_BYTES}-byte limit`);
writeFileSync(new URL('index.json', out), JSON.stringify({ stateHash: 1, ...provenance, races: races.length, totalBytes: total, coverage, list: races }, null, 2) + '\n');
console.log(`${races.length} races, ${(total / 1024 / 1024).toFixed(2)} MB`, JSON.stringify(coverage));
