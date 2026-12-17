import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { parentPort, workerData } from 'node:worker_threads';
import { circuits } from '../../src/content/circuits';
import { formatJson, trackContractIndex, trackToContract, TRACKS_DIR } from '../track-contract';
import type { DeterministicContext } from './harness';
import { sharedMath } from './shared-math';

const fixtureDir = new URL(`../../${TRACKS_DIR}`, import.meta.url);
const digest = (text: string) => createHash('sha256').update(text).digest('hex');
const checksum = (data: unknown) => digest(`${formatJson(data)}\n`);

function fixtureChecksum(file: string) {
  return digest(readFileSync(new URL(file, fixtureDir), 'utf8').replaceAll('\r\n', '\n'));
}

// Force every field (including memoizing accessors) while the realm still has native Math.
function realize(value: unknown, seen: WeakSet<object>) {
  if (typeof value !== 'object' || value === null || ArrayBuffer.isView(value) || seen.has(value)) return;
  seen.add(value);
  for (const key of Reflect.ownKeys(value)) {
    const child = Reflect.get(value, key);
    if (!Object.hasOwn(Object.getOwnPropertyDescriptor(value, key)!, 'value')) {
      throw new Error(`Track field ${String(key)} did not resolve to data with native Math`);
    }
    realize(child, seen);
  }
}

function verifyContract(phase: string, expectedIndex: string, expectedTracks: Readonly<Record<string, string>>) {
  if (checksum(trackContractIndex()) !== expectedIndex) {
    throw new Error(`Canonical track index checksum mismatch ${phase} injection`);
  }
  for (const { id, track } of circuits) {
    if (checksum(trackToContract(track)) !== expectedTracks[id]) {
      throw new Error(`Canonical track checksum mismatch for ${id} ${phase} injection`);
    }
  }
}

if (!parentPort) throw new Error('The determinism runner requires an isolated worker');
const seen = new WeakSet<object>();
for (const circuit of circuits) {
  realize(circuit.track, seen);
  Object.freeze(circuit.track);
  Object.freeze(circuit);
}
Object.freeze(circuits);

const indexChecksum = fixtureChecksum('index.json');
const trackChecksums = Object.freeze(Object.fromEntries(circuits.map(({ id }) => [id, fixtureChecksum(`${id}.json`)])));
verifyContract('before', indexChecksum, trackChecksums);

const native = Object.fromEntries(Object.keys(sharedMath).map(name => [name, Object.getOwnPropertyDescriptor(Math, name)!]));
let result: unknown;
try {
  for (const [name, value] of Object.entries(sharedMath)) {
    Object.defineProperty(Math, name, { ...native[name], value });
  }
  const task = await import(workerData.module);
  const context: DeterministicContext = Object.freeze({ circuits, trackChecksums });
  result = await task.default(context, workerData.input);
} finally {
  Object.defineProperties(Math, native);
}
// The contract exporter derives road and branch edges using Math. Recheck with the
// same native functions as the fixtures, on the very objects the task just used.
verifyContract('after', indexChecksum, trackChecksums);
parentPort.postMessage({ result, trackChecksums });
