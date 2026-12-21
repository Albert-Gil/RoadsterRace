import { mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { isDeepStrictEqual, parseArgs } from 'node:util';
import { gunzipSync, gzipSync } from 'node:zlib';
import { formatJson } from '../track-contract.ts';
import { runDeterministicTask } from './harness.ts';

const { values: { write } } = parseArgs({ options: { write: { type: 'boolean' } } });
const directory = new URL('../../fixtures/net/cpu/', import.meta.url);
const { result: { index, tracks } } = await runDeterministicTask(new URL('./cpu-routes.ts', import.meta.url));
const files = new Map(index.circuits.map(({ file }, i) => [file, tracks[i]]));
if (files.size !== tracks.length) throw new Error('Duplicate CPU fixture circuit');
files.set('index.json', index);

const recordings = [...files].map(([name, data]) => {
  // Omit unset optional fields while keeping every finite float, including signed zero.
  const record = JSON.parse(JSON.stringify(data, (_key, value) => {
    if (typeof value !== 'number') return value;
    if (!Number.isFinite(value)) throw new Error(`Non-finite CPU fixture value in ${name}`);
    return Object.is(value, -0) ? JSON.rawJSON('-0') : value;
  }));
  const json = `${formatJson(record)}\n`;
  if (!isDeepStrictEqual(JSON.parse(json), record)) throw new Error(`Lossy CPU fixture serialization in ${name}`);
  return [name, json];
});

if (write) mkdirSync(directory, { recursive: true });
for (const name of readdirSync(directory)) {
  if (/\.json(?:\.gz)?$/.test(name) && !files.has(name)) throw new Error(`Unexpected CPU fixture ${name}`);
}
for (const [name, json] of recordings) {
  const path = new URL(name, directory);
  const compressed = name.endsWith('.gz');
  if (write) {
    writeFileSync(path, compressed ? gzipSync(json, { level: 9 }) : json);
  } else {
    const stored = readFileSync(path);
    const storedJson = compressed ? gunzipSync(stored).toString('utf8') : stored.toString('utf8').replaceAll('\r\n', '\n');
    if (storedJson !== json) throw new Error(`Stale CPU fixture ${name}`);
  }
}
console.log(`${write ? 'Recorded' : 'Verified'} ${index.routes} Q146 CPU routes across ${tracks.length} circuits`);
