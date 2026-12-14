import { Capacitor, registerPlugin } from '@capacitor/core';
import type { RaceFrameSample } from '../presentation/race-sampler';
import { addProbe, addRace, applySnapshot, benchmarkSummary, exportJson, exportName, freshRecord, loadRecord, nextProbeDue, probeFrom, saveRecord, type BenchRecord, type NativeSnapshot, type Probe, type RaceContext } from './benchmark';

/**
 * U0.10 glue between the app and the pure benchmark record (src/app/benchmark.ts). Active only inside the Capacitor
 * iOS app, where the native PerfProbe plugin exists (ios/App/App/SceneDelegate.swift); everywhere else
 * `createBenchmark` returns null and nothing is collected. Temporary: remove after U1.7.
 */
interface PerfProbePlugin {
  snapshot(): Promise<NativeSnapshot>;
  share(options: { filename: string; json: string }): Promise<{ completed: boolean }>;
}
const PerfProbe = registerPlugin<PerfProbePlugin>('PerfProbe');

export type Benchmark = ReturnType<typeof startBenchmark>;
export const benchmarkAvailable = () => Capacitor.isNativePlatform() && Capacitor.isPluginAvailable('PerfProbe');
/** `raceMs` reads the running race sampler's racing time (ms): the one racing clock for readings and totals. */
export const createBenchmark = (buildId: string, raceMs: () => number | undefined) => benchmarkAvailable() ? startBenchmark(buildId, PerfProbe, undefined, raceMs) : null;
/** How often the app checks whether a reading is due; the readings themselves are scheduled on racing time (`nextProbeDue`). */
const CHECK_INTERVAL_MS = 1000;

export function startBenchmark(buildId: string, probe: PerfProbePlugin, storage: Storage | undefined = safeStorage(), raceMs: () => number | undefined = () => undefined) {
  let record: BenchRecord = loadRecord(storage, buildId, new Date());
  let racing = false;
  /** Accumulated racing time on the sampler's clock: recorded races plus the race now running. */
  const racingNow = () => record.racingMs + (raceMs() ?? 0);
  let lastProbeMs = record.racingMs;
  let raceStart: Probe | undefined;
  let launch: { homeMs?: number; processStartEpochMs?: number } | null = {};
  const save = () => saveRecord(storage, record);
  /** A native reading bound to the record current when it starts: if Clear replaces the record meanwhile, the result is dropped (null). */
  const read = async (racingMs: number) => {
    const owner = record;
    try { const s = await probe.snapshot(); if (owner !== record) return null; applySnapshot(owner, s); return { snapshot: s, probe: probeFrom(s, racingMs, Date.now()) }; }
    catch { return null; }
  };
  void read(record.racingMs).then(r => { if (r && launch) launch.processStartEpochMs = r.snapshot.processStartEpochMs; save(); });
  // Readings while racing only, so menus and pauses add no native calls; due on the sampler's racing time (U0.10.1 F1).
  setInterval(() => {
    if (!racing || document.hidden) return;
    const now = racingNow();
    if (now < nextProbeDue(lastProbeMs)) return;
    lastProbeMs = now;
    void read(now).then(r => { if (r) { addProbe(record, r.probe); save(); } });
  }, CHECK_INTERVAL_MS);
  return {
    summary: () => benchmarkSummary(record),
    /** Every app phase change: only `racing` runs the racing clock. */
    phase(isRacing: boolean) { racing = isRacing; },
    /** Home is on screen for the first time since launch. */
    homeShown() { if (launch && launch.homeMs === undefined) launch.homeMs = performance.now(); },
    /**
     * Times a circuit scene from `startedAt` (performance.now) to Babylon readiness. The first one after launch also
     * completes the cold launch entry.
     */
    circuitLoad(circuitId: string, choice: string, startedAt: number, whenReady: (done: () => void) => void) {
      const boot = !!launch;
      whenReady(() => {
        const now = performance.now();
        record.circuitLoads.push({ circuitId, choice, ms: Math.round(now - startedAt), boot });
        if (launch) {
          const page = performance.timeOrigin, start = launch.processStartEpochMs;
          record.launches.push({ at: new Date().toISOString(), processToPageMs: start ? Math.round(page - start) : null, pageToHomeMs: Math.round(launch.homeMs ?? now),
            pageToSceneReadyMs: Math.round(now), processToSceneReadyMs: start ? Math.round(page + now - start) : null });
          launch = null;
        }
        save();
      });
    },
    /** A fresh race began sampling (same moment as the scene's beginRaceSample). */
    raceStarted() {
      raceStart = undefined; lastProbeMs = record.racingMs;
      void read(record.racingMs).then(r => { if (r) { raceStart = r.probe; addProbe(record, r.probe); save(); } });
    },
    /** The race reached Results with the race sampler's summary. */
    raceEnded(context: RaceContext, frames: RaceFrameSample) {
      const start = raceStart; raceStart = undefined;
      const owner = record;
      void read(record.racingMs + frames.racingMs).then(r => {
        if (owner !== record) return; // Clear replaced the record while the end reading was pending: this race belongs to the cleared record
        addRace(record, context, frames, new Date(), start, r?.probe);
        if (r) addProbe(record, r.probe);
        save();
      });
    },
    /** Opens the iOS share sheet with the record as a JSON file. */
    async exportShare() {
      await read(record.racingMs);
      save();
      return probe.share({ filename: exportName(record, new Date()), json: exportJson(record) });
    },
    clear() { record = freshRecord(buildId, new Date()); raceStart = undefined; lastProbeMs = 0; save(); void read(0).then(() => save()); },
  };
}

function safeStorage() { try { return localStorage; } catch { return undefined; } }
