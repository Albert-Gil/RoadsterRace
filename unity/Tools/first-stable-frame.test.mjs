// node --test unity/Tools/first-stable-frame.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { measure, stableWindow } from './first-stable-frame.mjs';

const TOOL = fileURLToPath(new URL('./first-stable-frame.mjs', import.meta.url));
const T0 = 500_000, EPOCH = 1_797_000_000_000, STEP = 16.667;

/** A launch: process start at host 500,000, ready mark 2,500 ms later, one frame before it, the first scene frame shown at 2,540. */
function launch(steps = Array(80).fill(STEP), change = () => {}) {
  const presentedMs = [T0 + 2_500, T0 + 2_540];
  for (const step of steps) presentedMs.push(+(presentedMs.at(-1) + step).toFixed(3));
  const run = {
    schema: 1, source: 'unity-u1.3', buildId: 'unity-0.1.0-test', device: { machine: 'iPhone17,2', systemVersion: '26.2' },
    launches: [{ processToSceneReadyMs: 2_490 }], thermalChanges: [{ epochMs: EPOCH + 2_490, state: 'nominal' }],
    races: [{ circuitId: 'coastal-launch', mode: 'rendering-only-replay-4', choice: 'Medium', orientation: 'portrait',
      refresh: { mode: 'capped-60', targetFrameRate: 60 }, start: { thermalState: 'nominal', lowPowerMode: false } }],
    launchTrace: {
      processStartEpochMs: EPOCH, prewarmed: false, readyFrame: 1, capacity: 1200, touchedMs: null, interruptedMs: null,
      clocks: { loaded: { hostMs: T0 + 300, epochMs: EPOCH + 300, spreadMs: .001 }, ready: { hostMs: T0 + 2_500, epochMs: EPOCH + 2_500, spreadMs: .001 } },
      drawableIds: presentedMs.map((_, i) => i + 7), submittedMs: presentedMs.map((_, i) => T0 + 2_480 + i * 25), presentedMs,
    },
  };
  change(run, run.launchTrace);
  return run;
}
const near = (actual, expected) => assert.ok(Math.abs(actual - expected) < 1e-6, `${actual} is not ${expected}`);
const steady = n => Array(n).fill(STEP);
const unavailable = (run, reason) => {
  const { reasons } = measure(run);
  assert.equal(reasons.length, 1, reasons.join('; '));
  assert.match(reasons[0], reason);
};

test('a steady launch is stable from its first visible frame, never from a frame before the ready mark', () => {
  const r = measure(launch());
  assert.deepEqual(r.reasons, []);
  near(r.firstVisible, 2_540);
  near(r.firstStable, 2_540);
  assert.deepEqual([r.window.start, r.window.end, r.window.startDrawable, r.window.endDrawable], [1, 61, 8, 68]);
});

test('a long frame starts the window over at the frame after it', () => {
  near(measure(launch([STEP, 300, ...steady(70)])).firstStable, 2_540 + STEP + 300);
  near(measure(launch([...steady(59), 25.001, ...steady(60)])).firstStable, +(2_540 + 59 * STEP + 25.001).toFixed(3));
});

test('25 ms still counts and 60 intervals are needed', () => {
  near(measure(launch([...steady(30), 25, ...steady(29)])).firstStable, 2_540);
  unavailable(launch(steady(59)), /no 60 steady intervals in the 60 frames kept \(export later\)/);
  unavailable(launch(steady(59), (_, t) => { t.capacity = 61; }), /buffer is full/);
});

test('a frame that was never shown, has no report or is out of order is not bridged', () => {
  for (const gap of [0, null]) {
    const p = Array.from({ length: 100 }, (_, i) => 1_000 + i * 12);
    p[20] = gap;
    assert.deepEqual(stableWindow(p, 0), { start: 21, end: 81 });
  }
  const p = Array.from({ length: 100 }, (_, i) => 1_000 + i * 12);
  p[20] = p[19];
  assert.deepEqual(stableWindow(p, 0), { start: 20, end: 80 });
});

test('a first frame that was never shown is not the first visible one', () => {
  const r = measure(launch(steady(80), (_, t) => { t.presentedMs[1] = 0; }));
  near(r.firstVisible, 2_540 + STEP);
  near(r.firstStable, 2_540 + STEP);
});

test('a launch that breaks the protocol is unavailable, with the reason', () => {
  const with_ = change => launch(steady(80), change);
  unavailable(with_(run => { delete run.launchTrace; }), /no launch trace/);
  unavailable(with_((_, t) => { t.prewarmed = true; }), /prewarmed/);
  unavailable(with_((_, t) => { t.processStartEpochMs = null; }), /process start or a clock reading is missing/);
  unavailable(with_((_, t) => { t.clocks.ready = null; }), /process start or a clock reading is missing/);
  unavailable(with_((_, t) => { t.clocks.ready.epochMs += 40; }), /adjusted by 40\.0 ms/);
  unavailable(with_((_, t) => { t.clocks.loaded.spreadMs = 3; }), /interrupted/);
  unavailable(with_((_, t) => { t.readyFrame = null; }), /no frame was submitted after the ready mark/);
  unavailable(with_((_, t) => { t.drawableIds[5] = t.drawableIds[4]; }), /one drawable each/);
  unavailable(with_((_, t) => { t.touchedMs = T0 + 3_000; }), /touched/);
  unavailable(with_((_, t) => { t.interruptedMs = T0 + 3_000; }), /lost focus/);
  unavailable(with_(run => { run.races[0].refresh.mode = 'max-refresh'; }), /not in capped-60/);
  unavailable(with_(run => { run.races[0].start.thermalState = 'fair'; }), /start was not nominal/);
  unavailable(with_(run => { run.thermalChanges.push({ epochMs: EPOCH + 3_000, state: 'fair' }); }), /left nominal/);
  unavailable(with_(run => { run.launches[0].processToSceneReadyMs = 2_600; }), /earlier than the first Update/);
});

test('a touch, a pause or heat after the window does not matter', () => {
  assert.deepEqual(measure(launch(steady(80), (run, t) => {
    t.touchedMs = t.interruptedMs = T0 + 9_000;
    run.thermalChanges.push({ epochMs: EPOCH + 9_000, state: 'fair' });
  })).reasons, []);
});

test('the command reports three launches and refuses a mixed or repeated set', () => {
  const dir = mkdtempSync(join(tmpdir(), 'stable-'));
  try {
    const run = (...launches) => {
      const files = launches.map((l, i) => { const f = join(dir, i + '.json'); writeFileSync(f, JSON.stringify(l)); return f; });
      return spawnSync(process.execPath, [TOOL, ...files], { encoding: 'utf8' });
    };
    // Another start of the process, with the same latencies.
    const later = (seconds, change) => launch(steady(80), (r, t) => {
      t.processStartEpochMs += seconds * 1000; t.clocks.loaded.epochMs += seconds * 1000; t.clocks.ready.epochMs += seconds * 1000;
      r.thermalChanges = []; change?.(r, t);
    });
    let out = run(launch(), later(60), later(120));
    assert.equal(out.status, 0, out.stdout + out.stderr);
    assert.match(out.stdout, /result: 3 of 3 launches measured: 2540\.0 ms, 2540\.0 ms, 2540\.0 ms/);
    out = run(launch(), later(60, (_, t) => { t.prewarmed = true; }));
    assert.equal(out.status, 1);
    assert.match(out.stdout, /result: 1 of 2/);
    assert.equal(run(launch(), launch()).status, 2, 'the same launch twice');
    assert.equal(run(launch(), later(60, r => { r.buildId = 'other'; })).status, 2, 'another build');
    assert.equal(run().status, 2);
  } finally { rmSync(dir, { recursive: true, force: true }); }
});
