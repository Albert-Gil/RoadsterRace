import type { RaceFrameSample } from '../presentation/race-sampler';

/**
 * U0.10 web performance baseline (docs/plans/pending/unity-u0-u1-delivery.md, U0.10; procedure in
 * docs/benchmarks/2026-12-13-u0-10-procedure.md). Temporary test tooling for the Capacitor iOS app only: it collects one
 * record across consecutive races (and app relaunches, through localStorage) so the owner can export it as JSON and
 * U1.7 can compare Unity against it. Remove after U1.7. Pure: storage, clocks and the native probe are passed in.
 *
 * Racing frame statistics come from the existing race sampler (src/presentation/race-sampler.ts), which already leaves
 * out countdown, pause, menus, covered panels, background and loading intervals. This module only gathers them.
 */
export const BENCH_KEY = 'roadster-u010-benchmark';
export const BENCH_SCHEMA = 1;
/** The ten-minute thermal reading U0.10 asks for (accumulated foreground racing time). */
export const TEN_MINUTES_MS = 600_000;
/** How often the app reads memory and thermal state while racing. */
export const PROBE_INTERVAL_MS = 15_000;

export type ThermalState = 'nominal' | 'fair' | 'serious' | 'critical' | 'unknown';
/** What the native PerfProbe plugin returns (ios/App/App/SceneDelegate.swift). */
export interface NativeSnapshot {
  /** The app process's memory footprint (task_vm_info.phys_footprint, what Xcode and jetsam count). Excludes WebKit's WebContent and GPU processes. */
  physFootprintBytes: number;
  /** os_proc_available_memory(): how much more the app process may use before iOS ends it. */
  availableBytes: number;
  thermalState: ThermalState;
  lowPowerMode: boolean;
  memoryWarnings: number;
  /** Process start time (sysctl kinfo_proc), ms since the Unix epoch. */
  processStartEpochMs: number;
  /** Hardware identifier, e.g. iPhone17,2 (iPhone 16 Pro Max). */
  machine: string;
  systemName: string; systemVersion: string; appVersion: string; appBuild: string;
  /** Screen native pixels and maximum refresh rate (UIScreen.maximumFramesPerSecond). */
  nativeWidth: number; nativeHeight: number; maxFramesPerSecond: number;
  /** Every thermal state change since launch, with its time (ms since the Unix epoch). */
  thermalChanges: { state: ThermalState; epochMs: number }[];
}
/** One memory and thermal reading, stamped with the accumulated racing time at that moment. */
export interface Probe { epochMs: number; racingMs: number; thermalState: ThermalState; physFootprintBytes: number; availableBytes: number; lowPowerMode: boolean; memoryWarnings: number }
export interface RaceContext { circuitId: string; circuitName: string; mode: string; laps: number; cars: number; camera: string; orientation: 'landscape' | 'portrait'; choice: string; renderer: string }
export interface BenchRace extends RaceContext {
  endedAt: string;
  /** The race sampler's summary: tiers, render size and scale, p50/p95/p99, slow and jank counts, racing time. */
  frames: RaceFrameSample;
  /** Effective FPS: racing frames per second of racing time (every racing interval). */
  effectiveFps: number | null;
  /** Accumulated racing time before this race. */
  racingMsBefore: number;
  start?: Probe; end?: Probe;
}
export interface CircuitLoad { circuitId: string; choice: string; ms: number; boot: boolean }
export interface BenchRecord {
  schema: number;
  /** Fields the export explains once, so the JSON stands on its own. */
  scope: { memory: string; thermal: string; frames: string; coldLaunch: string; circuitLoad: string };
  startedAt: string;
  buildId: string;
  device: Omit<NativeSnapshot, 'physFootprintBytes' | 'availableBytes' | 'thermalChanges' | 'memoryWarnings' | 'lowPowerMode' | 'thermalState' | 'processStartEpochMs'> | null;
  /** Cold launches recorded in this record (one per relaunch). */
  launches: { at: string; processToPageMs: number | null; pageToHomeMs: number; pageToSceneReadyMs: number | null; processToSceneReadyMs: number | null }[];
  circuitLoads: CircuitLoad[];
  races: BenchRace[];
  /** Accumulated foreground racing time over every recorded race (from the race sampler). */
  racingMs: number;
  probes: Probe[];
  /** The first reading at or after ten minutes of accumulated racing. */
  tenMinute: Probe | null;
  thermalChanges: { state: ThermalState; epochMs: number }[];
}

const SCOPE: BenchRecord['scope'] = {
  memory: 'physFootprintBytes is the Capacitor app process only (task_vm_info.phys_footprint). WKWebView renders in separate WebContent and GPU processes that the app cannot read, so this is not total memory and not the JS heap.',
  thermal: 'ProcessInfo.thermalState: nominal, fair, serious or critical, as iOS reports it; not a temperature.',
  frames: 'Intervals between drawn frames while racing (requestAnimationFrame time in WKWebView), from the race sampler; countdown, pause, menus, covered panels, background and loading are excluded. Jank: intervals over 20 ms (missed 60 Hz) and 34 ms (under 30 Hz).',
  coldLaunch: 'From process start (sysctl) to the page, to Home shown, and to the first circuit scene ready (Babylon executeWhenReady, polled about every 100 ms).',
  circuitLoad: 'From the start of a circuit swap (or engine creation at boot) to Babylon executeWhenReady; about 100 ms resolution.',
};

export function freshRecord(buildId: string, now: Date): BenchRecord {
  return { schema: BENCH_SCHEMA, scope: SCOPE, startedAt: now.toISOString(), buildId, device: null, launches: [], circuitLoads: [], races: [], racingMs: 0, probes: [], tenMinute: null, thermalChanges: [] };
}

/** Reads the stored record; anything missing, unreadable or from another schema or build starts fresh. */
export function loadRecord(storage: Pick<Storage, 'getItem'> | undefined, buildId: string, now: Date): BenchRecord {
  try {
    const raw = storage?.getItem(BENCH_KEY);
    const value = raw ? JSON.parse(raw) as Partial<BenchRecord> : null;
    if (value && value.schema === BENCH_SCHEMA && value.buildId === buildId && Array.isArray(value.races) && Array.isArray(value.probes)
      && Array.isArray(value.launches) && Array.isArray(value.circuitLoads) && Array.isArray(value.thermalChanges) && typeof value.racingMs === 'number') return { ...value, scope: SCOPE } as BenchRecord;
  } catch { /* fall through: a broken record starts fresh */ }
  return freshRecord(buildId, now);
}
export function saveRecord(storage: Pick<Storage, 'setItem'> | undefined, record: BenchRecord) {
  try { storage?.setItem(BENCH_KEY, JSON.stringify(record)); } catch { /* storage full or blocked: keep the in-memory record */ }
}

export function probeFrom(snapshot: NativeSnapshot, racingMs: number, epochMs: number): Probe {
  return { epochMs, racingMs: Math.round(racingMs), thermalState: snapshot.thermalState, physFootprintBytes: snapshot.physFootprintBytes, availableBytes: snapshot.availableBytes, lowPowerMode: snapshot.lowPowerMode, memoryWarnings: snapshot.memoryWarnings };
}
/** Applies a native snapshot: device identity and the thermal change log (kept across relaunches, newest last). */
export function applySnapshot(record: BenchRecord, s: NativeSnapshot) {
  record.device = { machine: s.machine, systemName: s.systemName, systemVersion: s.systemVersion, appVersion: s.appVersion, appBuild: s.appBuild, nativeWidth: s.nativeWidth, nativeHeight: s.nativeHeight, maxFramesPerSecond: s.maxFramesPerSecond };
  const known = new Set(record.thermalChanges.map(c => `${c.epochMs}:${c.state}`));
  for (const c of s.thermalChanges) if (!known.has(`${c.epochMs}:${c.state}`)) record.thermalChanges.push(c);
}
/** Adds a reading; the first one at or after ten minutes of racing becomes the ten-minute reading. */
export function addProbe(record: BenchRecord, probe: Probe) {
  record.probes.push(probe);
  if (!record.tenMinute && probe.racingMs >= TEN_MINUTES_MS) record.tenMinute = probe;
}
export const effectiveFps = (frames: RaceFrameSample) => frames.racingMs > 0 ? Math.round(frames.totalFrames / (frames.racingMs / 1000) * 10) / 10 : null;
/** Adds a finished race and its racing time to the running total. */
export function addRace(record: BenchRecord, context: RaceContext, frames: RaceFrameSample, endedAt: Date, start?: Probe, end?: Probe) {
  const race: BenchRace = { ...context, endedAt: endedAt.toISOString(), frames, effectiveFps: effectiveFps(frames), racingMsBefore: record.racingMs, start, end };
  record.races.push(race);
  record.racingMs += frames.racingMs;
  return race;
}

/**
 * Wall-clock time spent in the racing phase of the race now running, for stamping readings between races (the race
 * sampler's exact racing time is added when the race ends). Opens when the phase becomes racing, closes when it
 * leaves racing (pause, results, coaching, background, which pauses the race).
 */
export class RacingClock {
  private openedAt: number | null = null;
  private closed = 0;
  phase(racing: boolean, now: number) {
    if (racing && this.openedAt === null) this.openedAt = now;
    else if (!racing && this.openedAt !== null) { this.closed += now - this.openedAt; this.openedAt = null; }
  }
  elapsed(now: number) { return this.closed + (this.openedAt === null ? 0 : now - this.openedAt); }
  get racing() { return this.openedAt !== null; }
  reset(now: number, racing = false) { this.closed = 0; this.openedAt = racing ? now : null; }
}

export const exportName = (record: BenchRecord, now: Date) => `roadster-u010-${record.device?.machine ?? 'device'}-${now.toISOString().replace(/[:.]/g, '-')}.json`;
export const exportJson = (record: BenchRecord) => JSON.stringify(record, null, 2);
/** What the Settings row shows. */
export const benchmarkSummary = (record: BenchRecord) => ({ races: record.races.length, racingMinutes: Math.floor(record.racingMs / 60_000), tenMinute: !!record.tenMinute });
