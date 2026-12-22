// node --test unity/Tools/gate-result.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { check, LIMITS, recordings, verdict } from './gate-result.mjs';

const TOOL = fileURLToPath(new URL('./gate-result.mjs', import.meta.url));
const T = 1_797_000_000_000, MIB = 1024 * 1024, RECORDED = recordings(), IDS = Object.keys(RECORDED);
const iso = ms => new Date(ms).toISOString();
const reading = epochMs => ({ epochMs, thermalState: 'nominal', lowPowerMode: false });

const base = (startedAt, coldMs) => ({
  schema: 1, source: 'unity-u1.3', buildId: 'unity-0.1.0-0123abcd',
  device: { machine: 'iPhone17,2', systemVersion: '27.2.1', scriptingBackend: 'il2cpp' },
  launches: [{ at: iso(startedAt + coldMs), processToSceneReadyMs: coldMs }],
  thermalChanges: [{ epochMs: startedAt + coldMs, state: 'nominal' }], memoryWarnings: [], probes: [], launchTrace: null,
  races: [{ circuitId: 'coastal-launch', mode: 'rendering-only-replay-4', choice: 'Medium' }],
});

/** Every figure exactly on its limit. */
function gate() {
  const run = base(T, 2_700), from = T + 60_000, to = from + 850_000;
  run.probes = [reading(from), reading(from + 400_000), reading(to)];
  run.races.push({
    circuitId: 'snowy-tahoe', mode: 'live-simulation-4', cars: 4, laps: 1, choice: 'Medium', inProgress: false,
    refresh: { mode: 'capped-60', targetFrameRate: 60 }, start: reading(from), end: reading(to), effectiveFps: 60,
    frames: { frameP95Ms: 16.7, frameP99Ms: 16.7, racingMs: 720_000 },
    presentation: { intervalSource: 'present-to-present', activeMs: 720_000, intervals: 59 * 720, effectiveFps: 59, frameP95Ms: 18, frameP99Ms: 20,
      frameMaxMs: 40, missedFrames: 2, missedThresholdMs: 25, stalls: [], truncated: false, lostReports: 0, hiddenIntervals: 0, notShown: 0 },
    memory: { sustainedBytes: 400 * MIB, peakBytes: 430 * MIB, growthBytes: 11 * MIB, growthFlagged: true, memoryWarnings: 0 },
    simulation: { stepUs: { p95: 300, p99: 400 }, droppedMs: 0, results: Array.from({ length: 21 }, (_, i) => {
      const id = IDS[i % 3], { ticks, hash } = RECORDED[id];
      return { id, ticks, recordedTicks: ticks, match: true, hash, expectedHash: hash, firstMismatchTick: null, finishTimes: [30.9, 30.8, 30.7, 29.3] };
    }) },
  });
  return run;
}

function launch(n) {
  const start = T - n * 100_000, host = 500_000, run = base(start, 3_000);
  const presentedMs = Array.from({ length: 80 }, (_, i) => +(host + 3_040 + i * 16.667).toFixed(3));
  Object.assign(run.races[0], { refresh: { mode: 'capped-60', targetFrameRate: 60 }, start: reading(start + 3_000) });
  run.launchTrace = { processStartEpochMs: start, prewarmed: false, readyFrame: 0, capacity: 1200, touchedMs: null, interruptedMs: null,
    clocks: { loaded: { hostMs: host + 300, epochMs: start + 300, spreadMs: .001 }, ready: { hostMs: host + 3_000, epochMs: start + 3_000, spreadMs: .001 } },
    drawableIds: presentedMs.map((_, i) => i + 1), submittedMs: presentedMs.map(ms => ms - 20), presentedMs };
  return run;
}

function files(change = () => {}) {
  const runs = [gate(), launch(1), launch(2), launch(3)];
  change(runs[0].races[1], ...runs);
  return runs.map((run, i) => ({ name: `file${i}.json`, run }));
}
const result = change => check(files(change), RECORDED);
const missed = r => r.limits.filter(l => !l.met).map(l => l.name);

test('a run with every figure on its limit meets them all, in any file order', () => {
  const r = result();
  assert.deepEqual([r.invalid, r.raceFaults, missed(r)], [[], [], []]);
  assert.equal(verdict(r), 0);
  assert.equal(r.limits.length, 10);
  assert.equal(verdict(check(files().reverse(), RECORDED)), 0);
});

test('peak, growth and the first stable frame are reported and never gate', () => {
  const r = result((race, run, first) => { race.memory.peakBytes = 900 * MIB; first.launchTrace.touchedMs = 1; });
  assert.equal(verdict(r), 0);
  assert(r.reported.includes('peak footprint: 900.0 MiB'));
  assert(r.reported.some(l => /FLAGGED/.test(l)));
  assert(r.reported.some(l => /^first stable frame 1: unavailable, the screen was touched/.test(l)));
  assert(r.reported.some(l => /^first stable frame 2: 3040\.0 ms/.test(l)));
});

for (const [name, change] of Object.entries({
  'effective FPS': race => { race.presentation.intervals--; },
  'frame interval p95': race => { race.presentation.frameP95Ms = 18.001; },
  'frame interval p99': race => { race.presentation.frameP99Ms = 20.001; },
  'sustained footprint': race => { race.memory.sustainedBytes++; },
  'memory warnings': race => { race.memory.memoryWarnings = 1; },
  'thermal states other than nominal': race => { race.end.thermalState = 'fair'; },
  'cold launch 1': (race, run, first) => { first.launches[0].processToSceneReadyMs = 3_001; },
  'cold launch 3': (race, run, a, b, third) => { third.launches[0].processToSceneReadyMs = 3_001; },
})) test(`just past the limit fails: ${name}`, () => {
  const r = result(change);
  assert.deepEqual([r.invalid, missed(r)], [[], [name]]);
  assert.equal(verdict(r), 1);
});

test('a short thermal change or a warning outside the readings still fails', () => {
  assert.deepEqual(missed(result((race, run) => { run.thermalChanges.push({ epochMs: race.start.epochMs + 5, state: 'serious' }); })), ['thermal states other than nominal']);
  assert.deepEqual(missed(result((race, run) => { run.memoryWarnings.push({ epochMs: T }); })), ['memory warnings']);
  assert.deepEqual(missed(result((race, run) => { run.thermalChanges.push({ epochMs: race.end.epochMs + 5, state: 'fair' }); })), []);
});

test('a race that differs or does not finish fails, also in a recording with other faults', () => {
  for (const change of [
    o => { o.hash = '0000000000000000'; }, o => { o.hash = '0000000000000000'; o.match = false; o.firstMismatchTick = 60; },
    o => { o.match = false; o.firstMismatchTick = 120; }, o => { o.ticks++; }, o => { o.finishTimes[2] = null; }, o => { o.finishTimes.pop(); },
  ]) {
    const r = result(race => change(race.simulation.results[4]));
    assert.deepEqual([r.invalid, r.raceFaults.length, missed(r), verdict(r)], [[], 1, ['races equal to the recording'], 1]);
    const short = result(race => { change(race.simulation.results[4]); race.presentation.activeMs = 60_000; });
    assert(short.invalid.length);
    assert.equal(verdict(short), 1);
  }
  // Stopping Live after a bad race and starting it again does not hide the race.
  const again = result((race, run) => { const bad = structuredClone(race); bad.simulation.results[0].hash = 'f'; run.races.splice(1, 0, bad); });
  assert.equal(verdict(again), 1);
});

test('a missing figure is never a pass', () => {
  for (const change of [
    race => { race.presentation.frameP95Ms = null; }, race => { delete race.presentation.frameP99Ms; }, race => { race.presentation.activeMs = null; },
    race => { race.presentation.intervals = null; }, race => { race.memory.sustainedBytes = null; }, race => { race.memory = null; },
    race => { race.memory.memoryWarnings = null; }, race => { race.end.thermalState = null; }, race => { race.start = null; },
    race => { race.presentation = null; }, race => { race.simulation = null; }, race => { race.simulation.results = []; },
    (race, run) => { delete run.memoryWarnings; }, (race, run, first) => { first.launches[0].processToSceneReadyMs = null; },
    (race, run, first) => { first.launchTrace = null; },
  ]) assert.equal(verdict(result(change)), 2, change.toString());
});

test('another scene, a short run or files that do not belong together are refused', () => {
  const refused = (change, reason) => {
    const r = result(change);
    assert.equal(verdict(r), 2, change.toString());
    assert(r.invalid.some(i => reason.test(i)), `${reason} not in ${r.invalid.join('; ')}`);
  };
  refused(race => { race.mode = 'rendering-only-replay-4'; }, /0 files with a Live run/);
  refused(race => { race.mode = 'live-simulation-1'; race.cars = 1; }, /not four cars/);
  refused(race => { race.circuitId = 'coastal-launch'; }, /not snowy-tahoe/);
  refused(race => { race.choice = 'Low'; }, /not Medium/);
  refused(race => { race.refresh = { mode: 'native-max', targetFrameRate: 120 }; }, /not capped-60/);
  refused(race => { race.inProgress = true; }, /still going/);
  refused(race => { race.presentation.activeMs = LIMITS.activeMs - 1; }, /720 s are needed/);
  refused(race => { race.presentation.intervalSource = 'update-cadence'; }, /no present-to-present/);
  refused(race => { race.presentation.lostReports = 3; }, /3 lost reports/);
  refused(race => { race.end.lowPowerMode = true; }, /Low Power Mode/);
  refused(race => { race.simulation.results[0].expectedHash = 'f'; }, /another recording/);
  refused(race => { race.simulation.results[0].id = 'solo-easy-lax-1l'; }, /not one of the three/);
  refused((race, run) => { run.races.push(structuredClone(race)); }, /holds 2 Live runs/);
  refused((race, run) => { run.device.machine = 'iPhone15,4'; }, /not the iPhone 16 Pro Max/);
  refused((race, run) => { run.device.scriptingBackend = 'mono'; }, /not the iPhone 16 Pro Max app/);
  refused((race, run, first) => { first.buildId = 'unity-0.1.0-ffffffff'; }, /different builds/);
  refused((race, run, first) => { first.device.systemVersion = '27.3'; }, /different builds, devices or iOS/);
  refused((race, run, first) => { first.launchTrace.prewarmed = true; }, /prewarmed/);
  refused((race, run, first, second) => { second.launches = structuredClone(first.launches); }, /same app launch/);
  refused((race, run, first) => { first.source = 'net-02.3.2-corpus'; }, /not a Stats export/);
  assert.equal(verdict(check(files().slice(0, 3), RECORDED)), 2);
});

test('the command prints each limit and returns the verdict', () => {
  const dir = mkdtempSync(join(tmpdir(), 'gate-'));
  try {
    const run = change => {
      const names = files(change).map(f => { const p = join(dir, f.name); writeFileSync(p, JSON.stringify(f.run)); return p; });
      return spawnSync(process.execPath, [TOOL, ...names], { encoding: 'utf8' });
    };
    const good = run();
    assert.equal(good.status, 0, good.stdout + good.stderr);
    assert.match(good.stdout, /pass {2}frame interval p95: 18 ms \(at most 18 ms\)/);
    assert.match(good.stdout, /result: ALL LIMITS MET \(the owner decides the gate\)\s*$/);
    const slow = run(race => { race.presentation.frameP99Ms = 33.3; });
    assert.equal(slow.status, 1);
    assert.match(slow.stdout, /FAIL {2}frame interval p99: 33\.3 ms/);
    const short = run(race => { race.presentation.activeMs = 300_000; race.presentation.frameP99Ms = 33.3; });
    assert.equal(short.status, 2);
    assert.match(short.stdout, /result: INVALID RECORDING \(and 1 limits missed in what was recorded\)/);
    assert.equal(spawnSync(process.execPath, [TOOL, 'none.json']).status, 2);
  } finally { rmSync(dir, { recursive: true }); }
});
