// NET-03.1.1: records what the reference server receives and sends in the 26 protocol traces, under the shared math (Q146).
// Usage (re-record after a change to the traces, corpus-u2 or the reference server):
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-server-traces.mjs --output <dir>
// <dir> must not exist: fixtures/net/server/traces to regenerate the stored traces (delete it first, deliberately), or a
// new directory outside fixtures to check that a fresh recording is byte-identical. tests/unit/net-trace.test.ts holds
// the runs against each trace's own expectations and the stored files against a fresh recording.
import { existsSync, mkdirSync, realpathSync, writeFileSync } from 'node:fs';
import { basename, dirname, isAbsolute, join, relative, resolve, sep } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';
import { gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../determinism/harness.ts';
import { sharedMath } from '../determinism/shared-math.ts';

const { values, positionals } = parseArgs({ options: { output: { type: 'string' } }, allowPositionals: true });
const usage = '--output must be a new directory outside fixtures or fixtures/net/server/traces';
if (!values.output || positionals.length) throw new Error(usage);
const resolved = resolve(values.output);
const parent = existsSync(dirname(resolved)) ? realpathSync(dirname(resolved)) : dirname(resolved);
const directory = join(parent, basename(resolved));
const fromFixtures = relative(realpathSync(fileURLToPath(new URL('../../fixtures/', import.meta.url))), directory);
const outside = isAbsolute(fromFixtures) || fromFixtures === '..' || fromFixtures.startsWith(`..${sep}`);
if ((!outside && fromFixtures !== join('net', 'server', 'traces')) || existsSync(directory)) throw new Error(usage);

const { result, trackChecksums } = await runDeterministicTask(new URL('./server-traces.ts', import.meta.url));
const failed = result.runs.filter(run => run.error && run.ablate !== 'finish-stall');
if (failed.length) throw new Error(`traces failed: ${failed.map(run => `${run.file} ${run.ablate ?? ''}: ${run.error}`).join('; ')}`);
mkdirSync(directory, { recursive: true });
const out = pathToFileURL(`${directory}${sep}`);
const count = (boundaries, key) => boundaries.reduce((counts, boundary) => {
  for (const { message } of boundary[key]) counts[message.t] = (counts[message.t] ?? 0) + 1;
  return counts;
}, {});
const list = result.recordings.map(({ file, trace }) => {
  const data = gzipSync(JSON.stringify(trace), { level: 9 });
  writeFileSync(new URL(`${file}.json.gz`, out), data);
  return { file: `${file}.json.gz`, trace: trace.trace, race: trace.race, bytes: data.length, ticks: trace.ticks,
    received: count(trace.boundaries, 'received'), sent: count(trace.boundaries, 'sent') };
});
const index = { protocol: result.recordings[0].trace.protocol, stateHash: 1, math: { set: 'Q146', version: 1, functions: Object.keys(sharedMath).sort() },
  trackChecksums, traces: list.length, totalBytes: list.reduce((sum, entry) => sum + entry.bytes, 0), list };
writeFileSync(new URL('index.json', out), `${JSON.stringify(index, null, 2)}\n`);
console.log(`${list.length} traces, ${index.totalBytes} bytes`);
