// U2.0.2: first stable frame of each launch, from the raw launchTrace in the app's Stats export. Node 24, no packages:
//   node unity/Tools/first-stable-frame.mjs LAUNCH1.json [LAUNCH2.json LAUNCH3.json]
// Definition: docs/plans/pending/unity-u2-delivery.md, "First stable frame measurement (U2.0.2)". One export is one launch.
// Reports only; there is no pass threshold. Exit code: 0 every launch measured, 1 a launch is unavailable (the reason is
// printed), 2 a file cannot be read, or the launches do not belong together.
import { readFileSync } from 'node:fs';
import { basename } from 'node:path';
import { pathToFileURL } from 'node:url';

export const INTERVALS = 60, LIMIT_MS = 25;
// The wall clock may drift this much from the display clock between the two readings; more is an adjustment.
const CLOCK_STEP_MS = 5, CLOCK_SPREAD_MS = 1;
const us = ms => Math.round(ms * 1000);

/** The earliest frame at or after `from` followed by 60 intervals of 0 < ms <= 25. Anything missing starts over. */
export function stableWindow(presented, from) {
  let start = -1;
  for (let i = from; i < presented.length; i++) {
    if (!(presented[i] > 0)) { start = -1; continue; }
    const step = start < 0 ? 0 : us(presented[i]) - us(presented[i - 1]);
    if (start < 0 || step <= 0 || step > LIMIT_MS * 1000) start = i;
    else if (i - start === INTERVALS) return { start, end: i };
  }
  return null;
}

export function measure(run) {
  const reasons = [], need = (ok, reason) => { if (!ok) reasons.push(reason); return ok; };
  const t = run.launchTrace, race = run.races?.[0], result = { reasons };
  if (!need(run.schema === 1 && run.source === 'unity-u1.3', 'not a Stats export')) return result;
  if (!need(t, 'the export has no launch trace (older build, or no display times)')) return result;
  need(run.launches?.length === 1, 'the export does not hold exactly one launch');
  need(!t.prewarmed, 'iOS prewarmed the app, so process start is not the start of the launch');
  need(race?.refresh?.mode === 'capped-60' && race.refresh.targetFrameRate === 60, 'the launch was not in capped-60');
  need(race?.start?.thermalState === 'nominal', 'the thermal state at the start was not nominal');

  const { loaded, ready } = t.clocks, { submittedMs: submitted, presentedMs: presented } = t;
  if (!need(t.processStartEpochMs > 0 && loaded && ready, 'the process start or a clock reading is missing')) return result;
  need(loaded.spreadMs <= CLOCK_SPREAD_MS && ready.spreadMs <= CLOCK_SPREAD_MS, 'a clock reading was interrupted');
  const drift = (ready.epochMs - ready.hostMs) - (loaded.epochMs - loaded.hostMs);
  need(Math.abs(drift) <= CLOCK_STEP_MS, `the wall clock was adjusted by ${drift.toFixed(1)} ms during the launch`);
  // Process start on the display clock, through the reading taken closest to it.
  const t0 = loaded.hostMs - (loaded.epochMs - t.processStartEpochMs), since = ms => ms - t0;
  need(t0 <= loaded.hostMs, 'the process start is later than the first clock reading');
  Object.assign(result, { t0, loaded: since(loaded.hostMs), ready: since(ready.hostMs), coldLaunch: run.launches?.[0]?.processToSceneReadyMs });
  need(result.coldLaunch == null || result.ready >= result.coldLaunch - CLOCK_STEP_MS, 'the ready mark is earlier than the first Update');

  const same = submitted.length === presented.length && submitted.length === t.drawableIds.length;
  if (!need(same && new Set(t.drawableIds).size === submitted.length && submitted.every((ms, i) => !i || ms >= submitted[i - 1]),
    'the frames are not one drawable each in submission order')) return result;
  if (!need(t.readyFrame != null && t.readyFrame < submitted.length, 'no frame was submitted after the ready mark')) return result;
  need(submitted[t.readyFrame] >= ready.hostMs, 'the ready frame was submitted before the ready mark');
  const first = presented.findIndex((ms, i) => i >= t.readyFrame && ms > 0);
  if (first >= 0) result.firstVisible = since(presented[first]);
  const window = stableWindow(presented, t.readyFrame);
  if (!need(window, `no ${INTERVALS} steady intervals in the ${submitted.length - t.readyFrame} frames kept`
    + (submitted.length >= t.capacity ? ' (the buffer is full)' : ' (export later)'))) return result;
  const end = presented[window.end], endEpoch = end + loaded.epochMs - loaded.hostMs;
  need(t.touchedMs == null || t.touchedMs > end, 'the screen was touched before the window ended');
  need(t.interruptedMs == null || t.interruptedMs > end, 'the app lost focus before the window ended');
  need((run.thermalChanges ?? []).every(c => c.state === 'nominal' || c.epochMs > endEpoch), 'the thermal state left nominal before the window ended');
  return Object.assign(result, { firstStable: since(presented[window.start]), window: { ...window,
    startDrawable: t.drawableIds[window.start], endDrawable: t.drawableIds[window.end], startMs: presented[window.start], endMs: end } });
}

/** What must be equal for launches to be reported together. */
export const setup = run => ({ build: run.buildId, device: run.device?.machine, ios: run.device?.systemVersion,
  refresh: run.races?.[0]?.refresh?.mode, circuit: run.races?.[0]?.circuitId, cars: run.races?.[0]?.mode, tier: run.races?.[0]?.choice,
  orientation: run.races?.[0]?.orientation, lowPowerMode: run.races?.[0]?.start?.lowPowerMode });

function main(files) {
  if (!files.length) { console.error('usage: first-stable-frame.mjs LAUNCH1.json [LAUNCH2.json LAUNCH3.json]'); return 2; }
  let runs;
  try { runs = files.map(f => JSON.parse(readFileSync(f, 'utf8'))); }
  catch (error) { console.error('INVALID: ' + error.message); return 2; }
  const ms = value => value == null ? 'n/a' : value.toFixed(1) + ' ms', stable = [];
  console.log('setup: ' + JSON.stringify(setup(runs[0])));
  runs.forEach((run, i) => {
    const r = measure(run), w = r.window;
    console.log(`\nlaunch ${i + 1}: ${basename(files[i])}`);
    console.log(`  after process start: first clock reading ${ms(r.loaded)}, first Update ${ms(r.coldLaunch)}, ready mark ${ms(r.ready)}, first visible frame ${ms(r.firstVisible)}`);
    if (w) console.log(`  window: frames ${w.start}-${w.end}, drawables ${w.startDrawable}-${w.endDrawable}, display clock ${w.startMs}-${w.endMs} ms (t0 ${r.t0.toFixed(3)})`);
    if (r.reasons.length) r.reasons.forEach(reason => console.log('  unavailable: ' + reason));
    else stable.push(r.firstStable);
    console.log('  first stable frame: ' + (r.reasons.length ? 'unavailable' : ms(r.firstStable)));
  });
  const starts = runs.map(r => r.launchTrace?.processStartEpochMs).filter(Boolean);
  if (new Set(runs.map(r => JSON.stringify(setup(r)))).size > 1) { console.log('\nINVALID: the launches differ in build, device or settings'); return 2; }
  if (new Set(starts).size < starts.length) { console.log('\nINVALID: two files are from the same launch'); return 2; }
  console.log(`\nresult: ${stable.length} of ${runs.length} launches measured` + (stable.length ? ': ' + stable.map(ms).join(', ') : ''));
  return stable.length === runs.length ? 0 : 1;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) process.exitCode = main(process.argv.slice(2));
