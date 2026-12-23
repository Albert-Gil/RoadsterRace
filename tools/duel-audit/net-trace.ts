/**
 * NET-01.2.1 / NET-01.2.3: reference for the online parts of docs/NET_PROTOCOL_V1.md (sections 6, 7 and 9): the press
 * judge, the client clock and pacing, the press lifecycle, checksum deferral, settled checkpoint reconciliation, the
 * drift classifier, checkpoint validation and the reconnect bootstrap. `runTrace` plays one room server and every seat's
 * client against each other over a deterministic network whose delays are whole ticks, using the real fixed-step
 * LocalRace on both sides. Each connection is its own ordered channel per direction. It is a specification check, not
 * game code: the live web room keeps Colyseus protocol (DUEL_PROTOCOL). Tests: tests/unit/net-protocol.test.ts, tests/unit/net-trace.test.ts.
 */
import { RULES } from '../../src/core/rules.ts';
import { CHECKPOINT_VERSION } from '../../src/core/simulation.ts';
import type { LocalRace } from '../../src/core/local-race.ts';
import type { Ability, DrawSample } from '../../src/core/types.ts';
import { createRace, decodeSnapshot, encodeSnapshot, raceSnapshot, restoreSnapshot, stateHash, type RaceSnapshot } from './net-corpus.ts';

// ---------------------------------------------------------------------------------------------------------------
// Section 6: timing settings and the press judge.

/** Advertised by the server in `start.timing`. Draft values: unqualified until the NET-03.4 bake-off measures them. */
export interface Timing { lateTicks: number; earlyTicks: number; checksumEvery: number; checkpointEvery: number; marginTicks: number }
export const DRAFT_TIMING: Timing = { lateTicks: 60, earlyTicks: 6, checksumEvery: 30, checkpointEvery: 300, marginTicks: 2 };

/** Section 6 constraints on `start.timing`; an empty list means valid. */
export function timingProblems(t: Timing): string[] {
  const problems: string[] = [];
  for (const k of ['lateTicks', 'earlyTicks', 'checksumEvery', 'checkpointEvery', 'marginTicks'] as const)
    if (!Number.isSafeInteger(t[k]) || t[k] < 0) problems.push(`${k} is not a non-negative integer`);
  if (t.lateTicks < 1 || t.earlyTicks < 1 || t.checksumEvery < 1 || t.checkpointEvery < 1) problems.push('a window or interval is zero');
  if (!(t.marginTicks < t.earlyTicks)) problems.push('marginTicks must be below earlyTicks');
  return problems;
}

export type ReceiptOutcome = 'too-late' | 'too-early' | 'duplicate' | 'not-racing';
export type StepOutcome = 'fired' | 'recharging' | 'unavailable';
/** Outcomes decided when the press arrives; the press never reaches a step and the client must cancel it. */
export const RECEIPT_OUTCOMES: readonly string[] = ['too-late', 'too-early', 'duplicate', 'not-racing'];
/** Section 6.2: presses due at one tick apply in seat order, then in this ability order, on the server and every client. */
export const ABILITY_ORDER: readonly Ability[] = ['hop', 'thrust'];
export const canonicalOrder = (a: { seat: number; ability: Ability }, b: { seat: number; ability: Ability }) =>
  a.seat - b.seat || ABILITY_ORDER.indexOf(a.ability) - ABILITY_ORDER.indexOf(b.ability);

export interface PressMessage { round: number; seat: number; tick: number; ability: Ability; sequence: number }
export interface JudgeContext { round: number; racing: boolean; sessionSeat: number; serverTick: number; lastSequence: number; waiting: { seat: number; ability: string }[] }
export type Verdict = { outcome: 'accepted' | ReceiptOutcome | 'not-your-seat'; tick: number; lastSequence: number };

/** Section 6, in order: seat, round/phase, sequence, late window, early window, same ability waiting. */
export function judgePress(c: JudgeContext, p: PressMessage, timing: Pick<Timing, 'lateTicks' | 'earlyTicks'> = DRAFT_TIMING): Verdict {
  const S = c.serverTick;
  if (p.seat !== c.sessionSeat) return { outcome: 'not-your-seat', tick: S, lastSequence: c.lastSequence };
  if (p.round !== c.round || !c.racing) return { outcome: 'not-racing', tick: S, lastSequence: c.lastSequence };
  if (p.sequence <= c.lastSequence) return { outcome: 'duplicate', tick: S, lastSequence: c.lastSequence };
  const lastSequence = p.sequence;
  if (p.tick < S - timing.lateTicks) return { outcome: 'too-late', tick: S, lastSequence };
  if (p.tick > S + timing.earlyTicks) return { outcome: 'too-early', tick: S, lastSequence };
  if (c.waiting.some(w => w.seat === p.seat && w.ability === p.ability)) return { outcome: 'duplicate', tick: S, lastSequence };
  return { outcome: 'accepted', tick: Math.max(p.tick, S), lastSequence };
}

// ---------------------------------------------------------------------------------------------------------------
// Section 6.1: client clock, startup and pacing. Everything here uses the client's own clock and pongs only.

export interface Pong { sentMs: number; receivedMs: number; tick: number; fraction: number }
/** Pings: every PING_FAST_TICKS until MIN_PONGS answers arrive on the current connection, then every PING_EVERY_TICKS. */
export const PING_FAST_TICKS = 6, PING_EVERY_TICKS = 30, MIN_PONGS = 3, KEEP_PONGS = 8;
/** Beyond this many ticks behind the target, the client steps to it at once. */
export const SNAP_TICKS = 30;
/** While behind (and not snapping), at most this many steps per tick of elapsed client time. */
export const CATCH_UP_RATE = 2;

/**
 * The race tick the client should have simulated by `nowMs` (client clock): the server tick of the pong with the
 * smallest round trip among the recent ones, plus the time elapsed since its ping left, plus the safety margin. This is
 * the server's tick plus the sampled one-way upstream delay plus margin, whatever the up/down split, so a press stamped
 * now reaches the server about `marginTicks` before the server simulates it. It estimates the upstream delay of the
 * sample; when the upstream delay changes, the next pongs move the target.
 */
export function clientTarget(pongs: readonly Pong[], nowMs: number, marginTicks: number) {
  if (!pongs.length) throw new Error('no pong yet');
  const best = pongs.reduce((a, b) => (b.receivedMs - b.sentMs < a.receivedMs - a.sentMs ? b : a));
  // The epsilon keeps a whole number of elapsed ticks whole after millisecond rounding.
  return Math.floor(best.tick + best.fraction + (nowMs - best.sentMs) / (RULES.dt * 1000) + 1e-6 + marginTicks);
}

/**
 * Section 6.1 pacing, independent of the render rate: steps to take now, given the target, the client time elapsed
 * since the previous call (in ticks, any frame rate or uneven frames) and the carried fractional credit. No step at or
 * ahead of the target (the target catches up in real time); at most CATCH_UP_RATE steps per elapsed tick while behind;
 * all at once beyond SNAP_TICKS behind. The client never steps past the target.
 */
export function paceSteps(tick: number, target: number, elapsedTicks: number, credit: number) {
  const behind = target - tick;
  if (behind <= 0) return { steps: 0, credit: 0 };
  if (behind > SNAP_TICKS) return { steps: behind, credit: 0 };
  const budget = credit + CATCH_UP_RATE * Math.max(0, elapsedTicks);
  const whole = Math.floor(budget + 1e-9), steps = Math.min(behind, whole);
  return { steps, credit: steps < behind ? Math.max(0, budget - whole) : 0 };
}

// ---------------------------------------------------------------------------------------------------------------
// Section 7: drift classification.

/** RaceState fields that must match exactly; a difference is a full resync whatever the position error. */
export const EXACT_STATE_FIELDS = ['tick', 'lap', 'lapTimes.length', 'thrustUntil', 'thrustReadyAt', 'hopReadyAt', 'hopCount', 'flightOrigin',
  'movement', 'activeJump', 'supportSectionId', 'checkpoint', 'thrustCount', 'finished', 'finishTime.null', 'collisionCount', 'recoveryCount',
  'recoveryWaiting'] as const;
/** Car checkpoint fields that must match exactly. */
export const EXACT_CHECKPOINT_FIELDS = ['queuedThrust', 'queuedHop', 'invalidFlight', 'gridPending', 'lastRecoveryDistance.null',
  'lapIncidents.barrierContacts', 'lapIncidents.carContacts', 'lapIncidents.recoveries'] as const;
/** Position tolerance (Q-NET-4's 1 cm, owner 2026-12-12): at or below it a mismatch is a numeric correction. */
export const DRIFT_TOLERANCE_M = 0.01;

const pick = (value: unknown, path: string): unknown => {
  const parts = path.split('.'), last = parts.at(-1);
  let v = value as Record<string, unknown> | null | undefined;
  for (const p of parts) {
    if (p === 'length' && p === last) return Array.isArray(v) ? v.length : undefined;
    if (p === 'null' && p === last) return v === null || v === undefined;
    v = v?.[p] as Record<string, unknown> | null | undefined;
  }
  return v;
};

export type DriftKind = 'equal' | 'numeric-correction' | 'full-resync';
/** Compares a client's settled state at a tick with the server's checkpoint for the same tick (section 7). */
export function classifyDrift(client: RaceSnapshot, server: RaceSnapshot, toleranceM = DRIFT_TOLERANCE_M) {
  const exactMismatches: string[] = [];
  const same = (a: unknown, b: unknown) => Object.is(a, b) || (Number.isNaN(a) && Number.isNaN(b));
  if (client.tick !== server.tick) exactMismatches.push('tick');
  if (client.contacts.count !== server.contacts.count) exactMismatches.push('contacts.count');
  if (JSON.stringify(client.contacts.ghostPairs) !== JSON.stringify(server.contacts.ghostPairs)) exactMismatches.push('contacts.ghostPairs');
  if (client.cars.length !== server.cars.length) return { kind: 'full-resync' as DriftKind, exactMismatches: ['cars.length'], maxPositionError: Infinity };
  let maxPositionError = 0;
  client.cars.forEach((a, i) => {
    const b = server.cars[i];
    for (const f of EXACT_STATE_FIELDS) if (!same(pick(a.state, f), pick(b.state, f))) exactMismatches.push(`cars[${i}].${f}`);
    for (const f of EXACT_CHECKPOINT_FIELDS) if (!same(pick(a, f), pick(b, f))) exactMismatches.push(`cars[${i}].${f}`);
    // Two arguments at a time: the shared math (Q146) has no three-argument hypot.
    const error = Math.hypot(Math.hypot(a.state.position.x - b.state.position.x, a.state.position.z - b.state.position.z), a.state.elevation - b.state.elevation);
    maxPositionError = Math.max(maxPositionError, Number.isNaN(error) ? Infinity : error);
  });
  const identical = JSON.stringify(encodeSnapshot(client)) === JSON.stringify(encodeSnapshot(server));
  const kind: DriftKind = identical ? 'equal' : exactMismatches.length || maxPositionError > toleranceM ? 'full-resync' : 'numeric-correction';
  return { kind, exactMismatches, maxPositionError };
}

// ---------------------------------------------------------------------------------------------------------------
// Section 7.1: checkpoint validation, before anything live is touched.

export const CHECKPOINT_REASONS = ['scheduled', 'resync', 'bootstrap'] as const;
export type CheckpointReason = typeof CHECKPOINT_REASONS[number];
export interface PendingPress { seat: number; ability: Ability; sequence: number; tick: number }
export interface CheckpointMessage { t: 'checkpoint'; round: number; reason: CheckpointReason; tick: number; hash: string; state: unknown;
  acks: { seat: number; sequence: number }[]; pending: PendingPress[] }

const isCount = (v: unknown) => Number.isSafeInteger(v) && (v as number) >= 0;
const isObject = (v: unknown): v is Record<string, unknown> => typeof v === 'object' && v !== null && !Array.isArray(v);

/**
 * The message-level checks a receiver makes on a checkpoint without any race state: envelope, snapshot shape and
 * version, the queued-press invariant, one sequence cursor per seat, and the pending list (effective tick at or after
 * the checkpoint, each sequence judged by its seat's cursor, at most one press per seat and ability, in application
 * order). Returns null, or a short reason.
 */
export function checkpointShapeProblem(m: unknown, seats?: number): string | null {
  if (!isObject(m)) return 'not an object';
  if (!CHECKPOINT_REASONS.includes(m.reason as CheckpointReason)) return 'reason';
  if (!isCount(m.tick) || !isCount(m.round) || (m.round as number) < 1) return 'tick or round';
  if (typeof m.hash !== 'string' || !/^[0-9a-f]{16}$/.test(m.hash)) return 'hash format';
  const state = m.state as { tick?: unknown; cars?: unknown };
  if (!isObject(state) || state.tick !== m.tick) return 'state tick';
  if (!Array.isArray(state.cars) || !state.cars.length) return 'state cars';
  const n = seats ?? state.cars.length;
  if (state.cars.length !== n) return 'car count';
  for (const car of state.cars as Record<string, unknown>[]) {
    if (!isObject(car) || car.v !== CHECKPOINT_VERSION) return 'car checkpoint version';
    if (car.queuedHop !== false || car.queuedThrust !== false) return 'queued press in state';
  }
  return checkpointCursorProblem(m, n);
}

/** The part of the check that every protocol version shares: one cursor per seat and a consistent pending list. */
export function checkpointCursorProblem(m: Record<string, unknown>, n: number): string | null {
  if (!Array.isArray(m.acks) || m.acks.length !== n) return 'acks: one per seat';
  const acks = new Map<number, number>();
  for (const a of m.acks as Record<string, unknown>[]) {
    if (!isObject(a) || !isCount(a.seat) || (a.seat as number) >= n || !isCount(a.sequence) || acks.has(a.seat as number)) return 'acks: seat cursor';
    acks.set(a.seat as number, a.sequence as number);
  }
  if (!Array.isArray(m.pending)) return 'pending';
  const seen = new Set<string>();
  let previous: PendingPress | undefined;
  for (const p of m.pending as PendingPress[]) {
    if (!isObject(p) || !isCount(p.seat) || p.seat >= n || !ABILITY_ORDER.includes(p.ability) || !isCount(p.tick) || !isCount(p.sequence) || p.sequence < 1) return 'pending entry';
    if (p.tick < (m.tick as number)) return 'pending before checkpoint tick';
    if (p.sequence > acks.get(p.seat)!) return 'pending beyond its seat cursor';
    if (seen.has(`${p.seat}#${p.sequence}`) || seen.has(`${p.seat}:${p.ability}`)) return 'pending duplicate';
    seen.add(`${p.seat}#${p.sequence}`); seen.add(`${p.seat}:${p.ability}`);
    if (previous && (p.tick < previous.tick || (p.tick === previous.tick && canonicalOrder(previous, p) >= 0))) return 'pending order';
    previous = p;
  }
  return null;
}

/**
 * The full receiver check: the shape above, then the snapshot restored into a scratch race (never the live one) must hash
 * to the message's `hash`. Returns the restored snapshot only when everything holds.
 */
export function verifyCheckpoint(m: unknown, scratch: LocalRace, seats?: number): { problem: string } | { snapshot: RaceSnapshot } {
  const shape = checkpointShapeProblem(m, seats);
  if (shape) return { problem: shape };
  const msg = m as CheckpointMessage;
  let snapshot: RaceSnapshot;
  try {
    snapshot = decodeSnapshot(msg.state);
    restoreSnapshot(scratch, snapshot);
  } catch (error) { return { problem: `restore: ${(error as Error).message}` }; }
  if (stateHash(scratch) !== msg.hash) return { problem: 'hash' };
  return { snapshot };
}

// ---------------------------------------------------------------------------------------------------------------
// The trace: one server and one client per seat over a deterministic network.

/** pending-ability swaps the ability of the first pending press (same seat, sequence and tick; the hash stays valid). */
export type CorruptKind = 'state' | 'hash' | 'car-version' | 'queued-hop' | 'acks-missing' | 'pending-beyond-ack' | 'tick' | 'pending-ability';
export interface TraceClient {
  seat: number; up: number; down: number;
  /** Presses at the client's own race tick (applied before that step), as the player would make them. */
  presses: { tick: number; ability: Ability }[];
  /** The connection drops at wall tick `from` and the client rejoins (cold) at wall tick `to`; several are allowed. */
  disconnect?: { from: number; to: number } | { from: number; to: number }[];
  /** The client's clock jumps ahead by `ticks` at wall tick `at` (an app resume, a clock step). */
  clockJump?: { at: number; ticks: number };
  /** Per-message upstream delay overrides, by press sequence: jitter on one press. */
  upFor?: Record<number, number>;
  /** Upstream delay for every message sent from wall tick `from` to `to` inclusive: a congestion spike (FIFO still holds). */
  upWindow?: { from: number; to: number; up: number };
  /** Downstream delay for every message the server sends from wall tick `from` to `to` inclusive. */
  downWindow?: { from: number; to: number; down: number };
  /** The client sends press `sequence` again at wall tick `at` (a duplicate on the wire). */
  resend?: { sequence: number; at: number }[];
  /** A float glitch on this device: `speed` is added to car `car` the first time this client simulates step `tick`. */
  drift?: { tick: number; car?: number; speed: number };
  /** Corrupts the n-th checkpoint the server sends to this client (1-based, any connection). */
  corrupt?: { nth: number; kind: CorruptKind }[];
}
export type Ablation = 'deferral' | 'cancellation' | 'pending' | 'epoch-fifo' | 'input-gate' | 'boundary' | 'arrival-order' | 'settled-compare'
  | 'checkpoint-validation' | 'lead' | 'finish-stall' | 'ability-compare';
export interface TraceSpec {
  lines: DrawSample[][]; circuit: string; laps: number; gridRotation: number; ticks: number; countdown?: number; timing?: Partial<Timing>; clients: TraceClient[];
  /** The server receives each tick's messages grouped by seat in descending seat order (FIFO within a connection kept). */
  arrival?: 'seat-descending';
  /**
   * Negative controls: switch off one rule to show a trace needs it. deferral, cancellation, pending (round 1);
   * epoch-fifo (one FIFO per direction shared by every connection), input-gate (a rejoining client presses before its
   * bootstrap), boundary (bootstrap built when the join arrives, before the batch is judged), arrival-order (judge and
   * apply in arrival order), settled-compare (compare a correction with speculative history and keep pre-checkpoint
   * history), checkpoint-validation (adopt without verifying), lead (no client step before the server's tick 0),
   * finish-stall (the settled replay keeps stepping a finished race; it throws instead of hanging), ability-compare (the
   * consistency check compares a pending press's tick but not its ability).
   */
  ablate?: Ablation;
  /** Receives every server boundary with traffic, for the NET-03.1.1 server traces (server-traces.ts). */
  record?: (boundary: WireBoundary) => void;
}
/** One message on one seat's connection; connections are numbered from 1 per seat, a rejoin opens the next. */
export interface WireMessage { seat: number; connection: number; message: Record<string, unknown> & { t: string } }
/**
 * One server boundary: what reached the server since the last one, in the order it was read (obsolete connections
 * included), and what the server sent, in sending order, before the network delays, drops or corrupts it.
 * `at` is the wall tick (negative in the countdown), `tick` the race tick before this boundary's step.
 */
export interface WireBoundary { at: number; tick: number; received: WireMessage[]; sent: WireMessage[] }

type Msg = Record<string, unknown> & { t: string };
interface Envelope { deliverAt: number; to: 'server' | number; epoch: number; msg: Msg }
export interface ServerResult { seat: number; sequence: number; ability: Ability; outcome: string; tick: number; stamped: number }
export interface Applied { tick: number; seat: number; ability: Ability; sequence: number }
export interface ClientStats {
  seat: number; pressesSent: number; retimed: number; cancelled: number; rewinds: number; replayedSteps: number; deferredChecksums: number;
  checksumsCompared: number; checksumMismatches: number; fullResyncs: number; numericCorrections: number; staleRepliesIgnored: number;
  reconnects: number; bootstrapPending: number; maxAhead: number;
  resyncRequests: number; checkpointsCompared: number; checkpointsRejected: number; obsoleteDropped: number; missedPresses: number;
  belowFloor: number; unknownRelays: number; resyncReplies: number; pingsSent: number;
}
export interface ServerStats { fenced: number; fencedPresses: number; staleJoins: number }
export interface Bootstrap { seat: number; epoch: number; tick: number; welcomeLastSequence: number; pending: PendingPress[] }

class ServerSim {
  readonly race: LocalRace;
  readonly lastSequence: number[]; readonly epochs: number[];
  queue: (PendingPress & { stamped: number })[] = [];
  results: ServerResult[] = []; applied: Applied[] = []; hashes = new Map<number, string>();
  judged: { seat: number; sequence: number; epoch: number; outcome: string }[] = [];
  bootstraps: Bootstrap[] = [];
  stats: ServerStats = { fenced: 0, fencedPresses: 0, staleJoins: 0 };
  constructor(readonly spec: TraceSpec, readonly timing: Timing, readonly round = 1) {
    this.race = createRace(spec.circuit, spec.laps, spec.gridRotation, spec.lines);
    this.lastSequence = spec.lines.map(() => 0); this.epochs = spec.lines.map(() => 1);
    this.hashes.set(0, stateHash(this.race));
  }
  start(): Msg { return { t: 'start', round: this.round, circuit: this.spec.circuit, laps: this.spec.laps, gridRotation: this.spec.gridRotation,
    countdownTicks: this.spec.countdown ?? 0, timing: this.timing, lines: this.spec.lines.map((samples, seat) => ({ seat, samples })) }; }
  /** Section 7.1: a checkpoint at the current boundary, with every seat's sequence cursor and accepted presses not yet applied. */
  checkpoint(reason: CheckpointReason): Msg {
    const pending = this.queue.filter(q => q.tick >= this.race.tick).map(({ seat, ability, sequence, tick }) => ({ seat, ability, sequence, tick }))
      .sort((a, b) => a.tick - b.tick || canonicalOrder(a, b));
    return { t: 'checkpoint', round: this.round, reason, tick: this.race.tick, hash: stateHash(this.race), state: encodeSnapshot(raceSnapshot(this.race)),
      acks: this.lastSequence.map((sequence, seat) => ({ seat, sequence })), pending };
  }
}

type Phase = 'connecting' | 'live';
interface Entry { seat: number; ability: Ability; sequence: number; confirmed: boolean }

class ClientSim {
  race: LocalRace;
  readonly scratch: LocalRace;
  readonly seats: number;
  phase: Phase = 'connecting';
  /** Bootstrap progress on the current connection: welcome, start and a verified checkpoint (or start at a new round). */
  welcomed: boolean; started: boolean; hasState: boolean;
  history = new Map<number, { snapshot: RaceSnapshot; hash: string }>();
  /** Measurement only: the last hash this client simulated for ticks whose history an adopted checkpoint discarded. */
  readonly discarded = new Map<number, string>();
  /** Section 7.1: the lowest tick history may rewind to; the last adopted checkpoint. */
  floor = 0;
  /** Inputs by the tick before whose step they apply, in application order (section 6.2). */
  readonly inputs = new Map<number, Entry[]>();
  /** Own unsettled presses: stamped tick and the tick their speculation currently sits at. */
  readonly pendingOwn = new Map<number, { stamped: number; at: number; ability: Ability }>();
  readonly accepted = new Map<number, number>(); readonly rejected = new Set<number>();
  /** Highest relayed sequence per seat, and the latest cursors seen, for checkpoint consistency. */
  readonly relayedUpTo: number[]; lastAcks: number[];
  readonly deferred: { tick: number; hash: string }[] = [];
  pongs: Pong[] = [];
  nextSequence = 1; awaitingReply = false; connected = true; epoch = 1; clockOffsetMs = 0;
  credit = 0; lastPaceMs: number | null = null; lastPingMs = -Infinity; driftDone = false;
  /** After a timing rejection, pongs whose ping left before this client time are dropped once a newer pong arrives. */
  staleBeforeMs = -Infinity;
  constructor(readonly spec: TraceSpec, readonly cfg: TraceClient, readonly timing: Timing, readonly stats: ClientStats) {
    this.race = createRace(spec.circuit, spec.laps, spec.gridRotation, spec.lines);
    this.scratch = createRace(spec.circuit, spec.laps, spec.gridRotation, spec.lines);
    this.seats = spec.lines.length;
    this.relayedUpTo = spec.lines.map(() => 0); this.lastAcks = spec.lines.map(() => 0);
    // The first join of a round: welcome and start arrived before the countdown, and H[0] follows from the lines.
    this.welcomed = this.started = this.hasState = true;
    this.remember();
  }
  remember() { this.history.set(this.race.tick, { snapshot: raceSnapshot(this.race), hash: stateHash(this.race) }); }
  add(tick: number, entry: Entry) {
    const list = this.inputs.get(tick) ?? [];
    list.push(entry); list.sort(canonicalOrder);
    this.inputs.set(tick, list);
  }
  remove(tick: number, seat: number, sequence: number) {
    const list = (this.inputs.get(tick) ?? []).filter(e => !(e.seat === seat && e.sequence === sequence));
    if (list.length) this.inputs.set(tick, list); else this.inputs.delete(tick);
  }
  has(seat: number, sequence: number) { return [...this.inputs.values()].some(l => l.some(e => e.seat === seat && e.sequence === sequence)); }
  stepOnce() {
    for (const e of this.inputs.get(this.race.tick) ?? []) e.ability === 'hop' ? this.race.pressHop(e.seat) : this.race.pressThrust(e.seat);
    const tick = this.race.tick;
    this.race.step(); this.race.drainEvents();
    if (this.cfg.drift && !this.driftDone && tick === this.cfg.drift.tick) { this.race.racers[this.cfg.drift.car ?? 0].state.speed += this.cfg.drift.speed; this.driftDone = true; }
    this.remember();
  }
  /** Rewinds to the state before the presses of `tick` and replays to where it was; never below the floor. */
  rewind(tick: number) {
    const to = this.race.tick;
    if (tick >= to) return true;
    if (tick < this.floor && this.spec.ablate !== 'settled-compare') { this.stats.belowFloor++; return false; }
    const saved = this.history.get(tick);
    if (!saved) return false;
    restoreSnapshot(this.race, saved.snapshot);
    this.stats.rewinds++;
    while (this.race.tick < to && !this.race.finished) { this.stepOnce(); this.stats.replayedSteps++; }
    return true;
  }
  /**
   * Section 7: the settled state at `tick`: the client's history replayed with confirmed inputs only, from just before
   * its earliest unconfirmed input. Every press the server had judged by then is confirmed on this connection (its relay
   * or rejection precedes the checkpoint), so this is what the server simulated. `null` when there is none: no history
   * at the base, or the replay cannot reach `tick` because every car of this race finished before it (section 7,
   * "Settled state unavailable"); the caller then counts a full resync and adopts.
   */
  settled(tick: number): { snapshot: RaceSnapshot; hash: string } | null {
    let base = Math.min(tick, this.race.tick);
    for (const [k, list] of this.inputs) if (k < base && list.some(e => !e.confirmed)) base = k;
    const saved = this.history.get(base);
    if (!saved) return null;
    if (base === tick) return saved;
    restoreSnapshot(this.scratch, saved.snapshot);
    let stalled = 0;
    while (this.scratch.tick < tick) {
      for (const e of this.inputs.get(this.scratch.tick) ?? []) if (e.confirmed) e.ability === 'hop' ? this.scratch.pressHop(e.seat) : this.scratch.pressThrust(e.seat);
      const before = this.scratch.tick;
      this.scratch.step(); this.scratch.drainEvents();
      if (this.scratch.tick > before) continue;
      // The old loop waited here forever (NET-01.2.4 P1); the control fails fast instead of hanging the test.
      if (this.spec.ablate !== 'finish-stall') return null;
      if (++stalled > 1000) throw new Error(`settled replay cannot advance past ${before}`);
    }
    return { snapshot: raceSnapshot(this.scratch), hash: stateHash(this.scratch) };
  }
  /** Section 7: a checksum is compared only once every own press stamped at or before its tick is settled. */
  evaluate(send: (msg: Msg) => void) {
    while (this.deferred.length) {
      const c = this.deferred[0];
      if (c.tick < this.floor) { this.deferred.shift(); continue; } // superseded by an adopted checkpoint
      const unsettled = this.spec.ablate !== 'deferral' && [...this.pendingOwn.values()].some(p => p.at <= c.tick);
      if (this.race.tick < c.tick || unsettled) return;
      this.deferred.shift();
      const own = this.history.get(c.tick);
      this.stats.checksumsCompared++;
      if (own?.hash === c.hash) continue;
      this.stats.checksumMismatches++;
      if (!this.awaitingReply) { this.awaitingReply = true; this.stats.resyncRequests++; send({ t: 'resync', round: 1, tick: c.tick }); }
    }
  }
  /** Section 6.2/7.1 consistency of a verified checkpoint with what this connection has already settled. */
  inconsistency(msg: CheckpointMessage, own: number): string | null {
    const acks = new Map(msg.acks.map(a => [a.seat, a.sequence]));
    // The full command: tick and ability (the state hash excludes pending input, so nothing else catches a swap).
    const ability = (a: Ability) => (this.spec.ablate === 'ability-compare' ? 'any' : a);
    const pending = new Map(msg.pending.map(p => [`${p.seat}#${p.sequence}`, `${p.tick}:${ability(p.ability)}`]));
    for (let s = 0; s < this.seats; s++) {
      if (acks.get(s)! < this.lastAcks[s]) return `seat ${s} cursor went back`;
      if (acks.get(s)! < this.relayedUpTo[s]) return `seat ${s} cursor behind a relay`;
    }
    for (const seq of [...this.accepted.keys(), ...this.rejected]) if (seq > acks.get(own)!) return 'own settled press beyond cursor';
    for (const [seq, p] of this.pendingOwn) if (seq <= acks.get(own)!) {
      const entry = pending.get(`${own}#${seq}`);
      if (!entry) return 'judged own press neither settled nor pending';
      if (!entry.endsWith(`:${ability(p.ability)}`)) return 'own press pending with another ability';
    }
    for (const [k, list] of this.inputs) for (const e of list) {
      if (!e.confirmed || k < msg.tick) continue;
      const entry = pending.get(`${e.seat}#${e.sequence}`);
      if (entry === `${k}:${ability(e.ability)}`) continue;
      return entry?.startsWith(`${k}:`) ? 'relayed press pending with another ability' : 'relayed press missing from pending';
    }
    for (const p of msg.pending) {
      if (p.seat === own && this.rejected.has(p.sequence)) return 'rejected press pending';
      if (p.seat === own && this.accepted.has(p.sequence) && this.accepted.get(p.sequence) !== p.tick) return 'own press at another tick';
    }
    return null;
  }
}

/** Plays the spec to wall tick `spec.ticks` and returns the server's verdicts and each client's lifecycle counters. */
export function runTrace(spec: TraceSpec) {
  const timing: Timing = { ...DRAFT_TIMING, ...spec.timing };
  const problems = timingProblems(timing);
  if (problems.length) throw new Error(`invalid timing: ${problems.join('; ')}`);
  const ab = spec.ablate;
  const server = new ServerSim(spec, timing);
  const stats: ClientStats[] = spec.clients.map(c => ({ seat: c.seat, pressesSent: 0, retimed: 0, cancelled: 0, rewinds: 0, replayedSteps: 0,
    deferredChecksums: 0, checksumsCompared: 0, checksumMismatches: 0, fullResyncs: 0, numericCorrections: 0, staleRepliesIgnored: 0,
    reconnects: 0, bootstrapPending: 0, maxAhead: 0, resyncRequests: 0, checkpointsCompared: 0, checkpointsRejected: 0, obsoleteDropped: 0,
    missedPresses: 0, belowFloor: 0, unknownRelays: 0, resyncReplies: 0, pingsSent: 0 }));
  const clients = spec.clients.map((c, i) => new ClientSim(spec, c, timing, stats[i]));
  const drops = spec.clients.map(c => (c.disconnect ? [c.disconnect].flat() : []));
  const sentSequences = spec.clients.map(() => [] as { sequence: number; epoch: number }[]);
  const sentPresses = spec.clients.map(() => new Map<number, Msg>());
  const checkpointsSent = spec.clients.map(() => 0);
  const wire: Envelope[] = [];
  const used = spec.clients.map(() => new Set<TraceClient['presses'][number]>());
  const recoveries = spec.lines.map(() => 0);
  const lastDelivery = new Map<string, number>();
  const dtMs = RULES.dt * 1000;
  let now = -(spec.countdown ?? 60), sendOrder = 0;
  const order = new WeakMap<Envelope, number>();
  const send = (from: 'server' | number, to: 'server' | number, msg: Msg, delay: number, epoch: number) => {
    // One ordered WebSocket per connection and direction: a message never overtakes an earlier one on the same socket.
    const key = ab === 'epoch-fifo' ? `${from}>${to}` : `${from}>${to}@${epoch}`, at = Math.max(now + delay, lastDelivery.get(key) ?? -Infinity);
    lastDelivery.set(key, at);
    const env: Envelope = { deliverAt: at, to, epoch, msg: { ...msg, from } };
    if (msg.t === 'ping' && typeof from === 'number') stats[from].pingsSent++;
    order.set(env, sendOrder++);
    wire.push(env);
  };
  const upOf = (i: number) => { const w = spec.clients[i].upWindow; return w && now >= w.from && now <= w.to ? w.up : spec.clients[i].up; };
  const downOf = (i: number) => { const w = spec.clients[i].downWindow; return w && now >= w.from && now <= w.to ? w.down : spec.clients[i].down; };
  const corruptFor = (i: number, msg: Msg): Msg => {
    const kind = spec.clients[i].corrupt?.find(c => c.nth === checkpointsSent[i])?.kind;
    if (!kind) return msg;
    const m = structuredClone(msg) as Msg & { state: { tick: number; cars: Record<string, unknown>[] }; acks: unknown[]; pending: PendingPress[]; hash: string; tick: number };
    if (kind === 'state') (m.state.cars[0].state as { speed: number }).speed += 1e-9;
    if (kind === 'hash') m.hash = m.hash.slice(0, 15) + (m.hash.endsWith('0') ? '1' : '0');
    if (kind === 'car-version') m.state.cars[0].v = 2;
    if (kind === 'queued-hop') m.state.cars[0].queuedHop = true;
    if (kind === 'acks-missing') m.acks = [];
    if (kind === 'pending-beyond-ack') m.pending = [...m.pending, { seat: 0, ability: 'thrust', sequence: 999, tick: m.tick + 1000 }];
    if (kind === 'tick') m.state.tick = m.tick + 1;
    if (kind === 'pending-ability') m.pending = m.pending.map((p, k) => (k ? p : { ...p, ability: p.ability === 'hop' ? 'thrust' : 'hop' }));
    return m;
  };
  let boundary = null as WireBoundary | null;
  const toClient = (i: number, msg: Msg) => {
    const seat = spec.clients[i].seat;
    boundary?.sent.push({ seat, connection: server.epochs[seat], message: structuredClone(msg) });
    if (msg.t === 'checkpoint') { checkpointsSent[i]++; msg = corruptFor(i, msg); }
    send('server', i, msg, downOf(i), server.epochs[spec.clients[i].seat]);
  };
  const clientNowMs = (i: number) => now * dtMs + clients[i].clockOffsetMs;
  const due = (to: 'server' | number) => {
    const out = wire.filter(e => e.to === to && e.deliverAt <= now).sort((a, b) => a.deliverAt - b.deliverAt || order.get(a)! - order.get(b)!);
    for (const e of out) wire.splice(wire.indexOf(e), 1);
    return out;
  };

  // ---- Server: one tick boundary. Fence, judge the whole batch, answer and bootstrap, then apply and step.
  const serverBoundary = () => {
    let batch = due('server');
    const seatOf = (env: Envelope) => spec.clients[env.msg.from as number].seat;
    if (spec.arrival === 'seat-descending') batch = [...batch].sort((a, b) => seatOf(b) - seatOf(a)); // stable: FIFO per connection kept
    if (spec.record) boundary = { at: now, tick: server.race.tick, sent: [], received: batch.map(env => {
      const { from: _from, ...message } = env.msg;
      return { seat: seatOf(env), connection: env.epoch, message: structuredClone(message) as Msg };
    }) };
    const joiners = new Set<number>();
    const handleJoin = (env: Envelope) => {
      const seat = seatOf(env);
      if (env.epoch <= server.epochs[seat]) { server.stats.staleJoins++; return false; }
      server.epochs[seat] = env.epoch; // fences the old connection: anything still arriving on it is ignored
      return true;
    };
    const bootstrap = (i: number) => {
      const seat = spec.clients[i].seat, cp = server.checkpoint('bootstrap');
      server.bootstraps.push({ seat, epoch: server.epochs[seat], tick: cp.tick as number, welcomeLastSequence: server.lastSequence[seat], pending: cp.pending as PendingPress[] });
      toClient(i, { t: 'welcome', seat, lastSequence: server.lastSequence[seat], round: 1 });
      toClient(i, server.start());
      toClient(i, cp);
    };
    if (ab === 'boundary') {
      // The round-2 model: each message handled as it comes, a join bootstrapped before the rest of the batch is judged.
      for (const env of batch) {
        if (env.msg.t === 'join') { if (handleJoin(env)) bootstrap(env.msg.from as number); continue; }
        handleMessage(env, new Set());
      }
    } else {
      for (const env of batch) if (env.msg.t === 'join' && handleJoin(env)) joiners.add(env.msg.from as number);
      const live = batch.filter(env => env.msg.t !== 'join');
      const presses = ab === 'arrival-order' ? live.filter(e => e.msg.t === 'press') : live.filter(e => e.msg.t === 'press').sort((a, b) => seatOf(a) - seatOf(b));
      for (const env of presses) handleMessage(env, joiners);
      for (const i of [...joiners].sort((a, b) => a - b)) bootstrap(i);
      for (const env of live) if (env.msg.t !== 'press') handleMessage(env, joiners);
    }
    if (server.race.finished) return;
    // Racing from the end of the countdown: apply the presses due at this tick in the shared order, step, report.
    if (now < 0) return;
    const tick = server.race.tick, dueNow = server.queue.filter(q => q.tick === tick);
    const applied = ab === 'arrival-order' ? dueNow : [...dueNow].sort(canonicalOrder);
    server.queue = server.queue.filter(q => q.tick !== tick);
    for (const q of applied) { q.ability === 'hop' ? server.race.pressHop(q.seat) : server.race.pressThrust(q.seat); server.applied.push({ tick, seat: q.seat, ability: q.ability, sequence: q.sequence }); }
    server.race.step();
    for (const event of server.race.drainEvents()) if (event.type === 'recovery') recoveries[event.player]++;
    server.hashes.set(server.race.tick, stateHash(server.race));
    for (const q of applied) {
      const outcome = server.race.racers[q.seat].takeOutcome(q.ability) ?? 'unavailable';
      server.results.push({ seat: q.seat, sequence: q.sequence, ability: q.ability, outcome, tick: q.tick, stamped: q.stamped });
      const i = spec.clients.findIndex(c => c.seat === q.seat);
      if (i >= 0) toClient(i, { t: 'press-result', round: 1, sequence: q.sequence, ability: q.ability, outcome, tick: q.tick });
    }
    if (server.race.tick % timing.checksumEvery === 0) spec.clients.forEach((_, i) => toClient(i, { t: 'checksum', round: 1, tick: server.race.tick, hash: stateHash(server.race) }));
    if (server.race.tick % timing.checkpointEvery === 0) spec.clients.forEach((_, i) => toClient(i, server.checkpoint('scheduled')));
  };

  const handleMessage = (env: Envelope, joiners: Set<number>) => {
    const msg = env.msg, i = msg.from as number, seat = spec.clients[i].seat;
    if (env.epoch !== server.epochs[seat]) { server.stats.fenced++; if (msg.t === 'press') server.stats.fencedPresses++; return; } // an obsolete connection
    if (msg.t === 'ping') { toClient(i, { t: 'pong', id: msg.id, clientMs: msg.clientMs, tick: now < 0 ? now : server.race.tick, fraction: 0 }); return; }
    if (msg.t === 'resync') { toClient(i, server.checkpoint('resync')); return; }
    if (msg.t !== 'press') return;
    const p = msg as unknown as PressMessage;
    const verdict = judgePress({ round: 1, racing: !server.race.finished, sessionSeat: seat, serverTick: server.race.tick,
      lastSequence: server.lastSequence[seat], waiting: server.queue }, p, timing);
    server.lastSequence[seat] = verdict.lastSequence;
    server.judged.push({ seat, sequence: p.sequence, epoch: env.epoch, outcome: verdict.outcome });
    if (verdict.outcome === 'accepted') {
      server.queue.push({ seat, ability: p.ability, sequence: p.sequence, tick: verdict.tick, stamped: p.tick });
      // A seat bootstrapping at this boundary gets the press in its checkpoint's pending list instead.
      spec.clients.forEach((_, k) => { if (!joiners.has(k)) toClient(k, { t: 'relay', round: 1, seat, ability: p.ability, sequence: p.sequence, tick: verdict.tick }); });
    } else {
      server.results.push({ seat, sequence: p.sequence, ability: p.ability, outcome: verdict.outcome, tick: verdict.tick, stamped: p.tick });
      toClient(i, { t: 'press-result', round: 1, sequence: p.sequence, ability: p.ability, outcome: verdict.outcome, tick: verdict.tick });
    }
  };

  // ---- Client.
  const adopt = (i: number, msg: CheckpointMessage, snapshot: RaceSnapshot, cold: boolean) => {
    const c = clients[i], own = spec.clients[i].seat;
    const to = cold ? msg.tick : Math.max(c.race.tick, msg.tick);
    for (const k of [...c.inputs.keys()]) if (k >= msg.tick || cold) c.inputs.set(k, c.inputs.get(k)!.filter(e => !e.confirmed && !cold));
    for (const k of [...c.inputs.keys()]) if (!c.inputs.get(k)!.length) c.inputs.delete(k);
    if (ab !== 'settled-compare' && !cold) {
      // An own press not yet judged can only take effect at or after this boundary: speculate it there.
      for (const [seq, p] of c.pendingOwn) if (p.at < msg.tick) {
        const ability = p.ability; c.remove(p.at, own, seq); p.at = msg.tick; c.add(msg.tick, { seat: own, ability, sequence: seq, confirmed: false });
      }
    }
    for (const p of ab === 'pending' && cold ? [] : msg.pending) {
      if (p.seat === own) {
        const mine = c.pendingOwn.get(p.sequence);
        if (mine) { c.remove(mine.at, own, p.sequence); c.pendingOwn.delete(p.sequence); }
        c.accepted.set(p.sequence, p.tick);
      }
      c.add(p.tick, { ...p, confirmed: true });
      c.relayedUpTo[p.seat] = Math.max(c.relayedUpTo[p.seat], p.sequence);
    }
    if (cold) stats[i].bootstrapPending += msg.pending.length;
    c.lastAcks = msg.acks.slice().sort((a, b) => a.seat - b.seat).map(a => a.sequence);
    for (const [k, h] of c.history) if (ab !== 'settled-compare' || cold || k > msg.tick) c.discarded.set(k, h.hash);
    if (ab === 'settled-compare' && !cold) { for (const k of [...c.history.keys()]) if (k > msg.tick) c.history.delete(k); }
    else c.history = new Map();
    restoreSnapshot(c.race, snapshot); c.remember();
    c.floor = msg.tick;
    while (c.race.tick < to && !c.race.finished) c.stepOnce();
  };

  const handleClient = (i: number, env: Envelope) => {
    const c = clients[i], msg = env.msg, own = spec.clients[i].seat, s = stats[i];
    const upstream = (m: Msg) => send(i, 'server', m, upOf(i), c.epoch);
    if (!c.connected || env.epoch !== c.epoch) { s.obsoleteDropped++; return; } // lost with the dropped connection
    // Before a verified state exists on this connection only the bootstrap messages matter; a later checkpoint supersedes the rest.
    if (!c.hasState && !['welcome', 'start', 'checkpoint', 'pong'].includes(msg.t)) return;
    switch (msg.t) {
      case 'pong': {
        const sentMs = msg.clientMs as number;
        if (sentMs >= c.staleBeforeMs) for (let k = c.pongs.length - 1; k >= 0; k--) if (c.pongs[k].sentMs < c.staleBeforeMs) c.pongs.splice(k, 1);
        c.pongs.push({ sentMs, receivedMs: clientNowMs(i), tick: msg.tick as number, fraction: msg.fraction as number });
        if (c.pongs.length > KEEP_PONGS) c.pongs.shift();
        break;
      }
      case 'welcome': c.welcomed = true; c.nextSequence = (msg.lastSequence as number) + 1; break;
      case 'start': c.started = true; break; // the lines are those of the spec: compiled once, identical by construction
      case 'relay': {
        const seat = msg.seat as number, sequence = msg.sequence as number, E = msg.tick as number, ability = msg.ability as Ability;
        c.relayedUpTo[seat] = Math.max(c.relayedUpTo[seat], sequence);
        if (seat === own) {
          const p = c.pendingOwn.get(sequence);
          if (!p) {
            if (c.accepted.has(sequence) || c.has(seat, sequence)) { s.staleRepliesIgnored++; break; }
            s.unknownRelays++; c.accepted.set(sequence, E); c.add(E, { seat, ability, sequence, confirmed: true });
            if (!c.rewind(E)) { if (!c.awaitingReply) { c.awaitingReply = true; s.resyncRequests++; upstream({ t: 'resync', round: 1, tick: E }); } }
            break;
          }
          c.pendingOwn.delete(sequence); c.accepted.set(sequence, E);
          c.remove(p.at, seat, sequence); c.add(E, { seat, ability, sequence, confirmed: true });
          if (E !== p.stamped) s.retimed++;
          if (E > p.stamped && ab !== 'lead') {
            // Arrived later than the clock estimate implies: re-estimate from fresh samples, as after a timing rejection.
            c.staleBeforeMs = clientNowMs(i);
            upstream({ t: 'ping', id: `t${sequence}`, clientMs: clientNowMs(i) }); c.lastPingMs = clientNowMs(i);
          }
          if (E !== p.at && !c.rewind(Math.min(p.at, E))) { if (!c.awaitingReply) { c.awaitingReply = true; s.resyncRequests++; upstream({ t: 'resync', round: 1, tick: E }); } }
        } else {
          if (c.has(seat, sequence)) { s.staleRepliesIgnored++; break; }
          c.add(E, { seat, ability, sequence, confirmed: true });
          if (!c.rewind(E)) { if (!c.awaitingReply) { c.awaitingReply = true; s.resyncRequests++; upstream({ t: 'resync', round: 1, tick: E }); } }
        }
        break;
      }
      case 'press-result': {
        const sequence = msg.sequence as number, p = c.pendingOwn.get(sequence);
        if (!RECEIPT_OUTCOMES.includes(msg.outcome as string)) break; // fired/recharging/unavailable: the replayed step decides the same
        if (!p) { s.staleRepliesIgnored++; break; } // already settled: never cancels an accepted press
        if (ab === 'cancellation') { c.pendingOwn.delete(sequence); break; }
        c.pendingOwn.delete(sequence); c.rejected.add(sequence); c.remove(p.at, own, sequence); s.cancelled++;
        c.rewind(p.at);
        if (msg.outcome === 'too-early' || msg.outcome === 'too-late') {
          c.staleBeforeMs = clientNowMs(i);
          upstream({ t: 'ping', id: `r${sequence}`, clientMs: clientNowMs(i) }); c.lastPingMs = clientNowMs(i);
        }
        break;
      }
      case 'checksum':
        c.deferred.push({ tick: msg.tick as number, hash: msg.hash as string });
        if ([...c.pendingOwn.values()].some(p => p.at <= (msg.tick as number))) s.deferredChecksums++;
        break;
      case 'checkpoint': {
        const cp = msg as unknown as CheckpointMessage;
        const bootstrapping = !c.hasState;
        if (bootstrapping && !(c.welcomed && c.started)) { s.checkpointsRejected++; break; } // out of order: wait for the next
        if (!bootstrapping && cp.tick < c.floor) { s.staleRepliesIgnored++; break; }
        // Verify into scratch state first: a bad checkpoint never touches the live race (section 7.1).
        let snapshot: RaceSnapshot;
        if (ab === 'checkpoint-validation') snapshot = decodeSnapshot(cp.state);
        else {
          const verified = verifyCheckpoint(cp, c.scratch, c.seats);
          const problem = 'problem' in verified ? verified.problem : bootstrapping ? null : c.inconsistency(cp, own);
          if (problem || !('snapshot' in verified)) {
            s.checkpointsRejected++;
            // Discard it and ask again (once per outstanding request; a bad reply re-arms the request).
            if (!c.awaitingReply || cp.reason !== 'scheduled') { c.awaitingReply = true; s.resyncRequests++; upstream({ t: 'resync', round: 1, tick: cp.tick }); }
            break;
          }
          snapshot = verified.snapshot;
        }
        if (bootstrapping) {
          if (cp.reason === 'resync') s.resyncReplies++;
          adopt(i, cp, snapshot, true); c.hasState = true; c.awaitingReply = false;
          if (ab !== 'input-gate') c.pendingOwn.clear();
          break;
        }
        if (cp.reason === 'resync') { c.awaitingReply = false; s.resyncReplies++; }
        // Settled reconciliation: compare with the state the server simulated, never with own speculation (section 7).
        const mine = ab === 'settled-compare' ? c.history.get(cp.tick) ?? null : c.settled(cp.tick);
        s.checkpointsCompared++;
        if (mine?.hash === cp.hash) break; // agrees: nothing to correct
        const drift = mine ? classifyDrift(mine.snapshot, snapshot) : { kind: 'full-resync' as DriftKind };
        if (drift.kind === 'full-resync') s.fullResyncs++; else if (drift.kind === 'numeric-correction') s.numericCorrections++;
        adopt(i, cp, snapshot, false);
        break;
      }
    }
    clients[i].evaluate(upstream);
  };

  const rejoin = (i: number) => {
    // Cold rejoin: a new connection with its own epoch; everything on the old one is dropped on both sides. Unsettled
    // presses are discarded (each is in the bootstrap's snapshot or pending list, or was lost); no press before bootstrap.
    const old = clients[i], cfg = spec.clients[i];
    const fresh = new ClientSim(spec, cfg, timing, stats[i]);
    fresh.epoch = old.epoch + 1; fresh.clockOffsetMs = old.clockOffsetMs; fresh.driftDone = old.driftDone;
    for (const [k, h] of old.discarded) fresh.discarded.set(k, h);
    for (const [k, h] of old.history) fresh.discarded.set(k, h.hash);
    if (ab === 'input-gate') {
      // The round-2 client: keeps its race, pongs and sequence and presses while joining.
      Object.assign(fresh, { race: old.race, history: old.history, pongs: old.pongs, nextSequence: old.nextSequence, phase: 'live' });
      fresh.welcomed = true; fresh.started = true; fresh.hasState = true;
      for (const [k, v] of old.inputs) fresh.inputs.set(k, v);
      fresh.floor = old.floor;
    } else { fresh.welcomed = fresh.started = fresh.hasState = false; }
    clients[i] = fresh;
    stats[i].reconnects++;
    send(i, 'server', { t: 'join', seatKey: 'k' }, upOf(i), fresh.epoch);
    send(i, 'server', { t: 'ping', id: `j${now}`, clientMs: clientNowMs(i) }, upOf(i), fresh.epoch); fresh.lastPingMs = clientNowMs(i);
  };

  const clientFrame = (i: number) => {
    const cfg = spec.clients[i];
    if (cfg.clockJump?.at === now) clients[i].clockOffsetMs += cfg.clockJump.ticks * dtMs;
    for (const d of drops[i]) { if (d.from === now) clients[i].connected = false; if (d.to === now) rejoin(i); }
    for (const env of due(i)) handleClient(i, env);
    const c = clients[i];
    if (!c.connected || c.race.finished) return;
    for (const r of cfg.resend ?? []) if (r.at === now && sentPresses[i].has(r.sequence)) send(i, 'server', sentPresses[i].get(r.sequence)!, upOf(i), c.epoch);
    const nowMs = clientNowMs(i);
    const fast = c.pongs.length < MIN_PONGS && ab !== 'input-gate';
    if (nowMs - c.lastPingMs >= (fast ? PING_FAST_TICKS : PING_EVERY_TICKS) * dtMs - 1e-6) {
      send(i, 'server', { t: 'ping', id: `p${now}`, clientMs: nowMs }, upOf(i), c.epoch); c.lastPingMs = nowMs;
    }
    // Gate: no step and no press before a verified state and three pongs on this connection (section 6.1 and 7.2).
    // Once live, a re-estimate (fresh samples after a timing rejection or a late retime) never stops the simulation.
    const ready = c.hasState && c.welcomed && c.started && c.pongs.length >= (ab === 'input-gate' || c.phase === 'live' ? 1 : MIN_PONGS);
    if (!ready) { c.lastPaceMs = null; return; }
    if (c.phase !== 'live') {
      c.phase = 'live';
      for (const press of cfg.presses) if (press.tick < c.race.tick && !used[i].has(press)) { used[i].add(press); stats[i].missedPresses++; }
    }
    const target = clientTarget(c.pongs, nowMs, timing.marginTicks);
    const elapsed = c.lastPaceMs === null ? 0 : (nowMs - c.lastPaceMs) / dtMs;
    c.lastPaceMs = nowMs;
    let { steps, credit } = paceSteps(c.race.tick, target, elapsed, c.credit);
    c.credit = credit;
    if (ab === 'lead' && now < 0) steps = 0;
    for (let k = 0; k < steps && !c.race.finished; k++) {
      const tick = c.race.tick;
      // A press is a player action: it happens once, even when a rejoined client simulates its tick again.
      for (const press of cfg.presses.filter(p => p.tick === tick && !used[i].has(p))) {
        used[i].add(press);
        const sequence = c.nextSequence++;
        c.pendingOwn.set(sequence, { stamped: tick, at: tick, ability: press.ability });
        c.add(tick, { seat: cfg.seat, ability: press.ability, sequence, confirmed: false });
        stats[i].pressesSent++;
        sentSequences[i].push({ sequence, epoch: c.epoch });
        const message: Msg = { t: 'press', round: 1, seat: cfg.seat, tick, ability: press.ability, sequence };
        sentPresses[i].set(sequence, message);
        send(i, 'server', message, cfg.upFor?.[sequence] ?? upOf(i), c.epoch);
      }
      c.stepOnce();
    }
    stats[i].maxAhead = Math.max(stats[i].maxAhead, c.race.tick - server.race.tick);
    c.evaluate(m => send(i, 'server', m, upOf(i), c.epoch));
  };

  for (let i = 0; i < clients.length; i++) { send(i, 'server', { t: 'ping', id: 'p0', clientMs: clientNowMs(i) }, spec.clients[i].up, 1); clients[i].lastPingMs = clientNowMs(i); }
  for (; now <= spec.ticks; now++) {
    serverBoundary();
    if (boundary && (boundary.received.length || boundary.sent.length)) spec.record?.(boundary);
    clients.forEach((_, i) => clientFrame(i));
  }
  // Final agreement: every client's history matches the server at every tick both have, from its last adopted checkpoint on
  // (compared, differing). `diverged` also counts the ticks a correction discarded: what the client had shown before it.
  const agreement = clients.map(c => {
    let compared = 0, differing = 0, diverged = 0;
    for (const [tick, hash] of server.hashes) {
      const mine = tick >= c.floor && tick <= c.race.tick ? c.history.get(tick)?.hash : undefined;
      if (mine !== undefined) { compared++; if (mine !== hash) differing++; }
      const last = mine ?? c.discarded.get(tick);
      if (last !== undefined && last !== hash) diverged++;
    }
    return { compared, differing, diverged, from: c.floor };
  });
  // Application order: each client's confirmed inputs from its floor match the server's applied presses, in order.
  const appliedOrder = clients.map(c => {
    const until = Math.min(c.race.tick, server.race.tick);
    const mine = [...c.inputs.entries()].filter(([k]) => k >= c.floor && k < until).sort(([a], [b]) => a - b)
      .flatMap(([tick, list]) => list.filter(e => e.confirmed).map(e => ({ tick, seat: e.seat, ability: e.ability, sequence: e.sequence })));
    const theirs = server.applied.filter(a => a.tick >= c.floor && a.tick < until);
    return { matches: JSON.stringify(mine) === JSON.stringify(theirs), client: mine, server: theirs };
  });
  return { results: server.results, stats, agreement, appliedOrder, recoveries, serverTick: server.race.tick, clients, server: server.stats,
    judged: server.judged, bootstraps: server.bootstraps, applied: server.applied, sentSequences, hashes: server.hashes };
}
