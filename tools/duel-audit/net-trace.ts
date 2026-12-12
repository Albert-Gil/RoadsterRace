/**
 * NET-01.2.1: reference for the online parts of docs/NET_PROTOCOL_V1.md (sections 6, 7 and 9): the press judge, the
 * client clock target, the press lifecycle, checksum deferral, the drift classifier and the reconnect bootstrap.
 * `runTrace` plays one room server and every seat's client against each other over a deterministic network whose
 * delays are whole ticks, using the real fixed-step LocalRace on both sides. It is a specification check, not game
 * code: the live web room keeps Colyseus protocol 12. Tests: tests/unit/net-protocol.test.ts, tests/unit/net-trace.test.ts.
 */
import { RULES } from '../../src/core/rules.ts';
import type { LocalRace } from '../../src/core/local-race.ts';
import type { Ability, DrawSample } from '../../src/core/types.ts';
import { createRace, decodeSnapshot, encodeSnapshot, raceSnapshot, restoreSnapshot, stateHash, type RaceSnapshot } from './net-corpus.ts';

// ---------------------------------------------------------------------------------------------------------------
// Section 6: timing settings and the press judge.

/** Advertised by the server in `start.timing`. Draft values: unqualified until the NET-03.4 bake-off measures them. */
export interface Timing { lateTicks: number; earlyTicks: number; checksumEvery: number; checkpointEvery: number; marginTicks: number }
export const DRAFT_TIMING: Timing = { lateTicks: 60, earlyTicks: 6, checksumEvery: 30, checkpointEvery: 300, marginTicks: 2 };

export type ReceiptOutcome = 'too-late' | 'too-early' | 'duplicate' | 'not-racing';
export type StepOutcome = 'fired' | 'recharging' | 'unavailable';
/** Outcomes decided when the press arrives; the press never reaches a step and the client must cancel it. */
export const RECEIPT_OUTCOMES: readonly string[] = ['too-late', 'too-early', 'duplicate', 'not-racing'];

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
// Section 6.1: client clock.

export interface Pong { sentMs: number; receivedMs: number; tick: number; fraction: number }

/**
 * The race tick the client should have simulated by `nowMs` (client clock): the server tick of the pong with the
 * smallest round trip among the recent ones, plus the time elapsed since its ping left, plus the safety margin. This is
 * the server's tick plus one-way upstream delay plus margin, whatever the up/down split, so a press stamped now
 * reaches the server about `marginTicks` before the server simulates it.
 */
export function clientTarget(pongs: readonly Pong[], nowMs: number, marginTicks: number) {
  if (!pongs.length) throw new Error('no pong yet');
  const best = pongs.reduce((a, b) => (b.receivedMs - b.sentMs < a.receivedMs - a.sentMs ? b : a));
  // The epsilon keeps a whole number of elapsed ticks whole after millisecond rounding.
  return Math.floor(best.tick + best.fraction + (nowMs - best.sentMs) / (RULES.dt * 1000) + 1e-6 + marginTicks);
}

/** Steps to simulate this frame: one when on target, two to catch up, half speed when ahead, and a snap beyond 30 ticks. */
export function stepsThisFrame(current: number, target: number, frame: number) {
  const behind = target - current;
  if (behind > 30) return behind;
  if (behind >= 2) return 2;
  if (behind >= 1) return 1;
  if (behind < -30) return 0;
  return behind === 0 && frame % 2 === 0 ? 1 : 0;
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
/** Compares a client's state at a tick with the server's checkpoint for the same tick (section 7). */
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
    const error = Math.hypot(a.state.position.x - b.state.position.x, a.state.position.z - b.state.position.z, a.state.elevation - b.state.elevation);
    maxPositionError = Math.max(maxPositionError, Number.isNaN(error) ? Infinity : error);
  });
  const identical = JSON.stringify(encodeSnapshot(client)) === JSON.stringify(encodeSnapshot(server));
  const kind: DriftKind = identical ? 'equal' : exactMismatches.length || maxPositionError > toleranceM ? 'full-resync' : 'numeric-correction';
  return { kind, exactMismatches, maxPositionError };
}

// ---------------------------------------------------------------------------------------------------------------
// The trace: one server and one client per seat over a deterministic network.

export interface TraceClient {
  seat: number; up: number; down: number;
  /** Presses at the client's own race tick (applied before that step), as the player would make them. */
  presses: { tick: number; ability: Ability }[];
  /** The connection drops at wall tick `from` and the client rejoins (cold) at wall tick `to`. */
  disconnect?: { from: number; to: number };
  /** The client's clock jumps ahead by `ticks` at wall tick `at` (an app resume, a clock step). */
  clockJump?: { at: number; ticks: number };
  /** Per-message upstream delay overrides, by press sequence: jitter on one press. */
  upFor?: Record<number, number>;
}
export interface TraceSpec {
  lines: DrawSample[][]; circuit: string; laps: number; gridRotation: number; ticks: number; countdown?: number; timing?: Partial<Timing>; clients: TraceClient[];
  /** Negative controls: switch off one rule of sections 6-7 to show the trace needs it. */
  ablate?: 'deferral' | 'cancellation' | 'pending';
}

type Msg = Record<string, unknown> & { t: string };
interface Envelope { deliverAt: number; to: 'server' | number; epoch: number; msg: Msg }
export interface ServerResult { seat: number; sequence: number; ability: Ability; outcome: string; tick: number; stamped: number }
export interface ClientStats {
  seat: number; pressesSent: number; retimed: number; cancelled: number; rewinds: number; replayedSteps: number; deferredChecksums: number;
  checksumsCompared: number; checksumMismatches: number; fullResyncs: number; numericCorrections: number; staleRepliesIgnored: number;
  reconnects: number; bootstrapPending: number; maxAhead: number;
}

class ServerSim {
  readonly race: LocalRace;
  readonly lastSequence: number[]; readonly epochs: number[];
  queue: { seat: number; ability: Ability; sequence: number; tick: number; stamped: number }[] = [];
  results: ServerResult[] = []; hashes = new Map<number, string>();
  constructor(readonly spec: TraceSpec, readonly timing: Timing, readonly round = 1) {
    this.race = createRace(spec.circuit, spec.laps, spec.gridRotation, spec.lines);
    this.lastSequence = spec.lines.map(() => 0); this.epochs = spec.lines.map(() => 1);
    this.hashes.set(0, stateHash(this.race));
  }
  start(): Msg { return { t: 'start', round: this.round, circuit: this.spec.circuit, laps: this.spec.laps, gridRotation: this.spec.gridRotation,
    countdownTicks: this.spec.countdown ?? 0, timing: this.timing, lines: this.spec.lines.map((samples, seat) => ({ seat, samples })) }; }
  /** Section 7.1: a checkpoint at the current boundary, with every seat's sequence cursor and accepted presses not yet applied. */
  checkpoint(): Msg {
    const state = raceSnapshot(this.race);
    return { t: 'checkpoint', round: this.round, tick: this.race.tick, hash: stateHash(this.race), state: encodeSnapshot(state),
      acks: this.lastSequence.map((sequence, seat) => ({ seat, sequence })),
      pending: this.queue.filter(q => q.tick >= this.race.tick).map(({ seat, ability, sequence, tick }) => ({ seat, ability, sequence, tick })) };
  }
}

class ClientSim {
  race: LocalRace;
  readonly history = new Map<number, { snapshot: RaceSnapshot; hash: string }>();
  /** Inputs by the tick before whose step they apply. */
  readonly inputs = new Map<number, { seat: number; ability: Ability; sequence: number; confirmed: boolean }[]>();
  readonly pendingOwn = new Map<number, { tick: number; ability: Ability; sentWall: number }>();
  readonly accepted = new Map<number, number>(); readonly rejected = new Set<number>();
  readonly deferred: { tick: number; hash: string }[] = [];
  readonly pongs: Pong[] = [];
  nextSequence = 1; awaitingResync = false; connected = true; epoch = 1; clockOffsetMs = 0; frame = 0;
  /** After a timing rejection, pongs whose ping left before this client time are dropped once a newer pong arrives. */
  staleBeforeMs = -Infinity;
  constructor(readonly spec: TraceSpec, readonly cfg: TraceClient, readonly timing: Timing, readonly stats: ClientStats) {
    this.race = createRace(spec.circuit, spec.laps, spec.gridRotation, spec.lines);
    this.remember();
  }
  remember() { this.history.set(this.race.tick, { snapshot: raceSnapshot(this.race), hash: stateHash(this.race) }); }
  add(tick: number, entry: { seat: number; ability: Ability; sequence: number; confirmed: boolean }) {
    const list = this.inputs.get(tick) ?? [];
    list.push(entry); list.sort((a, b) => a.seat - b.seat || a.ability.localeCompare(b.ability));
    this.inputs.set(tick, list);
  }
  remove(tick: number, seat: number, sequence: number) {
    const list = (this.inputs.get(tick) ?? []).filter(e => !(e.seat === seat && e.sequence === sequence));
    if (list.length) this.inputs.set(tick, list); else this.inputs.delete(tick);
  }
  stepOnce() {
    for (const e of this.inputs.get(this.race.tick) ?? []) e.ability === 'hop' ? this.race.pressHop(e.seat) : this.race.pressThrust(e.seat);
    this.race.step(); this.race.drainEvents(); this.remember();
  }
  /** Rewinds to the state before the presses of `tick` and replays to where it was. */
  rewind(tick: number) {
    const to = this.race.tick;
    if (tick >= to) return true;
    const saved = this.history.get(tick);
    if (!saved) return false;
    restoreSnapshot(this.race, saved.snapshot);
    this.stats.rewinds++;
    while (this.race.tick < to && !this.race.finished) { this.stepOnce(); this.stats.replayedSteps++; }
    return true;
  }
  /** Section 7: a checksum is compared only once every own press stamped at or before its tick is settled. */
  evaluate(send: (msg: Msg) => void) {
    while (this.deferred.length) {
      const c = this.deferred[0];
      const unsettled = this.spec.ablate !== 'deferral' && [...this.pendingOwn.values()].some(p => p.tick <= c.tick);
      if (this.race.tick < c.tick || unsettled) return;
      this.deferred.shift();
      const own = this.history.get(c.tick);
      this.stats.checksumsCompared++;
      if (own?.hash === c.hash) continue;
      this.stats.checksumMismatches++;
      if (!this.awaitingResync) { this.awaitingResync = true; send({ t: 'resync', round: 1, tick: c.tick }); }
    }
  }
}

/** Plays the spec to wall tick `spec.ticks` and returns the server's verdicts and each client's lifecycle counters. */
export function runTrace(spec: TraceSpec) {
  const timing: Timing = { ...DRAFT_TIMING, ...spec.timing };
  const server = new ServerSim(spec, timing);
  const stats: ClientStats[] = spec.clients.map(c => ({ seat: c.seat, pressesSent: 0, retimed: 0, cancelled: 0, rewinds: 0, replayedSteps: 0,
    deferredChecksums: 0, checksumsCompared: 0, checksumMismatches: 0, fullResyncs: 0, numericCorrections: 0, staleRepliesIgnored: 0,
    reconnects: 0, bootstrapPending: 0, maxAhead: 0 }));
  const clients = spec.clients.map((c, i) => new ClientSim(spec, c, timing, stats[i]));
  const wire: Envelope[] = [];
  const used = spec.clients.map(() => new Set<TraceClient['presses'][number]>());
  const recoveries = spec.lines.map(() => 0);
  const lastDelivery = new Map<string, number>();
  const dtMs = RULES.dt * 1000;
  let now = -(spec.countdown ?? 60);
  const send = (from: 'server' | number, to: 'server' | number, msg: Msg, delay: number, epoch: number) => {
    // One ordered WebSocket per direction: a message never overtakes an earlier one on the same channel.
    const key = `${from}>${to}`, at = Math.max(now + delay, lastDelivery.get(key) ?? -Infinity);
    lastDelivery.set(key, at);
    wire.push({ deliverAt: at, to, epoch, msg: { ...msg, from } });
  };
  const toClient = (i: number, msg: Msg) => send('server', i, msg, spec.clients[i].down, server.epochs[spec.clients[i].seat]);
  const toAll = (msg: Msg) => spec.clients.forEach((_, i) => toClient(i, msg));
  const clientNowMs = (i: number) => now * dtMs + clients[i].clockOffsetMs;
  const due = (to: 'server' | number) => {
    const out = wire.filter(e => e.to === to && e.deliverAt <= now);
    for (const e of out) wire.splice(wire.indexOf(e), 1);
    return out;
  };

  const coldStart = (i: number, start: Msg) => {
    const fresh = new ClientSim({ ...spec, lines: (start.lines as { samples: DrawSample[] }[]).map(l => l.samples) }, spec.clients[i], timing, stats[i]);
    fresh.pongs.push(...clients[i].pongs); fresh.clockOffsetMs = clients[i].clockOffsetMs; fresh.epoch = clients[i].epoch;
    clients[i] = fresh;
  };

  const handleServer = (env: Envelope) => {
    const msg = env.msg, i = msg.from as number, seat = spec.clients[i].seat;
    if (msg.t === 'join') {
      // Reconnect with the seat key: fence the old connection, then send welcome, start and a checkpoint, in order.
      server.epochs[seat]++;
      toClient(i, { t: 'welcome', seat, lastSequence: server.lastSequence[seat], round: 1 });
      toClient(i, server.start());
      toClient(i, server.checkpoint());
      return;
    }
    if (env.epoch !== server.epochs[seat]) return; // an obsolete connection
    if (msg.t === 'ping') { toClient(i, { t: 'pong', id: msg.id, clientMs: msg.clientMs, tick: now, fraction: 0 }); return; }
    if (msg.t === 'resync') { toClient(i, server.checkpoint()); return; }
    if (msg.t !== 'press') return;
    const p = msg as unknown as PressMessage;
    const verdict = judgePress({ round: 1, racing: now >= 0 && !server.race.finished, sessionSeat: seat, serverTick: server.race.tick,
      lastSequence: server.lastSequence[seat], waiting: server.queue }, p, timing);
    server.lastSequence[seat] = verdict.lastSequence;
    if (verdict.outcome === 'accepted') {
      server.queue.push({ seat, ability: p.ability, sequence: p.sequence, tick: verdict.tick, stamped: p.tick });
      toAll({ t: 'relay', round: 1, seat, ability: p.ability, sequence: p.sequence, tick: verdict.tick });
    } else {
      server.results.push({ seat, sequence: p.sequence, ability: p.ability, outcome: verdict.outcome, tick: verdict.tick, stamped: p.tick });
      toClient(i, { t: 'press-result', round: 1, sequence: p.sequence, ability: p.ability, outcome: verdict.outcome, tick: verdict.tick });
    }
  };

  const handleClient = (i: number, env: Envelope) => {
    const c = clients[i], msg = env.msg, own = spec.clients[i].seat, s = stats[i];
    const upstream = (m: Msg) => send(i, 'server', m, spec.clients[i].up, c.epoch);
    if (!c.connected || env.epoch !== c.epoch) return; // lost with the dropped connection
    switch (msg.t) {
      case 'pong': {
        const sentMs = msg.clientMs as number;
        if (sentMs >= c.staleBeforeMs) for (let k = c.pongs.length - 1; k >= 0; k--) if (c.pongs[k].sentMs < c.staleBeforeMs) c.pongs.splice(k, 1);
        c.pongs.push({ sentMs, receivedMs: clientNowMs(i), tick: msg.tick as number, fraction: msg.fraction as number });
        if (c.pongs.length > 8) c.pongs.shift();
        break;
      }
      case 'relay': {
        const seat = msg.seat as number, sequence = msg.sequence as number, E = msg.tick as number, ability = msg.ability as Ability;
        if (seat === own) {
          const p = c.pendingOwn.get(sequence);
          if (!p) { if (c.accepted.has(sequence)) s.staleRepliesIgnored++; else { c.accepted.set(sequence, E); c.add(E, { seat, ability, sequence, confirmed: true }); c.rewind(E); } break; }
          c.pendingOwn.delete(sequence); c.accepted.set(sequence, E);
          c.remove(p.tick, seat, sequence); c.add(E, { seat, ability, sequence, confirmed: true });
          if (E !== p.tick) { s.retimed++; c.rewind(Math.min(p.tick, E)); }
        } else {
          if ((c.inputs.get(E) ?? []).some(e => e.seat === seat && e.sequence === sequence)) { s.staleRepliesIgnored++; break; }
          c.add(E, { seat, ability, sequence, confirmed: true });
          if (!c.rewind(E)) upstream({ t: 'resync', round: 1, tick: E });
        }
        break;
      }
      case 'press-result': {
        const sequence = msg.sequence as number, p = c.pendingOwn.get(sequence);
        if (!RECEIPT_OUTCOMES.includes(msg.outcome as string)) break; // fired/recharging/unavailable: the replayed step decides the same
        if (!p) { s.staleRepliesIgnored++; break; } // already settled: never cancels an accepted press
        if (spec.ablate === 'cancellation') { c.pendingOwn.delete(sequence); break; }
        c.pendingOwn.delete(sequence); c.rejected.add(sequence); c.remove(p.tick, own, sequence); s.cancelled++;
        c.rewind(p.tick);
        if (msg.outcome === 'too-early' || msg.outcome === 'too-late') {
          c.staleBeforeMs = clientNowMs(i);
          upstream({ t: 'ping', id: `r${sequence}`, clientMs: clientNowMs(i) });
        }
        break;
      }
      case 'checksum':
        c.deferred.push({ tick: msg.tick as number, hash: msg.hash as string });
        if ([...c.pendingOwn.values()].some(p => p.tick <= (msg.tick as number))) s.deferredChecksums++;
        break;
      case 'welcome': c.nextSequence = (msg.lastSequence as number) + 1; break;
      case 'start': coldStart(i, msg); clients[i].nextSequence = c.nextSequence; break;
      case 'checkpoint': {
        const snapshot = decodeSnapshot(msg.state), tick = msg.tick as number;
        const mine = c.history.get(tick);
        const cold = c.race.tick === 0 && tick > 0;
        if (!cold && !c.awaitingResync) break; // a scheduled checkpoint: its checksum already covers it
        if (mine && !cold) {
          const drift = classifyDrift(mine.snapshot, snapshot);
          if (drift.kind === 'full-resync') s.fullResyncs++; else if (drift.kind === 'numeric-correction') s.numericCorrections++;
        } else if (!cold) s.fullResyncs++;
        const to = Math.max(c.race.tick, tick);
        // Adopt the server's state and its accepted future presses; keep own unsettled presses as speculation.
        for (const k of [...c.inputs.keys()]) if (k >= tick) c.inputs.set(k, c.inputs.get(k)!.filter(e => !e.confirmed));
        if (cold) s.bootstrapPending += (msg.pending as unknown[]).length;
        for (const p of spec.ablate === 'pending' ? [] : msg.pending as { seat: number; ability: Ability; sequence: number; tick: number }[]) {
          c.add(p.tick, { ...p, confirmed: true }); if (p.seat === own) c.accepted.set(p.sequence, p.tick);
        }
        for (const k of [...c.history.keys()]) if (k > tick) c.history.delete(k);
        restoreSnapshot(c.race, snapshot); c.remember();
        while (c.race.tick < to && !c.race.finished) c.stepOnce();
        c.awaitingResync = false;
        break;
      }
    }
    clients[i].evaluate(upstream);
  };

  for (let i = 0; i < clients.length; i++) send(i, 'server', { t: 'ping', id: 'p0', clientMs: clientNowMs(i) }, spec.clients[i].up, 1);
  for (; now <= spec.ticks; now++) {
    // Server: receive, judge and relay; then apply the presses due at this tick, step, and report.
    for (const env of due('server')) handleServer(env);
    if (now >= 0 && !server.race.finished) {
      const tick = server.race.tick, applied = server.queue.filter(q => q.tick === tick);
      server.queue = server.queue.filter(q => q.tick !== tick);
      for (const q of applied) q.ability === 'hop' ? server.race.pressHop(q.seat) : server.race.pressThrust(q.seat);
      server.race.step();
      for (const event of server.race.drainEvents()) if (event.type === 'recovery') recoveries[event.player]++;
      server.hashes.set(server.race.tick, stateHash(server.race));
      for (const q of applied) {
        const outcome = server.race.racers[q.seat].takeOutcome(q.ability) ?? 'unavailable';
        server.results.push({ seat: q.seat, sequence: q.sequence, ability: q.ability, outcome, tick: q.tick, stamped: q.stamped });
        const i = spec.clients.findIndex(c => c.seat === q.seat);
        if (i >= 0) toClient(i, { t: 'press-result', round: 1, sequence: q.sequence, ability: q.ability, outcome, tick: q.tick });
      }
      if (server.race.tick % timing.checksumEvery === 0) toAll({ t: 'checksum', round: 1, tick: server.race.tick, hash: stateHash(server.race) });
      if (server.race.tick % timing.checkpointEvery === 0) toAll(server.checkpoint());
    }
    // Clients: connection changes, receive, then simulate towards the clock target, pressing as scripted.
    clients.forEach((_, i) => {
      const cfg = spec.clients[i];
      if (cfg.clockJump?.at === now) clients[i].clockOffsetMs += cfg.clockJump.ticks * dtMs;
      if (cfg.disconnect?.from === now) clients[i].connected = false;
      if (cfg.disconnect?.to === now) {
        // Cold rejoin: unsettled presses are dropped (they are relayed in the checkpoint's pending list or were lost).
        const c = clients[i];
        c.connected = true; c.epoch++; stats[i].reconnects++; c.pendingOwn.clear(); c.deferred.length = 0;
        send(i, 'server', { t: 'join', seatKey: 'k' }, cfg.up, c.epoch);
        send(i, 'server', { t: 'ping', id: `j${now}`, clientMs: clientNowMs(i) }, cfg.up, c.epoch);
      }
      for (const env of due(i)) handleClient(i, env);
      const c = clients[i];
      if (!c.connected || !c.pongs.length || c.race.finished) return;
      if (now % 30 === 0) send(i, 'server', { t: 'ping', id: `p${now}`, clientMs: clientNowMs(i) }, cfg.up, c.epoch);
      const target = Math.max(0, clientTarget(c.pongs, clientNowMs(i), timing.marginTicks));
      const steps = now < 0 ? 0 : stepsThisFrame(c.race.tick, target, c.frame++);
      for (let k = 0; k < steps && !c.race.finished; k++) {
        const tick = c.race.tick;
        // A press is a player action: it happens once, even when a rejoined client simulates its tick again.
        for (const press of cfg.presses.filter(p => p.tick === tick && !used[i].has(p))) {
          used[i].add(press);
          const sequence = c.nextSequence++;
          c.pendingOwn.set(sequence, { tick, ability: press.ability, sentWall: now });
          c.add(tick, { seat: cfg.seat, ability: press.ability, sequence, confirmed: false });
          stats[i].pressesSent++;
          const up = cfg.upFor?.[sequence] ?? cfg.up;
          send(i, 'server', { t: 'press', round: 1, seat: cfg.seat, tick, ability: press.ability, sequence }, up, c.epoch);
        }
        c.stepOnce();
      }
      stats[i].maxAhead = Math.max(stats[i].maxAhead, c.race.tick - server.race.tick);
      c.evaluate(m => send(i, 'server', m, cfg.up, c.epoch));
    });
  }
  // Final agreement: every client's history matches the server at every tick both have, from the last checkpoint on.
  const agreement = clients.map(c => {
    let compared = 0, differing = 0;
    for (const [tick, hash] of server.hashes) {
      const mine = c.history.get(tick);
      if (!mine || tick > c.race.tick) continue;
      compared++; if (mine.hash !== hash) differing++;
    }
    return { compared, differing };
  });
  return { results: server.results, stats, agreement, recoveries, serverTick: server.race.tick, clients };
}
