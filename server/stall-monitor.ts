import { PerformanceObserver } from 'node:perf_hooks';
import { sampleCpuGroup, visibleCpuGroups, type CpuCounters, type CpuGroup } from './cgroup-cpu';

export type StallKind = 'tick-gap' | 'step' | 'frame' | 'enqueue';
type CpuReading = { requestedAt: number; readAt: number; groups: Awaited<ReturnType<typeof sampleCpuGroup>>[] };
type Stall = { kind: StallKind; circuit: string; tick: number; startedAt: number; endedAt: number; threadCpuMs?: number; discardedMs?: number };
const round = (ms: number) => +ms.toFixed(3);

export function cpuCounterDelta(before: CpuCounters | null, after: CpuCounters | null): CpuCounters {
  const result: CpuCounters = {};
  if (!before || !after) return result;
  for (const key of ['usageUsec', 'periods', 'throttledPeriods', 'throttledUsec', 'localThrottledUsec'] as const) {
    const a = before[key], b = after[key];
    if (a !== undefined && b !== undefined && b >= a) result[key] = b - a;
  }
  return result;
}

export class StallMonitor {
  private groups: CpuGroup[] = [];
  private samples: CpuReading[] = [];
  private gc: { start: number; duration: number }[] = [];
  private stalls: object[] = [];
  private nextLog = new Map<StallKind, number>();
  private samplePending = false;
  private readonly observer = new PerformanceObserver(list => {
    for (const entry of list.getEntries()) {
      this.gc.push({ start: entry.startTime, duration: entry.duration });
    }
    if (this.gc.length > 64) this.gc.splice(0, this.gc.length - 64);
  });

  constructor(private readonly active: () => boolean, private readonly log: (line: string) => void) {
    this.observer.observe({ entryTypes: ['gc'] });
    void visibleCpuGroups().then(groups => { this.groups = groups; });
    setInterval(() => {
      if (this.groups.length && this.active() && !this.samplePending) {
        this.samplePending = true;
        void this.sample().then(reading => {
          if (reading) {
            this.samples.push(reading);
            if (this.samples.length > 12) this.samples.shift();
          }
          this.samplePending = false;
        });
      }
    }, 250).unref();
  }

  private async sample(): Promise<CpuReading | undefined> {
    if (!this.groups.length) return;
    const requestedAt = performance.now();
    const groups = await Promise.all(this.groups.map(sampleCpuGroup));
    return { requestedAt, readAt: performance.now(), groups };
  }

  record(stall: Stall) {
    if ((this.nextLog.get(stall.kind) ?? 0) > stall.endedAt) return;
    this.nextLog.set(stall.kind, stall.endedAt + 1000);
    const before = this.samples.slice().reverse().find(reading => reading.readAt <= stall.startedAt);
    // GC entries are delivered asynchronously. Wait for the observer before correlating by timestamp.
    setTimeout(() => { void this.finish(stall, before); }, 25).unref();
  }

  private async finish(stall: Stall, before?: CpuReading) {
    const after = await this.sample();
    const gc = this.gc.filter(entry => entry.start < stall.endedAt && entry.start + entry.duration > stall.startedAt);
    const event = {
      type: 'duel-stall', at: Math.round(performance.timeOrigin + stall.endedAt),
      kind: stall.kind, circuit: stall.circuit, tick: stall.tick,
      startedAtMs: round(stall.startedAt), elapsedMs: round(stall.endedAt - stall.startedAt),
      threadCpuMs: stall.threadCpuMs, discardedMs: stall.discardedMs,
      gc: gc.map(entry => ({ startMs: round(entry.start), durationMs: round(entry.duration) })),
      cgroup: before && after ? {
        windowStartMs: round(before.requestedAt), windowEndMs: round(after.readAt),
        groups: after.groups.map(({ level, quotaUsec, periodUsec, counters }) => ({
          level, quotaUsec, periodUsec,
          delta: cpuCounterDelta(before.groups.find(group => group.level === level)?.counters ?? null, counters),
        })),
      } : null,
    };
    this.stalls.push(event);
    if (this.stalls.length > 16) this.stalls.shift();
    this.log(JSON.stringify(event));
  }

  snapshot() {
    return { quotaGroups: this.groups.map(({ level, quotaUsec, periodUsec }) => ({ level, quotaUsec, periodUsec })),
      recent: [...this.stalls] };
  }
}
