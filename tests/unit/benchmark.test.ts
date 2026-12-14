import { afterEach, describe, expect, it, vi } from 'vitest';
import { BENCH_KEY, BENCH_SCHEMA, PROBE_INTERVAL_MS, TEN_MINUTES_MS, addProbe, addRace, effectiveFps, exportJson, freshRecord, loadRecord, nextProbeDue, probeFrom, saveRecord, type NativeSnapshot, type RaceContext } from '../../src/app/benchmark';
import { createBenchmark, startBenchmark } from '../../src/app/benchmark-runtime';
import { RaceSampler, type SampleEnd } from '../../src/presentation/race-sampler';
import { benchmarkGroup, settingsPanel } from '../../src/ui/panels/settings';

const end: SampleEnd = { sessionStartLevel: 'medium', level: 'medium', changesDuring: [], stepDownPending: false, scale: 3, renderWidth: 2868, renderHeight: 1320, cssWidth: 956, cssHeight: 440, devicePixelRatio: 3 };
const context: RaceContext = { circuitId: 'coastal-launch', circuitName: 'Newport Island', mode: 'solo-race', laps: 3, cars: 4, camera: 'course', orientation: 'landscape', choice: 'auto', renderer: 'webgl2' };
const snapshot = (over: Partial<NativeSnapshot> = {}): NativeSnapshot => ({ physFootprintBytes: 300e6, availableBytes: 2e9, thermalState: 'nominal', lowPowerMode: false, memoryWarnings: 0, processStartEpochMs: 1_000, machine: 'iPhone17,2',
  systemName: 'iOS', systemVersion: '26.1', appVersion: '1.0', appBuild: '77', nativeWidth: 1320, nativeHeight: 2868, maxFramesPerSecond: 120, thermalChanges: [{ state: 'nominal', epochMs: 1_000 }], ...over });
/** One race's sample: `racing` frames of the given ms, plus non-racing intervals that must not count. */
function race(ms: number[]) {
  const s = new RaceSampler('medium', [], false, '956x440');
  for (const m of ms) s.record(m, 'racing');
  s.record(5000, 'other'); s.record(3000, 'hidden'); s.record(900, 'countdown'); s.record(400, 'loading');
  return s.summary(end);
}
class MemoryStorage { data = new Map<string, string>(); getItem(k: string) { return this.data.get(k) ?? null; } setItem(k: string, v: string) { this.data.set(k, v); } }

describe('race sampler U0.10 fields', () => {
  it('reports p99, racing time, jank counts and effective FPS from racing intervals only', () => {
    const r = race([...Array(98).fill(16), 25, 40]);
    expect(r).toMatchObject({ totalFrames: 100, frameP50Ms: 16, frameP95Ms: 16, frameP99Ms: 25, racingMs: 98 * 16 + 65, over20Frames: 2, over34Frames: 1 });
    expect(effectiveFps(r)).toBeCloseTo(100 / ((98 * 16 + 65) / 1000), 1);
  });
  it('negative control: a race with no racing frames has no percentiles, no racing time and no FPS', () => {
    const r = race([]);
    expect(r).toMatchObject({ frameP99Ms: null, racingMs: 0, over20Frames: 0, over34Frames: 0, otherFrames: 1, hiddenIntervals: 1 });
    expect(effectiveFps(r)).toBeNull();
  });
});

describe('benchmark record (U0.10)', () => {
  it('accumulates racing time across consecutive races and survives a reload', () => {
    const storage = new MemoryStorage(), now = new Date('2026-12-13T10:00:00Z');
    const record = loadRecord(storage, 'ios-77', now);
    addRace(record, context, race(Array(3600).fill(16.7)), now);
    saveRecord(storage, record);
    const again = loadRecord(storage, 'ios-77', now);
    const second = addRace(again, context, race(Array(1800).fill(16.7)), now);
    expect(second.racingMsBefore).toBe(Math.round(3600 * 16.7));
    expect(again.racingMs).toBe(Math.round(3600 * 16.7) + Math.round(1800 * 16.7));
    expect(again.races).toHaveLength(2);
  });
  it('takes the first reading at or after ten minutes of racing as the ten-minute reading', () => {
    const record = freshRecord('ios-77', new Date());
    addProbe(record, probeFrom(snapshot(), TEN_MINUTES_MS - 1, 1));
    expect(record.tenMinute).toBeNull();
    addProbe(record, probeFrom(snapshot({ thermalState: 'fair' }), TEN_MINUTES_MS + 4000, 2));
    addProbe(record, probeFrom(snapshot({ thermalState: 'serious' }), TEN_MINUTES_MS + 20000, 3));
    expect(record.tenMinute).toMatchObject({ thermalState: 'fair', racingMs: TEN_MINUTES_MS + 4000 });
  });
  it('negative controls: broken JSON, another schema or another build start a fresh record', () => {
    const storage = new MemoryStorage(), now = new Date();
    storage.setItem(BENCH_KEY, '{not json');
    expect(loadRecord(storage, 'ios-77', now).races).toEqual([]);
    const old = freshRecord('ios-77', now); old.racingMs = 5; old.schema = BENCH_SCHEMA + 1; saveRecord(storage, old);
    expect(loadRecord(storage, 'ios-77', now).racingMs).toBe(0);
    const other = freshRecord('ios-76', now); other.racingMs = 5; saveRecord(storage, other);
    expect(loadRecord(storage, 'ios-77', now).racingMs).toBe(0);
    expect(loadRecord(undefined, 'ios-77', now).buildId).toBe('ios-77');
  });
  it('exports JSON that names the memory scope and never claims total memory', () => {
    const json = JSON.parse(exportJson(freshRecord('ios-77', new Date())));
    expect(json.scope.memory).toMatch(/app process only/);
    expect(json.scope.memory).toMatch(/not total memory/);
  });
  it('schedules readings on racing time: every interval, and exactly at ten minutes when that comes first (U0.10.1 F1)', () => {
    expect(nextProbeDue(0)).toBe(PROBE_INTERVAL_MS);
    expect(nextProbeDue(TEN_MINUTES_MS - 1000)).toBe(TEN_MINUTES_MS);
    expect(nextProbeDue(TEN_MINUTES_MS)).toBe(TEN_MINUTES_MS + PROBE_INTERVAL_MS);
  });
});

describe('benchmark runtime (U0.10)', () => {
  afterEach(() => { vi.useRealTimers(); vi.unstubAllGlobals(); });
  it('negative control: collects nothing outside the native iOS app', () => {
    expect(createBenchmark('local', () => undefined)).toBeNull();
    expect(benchmarkGroup(undefined)).toBe('');
    expect(settingsPanel({ soundOn: true, graphics: { choice: 'auto', level: 'medium', renderer: 'webgl2', activeRenderer: 'webgl2' }, buildId: 'local' })).not.toContain('bench-export');
  });
  /** A runtime on fake timers whose race sampler clock (`sampled`) only moves when the test says so. */
  function runtime(stored?: ReturnType<typeof freshRecord>) {
    vi.useFakeTimers(); vi.stubGlobal('document', { hidden: false });
    const storage = new MemoryStorage();
    if (stored) saveRecord(storage, stored);
    let hold = false, next = snapshot();
    const pending: (() => void)[] = [];
    const probe = {
      snapshot: vi.fn((): Promise<NativeSnapshot> => { const s = next; return hold ? new Promise(res => pending.push(() => res(s))) : Promise.resolve(s); }),
      share: vi.fn(async (_options: { filename: string; json: string }) => ({ completed: true })),
    };
    const clock = { sampled: 0 };
    const bench = startBenchmark('ios-77', probe, storage as unknown as Storage, () => clock.sampled);
    const saved = () => JSON.parse(storage.getItem(BENCH_KEY)!);
    /** Wall seconds pass; the sampler's racing time grows by `racingMs` of them (the rest was loading, covered or hidden). */
    const wall = async (wallMs: number, racingMs = wallMs) => { for (let t = 0; t < wallMs; t += 1000) { clock.sampled += Math.min(1000, Math.max(0, racingMs - t)); await vi.advanceTimersByTimeAsync(1000); } };
    return { bench, probe, clock, storage, saved, wall, hold: (value: boolean, snap = snapshot()) => { hold = value; next = snap; }, release: async () => { pending.splice(0).forEach(f => f()); await vi.advanceTimersByTimeAsync(0); } };
  }
  const preloaded = (racingMs: number) => { const r = freshRecord('ios-77', new Date()); r.racingMs = racingMs; return r; };
  it('F1: loading time in the racing phase does not move the ten-minute reading earlier', async () => {
    const t = runtime(preloaded(TEN_MINUTES_MS - 1000));
    await t.wall(0); t.bench.raceStarted(); t.bench.phase(true);
    await t.wall(16_000, 500); // sixteen wall seconds in the racing phase (loading, covered), only 0.5 s of them drawn racing
    expect(t.saved().tenMinute).toBeNull();
    expect(t.saved().probes.every((p: { racingMs: number }) => p.racingMs < TEN_MINUTES_MS)).toBe(true);
    t.bench.phase(false); t.bench.raceEnded(context, race([500]));
    await t.release(); await vi.advanceTimersByTimeAsync(0);
    expect(t.saved().racingMs).toBe(TEN_MINUTES_MS - 500);
    expect(t.saved().tenMinute).toBeNull(); // the finished total is under ten minutes, so no reading may claim ten
  });
  it('F1: the ten-minute reading comes at ten minutes of racing time, not seconds later and not on a paused tick', async () => {
    const t = runtime(preloaded(TEN_MINUTES_MS - 5000));
    await t.wall(0); t.bench.raceStarted(); t.bench.phase(true);
    await t.wall(3000);
    t.bench.phase(false); await t.wall(60_000, 0); // paused across many ticks: no racing time, no reading
    expect(t.saved().tenMinute).toBeNull();
    t.bench.phase(true); await t.wall(2000);
    const ten = t.saved().tenMinute;
    expect(ten.racingMs).toBeGreaterThanOrEqual(TEN_MINUTES_MS);
    expect(ten.racingMs).toBeLessThan(TEN_MINUTES_MS + 1000 + 1);
  });
  it('F1: the first reading of a race comes one interval of racing time in, even after a long pause', async () => {
    const t = runtime();
    await t.wall(0); t.bench.raceStarted(); t.bench.phase(true);
    await t.wall(14_000); t.bench.phase(false); await t.wall(60_000, 0); t.bench.phase(true);
    await t.wall(2000);
    const during = t.saved().probes.filter((p: { racingMs: number }) => p.racingMs > 0);
    expect(during).toHaveLength(1);
    expect(during[0].racingMs).toBeGreaterThanOrEqual(PROBE_INTERVAL_MS);
    expect(during[0].racingMs).toBeLessThanOrEqual(PROBE_INTERVAL_MS + 1000);
  });
  it('F2: a race-end reading still pending when Clear runs cannot repopulate the cleared record', async () => {
    const t = runtime();
    await t.wall(0); t.bench.raceStarted(); t.bench.phase(true); await t.wall(1000); t.bench.phase(false);
    t.hold(true, snapshot({ thermalState: 'serious', thermalChanges: [{ state: 'serious', epochMs: 999 }] }));
    t.bench.raceEnded(context, race(Array(1000).fill(16))); // end reading pending
    t.hold(true, snapshot()); t.bench.clear();
    expect(t.saved().races).toHaveLength(0);
    await t.release(); // the old end reading resolves after Clear
    expect(t.saved()).toMatchObject({ races: [], racingMs: 0, probes: [], tenMinute: null });
    expect(t.saved().thermalChanges.some((c: { state: string }) => c.state === 'serious')).toBe(false);
    expect(t.bench.summary()).toEqual({ races: 0, racingMinutes: 0, tenMinute: false });
  });
  it('F2: a race-start reading pending at Clear adds no probe and is not paired with the next race', async () => {
    const t = runtime();
    await t.wall(0);
    t.hold(true, snapshot({ thermalState: 'critical' }));
    t.bench.raceStarted(); t.bench.clear();
    t.hold(false); await t.release();
    expect(t.saved().probes.some((p: { thermalState: string }) => p.thermalState === 'critical')).toBe(false);
    t.bench.raceStarted(); t.bench.phase(true); await t.wall(1000); t.bench.phase(false);
    t.bench.raceEnded(context, race([1000])); await vi.advanceTimersByTimeAsync(0);
    expect(t.saved().races[0].start.thermalState).toBe('nominal');
  });
  it('records a race with start and end readings, and reads only while racing', async () => {
    const t = runtime();
    const { bench, probe, storage } = t;
    await vi.advanceTimersByTimeAsync(0);
    const atLaunch = probe.snapshot.mock.calls.length;
    await t.wall(PROBE_INTERVAL_MS * 3, 0);
    expect(probe.snapshot.mock.calls.length).toBe(atLaunch); // menus: no readings
    bench.raceStarted(); bench.phase(true);
    await t.wall(PROBE_INTERVAL_MS * 2);
    bench.phase(false);
    bench.raceEnded(context, race(Array(1000).fill(16)));
    await vi.advanceTimersByTimeAsync(0);
    const saved = JSON.parse(storage.getItem(BENCH_KEY)!);
    expect(saved.races).toHaveLength(1);
    expect(saved.races[0].start.thermalState).toBe('nominal');
    expect(saved.races[0].end.racingMs).toBe(16000);
    expect(saved.racingMs).toBe(16000);
    expect(saved.device.machine).toBe('iPhone17,2');
    expect(bench.summary()).toEqual({ races: 1, racingMinutes: 0, tenMinute: false });
    expect(settingsPanel({ soundOn: true, graphics: { choice: 'auto', level: 'medium', renderer: 'webgl2', activeRenderer: 'webgl2' }, buildId: 'ios-77', benchmark: bench.summary() })).toContain('1 race, 0 min racing');
    await bench.exportShare();
    expect(probe.share.mock.calls[0]![0].filename).toMatch(/^roadster-u010-iPhone17,2-.*\.json$/);
  });
});
