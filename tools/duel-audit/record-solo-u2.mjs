// NET-02.5.3: records the Solo Race corpus (seat 0 human, seats 1-3 CPU drivers) into a new directory, under the Q146
// twin in the isolated determinism worker. Usage (re-record after any rules, compiler, contact, computer, checkpoint or
// track version change):
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-solo-u2.mjs --output <dir>
// <dir> must not exist: fixtures/net/solo-u2 to regenerate the stored corpus (delete it first, deliberately), or a new
// directory outside fixtures to check that a fresh recording is byte-identical.
import { existsSync, mkdirSync, readdirSync, readFileSync, realpathSync, statSync, writeFileSync } from 'node:fs';
import { basename, dirname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../determinism/harness.ts';

const { values, positionals } = parseArgs({ options: { output: { type: 'string' } }, allowPositionals: true });
const LIMIT_BYTES = 5 * 1024 * 1024; // Q-NET-8, as corpus-2

function separateOutput(path) {
  const resolved = resolve(path);
  const directory = join(realpathSync(dirname(resolved)), basename(resolved));
  const fixtures = realpathSync(fileURLToPath(new URL('../../fixtures/', import.meta.url)));
  const fromFixtures = relative(fixtures, directory);
  const outsideFixtures = isAbsolute(fromFixtures) || fromFixtures === '..' || fromFixtures.startsWith(`..${sep}`);
  if ((!outsideFixtures && fromFixtures !== join('net', 'solo-u2')) || existsSync(directory)) {
    throw new Error('--output must be a new directory outside fixtures or fixtures/net/solo-u2');
  }
  return pathToFileURL(`${directory}${sep}`);
}

if (!values.output || positionals.length) throw new Error('--output must be a new directory outside fixtures or fixtures/net/solo-u2');
const out = separateOutput(values.output);
const { result, trackChecksums } = await runDeterministicTask(new URL('./record-solo-u2.ts', import.meta.url));
mkdirSync(out);
for (const { race, elapsed } of result.recordings) {
  writeFileSync(new URL(`${race.id}.json.gz`, out), gzipSync(JSON.stringify(race), { level: 9 }));
  console.log(`${race.id}: ${race.ticks} ticks, ${Math.round(elapsed)} ms`, JSON.stringify(race.summary));
}

const expected = result.recordings.map(({ race }) => `${race.id}.json.gz`).sort();
const files = readdirSync(out).filter(f => f.endsWith('.json.gz')).sort();
if (JSON.stringify(files) !== JSON.stringify(expected)) throw new Error('solo files do not match the scenario list');
const races = files.map(file => {
  const race = JSON.parse(gunzipSync(readFileSync(new URL(file, out))).toString('utf8'));
  return { id: race.id, file, bytes: statSync(new URL(file, out)).size, circuit: race.circuit, difficulty: race.difficulty, seed: race.seed,
    laps: race.laps, gridRotation: race.gridRotation, ...(race.round === undefined ? {} : { round: race.round }), ticks: race.ticks,
    versions: race.versions, summary: race.summary };
});
const total = races.reduce((sum, r) => sum + r.bytes, 0);
const sum = key => races.reduce((n, r) => n + r.summary[key], 0);
const coverage = { contacts: sum('contacts'), recoveries: sum('recoveries'), hazardCrashes: sum('hazardCrashes'), hops: sum('hops'),
  thrusts: sum('thrusts'), computerPresses: sum('computerPresses') };
for (const key of ['contacts', 'recoveries', 'hops', 'thrusts', 'computerPresses']) {
  if (!coverage[key]) throw new Error(`solo corpus has no ${key}`);
}
if (total > LIMIT_BYTES) throw new Error(`solo corpus is ${total} bytes, over the ${LIMIT_BYTES}-byte limit`);
const index = { stateHash: 1, math: result.math, trackChecksums, races: races.length, totalBytes: total, coverage, list: races };
writeFileSync(new URL('index.json', out), JSON.stringify(index, null, 2) + '\n');
console.log(`${races.length} races, ${(total / 1024 / 1024).toFixed(2)} MB`, JSON.stringify(coverage));
