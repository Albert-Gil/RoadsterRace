import { readdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { describe, expect, it } from 'vitest';
import { RULES } from '../../src/core/rules';
import { createRace, raceSnapshot, type CorpusRace } from '../../tools/duel-audit/net-corpus';
import { classifyDrift, clientTarget, DRAFT_TIMING, runTrace, stepsThisFrame, type ClientStats, type TraceClient, type TraceSpec } from '../../tools/duel-audit/net-trace';

// NET-01.2.1: message traces for docs/NET_PROTOCOL_V1.md sections 6 and 7, played by a reference server and one client per
// seat over a deterministic network (delays in whole ticks) with the real LocalRace on every side. Each trace states the
// server's verdicts and the client lifecycle counters; its controls switch one rule off to show the trace depends on it.
const dir = new URL('../../fixtures/net/protocol/traces/', import.meta.url);
const corpus = (id: string) => JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/net/corpus/${id}.json.gz`, import.meta.url))).toString('utf8')) as CorpusRace;
type Expect = { results?: unknown[]; recoveries?: number[]; clients?: (Partial<ClientStats> & { seat: number })[]; diverges?: boolean };
interface Trace { name: string; corpus: string; ticks: number; timing?: TraceSpec['timing']; clients: TraceClient[]; expect: Expect; controls?: { ablate: TraceSpec['ablate']; expect: Expect }[] }
const traces = readdirSync(dir).filter(f => f.endsWith('.json')).sort().map(f => JSON.parse(readFileSync(new URL(f, dir), 'utf8')) as Trace);

const play = (trace: Trace, ablate?: TraceSpec['ablate']) => {
  const race = corpus(trace.corpus);
  return runTrace({ lines: race.lines, circuit: race.circuit, laps: race.laps, gridRotation: race.gridRotation, countdown: 60,
    ticks: trace.ticks, timing: trace.timing, clients: trace.clients, ablate });
};
const check = (out: ReturnType<typeof runTrace>, e: Expect) => {
  if (e.results) expect(out.results).toEqual(e.results);
  if (e.recoveries) expect(out.recoveries).toEqual(e.recoveries);
  for (const c of e.clients ?? []) expect(out.stats.find(s => s.seat === c.seat)).toMatchObject(c);
};

describe('native protocol message traces', () => {
  it.each(traces.map(t => [t.name, t] as const))('%s', (_name, trace) => {
    const out = play(trace);
    check(out, trace.expect);
    // Every client ends on the server's history at every tick both hold, with no full resync.
    for (const [i, a] of out.agreement.entries()) {
      expect(a.compared, `client ${i} compared ticks`).toBeGreaterThan(100);
      expect(a.differing, `client ${i} differing ticks`).toBe(0);
      expect(out.stats[i].fullResyncs).toBe(0);
    }
    for (const control of trace.controls ?? []) {
      const ablated = play(trace, control.ablate);
      check(ablated, control.expect);
      if (control.expect.diverges) expect(ablated.agreement.some(a => a.differing > 0), `without ${control.ablate} a client diverges`).toBe(true);
    }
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
  it('steps one per frame on target, catches up at two, slows to half speed when ahead and snaps beyond 30 ticks', () => {
    expect(stepsThisFrame(100, 101, 0)).toBe(1);
    expect(stepsThisFrame(100, 105, 0)).toBe(2);
    expect(stepsThisFrame(100, 140, 0)).toBe(40);
    expect([stepsThisFrame(100, 100, 0), stepsThisFrame(100, 100, 1)]).toEqual([1, 0]);
    expect(stepsThisFrame(110, 100, 0)).toBe(0);
    expect(stepsThisFrame(140, 100, 0)).toBe(0);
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
