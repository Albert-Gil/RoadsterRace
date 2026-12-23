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
const BUILD = 'unity-0.1.0-0123abcd', T = 1_797_000_000_000, MIB = 1024 * 1024, RECORDED = recordings(), IDS = Object.keys(RECORDED);
const iso = ms => new Date(ms).toISOString();
const reading = epochMs => ({ epochMs, thermalState: 'nominal', lowPowerMode: false });

const base = (startedAt, coldMs) => ({
  schema: 1, source: 'unity-u1.3', buildId: BUILD,
  device: { machine: 'iPhone17,2', systemVersion: '27.2.1', scriptingBackend: 'il2cpp' },
  launches: [{ at: iso(startedAt + coldMs), processToSceneReadyMs: coldMs }],
  thermalChanges: [{ epochMs: startedAt + coldMs, state: 'nominal' }], memoryWarnings: [], probes: [], launchTrace: null,
  races: [{ circuitId: 'coastal-launch', mode: 'rendering-only-replay-4', choice: 'Medium', orientation: 'portrait' }],
});

const ended = i => {
  const id = IDS[i % 3], { ticks, hash, compared } = RECORDED[id];
  return { id, ticks, recordedTicks: ticks, match: true, hash, expectedHash: hash, hashesCompared: compared, firstMismatchTick: null, finishTimes: [30.9, 30.8, 30.7, 29.3] };
};
const sum = (results, key) => results.reduce((n, r) => n + r[key], 0);

/** Every figure exactly on its limit, exported at the results of race 22 as the owner's steps say. */
function gate() {
  const run = base(T, 2_700), from = T + 60_000, to = from + 850_000;
  run.probes = [reading(from), reading(from + 400_000), reading(to)];
  run.races.push({
    circuitId: 'snowy-tahoe', mode: 'live-simulation-4', cars: 4, laps: 1, choice: 'Medium', orientation: 'portrait', inProgress: false,
    refresh: { mode: 'capped-60', targetFrameRate: 60 }, start: reading(from), end: reading(to), effectiveFps: 60,
    frames: { frameP95Ms: 16.7, frameP99Ms: 16.7, racingMs: 720_000 },
    presentation: { intervalSource: 'present-to-present', activeMs: 720_000, intervals: 59 * 720, effectiveFps: 59, frameP95Ms: 18, frameP99Ms: 20,
      frameMaxMs: 40, missedFrames: 2, missedThresholdMs: 25, stalls: [], truncated: false, lostReports: 0, hiddenIntervals: 0, notShown: 0 },
    memory: { sustainedBytes: 400 * MIB, peakBytes: 430 * MIB, growthBytes: 11 * MIB, growthFlagged: true, memoryWarnings: 0 },
    simulation: { ticks: 0, stepUs: { p95: 300, p99: 400 }, droppedMs: 0, results: Array.from({ length: 22 }, (_, i) => ended(i)) },
  });
  const { simulation } = run.races.at(-1);
  simulation.ticks = sum(simulation.results, 'ticks');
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
const result = change => check(files(change), RECORDED, BUILD);
const missed = r => r.limits.filter(l => !l.met).map(l => l.name);

test('a run with every figure on its limit meets them all, in any file order', () => {
  const r = result();
  assert.deepEqual([r.invalid, r.raceFaults, missed(r)], [[], [], []]);
  assert.equal(verdict(r), 0);
  assert.equal(r.limits.length, 10);
  assert.equal(verdict(check(files().reverse(), RECORDED, BUILD)), 0);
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
    o => { o.match = false; o.firstMismatchTick = 120; }, (o, s) => { o.ticks++; s.ticks++; }, o => { o.hash = '0000000000000000'; o.match = false; o.hashesCompared = 20; o.firstMismatchTick = 1200; }, o => { o.finishTimes[2] = null; }, o => { o.finishTimes.pop(); },
  ]) {
    const r = result(race => change(race.simulation.results[4], race.simulation));
    assert.deepEqual([r.invalid, r.raceFaults.length, missed(r), verdict(r)], [[], 1, ['races equal to the recording'], 1]);
    const short = result(race => { change(race.simulation.results[4], race.simulation); race.presentation.activeMs = 60_000; });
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
    race => { race.simulation.ticks = null; }, race => { delete race.simulation.results[3].hash; }, race => { race.simulation.results[3].ticks = null; }, race => { race.orientation = null; },
    (race, run) => { delete run.memoryWarnings; }, (race, run, first) => { first.launches[0].processToSceneReadyMs = null; },
    (race, run, first) => { first.launchTrace = null; }, (race, run, first) => { first.races[0].start = null; }, (race, run, first) => { delete first.device; },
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
  refused((race, run, first) => { first.buildId = 'unity-0.1.0-ffffffff'; }, /from build unity-0\.1\.0-ffffffff, not unity-0\.1\.0-0123abcd/);
  refused((race, run, first) => { first.device.systemVersion = '27.3'; }, /recorded on iOS 27\.3, file0\.json on iOS 27\.2\.1/);
  refused((race, run, first) => { first.launchTrace.prewarmed = true; }, /prewarmed/);
  refused((race, run, first, second) => { second.launches = structuredClone(first.launches); }, /file2\.json: from the same app launch as file1\.json/);
  refused((race, run, first) => { first.source = 'net-02.3.2-corpus'; }, /not a Stats export/);
  assert.equal(verdict(check(files().slice(0, 3), RECORDED, BUILD)), 2);
});

// AUD-01.1 F1: a race may not be missing, repeated or only partly compared.
const invalidOnly = (change, reason) => {
  const r = result(change);
  assert.deepEqual([r.raceFaults, missed(r), verdict(r)], [[], [], 2], change.toString());
  assert(r.invalid.some(i => reason.test(i)), `${reason} not in ${r.invalid.join('; ')}`);
  return r;
};

test('a complete run follows the cycle and adds up', () => {
  assert.deepEqual(IDS.map(id => [RECORDED[id].ticks, RECORDED[id].compared]), [[1858, 32], [1996, 35], [1991, 35]]);
  const { simulation } = gate().races[1];
  assert.deepEqual([simulation.ticks, sum(simulation.results, 'hashesCompared')], [42_773, 746]);
  assert(result().reported.some(l => /^simulation: 22 races, 42773 ticks, 746 compared hashes/.test(l)));
});

test('a missing or repeated race is refused, whatever the active time says', () => {
  invalidOnly(({ simulation: s }) => { s.results.splice(4, 1); }, /race 5 is solo-hard.*, but solo-normal.* was due/);
  invalidOnly(({ simulation: s }) => { s.results.splice(4, 1); s.ticks = sum(s.results, 'ticks'); }, /a race is missing or repeated/);
  invalidOnly(({ simulation: s }) => { s.results.shift(); }, /race 1 is solo-normal.*, but solo-easy.* was due/);
  invalidOnly(({ simulation: s }) => { s.results.pop(); }, /1858 simulated ticks are in no listed race/);
  invalidOnly(({ simulation: s }) => { s.results.splice(3, 3); }, /5845 simulated ticks are in no listed race/);
  invalidOnly(({ simulation: s }) => { s.results.length = 1; }, /simulated ticks are in no listed race/);
  invalidOnly(({ simulation: s }) => { delete s.ticks; }, /no number of simulated ticks/);
  invalidOnly(({ simulation: s }) => { s.results.splice(3, 0, structuredClone(s.results[2])); }, /race 4 is solo-hard.*, but solo-easy.* was due/);
  invalidOnly(({ simulation: s }) => { s.results.push(...[1, 2, 3].map(ended)); }, /5845 more ticks than were simulated/);
});

test('skipped comparisons are missing evidence, not a difference', () => {
  invalidOnly(({ simulation: s }) => { for (const r of s.results) r.hashesCompared = 0; }, /race 22 .*: 0 of 32 hashes compared/);
  invalidOnly(({ simulation: s }) => { delete s.results[1].hashesCompared; }, /race 2 .*: undefined of 35 hashes compared/);
  // What the app writes then: it does not call the race a match, but no tick differed.
  invalidOnly(({ simulation: s }) => { Object.assign(s.results[1], { hashesCompared: 34, match: false }); }, /race 2 .*: 34 of 35 hashes compared/);
  assert.equal(verdict(result(({ simulation: s }) => { s.results[1].match = false; })), 1);
});

test('one unfinished race at the end is accepted and printed', () => {
  const r = result(({ simulation: s }) => { s.ticks += 1_995; });
  assert.equal(verdict(r), 0);
  assert(r.reported.includes('unfinished race at the end: 1995 of 1996 ticks of solo-normal-snowy-tahoe-1l, not compared'));
  invalidOnly(({ simulation: s }) => { s.ticks += 1_996; }, /1996 simulated ticks are in no listed race/);
  // The 720 s stay a rule of their own: 21 races with the unfinished one are enough when the time is.
  assert.equal(verdict(result(({ simulation: s }) => { s.results.pop(); s.ticks -= 58; })), 0);
  invalidOnly(race => { race.presentation.activeMs = LIMITS.activeMs - 1; race.presentation.intervals = 60 * 720; }, /720 s are needed/);
});

// AUD-01.1 F2: the setup, and each file on its own.
test('a wrong setup is refused, and the reason names the file', () => {
  const r = invalidOnly((race, ...runs) => { for (const run of runs) delete run.buildId; }, /file0\.json: from build \(no build ID\)/);
  assert.equal(r.invalid.length, 4);
  assert.equal(verdict(check(files(), RECORDED)), 2);
  for (const ms of [-1, 0]) invalidOnly((race, run, first) => { first.launches[0].processToSceneReadyMs = ms; }, /file1\.json: an impossible launch time/);
  invalidOnly(race => { race.orientation = 'landscape'; }, /file0\.json: the Live run is in landscape/);
  invalidOnly((race, run, first, second) => { second.races[0].refresh = { mode: 'native-max', targetFrameRate: 120 }; }, /file2\.json: the refresh mode is native-max/);
  invalidOnly((race, run, a, b, third) => { third.races[0].start.thermalState = 'fair'; }, /file3\.json: the thermal state at the start was fair/);
  invalidOnly((race, run) => { delete run.device.systemVersion; }, /file0\.json: no iOS version/);
});

test('a launch that was only touched too early keeps its launch time (Q221 A)', () => {
  const touched = ms => result((race, run, first) => { first.launches[0].processToSceneReadyMs = ms; first.launches[0].at = iso(T - 100_000 + ms); first.launchTrace.touchedMs = 503_100; });
  assert.deepEqual([verdict(touched(2_900)), touched(2_900).invalid], [0, []]);
  assert(touched(2_900).reported.some(l => /^first stable frame 1: unavailable, the screen was touched/.test(l)));
  assert.deepEqual([verdict(touched(3_001)), touched(3_001).invalid, missed(touched(3_001))], [1, [], ['cold launch 1']]);
});

test('a clock adjustment makes a launch invalid only when it could change the result (Q223 A)', () => {
  const adjusted = (ms, by) => {
    const r = result((race, run, first) => {
      Object.assign(first.launches[0], { processToSceneReadyMs: ms, at: iso(T - 100_000 + ms) });
      first.launchTrace.clocks.ready.epochMs += by;
    });
    assert.equal(r.reported.some(l => /^NOTE: the wall clock was adjusted by .* cold launch 1 took/.test(l)), Math.abs(by) > 5);
    return [verdict(r), r.invalid.length];
  };
  // Set back by 2 s, a launch of 4.7 s reads as 2.7 s. Set forward, one of 2.5 s reads as 3.5 s.
  assert.deepEqual(adjusted(2_700, -2_000), [2, 1]);
  assert.deepEqual(adjusted(3_500, 1_000), [2, 1]);
  // On one side of the limit either way, the launch time counts: pass, and a miss stays a miss.
  assert.deepEqual(adjusted(2_700, -300), [0, 0]);
  assert.deepEqual(adjusted(2_700, -301), [2, 1]);
  assert.deepEqual(adjusted(2_700, 1_000), [0, 0]);
  assert.deepEqual(adjusted(3_500, 499), [1, 0]);
  assert.deepEqual(adjusted(3_500, -1_000), [1, 0]);
  // Up to 5 ms is drift between the two clocks, not an adjustment.
  assert.deepEqual(adjusted(2_998, -5), [0, 0]);
  const { invalid } = result((race, run, first) => { first.launches[0].processToSceneReadyMs = 2_700; first.launchTrace.clocks.ready.epochMs -= 2_000; });
  assert.match(invalid[0], /^file1\.json: the wall clock was adjusted by -2000\.0 ms during the launch, so it took between 2700 and 4700 ms, on both sides of 3000 ms/);
});

test('a limit missed in a valid file is a result, whatever is wrong with another file (Q217 A)', () => {
  const both = change => { const r = result(change); return [verdict(r), missed(r), r.files.filter(f => f.invalid.length).map(f => f.name)]; };
  assert.deepEqual(both((race, run, first) => { race.presentation.frameP99Ms = 21; first.launchTrace.prewarmed = true; }), [1, ['frame interval p99'], ['file1.json']]);
  assert.deepEqual(both((race, run, a, second) => { race.presentation.activeMs = 60_000; second.launches[0].processToSceneReadyMs = 3_001; }), [1, ['cold launch 2'], ['file0.json']]);
  assert.deepEqual(both((race, run, a, second) => { race.presentation.frameP99Ms = 21; second.source = 'net-02.3.2-corpus'; }), [1, ['frame interval p99'], ['file2.json']]);
  assert.deepEqual(both((race, run, a, second) => { race.presentation.frameP99Ms = 21; second.launchTrace.clocks = null; }), [1, ['frame interval p99'], ['file2.json']]);
  // A miss inside the invalid file itself is not a valid one.
  assert.deepEqual(both((race, run, first) => { Object.assign(first.launches[0], { processToSceneReadyMs: 3_500 }); first.launchTrace.prewarmed = true; }), [2, ['cold launch 1'], ['file1.json']]);
  // A race that differs counts even in a file with two launches.
  assert.equal(verdict(result((race, run) => { race.simulation.results[2].hash = 'f'; run.launches.push(run.launches[0]); })), 1);
});

test('resized windows, lost focus and unordered display times are reported', () => {
  const r = result((race, run, first) => { race.frames.resized = true; race.presentation.hiddenIntervals = 2; race.presentation.outOfOrder = 3; first.races[0].frames = { resized: true }; });
  assert.equal(verdict(r), 0);
  for (const line of [/turned during the Live run/, /turned during cold launch 1/, /lost focus during the run \(2 /, /^NOTE: 3 display times/]) assert(r.reported.some(l => line.test(l)), String(line));
});

test('after one repeated launch the four intended files pass, and the newest four do not', () => {
  const [run, bad, second, third] = files((race, _, first) => { first.launchTrace.prewarmed = true; });
  const again = { name: 'again.json', run: launch(-20) }; // recorded after the gate run
  assert(Date.parse(again.run.launches[0].at) > run.run.races[1].end.epochMs);
  const fixed = check([second, third, run, again], RECORDED, BUILD);
  assert.deepEqual([verdict(fixed), fixed.invalid], [0, []]);
  const newest = check([bad, third, run, again], RECORDED, BUILD);
  assert.deepEqual([verdict(newest), newest.invalid], [2, ['file1.json: iOS prewarmed the app, so this is not a cold launch']]);
});

test('the command prints each limit and returns the verdict', () => {
  const dir = mkdtempSync(join(tmpdir(), 'gate-'));
  try {
    const run = change => {
      const names = files(change).map(f => { const p = join(dir, f.name); writeFileSync(p, JSON.stringify(f.run)); return p; });
      return spawnSync(process.execPath, [TOOL, '--build', BUILD, ...names], { encoding: 'utf8' });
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
    assert.match(short.stdout, /ask the agent before repeating anything: file0\.json is the gate run/);
    const mixed = run((race, _, first) => { race.presentation.frameP99Ms = 21; first.launchTrace.prewarmed = true; });
    assert.equal(mixed.status, 1);
    assert.match(mixed.stdout, /record again: file1\.json, only this cold launch, on build unity-0\.1\.0-0123abcd and the same iOS version/);
    assert.match(mixed.stdout, /result: LIMIT MISSED \(and 1 of the files not valid\)\s*$/);
    const different = run(race => { race.simulation.results[2].hash = 'f'; race.presentation.activeMs = 60_000; });
    assert.equal(different.status, 1);
    assert.match(different.stdout, /do not repeat: file0\.json holds a race that differs/);
    // One unreadable file does not hide what the others show.
    const paths = [0, 1, 2, 3].map(i => join(dir, `file${i}.json`)), command = (...args) => spawnSync(process.execPath, [TOOL, ...args], { encoding: 'utf8' });
    run(race => { race.presentation.frameP99Ms = 21; });
    writeFileSync(paths[2], '{ "schema": 1,');
    const broken = command('--build', BUILD, ...paths);
    assert.equal(broken.status, 1, broken.stderr);
    assert.match(broken.stdout, /ask the agent: file2\.json cannot be used/);
    // The build ID is required, and the short form in the records would refuse four valid files.
    run();
    for (const args of [paths, ['--build', '0123abcd', ...paths], ['--build', BUILD, ...paths.slice(1)], ['--build', BUILD, '--other', ...paths], ['none.json']]) {
      const refused = command(...args);
      assert.equal(refused.status, 2);
      assert.match(refused.stderr, /usage: gate-result\.mjs --build/);
      assert.equal(refused.stdout, '');
    }
  } finally { rmSync(dir, { recursive: true }); }
});
