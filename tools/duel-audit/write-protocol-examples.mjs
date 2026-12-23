// NET-03.1.1: writes the version 2 message examples, fixtures/net/server/protocol/{valid,invalid}. They are the version 1
// examples (fixtures/net/protocol, unchanged) in the version 2 forms, plus the cases only version 2 has. Usage, after a
// rules, compiler, contact, track or checkpoint layout change:
//   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- checkpoints --race coastal-launch-2p-1l --tick 600 --out <state.json>
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/write-protocol-examples.mjs <state.json>
import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { findCircuit } from '../../src/content/circuits.ts';
import { currentVersions } from './net-corpus.ts';
import { encodeLine } from './net-lines.ts';
import { PROTOCOL_VERSION } from './net-messages.ts';

const [statePath] = process.argv.slice(2);
if (!statePath) throw new Error('usage: write-protocol-examples.mjs <state.json>');
const states = JSON.parse(readFileSync(statePath, 'utf8'));
const from = new URL('../../fixtures/net/protocol/', import.meta.url), to = new URL('../../fixtures/net/server/protocol/', import.meta.url);
const old = path => JSON.parse(readFileSync(new URL(`${path}.json`, from), 'utf8'));
rmSync(to, { recursive: true, force: true });
for (const sub of ['valid/', 'invalid/']) mkdirSync(new URL(sub, to), { recursive: true });
const write = (path, value) => writeFileSync(new URL(`${path}.json`, to), `${JSON.stringify(value, null, 2)}\n`);

const { track } = findCircuit('coastal-launch');
const { rules, compiler, contact, stateHash, track: trackVersion } = currentVersions(track);
const versions = { protocol: PROTOCOL_VERSION, rules, compiler, contact, track: trackVersion, stateHash };
/** A version 1 example in the version 2 forms. A `reject` carries the server's own set, one rules version ahead. */
function convert(message) {
  const out = { ...message, v: PROTOCOL_VERSION };
  if (out.versions) out.versions = versions;
  if (out.server) out.server = { ...versions, rules: rules + 1 };
  if (out.t === 'line') out.samples = encodeLine(out.samples);
  if (out.t === 'start' && out.lines) out.lines = out.lines.map(line => ({ ...line, samples: encodeLine(line.samples) }));
  return out;
}

for (const name of ['join-code', 'join-create', 'join-reconnect', 'line', 'press', 'resync', 'ping', 'leave', 'welcome', 'pong', 'reject-version', 'start',
  'relay', 'press-result-fired', 'press-result-too-late', 'press-result-not-racing', 'checksum', 'finish']) write(`valid/${name}`, convert(old(`valid/${name}`)));

// Corpus race coastal-launch-2p-1l at tick 600: a car contact in the log, three presses judged per seat, the third
// Thrust of seat 0 due at this very tick.
const checkpoint = { ns: 'rr-native', v: PROTOCOL_VERSION, t: 'checkpoint', round: 1, reason: 'scheduled', tick: states.tick, hash: states.checkpoint.hash,
  state: states.checkpoint.state, acks: [{ seat: 0, sequence: 3 }, { seat: 1, sequence: 3 }], pending: [{ seat: 0, ability: 'thrust', sequence: 3, tick: states.tick }] };
write('valid/checkpoint', checkpoint);

const invalid = (name, expect, detail, message, needs) => write(`invalid/${name}`, { expect, detail, ...(needs ? { needs } : {}), message });
const without = (message, key) => { const copy = { ...message }; delete copy[key]; return copy; };
const line = convert(old('valid/line')), start = convert(old('valid/start'));
invalid('wrong-namespace', 'namespace', 'ns', convert(old('invalid/wrong-namespace').message));
invalid('web-protocol-join', 'namespace', 'ns', old('invalid/web-protocol-join').message);
invalid('wrong-version', 'version-mismatch', 'v', { ...convert(old('valid/press')), v: PROTOCOL_VERSION - 1 });
invalid('unknown-type', 'bad-message', 'type', convert(old('invalid/unknown-type').message));
for (const name of ['press-bad-ability', 'press-fractional-tick', 'press-without-seat', 'finish-bad-rank', 'start-without-timing'])
  invalid(name, 'bad-message', 'fields', convert(old(`invalid/${name}`).message));
invalid('start-margin-not-below-early', 'bad-message', 'timing', convert(old('invalid/start-margin-not-below-early').message));
invalid('start-line-seats', 'bad-message', 'lines: one per seat, in seat order', { ...start, lines: [...start.lines].reverse() });
invalid('start-bad-line', 'bad-message', 'line: length', { ...start, lines: start.lines.map((l, i) => (i ? { ...l, samples: l.samples.slice(0, -4) } : l)) });
invalid('line-version-1-samples', 'bad-message', 'fields', { ...line, samples: old('valid/line').samples });
invalid('line-cut', 'bad-message', 'line: length', { ...line, samples: line.samples.slice(0, -1) });
invalid('line-not-base64', 'bad-message', 'line: not base64', { ...line, samples: `*${line.samples.slice(1)}` });
invalid('line-not-finite', 'bad-message', 'line: not a finite number', { ...line, samples: encodeLine([[-12.5, 40, 0], [-12.4, NaN, 410]]) });

const bytes = Buffer.from(checkpoint.state, 'base64');
const altered = change => { const copy = Buffer.from(bytes); change(copy); return copy; };
const text = data => data.toString('base64');
/** FNV-1a 32 of `trackId@version` and every byte but the checksum's own four (dotnet/README.md, Compact checkpoint). */
function reseal(data) {
  let hash = 2166136261;
  const feed = b => { hash = Math.imul(hash ^ b, 16777619) >>> 0; };
  for (const b of Buffer.from(`${track.id}@${track.version}`)) feed(b);
  data.forEach((b, i) => { if (i < 12 || i >= 16) feed(b); });
  data.writeUInt32LE(hash, 12);
}
const same = Buffer.from(bytes);
reseal(same);
if (!same.equals(bytes)) throw new Error('the checksum rule here no longer matches CompactCheckpoint');
const flipped = checkpoint.hash.slice(0, 15) + (checkpoint.hash.endsWith('0') ? '1' : '0');
invalid('checkpoint-without-reason', 'bad-message', 'fields', without(checkpoint, 'reason'));
invalid('checkpoint-without-pending', 'bad-message', 'fields', without(checkpoint, 'pending'));
invalid('checkpoint-json-state', 'bad-message', 'fields', { ...checkpoint, state: { tick: states.tick, cars: [] } });
invalid('checkpoint-not-base64', 'bad-message', 'state: not base64', { ...checkpoint, state: `*${checkpoint.state.slice(1)}` });
invalid('checkpoint-placeholder-state', 'bad-message', 'state: not a checkpoint', { ...checkpoint, state: 'AAAA' });
invalid('checkpoint-layout-version', 'bad-message', 'state: layout version', { ...checkpoint, state: text(altered(b => { b[1] = 2; reseal(b); })) });
invalid('checkpoint-other-hash', 'bad-message', 'state: another hash', { ...checkpoint, hash: flipped });
invalid('checkpoint-empty-acks', 'bad-message', 'acks: one per seat', { ...checkpoint, acks: [] });
invalid('checkpoint-duplicate-ack-seat', 'bad-message', 'acks: seat cursor', { ...checkpoint, acks: [checkpoint.acks[0], checkpoint.acks[0]] });
invalid('checkpoint-pending-beyond-ack', 'bad-message', 'pending beyond its seat cursor', { ...checkpoint, pending: [{ ...checkpoint.pending[0], sequence: 4 }] });
invalid('checkpoint-pending-duplicate', 'bad-message', 'pending duplicate', { ...checkpoint, pending: [{ ...checkpoint.pending[0], sequence: 2 }, checkpoint.pending[0]] });
invalid('checkpoint-pending-before-tick', 'bad-message', 'pending before checkpoint tick', { ...checkpoint, pending: [{ ...checkpoint.pending[0], tick: states.tick - 1 }] });
// Only a restore into scratch state can refuse these (section 7.1, steps 2 and 4).
invalid('checkpoint-cut-state', 'bad-message', 'restore', { ...checkpoint, state: text(bytes.subarray(0, -1)) }, 'restore');
invalid('checkpoint-altered-state', 'bad-message', 'restore', { ...checkpoint, state: text(altered(b => { b[b.length - 6] ^= 1; })) }, 'restore');
invalid('checkpoint-altered-and-resealed', 'bad-message', 'restore', { ...checkpoint, state: text(altered(b => { b[b.length - 6] ^= 1; reseal(b); })) }, 'restore');
invalid('checkpoint-tick-mismatch', 'bad-message', 'state tick', { ...checkpoint, tick: states.tick - 300 }, 'restore');
invalid('checkpoint-queued-hop', 'bad-message', 'queued press in state', { ...checkpoint, ...states.queuedHop }, 'restore');
