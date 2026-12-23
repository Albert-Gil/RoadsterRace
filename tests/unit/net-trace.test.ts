import { readdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { beforeAll, describe, expect, it } from 'vitest';
import { RULES } from '../../src/core/rules';
import { createRace, encodeSnapshot, raceSnapshot, stateHash, type CorpusRace } from '../../tools/duel-audit/net-corpus';
import { classifyDrift, clientTarget, DRAFT_TIMING, MIN_PONGS, paceSteps, runTrace, SNAP_TICKS, timingProblems, verifyCheckpoint, type Bootstrap, type ClientStats,
  type CheckpointMessage, type CorruptKind, type ServerStats, type TraceClient, type TraceSpec } from '../../tools/duel-audit/net-trace';
import { runDeterministicTask } from '../../tools/determinism/harness';
import type { default as recordServerTraces, ServerTrace, TraceOutcome } from '../../tools/duel-audit/server-traces';
import serverTraces from '../../fixtures/net/server/traces/index.json';

// NET-01.2.1 / NET-01.2.3: message traces for docs/NET_PROTOCOL_V1.md sections 6 and 7, played by a reference server and one
// client per seat over a deterministic network (delays in whole ticks, one ordered channel per connection and direction)
// with the real LocalRace on every side. Each trace states the server's verdicts and the client lifecycle counters; its
// controls switch one rule off and state the failure that follows. Traces 09-23 are the NET-01.2.2 round-2 regressions;
// 24-26 are the NET-01.2.5 fixes of the NET-01.2.4 check (an early finish before a checkpoint, a swapped pending ability).
const dir = new URL('../../fixtures/net/protocol/traces/', import.meta.url);
const corpus = (id: string) => JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/net/corpus/${id}.json.gz`, import.meta.url))).toString('utf8')) as CorpusRace;
type Expect = {
  results?: unknown[]; recoveries?: number[]; clients?: (Partial<ClientStats> & { seat: number })[]; server?: Partial<ServerStats>;
  bootstraps?: Partial<Bootstrap>[]; agreement?: { diverged: number }[]; appliedOrder?: boolean[]; diverges?: boolean; stillDiffers?: boolean;
  /** Fewest ticks each client compares with the server (default 101); a race that ends at the adopted checkpoint has 1. */
  minCompared?: number;
  /** A control that must fail fast with this message instead of hanging (finish-stall). */
  throws?: string;
};
interface Trace { name: string; corpus: string; ticks: number; timing?: TraceSpec['timing']; arrival?: TraceSpec['arrival']; clients: TraceClient[];
  expect: Expect; controls?: { ablate: TraceSpec['ablate']; expect: Expect }[] }
const traces = readdirSync(dir).filter(f => f.endsWith('.json')).sort().map(f => JSON.parse(readFileSync(new URL(f, dir), 'utf8')) as Trace);
const byName = (prefix: string) => {
  const file = readdirSync(dir).find(f => f.startsWith(prefix))!;
  return JSON.parse(readFileSync(new URL(file, dir), 'utf8')) as Trace;
};

const play = (trace: Trace, ablate?: TraceSpec['ablate'], extra: Partial<TraceSpec> = {}) => {
  const race = corpus(trace.corpus);
  return runTrace({ lines: race.lines, circuit: race.circuit, laps: race.laps, gridRotation: race.gridRotation, countdown: 60,
    ticks: trace.ticks, timing: trace.timing, arrival: trace.arrival, clients: trace.clients, ablate, ...extra });
};
type Out = ReturnType<typeof runTrace>;
const check = (out: TraceOutcome, e: Expect) => {
  if (e.results) expect(out.results).toEqual(e.results);
  if (e.recoveries) expect(out.recoveries).toEqual(e.recoveries);
  for (const c of e.clients ?? []) expect(out.stats.find(s => s.seat === c.seat)).toMatchObject(c);
  if (e.server) expect(out.server).toMatchObject(e.server);
  if (e.bootstraps) expect(out.bootstraps).toMatchObject(e.bootstraps);
  if (e.appliedOrder) expect(out.appliedOrder.map(a => a.matches)).toEqual(e.appliedOrder);
  if (e.stillDiffers) expect(out.agreement.some(a => a.differing > 0), 'a client never converges').toBe(true);
};

/** The contract every run must keep, whatever its network: checked independently of hash agreement. */
const invariants = (out: TraceOutcome, trace: Trace) => {
  for (const [i, a] of out.agreement.entries()) {
    expect(a.compared, `client ${i} compared ticks`).toBeGreaterThanOrEqual(trace.expect.minCompared ?? 101);
    expect(a.differing, `client ${i} differing ticks`).toBe(0);
    expect(a.diverged, `client ${i} ticks it showed differently before a correction`).toBe(trace.expect.agreement?.[i].diverged ?? 0);
    // Zero unless the trace states otherwise: a race that already differs in an exact field (24, 25) resyncs fully once.
    const fullResyncs = trace.expect.clients?.find(c => c.seat === trace.clients[i].seat)?.fullResyncs ?? 0;
    expect(out.stats[i].fullResyncs, `client ${i} full resyncs`).toBe(fullResyncs);
    expect(out.stats[i].belowFloor, `client ${i} rewinds below its floor`).toBe(0);
    // Section 6.2: every client applies the server's presses at the same ticks in the same order.
    expect(out.appliedOrder[i].matches, `client ${i} application order`).toBe(true);
  }
  // Sequences: judged in increasing order per seat (a resent press is the only duplicate), and on each connection a client
  // continues from welcome.lastSequence + 1 without gaps (section 7.2).
  const resends = trace.clients.some(c => c.resend?.length);
  for (const seat of trace.clients.map(c => c.seat)) {
    const judged = out.judged.filter(j => j.seat === seat && j.outcome !== 'duplicate').map(j => j.sequence);
    expect(judged, `seat ${seat} judged sequences`).toEqual([...judged].sort((a, b) => a - b));
    expect(new Set(judged).size).toBe(judged.length);
  }
  if (!resends) expect(out.results.filter(r => r.outcome === 'duplicate')).toEqual([]);
  out.sentSequences.forEach((sent, i) => {
    for (const epoch of new Set(sent.map(s => s.epoch))) {
      const seqs = sent.filter(s => s.epoch === epoch).map(s => s.sequence);
      seqs.forEach((q, k) => k && expect(q, `client ${i} epoch ${epoch} sequences`).toBe(seqs[k - 1] + 1));
      const boot = out.bootstraps.filter(b => b.seat === trace.clients[i].seat && b.epoch === epoch).at(-1);
      if (boot) expect(seqs[0], `client ${i} first sequence after rejoin`).toBe(boot.welcomeLastSequence + 1);
    }
  });
};

describe('native protocol message traces', () => {
  it.each(traces.map(t => [t.name, t] as const))('%s', (_name, trace) => {
    const out = play(trace);
    check(out, trace.expect);
    invariants(out, trace);
    for (const control of trace.controls ?? []) {
      if (control.expect.throws) { expect(() => play(trace, control.ablate)).toThrow(control.expect.throws); continue; }
      const ablated = play(trace, control.ablate);
      check(ablated, control.expect);
      if (control.expect.diverges) expect(ablated.agreement.some(a => a.diverged > 0), `without ${control.ablate} a client diverges`).toBe(true);
    }
  }, 180_000);
});

// NET-03.1.1: the C# room is compared with fixtures/net/server/traces, recorded in the determinism worker under the shared
// math (Q146) from the corpus-u2 lines. Every trace and control must keep its own expectations there too.
describe('the traces under the shared math, as recorded for the C# room', () => {
  const stored = new URL('../../fixtures/net/server/traces/', import.meta.url);
  let fresh: ReturnType<typeof recordServerTraces>, trackChecksums: Readonly<Record<string, string>>;
  beforeAll(async () => {
    ({ result: fresh, trackChecksums } = await runDeterministicTask<typeof fresh>(new URL('../../tools/duel-audit/server-traces.ts', import.meta.url)));
  }, 600_000);
  it.each(traces.map(t => [t.name, t] as const))('%s', (_name, trace) => {
    const file = fresh.recordings.find(r => r.trace.trace === trace.name)!.file;
    const [run, ...controls] = fresh.runs.filter(r => r.file === file);
    expect(run).toMatchObject({ ablate: null, error: null });
    check(run.outcome!, trace.expect);
    invariants(run.outcome!, trace);
    expect(controls.map(c => c.ablate)).toEqual((trace.controls ?? []).map(c => c.ablate));
    (trace.controls ?? []).forEach((control, i) => {
      const { error, outcome } = controls[i];
      if (control.expect.throws) { expect(error).toContain(control.expect.throws); return; }
      expect(error).toBeNull();
      check(outcome!, control.expect);
      if (control.expect.diverges) expect(outcome!.agreement.some(a => a.diverged > 0), `without ${control.ablate} a client diverges`).toBe(true);
    });
  });
  it('match the stored recordings (re-record with tools/duel-audit/record-server-traces.mjs)', () => {
    expect(trackChecksums).toEqual(serverTraces.trackChecksums);
    expect(readdirSync(stored).filter(f => f.endsWith('.json.gz')).sort()).toEqual(serverTraces.list.map(entry => entry.file));
    expect(serverTraces.list.map(entry => entry.file)).toEqual(fresh.recordings.map(r => `${r.file}.json.gz`));
    for (const { file, trace } of fresh.recordings) {
      const recorded = JSON.parse(gunzipSync(readFileSync(new URL(`${file}.json.gz`, stored))).toString('utf8')) as ServerTrace;
      expect(JSON.stringify(recorded) === JSON.stringify(trace), `${file} differs from a fresh recording`).toBe(true);
    }
  });
});

describe('round-2 regressions and interactions (NET-01.2.2 R2.1-R2.5)', () => {
  it('R2.1: an unjudged own press does not change how a correction is classified', () => {
    const withHop = play(byName('09-')), trace = byName('09-');
    const noHop = play({ ...trace, clients: [{ ...trace.clients[0], presses: [] }, trace.clients[1]] });
    const counts = (o: Out) => ({ full: o.stats[0].fullResyncs, numeric: o.stats[0].numericCorrections, requests: o.stats[0].resyncRequests });
    expect(counts(withHop)).toEqual(counts(noHop));
    expect(counts(withHop)).toEqual({ full: 0, numeric: 1, requests: 1 });
    // The negative control is the round-2 failure: one full resync plus one numeric correction, a second request.
    expect(counts(play(trace, 'settled-compare'))).toEqual({ full: 1, numeric: 1, requests: 2 });
  }, 120_000);
  it('R2.3: a same-boundary rejoin gives the same bootstrap and results in either arrival order', () => {
    for (const prefix of ['13-', '14-']) {
      const trace = byName(prefix);
      const [a, b] = [play(trace), play(trace, undefined, { arrival: 'seat-descending' })];
      expect(b.bootstraps).toEqual(a.bootstraps);
      expect(b.results).toEqual(a.results);
      expect(b.applied).toEqual(a.applied);
      expect(b.agreement).toEqual(a.agreement);
    }
  }, 120_000);
  it('R2.3: reversed arrival changes nothing on the server when it judges and applies in the shared order', () => {
    const trace = byName('15-');
    const normal = play({ ...trace, arrival: undefined }), reversed = play(trace);
    expect(reversed.results).toEqual(normal.results);
    expect(reversed.applied).toEqual(normal.applied);
    // Independent queue flags hide a wrong order from the state hash: the order assertion, not hash agreement, catches it.
    const ablated = play(trace, 'arrival-order');
    expect(ablated.agreement.every(a => a.differing === 0 && a.diverged === 0)).toBe(true);
    expect(ablated.appliedOrder.map(a => a.matches)).toEqual([false, false]);
  }, 120_000);
  it.each<CorruptKind>(['state', 'hash', 'car-version', 'queued-hop', 'acks-missing', 'pending-beyond-ack', 'tick'])(
    'R2.5: a %s-corrupted bootstrap is discarded before it touches live state and the retry bootstraps the client', kind => {
      const trace = byName('17-');
      const clean = play({ ...trace, clients: [{ ...trace.clients[0], corrupt: undefined }, trace.clients[1]] });
      const out = play({ ...trace, clients: [{ ...trace.clients[0], corrupt: [{ nth: 2, kind }] }, trace.clients[1]] });
      expect(out.results).toEqual(clean.results);
      expect(out.stats[0]).toMatchObject({ checkpointsRejected: 1, resyncRequests: 1, resyncReplies: 1, numericCorrections: 0, fullResyncs: 0 });
      expect(out.agreement[0]).toMatchObject({ differing: 0, diverged: 0 });
      invariants(out, trace);
    }, 120_000);
  it('R2.5: a corrupted scheduled checkpoint is rejected while live; the reply agrees and nothing is corrected', () => {
    const trace: Trace = { ...byName('01-'), corpus: 'coastal-launch-2p-1l', clients: [{ seat: 0, up: 3, down: 3, presses: [{ tick: 304, ability: 'hop' }], corrupt: [{ nth: 1, kind: 'state' }] },
      { seat: 1, up: 2, down: 6, presses: [] }], expect: {} };
    const out = play({ ...trace, ticks: 420 });
    expect(out.stats[0]).toMatchObject({ checkpointsRejected: 1, resyncRequests: 1, resyncReplies: 1, numericCorrections: 0, fullResyncs: 0 });
    invariants(out, { ...trace, ticks: 420 });
  }, 120_000);
  it('R2.4: the trace rejects a margin that is not below earlyTicks (the round-2 trace 05 used 6 = 6)', () => {
    expect(timingProblems({ ...DRAFT_TIMING, marginTicks: 6 })).toContain('marginTicks must be below earlyTicks');
    expect(timingProblems(DRAFT_TIMING)).toEqual([]);
    expect(() => play({ ...byName('05-'), timing: { marginTicks: 6 } })).toThrow(/marginTicks/);
  });
  it('R2.4: from its own pongs alone, each client starts its lead in the countdown and is upstream + margin ahead at tick 0', () => {
    for (const [up, down] of [[8, 2], [2, 8], [5, 5]]) {
      const out = play({ ...byName('01-'), ticks: 0, clients: [{ seat: 0, up, down, presses: [] }, { seat: 1, up: down, down: up, presses: [] }] });
      expect(out.clients[0].race.tick).toBe(up + DRAFT_TIMING.marginTicks);
      expect(out.clients[1].race.tick).toBe(down + DRAFT_TIMING.marginTicks);
      for (const s of out.stats) expect(s.pingsSent).toBeGreaterThanOrEqual(MIN_PONGS);
    }
  });
});

describe('NET-01.2.4 check findings (NET-01.2.5)', () => {
  it('P2: a verified checkpoint that relabels a relayed Hop as Thrust is inconsistent with the connection', () => {
    // The reviewer's probe: the hash is valid (pending input is outside it), so only the consistency check can catch it.
    const trace = byName('01-'), race = corpus('coastal-launch-2p-1l');
    const client = play({ ...trace, corpus: 'coastal-launch-2p-1l', clients: [{ seat: 0, up: 3, down: 4, presses: [] }, { seat: 1, up: 3, down: 4, presses: [] }] },
      undefined, { ticks: 0 }).clients[0];
    const server = createRace(race.circuit, race.laps, race.gridRotation, race.lines);
    while (server.tick < 303) server.step();
    const checkpoint: CheckpointMessage = { t: 'checkpoint', round: 1, reason: 'scheduled', tick: 303, hash: stateHash(server), state: encodeSnapshot(raceSnapshot(server)),
      acks: [{ seat: 0, sequence: 0 }, { seat: 1, sequence: 1 }], pending: [{ seat: 1, sequence: 1, tick: 304, ability: 'thrust' }] };
    client.add(304, { seat: 1, sequence: 1, ability: 'hop', confirmed: true });
    client.relayedUpTo[1] = 1;
    expect('snapshot' in verifyCheckpoint(checkpoint, client.scratch, 2)).toBe(true);
    expect(client.inconsistency(checkpoint, 0)).toBe('relayed press pending with another ability');
    expect(client.inconsistency({ ...checkpoint, pending: [{ ...checkpoint.pending[0], ability: 'hop' }] }, 0)).toBeNull();
  }, 120_000);
});

describe('client clock (section 6.1)', () => {
  const dtMs = RULES.dt * 1000;
  // A ping leaves at client time c0 and reaches the server after `up` ticks; the pong reports that server tick.
  const pong = (c0: number, up: number, down: number, serverAtSend: number) =>
    ({ sentMs: c0 * dtMs, receivedMs: (c0 + up + down) * dtMs, tick: serverAtSend + up, fraction: 0 });
  it.each([[5, 5], [8, 2], [2, 8], [1, 11]])('targets server tick + upstream + margin for up %i, down %i', (up, down) => {
    // Client and server clocks are offset by 1000 ticks: only differences matter.
    const target = clientTarget([pong(1000, up, down, 0)], (1000 + 50) * dtMs, DRAFT_TIMING.marginTicks);
    expect(target).toBe(50 + up + DRAFT_TIMING.marginTicks);
  });
  it('uses the pong with the smallest round trip', () => {
    const queued = { ...pong(1000, 5, 5, 0), receivedMs: (1000 + 30) * dtMs, tick: 15 };
    expect(clientTarget([queued, pong(1010, 5, 5, 10)], 1050 * dtMs, 2)).toBe(57);
  });
  it('waits at or ahead of the target, catches up at twice real time, and snaps beyond 30 ticks', () => {
    expect(paceSteps(100, 100, 1, 0).steps).toBe(0);
    expect(paceSteps(110, 100, 1, 0).steps).toBe(0);
    expect(paceSteps(140, 100, 1, 0).steps).toBe(0);
    expect(paceSteps(100, 101, 1, 0).steps).toBe(1);
    expect(paceSteps(100, 110, 1, 0).steps).toBe(2);
    expect(paceSteps(100, 100 + SNAP_TICKS + 1, 1, 0).steps).toBe(SNAP_TICKS + 1);
  });
  // A target that advances with real time from 20 ticks behind, sampled at different frame rates.
  const pace = (frameTicks: number[], behind = 20) => {
    let tick = 0, credit = 0, t = 0;
    const at: { t: number; tick: number; target: number }[] = [];
    for (const f of frameTicks) {
      t += f;
      const target = Math.floor(behind + t + 1e-9);
      const r = paceSteps(tick, target, f, credit);
      tick += r.steps; credit = r.credit;
      at.push({ t, tick, target });
    }
    return at;
  };
  it('paces the same at 30, 60, 120 Hz and uneven frames: never past the target, caught up after the same time', () => {
    const seconds = 2, runs = [[2], [1], [0.5], [0.5, 1.5, 1, 0.25, 0.75]].map(cycle => {
      const frames: number[] = [];
      for (let t = 0; t < seconds * 60;) for (const f of cycle) { frames.push(f); t += f; }
      return pace(frames);
    });
    for (const run of runs) {
      expect(run.every(p => p.tick <= p.target)).toBe(true);
      const caught = run.find(p => p.tick === p.target)!.t;
      expect(caught).toBeGreaterThanOrEqual(19.5); expect(caught).toBeLessThanOrEqual(21);
      expect(run.filter(p => p.t >= 22).every(p => p.tick === p.target)).toBe(true);
    }
  });
});

describe('drift classification (section 7)', () => {
  const race = corpus('coastal-launch-2p-1l');
  const snapshot = () => {
    const r = createRace(race.circuit, race.laps, race.gridRotation, race.lines);
    for (let i = 0; i < 300; i++) r.step();
    return raceSnapshot(r);
  };
  it('is equal for identical states', () => expect(classifyDrift(snapshot(), snapshot()).kind).toBe('equal'));
  it('treats a position difference up to 1 cm as a numeric correction (Q-NET-4), and more as a full resync', () => {
    const a = snapshot(), b = snapshot();
    b.cars[1].state.position.x += 0.009;
    expect(classifyDrift(a, b)).toMatchObject({ kind: 'numeric-correction', exactMismatches: [] });
    b.cars[1].state.position.x += 0.002;
    expect(classifyDrift(a, b).kind).toBe('full-resync');
  });
  it('treats a speed-only difference with no position error as a numeric correction (review finding 5)', () => {
    const a = snapshot(), b = snapshot();
    b.cars[0].state.speed += 1e-12;
    expect(classifyDrift(a, b)).toMatchObject({ kind: 'numeric-correction', maxPositionError: 0 });
  });
  it('treats any difference in an exact field as a full resync', () => {
    for (const change of [(s: ReturnType<typeof snapshot>) => { s.cars[0].state.hopCount++; }, (s: ReturnType<typeof snapshot>) => { s.cars[1].state.lap++; },
      (s: ReturnType<typeof snapshot>) => { s.cars[0].queuedHop = true; }, (s: ReturnType<typeof snapshot>) => { s.contacts.count++; }]) {
      const a = snapshot(), b = snapshot();
      change(b);
      expect(classifyDrift(a, b).kind).toBe('full-resync');
    }
  });
});
