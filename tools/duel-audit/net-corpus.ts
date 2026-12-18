/**
 * NET-01.3: recorded race corpus for the native (C#) port. Scenarios, the state hash (`stateHash` 1) and the snapshot
 * format defined in docs/NET_PROTOCOL_V1.md section 8, and a replay that checks a recording tick by tick.
 * Recorder CLI: tools/duel-audit/record-net-corpus.mjs. Test: tests/unit/net-corpus.test.ts.
 * Reads the TypeScript simulation only; src/core is not changed.
 */
import { circuits, findCircuit } from '../../src/content/circuits.ts';
import { compileRoute, createPracticeSamples, COMPILER_VERSION } from '../../src/core/route.ts';
import { LocalRace } from '../../src/core/local-race.ts';
import { RULES } from '../../src/core/rules.ts';
import { CHECKPOINT_VERSION, type RacerCheckpoint } from '../../src/core/simulation.ts';
import { CONTACT_RULES } from '../../src/core/vehicle-contact.ts';
import type { ContactLog } from '../../src/core/stepping.ts';
import type { Ability, CompiledRoute, DrawSample, RaceState, TrackDefinition } from '../../src/core/types.ts';

export const STATE_HASH_VERSION = 1;
export const SNAPSHOT_EVERY_TICKS = 300;
const MAX_TICKS = 12000;

export interface CorpusVersions { rules: number; compiler: number; contact: number; checkpoint: number; stateHash: number; track: { id: string; version: number } }
export interface CorpusPress { tick: number; seat: number; ability: Ability }
export interface CorpusSnapshot { tick: number; state: unknown }
export interface CorpusSummary { finished: boolean; contacts: number; recoveries: number; hazardCrashes: number; hops: number; thrusts: number; hazardRoutes: number; finishTimes: (number | null)[] }
export interface CorpusRace {
  id: string; versions: CorpusVersions; circuit: string; laps: number; gridRotation: number;
  lines: DrawSample[][]; presses: CorpusPress[]; ticks: number;
  /** 16 lowercase hex characters per tick: the hash before the first step (index 0), then after each step. */
  hashes: string; snapshots: CorpusSnapshot[]; summary: CorpusSummary;
}
export interface CorpusScenario { id: string; circuit: string; seats: number; laps: number; gridRotation: number; hazard?: boolean }

export const currentVersions = (track: TrackDefinition): CorpusVersions => ({ rules: RULES.version, compiler: COMPILER_VERSION,
  contact: CONTACT_RULES.version, checkpoint: CHECKPOINT_VERSION, stateHash: STATE_HASH_VERSION, track: { id: track.id, version: track.version } });

/** All registered circuits at 1, 2, 4 and 6 seats; 3 and 5 seats on two; one 2-lap race; one deliberate hazard line. */
export function corpusScenarios(): CorpusScenario[] {
  const list: CorpusScenario[] = [];
  for (const { id } of circuits) for (const seats of [1, 2, 4, 6]) list.push({ id: `${id}-${seats}p-1l`, circuit: id, seats, laps: 1, gridRotation: seats === 4 ? 1 : 0 });
  for (const id of ['coastal-launch', 'golden-gate']) for (const seats of [3, 5]) list.push({ id: `${id}-${seats}p-1l`, circuit: id, seats, laps: 1, gridRotation: 0 });
  list.push({ id: 'coastal-launch-4p-2l', circuit: 'coastal-launch', seats: 4, laps: 2, gridRotation: 2 });
  list.push({ id: 'coastal-launch-2p-1l-hazard', circuit: 'coastal-launch', seats: 2, laps: 1, gridRotation: 0, hazard: true });
  return list;
}

/** Fixed press schedule (the same shape as tools/check-legacy-handling.mjs), staggered by seat. */
const pressesAt = (tick: number, seats: number): CorpusPress[] => {
  const out: CorpusPress[] = [];
  for (let seat = 0; seat < seats; seat++) {
    if ((tick + seat * 63) % 300 === 0 && tick > 0) out.push({ tick, seat, ability: 'thrust' });
    if ((tick + seat * 97) % 480 === 240) out.push({ tick, seat, ability: 'hop' });
  }
  return out;
};

const compile = (samples: DrawSample[], track: TrackDefinition): CompiledRoute => {
  const compiled = compileRoute(samples, track);
  if (!compiled.ok) throw new Error(`corpus line rejected on ${track.id}: ${compiled.message}`);
  return compiled.route;
};

/**
 * Practice lines with a straight chord cut across an inside corner, in a fixed search order, whose routes compile with
 * a barrier hazard at least 5 m long. recordRace keeps the first one whose car really crashes there in the race.
 */
function* hazardCandidates(track: TrackDefinition, duration: number): Generator<DrawSample[]> {
  const base = createPracticeSamples(track, duration), n = base.length;
  for (let span = 8; span < n / 3; span += 4) for (let i = 2; i + span < n - 2; i += 3) {
    const a = base[i], b = base[i + span];
    const chord = Array.from({ length: span - 1 }, (_, k) => {
      const t = (k + 1) / span;
      return { x: a.x + (b.x - a.x) * t, z: a.z + (b.z - a.z) * t, time: a.time + (b.time - a.time) * t };
    });
    const samples = [...base.slice(0, i + 1), ...chord, ...base.slice(i + span)];
    const compiled = compileRoute(samples, track);
    if (compiled.ok && compiled.route.hazards?.some(h => h.kind === 'barrier' && h.to - h.from >= 5)) yield samples;
  }
}

export function scenarioLines(scenario: CorpusScenario, hazard?: DrawSample[]): DrawSample[][] {
  const track = findCircuit(scenario.circuit).track;
  return Array.from({ length: scenario.seats }, (_, seat) => {
    const duration = 7 + seat * 0.15;
    if (scenario.hazard && seat === 1) {
      if (!hazard) throw new Error('a hazard scenario needs its chosen hazard line');
      return hazard;
    }
    // Seat 1 of multi-seat races takes the circuit's first Hop lane, so branch routes are covered too.
    const lane = scenario.seats > 1 && seat === 1 ? track.hopShortcuts?.[0]?.id : undefined;
    return createPracticeSamples(track, duration, lane ?? false);
  });
}

// ---------------------------------------------------------------------------------------------------------------
// State hash v1: FNV-1a 64 over a tagged byte encoding (docs/NET_PROTOCOL_V1.md section 8).

/** FNV-1a 64 with four 16-bit limbs (prime 2^40 + 0x1b3), so it needs no BigInt. */
class Fnv64 {
  private h = [0x2325, 0x8422, 0x9ce4, 0xcbf2]; // offset basis 0xcbf29ce484222325, least significant limb first
  byte(b: number) {
    const h = this.h;
    h[0] ^= b & 0xff;
    // h * 0x1b3 + (h << 40) mod 2^64; limb 0 shifted by 40 bits lands in limbs 2 and 3, limb 1 in limb 3.
    const c0 = h[0] * 0x1b3;
    const c1 = h[1] * 0x1b3 + (c0 >>> 16);
    const c2 = h[2] * 0x1b3 + (c1 >>> 16) + ((h[0] << 8) & 0xffff);
    const c3 = h[3] * 0x1b3 + (c2 >>> 16) + (h[0] >>> 8) + ((h[1] << 8) & 0xffff);
    h[0] = c0 & 0xffff; h[1] = c1 & 0xffff; h[2] = c2 & 0xffff; h[3] = c3 & 0xffff;
  }
  hex() { return this.h.slice().reverse().map(limb => limb.toString(16).padStart(4, '0')).join(''); }
}

const f64 = new DataView(new ArrayBuffer(8));
const encoder = new TextEncoder();
const TAG = { null: 0, number: 1, false: 2, true: 3, string: 4, array: 5, object: 6 } as const;

function u32(hash: Fnv64, value: number) { for (let i = 0; i < 4; i++) hash.byte(value >>> (8 * i)); }
/** Tagged value: numbers as little-endian float64 bits (NaN canonical, -0 and ±Infinity kept), objects with sorted keys. */
function feed(hash: Fnv64, value: unknown): void {
  if (value === null || value === undefined) return hash.byte(TAG.null);
  if (typeof value === 'number') {
    hash.byte(TAG.number);
    f64.setFloat64(0, Number.isNaN(value) ? NaN : value, true);
    for (let i = 0; i < 8; i++) hash.byte(f64.getUint8(i));
    return;
  }
  if (typeof value === 'boolean') return hash.byte(value ? TAG.true : TAG.false);
  if (typeof value === 'string') {
    const bytes = encoder.encode(value);
    hash.byte(TAG.string); u32(hash, bytes.length); for (const b of bytes) hash.byte(b);
    return;
  }
  if (Array.isArray(value)) { hash.byte(TAG.array); u32(hash, value.length); for (const item of value) feed(hash, item); return; }
  if (typeof value === 'object') {
    const keys = Object.keys(value as object).filter(k => (value as Record<string, unknown>)[k] !== undefined).sort();
    hash.byte(TAG.object); u32(hash, keys.length);
    for (const k of keys) { feed(hash, k); feed(hash, (value as Record<string, unknown>)[k]); }
    return;
  }
  throw new Error(`cannot hash a ${typeof value}`);
}

/** Every RaceState field, in hash order. A new field fails the corpus test until the spec and this list are updated. */
export const STATE_FIELDS: readonly (keyof RaceState)[] = ['tick', 'time', 'distance', 'speed', 'lap', 'lapTimes', 'lapStartedAt',
  'thrustUntil', 'thrustReadyAt', 'hopReadyAt', 'hopCount', 'flightOrigin', 'flightStartedAt', 'position', 'elevation',
  'verticalVelocity', 'movement', 'activeJump', 'velocity', 'heading', 'steeringRate', 'acceleration', 'desiredSpeed',
  'slipAngle', 'lineError', 'drifting', 'driftCount', 'sandAmount', 'surface', 'supportSectionId', 'supportSurfaceId',
  'intendedLandingSurfaceId', 'checkpoint', 'thrustCount', 'finished', 'finishTime', 'collisionCount', 'recoveryCount',
  'recoveringUntil', 'recoveryWaiting'];
/** RacerCheckpoint fields after `state`, in hash order (`v` is covered by the corpus versions). */
const CHECKPOINT_FIELDS = ['queuedThrust', 'queuedHop', 'lastSafeDistance', 'stuckTicks', 'lastCollisionTick', 'collisionNearbyUntil',
  'progressAnchor', 'invalidFlight', 'lastRecoveryDistance', 'gridPending'] as const;

const contactsOf = (race: LocalRace) => (race as unknown as { contacts: ContactLog }).contacts;
const sortedEntries = (map: Map<string, number>) => [...map.entries()].sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0));

/** The full deterministic state: race tick, contact log, then each car's checkpoint (SYNC-01.2 format) in seat order. */
export function raceSnapshot(race: LocalRace) {
  const contacts = contactsOf(race);
  return { tick: race.tick,
    contacts: { count: contacts.count, lastImpact: sortedEntries(contacts.lastImpact), lastScrape: sortedEntries(contacts.lastScrape),
      ghostPairs: contacts.ghostPairs ? [...contacts.ghostPairs].sort() : null },
    cars: race.racers.map(racer => racer.checkpoint()) };
}

export function stateHash(race: LocalRace): string {
  return hashSnapshot(raceSnapshot(race));
}

export function hashSnapshot(snapshot: RaceSnapshot): string {
  const hash = new Fnv64();
  feed(hash, snapshot.tick);
  feed(hash, snapshot.contacts.count); feed(hash, snapshot.contacts.lastImpact); feed(hash, snapshot.contacts.lastScrape);
  feed(hash, snapshot.contacts.ghostPairs);
  u32(hash, snapshot.cars.length);
  for (const car of snapshot.cars) {
    for (const key of Object.keys(car.state)) if (!STATE_FIELDS.includes(key as keyof RaceState)) throw new Error(`RaceState.${key} is not in the state hash spec`);
    for (const key of STATE_FIELDS) feed(hash, car.state[key]);
    for (const key of CHECKPOINT_FIELDS) feed(hash, (car as RacerCheckpoint)[key]);
    const { barrierContacts, carContacts, recoveries } = car.lapIncidents;
    feed(hash, barrierContacts); feed(hash, carContacts); feed(hash, recoveries);
  }
  return hash.hex();
}

/** JSON-safe snapshot: -0, ±Infinity and NaN become the strings "-0", "Infinity", "-Infinity", "NaN". */
export const encodeSnapshot = (value: unknown): unknown => JSON.parse(JSON.stringify(value, (_k, v) =>
  typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? (Object.is(v, -0) ? '-0' : String(v)) : v));

/** Inverse of encodeSnapshot: the strings "-0", "Infinity", "-Infinity" and "NaN" become those numbers again. */
export const decodeSnapshot = <T = RaceSnapshot>(value: unknown): T => JSON.parse(JSON.stringify(value), (_k, v) =>
  v === '-0' ? -0 : v === 'Infinity' ? Infinity : v === '-Infinity' ? -Infinity : v === 'NaN' ? NaN : v) as T;

export type RaceSnapshot = ReturnType<typeof raceSnapshot>;

/**
 * Puts a decoded snapshot into a race built from the same lines, circuit, laps and grid rotation: race tick, contact
 * log and every car. Pending events are dropped. Restoring then stepping is bit-exact with the original race.
 */
export function restoreSnapshot(race: LocalRace, snapshot: RaceSnapshot) {
  if (snapshot.cars.length !== race.racers.length) throw new Error(`snapshot has ${snapshot.cars.length} cars, race has ${race.racers.length}`);
  race.tick = snapshot.tick;
  const contacts = contactsOf(race), c = snapshot.contacts;
  contacts.events.length = 0; contacts.count = c.count;
  contacts.lastImpact = new Map(c.lastImpact); contacts.lastScrape = new Map(c.lastScrape);
  if (c.ghostPairs) contacts.ghostPairs = new Set(c.ghostPairs); else delete contacts.ghostPairs;
  snapshot.cars.forEach((car, i) => race.racers[i].restore(car));
  race.drainEvents();
}

/** A fresh race for a line set (the compiled routes may be shared between races of the same line set). */
export const createRace = (circuit: string, laps: number, gridRotation: number, lines: DrawSample[][] | CompiledRoute[]) => {
  const track = findCircuit(circuit).track;
  const routes = lines.map(l => Array.isArray(l) ? compile(l, track) : l);
  return new LocalRace(routes, track, laps, gridRotation);
};

// ---------------------------------------------------------------------------------------------------------------

/** Runs a race from its inputs, calling `onTick` with the hash before the first step and after every step. */
export function runRace(circuit: string, laps: number, gridRotation: number, lines: DrawSample[][], presses: CorpusPress[] | 'schedule',
  onTick: (tick: number, hash: string, race: LocalRace) => void, maxTicks = MAX_TICKS) {
  const track = findCircuit(circuit).track;
  if (track.id !== circuit) throw new Error(`unknown circuit ${circuit}`);
  const race = new LocalRace(lines.map(samples => compile(samples, track)), track, laps, gridRotation);
  const used: CorpusPress[] = [];
  const byTick = new Map<number, CorpusPress[]>();
  if (presses !== 'schedule') for (const p of presses) byTick.set(p.tick, [...(byTick.get(p.tick) ?? []), p]);
  const summary = { contacts: 0, recoveries: 0, hazardCrashes: 0, hops: 0, thrusts: 0 };
  onTick(0, stateHash(race), race);
  while (!race.finished && race.tick < maxTicks) {
    const due = presses === 'schedule' ? pressesAt(race.tick, lines.length) : byTick.get(race.tick) ?? [];
    for (const p of due) { p.ability === 'hop' ? race.pressHop(p.seat) : race.pressThrust(p.seat); used.push(p); }
    race.step();
    for (const event of race.drainEvents()) {
      if (event.type === 'car-impact') summary.contacts++;
      else if (event.type === 'recovery') { summary.recoveries++; if ((event.penalty ?? 0) > 0) summary.hazardCrashes++; }
      else if (event.type === 'hop') summary.hops++;
      else if (event.type === 'thrust') summary.thrusts++;
    }
    onTick(race.tick, stateHash(race), race);
  }
  return { race, used, summary };
}

export function recordRace(scenario: CorpusScenario): CorpusRace {
  const track = findCircuit(scenario.circuit).track;
  const attempts = scenario.hazard ? hazardCandidates(track, 7.15) : [undefined][Symbol.iterator]();
  for (const hazard of attempts) {
    const lines = scenarioLines(scenario, hazard);
    const hashes: string[] = [], snapshots: CorpusSnapshot[] = [];
    const { race, used, summary } = runRace(scenario.circuit, scenario.laps, scenario.gridRotation, lines, 'schedule', (tick, hash, r) => {
      hashes.push(hash);
      if (tick % SNAPSHOT_EVERY_TICKS === 0) snapshots.push({ tick, state: encodeSnapshot(raceSnapshot(r)) });
    });
    if (scenario.hazard && summary.hazardCrashes === 0) continue;
    if (!race.finished) throw new Error(`${scenario.id} did not finish within ${MAX_TICKS} ticks`);
    return finishRecord(scenario, track, lines, race, used, summary, hashes, snapshots);
  }
  throw new Error(`${scenario.id}: no hazard line produced a hazard crash`);
}

function finishRecord(scenario: CorpusScenario, track: TrackDefinition, lines: DrawSample[][], race: LocalRace, used: CorpusPress[],
  summary: Omit<CorpusSummary, 'finished' | 'hazardRoutes' | 'finishTimes'>, hashes: string[], snapshots: CorpusSnapshot[]): CorpusRace {
  return { id: scenario.id, versions: currentVersions(track), circuit: scenario.circuit, laps: scenario.laps, gridRotation: scenario.gridRotation,
    lines, presses: used, ticks: race.tick, hashes: hashes.join(''), snapshots,
    summary: { finished: race.finished, ...summary, hazardRoutes: race.routes.filter(route => route.hazards?.length).length,
      finishTimes: race.racers.map(r => r.state.finishTime) } };
}

/** Replays a recording from its stored inputs. Returns null when every tick matches, else the first divergence. */
export function replayRace(recorded: CorpusRace) {
  const expected = (tick: number) => recorded.hashes.slice(tick * 16, tick * 16 + 16);
  let divergence: { tick: number; expected: string; actual: string; snapshot: unknown } | null = null;
  const snapshots = new Map(recorded.snapshots.map(s => [s.tick, JSON.stringify(s.state)]));
  const { race } = runRace(recorded.circuit, recorded.laps, recorded.gridRotation, recorded.lines, recorded.presses, (tick, hash, r) => {
    if (divergence) return;
    if (hash !== expected(tick)) divergence = { tick, expected: expected(tick), actual: hash, snapshot: encodeSnapshot(raceSnapshot(r)) };
    else if (snapshots.has(tick) && JSON.stringify(encodeSnapshot(raceSnapshot(r))) !== snapshots.get(tick))
      divergence = { tick, expected: 'stored snapshot', actual: 'different snapshot', snapshot: encodeSnapshot(raceSnapshot(r)) };
  }, recorded.ticks);
  if (!divergence && race.tick !== recorded.ticks) divergence = { tick: race.tick, expected: `${recorded.ticks} ticks`, actual: `${race.tick} ticks`, snapshot: null };
  return divergence;
}

export const fnv64Hex = (bytes: Iterable<number>) => { const h = new Fnv64(); for (const b of bytes) h.byte(b); return h.hex(); };
