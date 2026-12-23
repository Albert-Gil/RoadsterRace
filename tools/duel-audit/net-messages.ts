/**
 * NET-03.1.1: the receiver's first check of a protocol version 2 message (docs/NET_PROTOCOL_V1.md sections 2 to 7), as
 * the version 1 validator in tests/unit/net-protocol.test.ts does for the version 1 fixtures. It needs no race. What
 * only a restored checkpoint can show (its checksum, contents, tick and queued presses) is checked in C#, the one
 * place that reads the compact bytes. It is a reference for the fixtures, not game code.
 */
import { ABILITY_ORDER, checkpointCursorProblem, timingProblems, type Timing } from './net-trace.ts';
import { lineProblem } from './net-lines.ts';

export const PROTOCOL_VERSION = 2;
/** The largest `state` text accepted, checked before decoding: 6 KiB of bytes, above twice the built worst case (2,159 B). */
export const MAX_STATE_CHARS = 8192;
const COMPACT_MAGIC = 0xc1, COMPACT_VERSION = 1, COMPACT_HEADER_BYTES = 16;

type Check = (value: unknown) => boolean;
const num: Check = v => typeof v === 'number' && Number.isFinite(v);
const signed: Check = v => Number.isSafeInteger(v);
const int: Check = v => signed(v) && (v as number) >= 0;
const pos: Check = v => signed(v) && (v as number) >= 1;
const str: Check = v => typeof v === 'string' && v.length > 0;
const hex64: Check = v => typeof v === 'string' && /^[0-9a-f]{16}$/.test(v);
const oneOf = (...values: readonly string[]): Check => v => values.includes(v as string);
const nullable = (check: Check): Check => v => v === null || check(v);
const obj = (fields: Record<string, Check>, optional: Record<string, Check> = {}): Check => v =>
  typeof v === 'object' && v !== null && !Array.isArray(v) &&
  Object.entries(fields).every(([k, c]) => c((v as Record<string, unknown>)[k])) &&
  Object.entries(optional).every(([k, c]) => !(k in (v as object)) || c((v as Record<string, unknown>)[k]));
const list = (check: Check, min = 0): Check => v => Array.isArray(v) && v.length >= min && v.every(check);
const ability = oneOf(...ABILITY_ORDER);
const versions = obj({ protocol: pos, rules: pos, compiler: pos, contact: pos, track: obj({ id: str, version: pos }), stateHash: pos });
const timing = obj({ lateTicks: int, earlyTicks: int, checksumEvery: pos, checkpointEvery: pos, marginTicks: int });

interface Shape { from: 'client' | 'server'; fields: Record<string, Check>; optional?: Record<string, Check> }
export const MESSAGES: Record<string, Shape> = {
  join: { from: 'client', fields: { versions, room: nullable(str), name: str, paint: str }, optional: { circuit: str, laps: pos, seats: pos, seatId: str, seatKey: str } },
  line: { from: 'client', fields: { round: pos, seat: int, samples: str } },
  press: { from: 'client', fields: { round: pos, seat: int, tick: int, ability, sequence: pos } },
  resync: { from: 'client', fields: { round: pos, tick: int } },
  ping: { from: 'client', fields: { id: str, clientMs: num } },
  leave: { from: 'client', fields: {} },
  welcome: { from: 'server', fields: { seat: int, seatId: str, seatKey: str, room: str, host: int, round: int, lastSequence: int, versions } },
  pong: { from: 'server', fields: { id: str, clientMs: num, tick: signed, fraction: v => num(v) && (v as number) >= 0 && (v as number) < 1 } },
  reject: { from: 'server', fields: { reason: oneOf('namespace', 'version-mismatch', 'room-full', 'room-not-found', 'invite-expired', 'bad-message', 'bad-line', 'not-your-seat') },
    optional: { server: versions, detail: str } },
  start: { from: 'server', fields: { round: pos, circuit: str, laps: pos, countdownTicks: int, gridRotation: int, timing, lines: list(obj({ seat: int, samples: str }), 1) } },
  relay: { from: 'server', fields: { round: pos, seat: int, ability, sequence: pos, tick: int } },
  'press-result': { from: 'server', fields: { round: pos, sequence: pos, ability, tick: int,
    outcome: oneOf('fired', 'recharging', 'unavailable', 'too-late', 'too-early', 'duplicate', 'not-racing') } },
  checksum: { from: 'server', fields: { round: pos, tick: int, hash: hex64 } },
  checkpoint: { from: 'server', fields: { round: pos, reason: oneOf('scheduled', 'resync', 'bootstrap'), tick: int, hash: hex64, state: str,
    acks: list(obj({ seat: int, sequence: int })), pending: list(obj({ seat: int, ability, sequence: pos, tick: int })) } },
  finish: { from: 'server', fields: { round: pos, tick: int, standings: list(obj({ seat: int, rank: pos, finishMs: nullable(int), progressCm: int }), 1) } },
};

/** What the 16-byte header of a compact state shows without a race, or null. Layout: dotnet/README.md. */
function stateProblem(state: string, hash: string): string | null {
  if (state.length > MAX_STATE_CHARS) return 'state: too long';
  if (state.length % 4 || !/^[A-Za-z0-9+/]+={0,2}$/.test(state)) return 'state: not base64';
  const bytes = Buffer.from(state, 'base64');
  if (bytes.toString('base64') !== state) return 'state: not base64';
  if (bytes.length < COMPACT_HEADER_BYTES || bytes[0] !== COMPACT_MAGIC) return 'state: not a checkpoint';
  if (bytes[1] !== COMPACT_VERSION) return 'state: layout version';
  if (bytes.readBigUInt64LE(4).toString(16).padStart(16, '0') !== hash) return 'state: another hash';
  return null;
}

/** Null when the message is well formed, else the `reject` reason and which check failed. */
export function checkMessage(message: unknown): { reason: string; detail: string } | null {
  const bad = (detail: string) => ({ reason: 'bad-message', detail });
  if (typeof message !== 'object' || message === null || Array.isArray(message)) return bad('not an object');
  const m = message as Record<string, unknown>;
  if (m.ns !== 'rr-native') return { reason: 'namespace', detail: 'ns' };
  if (m.v !== PROTOCOL_VERSION) return { reason: 'version-mismatch', detail: 'v' };
  const shape = typeof m.t === 'string' && Object.hasOwn(MESSAGES, m.t) ? MESSAGES[m.t] : undefined;
  if (!shape) return bad('type');
  if (!obj(shape.fields, shape.optional)(m)) return bad('fields');
  if (m.t === 'line') { const problem = lineProblem(m.samples); if (problem) return bad(problem); }
  if (m.t === 'start') {
    if (timingProblems(m.timing as Timing).length) return bad('timing');
    const lines = m.lines as { seat: number; samples: string }[];
    if (lines.some((line, i) => line.seat !== i)) return bad('lines: one per seat, in seat order');
    for (const line of lines) { const problem = lineProblem(line.samples); if (problem) return bad(problem); }
  }
  if (m.t === 'checkpoint') {
    const problem = stateProblem(m.state as string, m.hash as string);
    if (problem) return bad(problem);
    const cursors = checkpointCursorProblem(m, Buffer.from(m.state as string, 'base64')[2]);
    if (cursors) return bad(cursors);
  }
  return null;
}
