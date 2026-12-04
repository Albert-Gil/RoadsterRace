/**
 * Live numbers from the room server for sizing its room limit (served at /stats, no secrets): how long each
 * 60 Hz simulation step takes per circuit, how much real time the rooms fell behind, rooms open by circuit,
 * and how quickly the process became ready after a (cold) start. One `duel-steps` log line per circuit per
 * minute carries the same step numbers.
 */
import { monitorEventLoopDelay } from 'node:perf_hooks';
import { StallMonitor } from './stall-monitor';

export interface StepSummary { samples: number; meanMs: number; medianMs: number; p95Ms: number; maxMs: number }
function summarise(values: number[]): StepSummary {
  const sorted = [...values].sort((a, b) => a - b), at = (q: number) => +sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * q))].toFixed(3);
  return { samples: sorted.length, meanMs: +(sorted.reduce((a, b) => a + b, 0) / sorted.length).toFixed(3), medianMs: at(0.5), p95Ms: at(0.95), maxMs: at(1) };
}

export class ServerStats {
  private current = new Map<string, number[]>();
  private minutes: { at: number; circuit: string; summary: StepSummary; behindMs: number }[] = [];
  private behind = new Map<string, number>();
  private rooms = new Map<string, number>();
  /** B31 (plan §12 gate A/B): seats of each open room by circuit, frame-build times, process CPU and event-loop lag. */
  private seats = new Map<string, number[]>();
  private frames = new Map<string, number[]>();
  private enqueues = new Map<string, number[]>();
  /** Cumulative count and sum per circuit and kind, never reset: a harness diffs them to scope means to its own run. */
  private totals = new Map<string, { n: number; sumMs: number }>();
  private total(key: string, ms: number) { const t = this.totals.get(key) ?? { n: 0, sumMs: 0 }; t.n++; t.sumMs += ms; this.totals.set(key, t); }
  private cpuMinutes: { at: number; msPerS: number; lagP99Ms: number }[] = [];
  // Monotonic wall clock; one CPU/time pair per roll is both the closing reading and the next baseline (B31 review 1).
  private cpuMark = { at: performance.now(), usage: process.cpuUsage() };
  /** Lag sampling resolution (ms); `DUEL_LAG_MONITOR=0` turns the monitor off to measure its own cost (B31 review 2). */
  readonly lagResolutionMs = 10;
  private lag = monitorEventLoopDelay({ resolution: 10 });
  private lagOn = false;
  readyMs?: number;
  stallMonitor?: StallMonitor;
  startLagMonitor() {
    if (this.lagOn || process.env.DUEL_LAG_MONITOR === '0') return;
    this.lag.enable(); this.lagOn = true;
    this.stallMonitor = new StallMonitor(() => this.openRooms > 0, this.log);
  }
  constructor(readonly startedAt = Date.now(), private log: (line: string) => void = line => console.log(line)) {}

  recordStep(circuit: string, ms: number) {
    this.total(circuit + ':steps', ms);
    let list = this.current.get(circuit);
    if (!list) this.current.set(circuit, list = []);
    list.push(ms);
  }
  /** Real time a room could not simulate (its accumulator was capped). */
  recordBehind(circuit: string, ms: number) { this.behind.set(circuit, (this.behind.get(circuit) ?? 0) + ms); }
  roomOpened(circuit: string, seats = 4) { this.rooms.set(circuit, (this.rooms.get(circuit) ?? 0) + 1); this.seats.set(circuit, [...(this.seats.get(circuit) ?? []), seats]); }
  roomClosed(circuit: string, seats = 4) {
    const n = (this.rooms.get(circuit) ?? 1) - 1; if (n > 0) this.rooms.set(circuit, n); else this.rooms.delete(circuit);
    const list = this.seats.get(circuit) ?? [], at = list.indexOf(seats); if (at >= 0) list.splice(at, 1); if (list.length) this.seats.set(circuit, list); else this.seats.delete(circuit);
  }
  /** Time to build one broadcast frame (state copy, standings, packing). */
  recordFrame(circuit: string, ms: number) { this.total(circuit + ':frames', ms); let list = this.frames.get(circuit); if (!list) this.frames.set(circuit, list = []); list.push(ms); }
  /** Time to serialise and enqueue one frame to every client (Colyseus `broadcast`). */
  recordEnqueue(circuit: string, ms: number) { this.total(circuit + ':enqueue', ms); let list = this.enqueues.get(circuit); if (!list) this.enqueues.set(circuit, list = []); list.push(ms); }
  /** Process CPU (user + system) per wall second since the last mark, and event-loop lag p99, in ms. */
  private sampleProcess(at = performance.now(), usage = process.cpuUsage()) {
    const used = (usage.user - this.cpuMark.usage.user + usage.system - this.cpuMark.usage.system) / 1000, wall = Math.max(1, at - this.cpuMark.at);
    // The histogram records each sampling interval, so its floor is the resolution; gate B's lag is the excess over it.
    const p99 = this.lagOn && this.lag.count ? this.lag.percentile(99) / 1e6 : null;
    return { msPerS: +(used / (wall / 1000)).toFixed(2), windowS: +(wall / 1000).toFixed(1), lagP99Ms: p99 === null ? null : +p99.toFixed(2), lagExcessP99Ms: p99 === null ? null : +Math.max(0, p99 - this.lagResolutionMs).toFixed(2), lagSamples: this.lagOn ? this.lag.count : 0 };
  }
  get openRooms() { let n = 0; for (const v of this.rooms.values()) n += v; return n; }

  /** Closes the current minute: logs and keeps one summary per circuit (the last hour is kept). */
  rollMinute(now = Date.now()) {
    for (const [circuit, values] of this.current) {
      if (!values.length) continue;
      const summary = summarise(values), behindMs = Math.round(this.behind.get(circuit) ?? 0);
      this.minutes.push({ at: now, circuit, summary, behindMs });
      this.log(JSON.stringify({ type: 'duel-steps', circuit, rooms: this.rooms.get(circuit) ?? 0, ...summary, behindMs }));
    }
    const at = performance.now(), usage = process.cpuUsage(), cpu = this.sampleProcess(at, usage);
    // A timestamped window per minute (B31 review 3): process CPU and lag, and per circuit rooms, seats, steps, behind, frames.
    const circuits = Object.fromEntries([...new Set([...this.rooms.keys(), ...this.frames.keys()])].map(c => [c, { rooms: this.rooms.get(c) ?? 0, seats: this.seats.get(c) ?? [], frames: this.frames.get(c)?.length ? summarise(this.frames.get(c)!) : null, enqueue: this.enqueues.get(c)?.length ? summarise(this.enqueues.get(c)!) : null }]));
    this.cpuMinutes.push({ at: now, msPerS: cpu.msPerS, lagP99Ms: cpu.lagP99Ms ?? 0 });
    this.log(JSON.stringify({ type: 'duel-process', at: now, ...cpu, lagResolutionMs: this.lagResolutionMs, circuits }));
    this.cpuMark = { at, usage }; this.lag.reset();
    while (this.cpuMinutes.length && this.cpuMinutes[0].at < now - 3_600_000) this.cpuMinutes.shift();
    this.current.clear(); this.behind.clear(); this.frames.clear(); this.enqueues.clear();
    while (this.minutes.length && this.minutes[0].at < now - 3_600_000) this.minutes.shift();
  }

  snapshot(now = Date.now()) {
    const lastMinute: Record<string, StepSummary & { behindMs: number }> = {}, lastHour: Record<string, StepSummary & { minutes: number; behindMs: number }> = {};
    for (const [circuit, values] of this.current) if (values.length) lastMinute[circuit] = { ...summarise(values), behindMs: Math.round(this.behind.get(circuit) ?? 0) };
    const byCircuit = new Map<string, typeof this.minutes>();
    for (const m of this.minutes) { const list = byCircuit.get(m.circuit) ?? []; list.push(m); byCircuit.set(m.circuit, list); }
    for (const [circuit, list] of byCircuit) {
      lastHour[circuit] = {
        samples: list.reduce((n, m) => n + m.summary.samples, 0),
        meanMs: +(list.reduce((n, m) => n + m.summary.meanMs * m.summary.samples, 0) / Math.max(1, list.reduce((n, m) => n + m.summary.samples, 0))).toFixed(3),
        medianMs: +(list.reduce((n, m) => n + m.summary.medianMs * m.summary.samples, 0) / Math.max(1, list.reduce((n, m) => n + m.summary.samples, 0))).toFixed(3),
        p95Ms: Math.max(...list.map(m => m.summary.p95Ms)), maxMs: Math.max(...list.map(m => m.summary.maxMs)),
        minutes: list.length, behindMs: list.reduce((n, m) => n + m.behindMs, 0),
      };
    }
    return { ok: true, uptimeSeconds: Math.round((now - this.startedAt) / 1000), readyMs: this.readyMs ?? null,
      rooms: Object.fromEntries(this.rooms), roomSeats: Object.fromEntries(this.seats), stepsLastMinute: lastMinute, stepsLastHour: lastHour,
      framesLastMinute: Object.fromEntries([...this.frames].filter(([, v]) => v.length).map(([c, v]) => [c, summarise(v)])),
      totals: Object.fromEntries([...this.totals].map(([k, t]) => [k, { n: t.n, sumMs: +t.sumMs.toFixed(3) }])),
      enqueueLastMinute: Object.fromEntries([...this.enqueues].filter(([, v]) => v.length).map(([c, v]) => [c, summarise(v)])),
      // stepsLastHour p95Ms/maxMs are the highest minute values, not a pooled percentile.
      // Quota on Render Free: 0.1 CPU = 100 ms per second; gate B allows at most 60 % of it.
      process: { ...((p) => ({ cpuMsPerSecondNow: p.msPerS, windowS: p.windowS, lagP99MsNow: p.lagP99Ms, lagExcessP99MsNow: p.lagExcessP99Ms, lagSamples: p.lagSamples }))(this.sampleProcess()), lagResolutionMs: this.lagResolutionMs,
        // Cumulative counters so a harness can diff CPU over exactly its own workload (B02b).
        cpuTotalMs: +((process.cpuUsage().user + process.cpuUsage().system) / 1000).toFixed(1), monotonicMs: +performance.now().toFixed(1),
        cpuMsPerSecondLastHour: this.cpuMinutes.length ? Math.max(...this.cpuMinutes.map(m => m.msPerS)) : null,
        lagP99MsLastHour: this.cpuMinutes.length ? Math.max(...this.cpuMinutes.map(m => m.lagP99Ms)) : null, minutes: this.cpuMinutes.length },
      ...(this.stallMonitor && { stallDiagnostics: this.stallMonitor.snapshot() }),
      tickBudgetMs: +(1000 / 60).toFixed(3) };
  }
}

/** The process's numbers, measured from process start (so readyMs includes module loading after a cold start). */
export const stats = new ServerStats(Date.now() - Math.round(process.uptime() * 1000));
stats.startLagMonitor();
const minuteTimer = setInterval(() => stats.rollMinute(), 60_000);
minuteTimer.unref?.();
