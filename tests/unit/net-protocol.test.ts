import { readdirSync, readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

// NET-01.2: the native room protocol v1 contract (docs/NET_PROTOCOL_V1.md). The validator and the press judge below are
// a reference for the fixtures, not game code: the live web room keeps Colyseus protocol 12.
const dir = new URL('../../fixtures/net/protocol/', import.meta.url);
const load = (path: string) => JSON.parse(readFileSync(new URL(path, dir), 'utf8')) as unknown;
const files = (sub: string) => readdirSync(new URL(`${sub}/`, dir)).filter(f => f.endsWith('.json')).sort();

type Check = (value: unknown) => boolean;
const int: Check = v => Number.isSafeInteger(v) && (v as number) >= 0;
const pos: Check = v => int(v) && (v as number) >= 1;
const num: Check = v => typeof v === 'number' && Number.isFinite(v);
const str: Check = v => typeof v === 'string' && v.length > 0;
const hex64: Check = v => typeof v === 'string' && /^[0-9a-f]{16}$/.test(v);
const oneOf = (...values: string[]): Check => v => values.includes(v as string);
const nullable = (check: Check): Check => v => v === null || check(v);
const obj = (fields: Record<string, Check>, optional: Record<string, Check> = {}): Check => v =>
  typeof v === 'object' && v !== null && !Array.isArray(v) &&
  Object.entries(fields).every(([k, c]) => c((v as Record<string, unknown>)[k])) &&
  Object.entries(optional).every(([k, c]) => !(k in (v as object)) || c((v as Record<string, unknown>)[k]));
const list = (check: Check, min = 0): Check => v => Array.isArray(v) && v.length >= min && v.every(check);
const sample: Check = v => Array.isArray(v) && v.length === 3 && v.every(num);
const ability = oneOf('hop', 'thrust');
const versions = obj({ protocol: pos, rules: pos, compiler: pos, contact: pos, track: obj({ id: str, version: pos }), stateHash: pos });
const reasons = ['namespace', 'version-mismatch', 'room-full', 'room-not-found', 'invite-expired', 'bad-message', 'bad-line', 'not-your-seat'];

const messages: Record<string, { fields: Record<string, Check>; optional?: Record<string, Check> }> = {
  join: { fields: { versions, room: nullable(str), name: str, paint: str },
    optional: { circuit: str, laps: pos, seats: pos, seatId: str, seatKey: str } },
  line: { fields: { round: pos, seat: int, samples: list(sample, 2) } },
  press: { fields: { round: pos, seat: int, tick: int, ability, sequence: pos } },
  resync: { fields: { round: pos, tick: int } },
  leave: { fields: {} },
  welcome: { fields: { seat: int, seatId: str, seatKey: str, room: str, host: int, versions } },
  reject: { fields: { reason: oneOf(...reasons) }, optional: { server: versions, detail: str } },
  start: { fields: { round: pos, circuit: str, laps: pos, countdownTicks: int, gridRotation: int,
    lines: list(obj({ seat: int, samples: list(sample, 2) }), 1) } },
  relay: { fields: { round: pos, seat: int, ability, sequence: pos, tick: int } },
  'press-result': { fields: { round: pos, sequence: pos, ability, tick: int,
    outcome: oneOf('fired', 'recharging', 'unavailable', 'too-late', 'too-early', 'duplicate') } },
  checksum: { fields: { round: pos, tick: int, hash: hex64 } },
  checkpoint: { fields: { round: pos, tick: int, hash: hex64, state: obj({}) } },
  finish: { fields: { round: pos, tick: int, standings: list(obj({ seat: int, rank: pos, finishMs: nullable(int), progressCm: int }), 1) } },
};

/** The server's first answer to a message: null when it is well formed, else the reject reason. */
function validate(message: unknown): string | null {
  if (typeof message !== 'object' || message === null) return 'bad-message';
  const m = message as Record<string, unknown>;
  if (m.ns !== 'rr-native') return 'namespace';
  if (m.v !== 1) return 'version-mismatch';
  const spec = typeof m.t === 'string' ? messages[m.t] : undefined;
  if (!spec) return 'bad-message';
  return obj(spec.fields, spec.optional)(m) ? null : 'bad-message';
}

interface Press { round: number; seat: number; tick: number; ability: 'hop' | 'thrust'; sequence: number }
interface PressCase {
  name: string; round: number; racing: boolean; sessionSeat: number; serverTick: number; lastSequence: number;
  waiting: { seat: number; ability: string }[]; press: Press;
  expect: { outcome: string; tick: number; lastSequence?: number };
}
const LATE_WINDOW_TICKS = 60, EARLY_WINDOW_TICKS = 6;

/** Reference for section 6 of the protocol: the order of checks, the effective tick and the sequence bookkeeping. */
function judge(c: PressCase) {
  const S = c.serverTick, p = c.press;
  if (p.seat !== c.sessionSeat) return { outcome: 'not-your-seat', tick: S, lastSequence: c.lastSequence };
  if (p.round !== c.round || !c.racing) return { outcome: 'unavailable', tick: S, lastSequence: c.lastSequence };
  if (p.sequence <= c.lastSequence) return { outcome: 'duplicate', tick: S, lastSequence: c.lastSequence };
  const lastSequence = p.sequence;
  if (p.tick < S - LATE_WINDOW_TICKS) return { outcome: 'too-late', tick: S, lastSequence };
  if (p.tick > S + EARLY_WINDOW_TICKS) return { outcome: 'too-early', tick: S, lastSequence };
  if (c.waiting.some(w => w.seat === p.seat && w.ability === p.ability)) return { outcome: 'duplicate', tick: S, lastSequence };
  return { outcome: 'accepted', tick: Math.max(p.tick, S), lastSequence };
}

describe('native room protocol v1 fixtures', () => {
  it('covers every message type with a valid example', () => {
    const types = new Set(files('valid').map(f => (load(`valid/${f}`) as { t: string }).t));
    expect([...types].sort()).toEqual(Object.keys(messages).sort());
  });
  it.each(files('valid'))('valid/%s is well formed and round-trips through JSON unchanged', file => {
    const text = readFileSync(new URL(`valid/${file}`, dir), 'utf8');
    const message = JSON.parse(text);
    expect(validate(message)).toBeNull();
    expect(JSON.stringify(message, null, 2) + '\n').toBe(text.replace(/\r\n/g, '\n'));
  });
  it.each(files('invalid'))('invalid/%s is rejected with its expected reason', file => {
    const { expect: reason, message } = load(`invalid/${file}`) as { expect: string; message: unknown };
    expect(validate(message)).toBe(reason);
  });
  it('rejects every web protocol join (separate namespaces, no cross-play)', () => {
    expect(validate({ t: 'join', protocol: 12 })).toBe('namespace');
    expect(validate({ ns: 'rr-native', v: 12, t: 'join' })).toBe('version-mismatch');
  });
  const cases = load('press-cases.json') as PressCase[];
  it.each(cases.map(c => [c.name, c] as const))('press timing: %s', (_name, c) => {
    expect(validate(c.press)).toBeNull();
    const verdict = judge(c);
    expect({ outcome: verdict.outcome, tick: verdict.tick }).toEqual({ outcome: c.expect.outcome, tick: c.expect.tick });
    if (c.expect.lastSequence !== undefined) expect(verdict.lastSequence).toBe(c.expect.lastSequence);
  });
});
