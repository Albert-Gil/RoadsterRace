import { readdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import { createRace, decodeSnapshot, encodeSnapshot, raceSnapshot, restoreSnapshot, stateHash, STATE_FIELDS, type CorpusRace } from '../../tools/duel-audit/net-corpus';
import { checkpointShapeProblem, judgePress, timingProblems, verifyCheckpoint, type JudgeContext, type PressMessage, type Timing } from '../../tools/duel-audit/net-trace';

// NET-01.2: the native room protocol v1 contract (docs/NET_PROTOCOL_V1.md). The validator and the press judge below are
// a reference for the fixtures, not game code: the live web room keeps its Colyseus protocol (DUEL_PROTOCOL). The judge is shared with the
// message traces (tools/duel-audit/net-trace.ts, tests/unit/net-trace.test.ts).
const dir = new URL('../../fixtures/net/protocol/', import.meta.url);
const load = (path: string) => JSON.parse(readFileSync(new URL(path, dir), 'utf8')) as unknown;
const files = (sub: string) => readdirSync(new URL(`${sub}/`, dir)).filter(f => f.endsWith('.json')).sort();

// The checkpoint fixtures are snapshots of this corpus race; a receiver restores them into a race of the same lines.
const yosemite = JSON.parse(gunzipSync(readFileSync(new URL('../../fixtures/net/corpus/capitan-yosemite-2p-1l.json.gz', import.meta.url))).toString('utf8')) as CorpusRace;
const receiverProblem = (message: unknown) => {
  const verified = verifyCheckpoint(message, createRace(yosemite.circuit, yosemite.laps, yosemite.gridRotation, yosemite.lines), yosemite.lines.length);
  return 'problem' in verified ? { reason: 'bad-message', detail: verified.problem } : null;
};

type Check = (value: unknown) => boolean;
const int: Check = v => Number.isSafeInteger(v) && (v as number) >= 0;
const signed: Check = v => Number.isSafeInteger(v);
const bool: Check = v => typeof v === 'boolean';
/** A snapshot number (section 8): a finite JSON number, or "-0", "Infinity", "-Infinity" or "NaN". */
const f64: Check = v => (typeof v === 'number' && Number.isFinite(v)) || ['-0', 'Infinity', '-Infinity', 'NaN'].includes(v as string);
const fraction: Check = v => typeof v === 'number' && v >= 0 && v < 1;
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
const point = obj({ x: f64, z: f64 });
/** Section 8 types of the 40 RaceState fields (three optional ids may be absent). */
const stateTypes: Record<string, Check> = {
  lapTimes: list(f64), flightOrigin: nullable(oneOf('hop', 'ramp', 'crest', 'ski', 'fall')), position: point, velocity: point,
  movement: oneOf('grounded', 'airborne'), activeJump: nullable(str), drifting: bool, finished: bool, recoveryWaiting: bool,
  surface: oneOf('asphalt', 'sand', 'packed-dirt', 'packed-snow', 'deep-snow'), finishTime: nullable(f64), tick: int, lap: int,
  hopCount: int, thrustCount: int, driftCount: int, checkpoint: int, collisionCount: int, recoveryCount: int };
const optionalState = ['supportSectionId', 'supportSurfaceId', 'intendedLandingSurfaceId'];
const raceState = obj(Object.fromEntries(STATE_FIELDS.filter(k => !optionalState.includes(k)).map(k => [k, stateTypes[k] ?? f64])),
  Object.fromEntries(optionalState.map(k => [k, str])));
const car = obj({ v: pos, state: raceState, queuedThrust: bool, queuedHop: bool, lastSafeDistance: f64, stuckTicks: f64, lastCollisionTick: f64,
  collisionNearbyUntil: f64, progressAnchor: f64, invalidFlight: bool, lastRecoveryDistance: nullable(f64), gridPending: bool,
  lapIncidents: obj({ barrierContacts: int, carContacts: int, recoveries: int }) });
const pairTimes = list(v => Array.isArray(v) && v.length === 2 && str(v[0]) && f64(v[1]));
const snapshot = obj({ tick: int, contacts: obj({ count: int, lastImpact: pairTimes, lastScrape: pairTimes, ghostPairs: nullable(list(str)) }), cars: list(car, 1) });
const timing = obj({ lateTicks: int, earlyTicks: int, checksumEvery: pos, checkpointEvery: pos, marginTicks: int });
const reasons = ['namespace', 'version-mismatch', 'room-full', 'room-not-found', 'invite-expired', 'bad-message', 'bad-line', 'not-your-seat'];

const messages: Record<string, { fields: Record<string, Check>; optional?: Record<string, Check> }> = {
  join: { fields: { versions, room: nullable(str), name: str, paint: str },
    optional: { circuit: str, laps: pos, seats: pos, seatId: str, seatKey: str } },
  line: { fields: { round: pos, seat: int, samples: list(sample, 2) } },
  press: { fields: { round: pos, seat: int, tick: int, ability, sequence: pos } },
  resync: { fields: { round: pos, tick: int } },
  ping: { fields: { id: str, clientMs: num } },
  leave: { fields: {} },
  welcome: { fields: { seat: int, seatId: str, seatKey: str, room: str, host: int, round: int, lastSequence: int, versions } },
  pong: { fields: { id: str, clientMs: num, tick: signed, fraction } },
  reject: { fields: { reason: oneOf(...reasons) }, optional: { server: versions, detail: str } },
  start: { fields: { round: pos, circuit: str, laps: pos, countdownTicks: int, gridRotation: int, timing,
    lines: list(obj({ seat: int, samples: list(sample, 2) }), 1) } },
  relay: { fields: { round: pos, seat: int, ability, sequence: pos, tick: int } },
  'press-result': { fields: { round: pos, sequence: pos, ability, tick: int,
    outcome: oneOf('fired', 'recharging', 'unavailable', 'too-late', 'too-early', 'duplicate', 'not-racing') } },
  checksum: { fields: { round: pos, tick: int, hash: hex64 } },
  checkpoint: { fields: { round: pos, reason: oneOf('scheduled', 'resync', 'bootstrap'), tick: int, hash: hex64, state: snapshot, acks: list(obj({ seat: int, sequence: int })),
    pending: list(obj({ seat: int, ability, sequence: pos, tick: int })) } },
  finish: { fields: { round: pos, tick: int, standings: list(obj({ seat: int, rank: pos, finishMs: nullable(int), progressCm: int }), 1) } },
};

/**
 * The receiver's first check of a message, without any race state: null when it is well formed, else the reason and a
 * detail. The server applies it to client messages and answers `reject`; the client applies it to server messages and
 * discards a bad one (a bad checkpoint is discarded and `resync` sent again, section 7.1).
 */
function check(message: unknown): { reason: string; detail: string } | null {
  if (typeof message !== 'object' || message === null) return { reason: 'bad-message', detail: 'not an object' };
  const m = message as Record<string, unknown>;
  if (m.ns !== 'rr-native') return { reason: 'namespace', detail: 'ns' };
  if (m.v !== 1) return { reason: 'version-mismatch', detail: 'v' };
  const spec = typeof m.t === 'string' ? messages[m.t] : undefined;
  if (!spec) return { reason: 'bad-message', detail: 'type' };
  if (!obj(spec.fields, spec.optional)(m)) return { reason: 'bad-message', detail: 'fields' };
  // Section 6: the margin stays below the early window. Section 7.1: the checkpoint's own invariants.
  if (m.t === 'start' && timingProblems(m.timing as Timing).length) return { reason: 'bad-message', detail: 'timing' };
  if (m.t === 'checkpoint') { const problem = checkpointShapeProblem(m); if (problem) return { reason: 'bad-message', detail: problem }; }
  return null;
}
const validate = (message: unknown) => check(message)?.reason ?? null;

interface PressCase extends JudgeContext {
  name: string; press: PressMessage; expect: { outcome: string; tick: number; lastSequence?: number };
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
    const { expect: reason, detail, message } = load(`invalid/${file}`) as { expect: string; detail?: string; message: unknown };
    // A checkpoint is verified completely by the client: message checks, then a scratch restore that must hash to `hash`.
    const found = check(message) ?? ((message as { t: string }).t === 'checkpoint' ? receiverProblem(message) : null);
    expect(found?.reason ?? null).toBe(reason);
    if (detail) expect(found?.detail).toBe(detail);
  });
  it('rejects every web protocol join (separate namespaces, no cross-play)', () => {
    expect(validate({ t: 'join', protocol: 12 })).toBe('namespace');
    expect(validate({ ns: 'rr-native', v: 12, t: 'join' })).toBe('version-mismatch');
  });
  const cases = load('press-cases.json') as PressCase[];
  it.each(cases.map(c => [c.name, c] as const))('press timing: %s', (_name, c) => {
    expect(validate(c.press)).toBeNull();
    const verdict = judgePress(c, c.press);
    expect({ outcome: verdict.outcome, tick: verdict.tick }).toEqual({ outcome: c.expect.outcome, tick: c.expect.tick });
    if (c.expect.lastSequence !== undefined) expect(verdict.lastSequence).toBe(c.expect.lastSequence);
  });
});

describe('checkpoint snapshot contract (section 8)', () => {
  // valid/checkpoint.json is the corpus snapshot of capitan-yosemite-2p-1l at tick 1800, with seat 0's Thrust pending at 1800.
  const corpus = JSON.parse(gunzipSync(readFileSync(new URL('../../fixtures/net/corpus/capitan-yosemite-2p-1l.json.gz', import.meta.url))).toString('utf8')) as CorpusRace;
  const message = load('valid/checkpoint.json') as { tick: number; hash: string; state: unknown; pending: { seat: number; ability: string; tick: number }[] };
  const restored = () => {
    const race = createRace(corpus.circuit, corpus.laps, corpus.gridRotation, corpus.lines);
    restoreSnapshot(race, decodeSnapshot(message.state));
    return race;
  };
  const recorded = (tick: number) => corpus.hashes.slice(tick * 16, tick * 16 + 16);
  it('decodes, restores and hashes to its own hash and the recorded hash for that tick', () => {
    const race = restored();
    expect(stateHash(race)).toBe(message.hash);
    expect(message.hash).toBe(recorded(message.tick));
    expect(encodeSnapshot(raceSnapshot(race))).toEqual(message.state);
  });
  it('resumes from its tick: pending presses apply before that step, and the next 60 hashes match the recording', () => {
    const race = restored(), presses = [...message.pending, ...corpus.presses.filter(p => p.tick > message.tick)];
    while (race.tick < message.tick + 60) {
      for (const p of presses.filter(q => q.tick === race.tick)) p.ability === 'hop' ? race.pressHop(p.seat) : race.pressThrust(p.seat);
      race.step(); race.drainEvents();
      expect(stateHash(race), `tick ${race.tick}`).toBe(recorded(race.tick));
    }
  });
  it('verifies in scratch state: the valid checkpoint passes, and verification never touches a live race', () => {
    expect(receiverProblem(message)).toBeNull();
    const live = restored(), before = stateHash(live);
    const altered = load('invalid/checkpoint-altered-state.json') as { message: unknown };
    const scratch = createRace(corpus.circuit, corpus.laps, corpus.gridRotation, corpus.lines);
    expect(verifyCheckpoint(altered.message, scratch, 2)).toEqual({ problem: 'hash' });
    expect(stateHash(live)).toBe(before);
  });
  it('rejects a checkpoint for a different number of seats than the room has', () => {
    expect(checkpointShapeProblem(message, 3)).toBe('car count');
    expect(checkpointShapeProblem(message, 2)).toBeNull();
  });
  it('detects an altered hash or state', () => {
    expect(stateHash(restored())).not.toBe('0000000000000000');
    const state = decodeSnapshot(message.state);
    state.cars[1].state.speed += 1e-9;
    const race = createRace(corpus.circuit, corpus.laps, corpus.gridRotation, corpus.lines);
    restoreSnapshot(race, state);
    expect(stateHash(race)).not.toBe(message.hash);
  });
  it('round-trips signed zero and non-finite numbers through the string sentinels', () => {
    const state = decodeSnapshot(message.state);
    Object.assign(state.cars[0].state, { slipAngle: -0, lineError: NaN, recoveringUntil: -Infinity, thrustUntil: Infinity });
    const encoded = encodeSnapshot(state) as typeof message.state & { cars: { state: Record<string, unknown> }[] };
    expect(encoded.cars[0].state).toMatchObject({ slipAngle: '-0', lineError: 'NaN', recoveringUntil: '-Infinity', thrustUntil: 'Infinity' });
    expect(validate({ ...message, ns: 'rr-native', v: 1, t: 'checkpoint', state: encoded })).toBeNull();
    const back = decodeSnapshot(JSON.parse(JSON.stringify(encoded)));
    expect(Object.is(back.cars[0].state.slipAngle, -0)).toBe(true);
    expect(back.cars[0].state.lineError).toBeNaN();
    expect([back.cars[0].state.recoveringUntil, back.cars[0].state.thrustUntil]).toEqual([-Infinity, Infinity]);
    const a = createRace(corpus.circuit, corpus.laps, corpus.gridRotation, corpus.lines), b = createRace(corpus.circuit, corpus.laps, corpus.gridRotation, corpus.lines);
    restoreSnapshot(a, state); restoreSnapshot(b, back);
    expect(stateHash(b)).toBe(stateHash(a));
  });
});
