// U2.1-G: checks the gate run and its three cold launches against the Q157 limits, at the repository root with Node 24:
//   node unity/Tools/gate-result.mjs GATE.json LAUNCH1.json LAUNCH2.json LAUNCH3.json   (Stats exports, in any order)
// Limits and meanings: docs/plans/pending/unity-u2-delivery.md, "U2.1-G gate". This tool adds none and does not decide the
// gate: the owner does. The app's own hash verdicts are not trusted, each race is compared with its recording in fixtures/.
// Exit code: 0 every limit met, 1 a limit missed, 2 the files are not a valid gate recording (a figure is missing, the run
// is another scene or too short, or the files do not belong together). A race that differs from its recording or has a car
// that did not finish is always 1, also in a recording with other faults, so it cannot be taken for a recording fault.
import { readFileSync } from 'node:fs';
import { basename } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { pathToFileURL } from 'node:url';
import { measure } from './first-stable-frame.mjs';

const MIB = 1024 * 1024, DEVICE = 'iPhone17,2'; // iPhone 16 Pro Max
export const LIMITS = { fps: 59, p95Ms: 18, p99Ms: 20, sustainedMiB: 400, coldLaunchMs: 3000, activeMs: 720_000, launches: 3 };
const RACES = ['easy', 'normal', 'hard'].map(d => `solo-${d}-snowy-tahoe-1l`), CARS = 4;

const isNumber = v => typeof v === 'number' && Number.isFinite(v);
const isLive = race => /^live-simulation-/.test(race?.mode ?? '');
const start = run => Date.parse(run.launches?.[0]?.at) - run.launches?.[0]?.processToSceneReadyMs;

/** The recorded length and final hash of the three Tahoe races. */
export function recordings() {
  return Object.fromEntries(RACES.map(id => {
    const { ticks, hashes } = JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/net/solo-u2/${id}.json.gz`, import.meta.url))));
    return [id, { ticks, hash: hashes.slice(-16) }];
  }));
}

/** `files` is [{ name, run }]. Returns the limits, the invalid reasons, the race failures and what is only reported. */
export function check(files, recorded) {
  const invalid = [], raceFaults = [], limits = [], reported = [];
  const need = (ok, reason) => { if (!ok) invalid.push(reason); return ok; };
  // A missing figure never counts as met: in JavaScript null <= 18 is true.
  const limit = (name, value, met, rule, text = String(value)) => {
    if (need(isNumber(value), `${name}: no figure in the export`)) limits.push({ name, value, rule, text, met: met(value) });
  };
  const result = { invalid, raceFaults, limits, reported };

  for (const { name, run } of files) {
    if (!need(run?.schema === 1 && run.source === 'unity-u1.3' && Array.isArray(run.races), `${name}: not a Stats export`)) return result;
    need(run.launches?.length === 1, `${name}: does not hold exactly one app launch`);
    need(run.device?.machine === DEVICE && run.device.scriptingBackend === 'il2cpp', `${name}: not the iPhone 16 Pro Max app (${run.device?.machine}, ${run.device?.scriptingBackend})`);
  }
  const identity = run => JSON.stringify([run.buildId, run.device?.machine, run.device?.systemVersion]);
  need(new Set(files.map(f => identity(f.run))).size === 1, 'the files come from different builds, devices or iOS versions');
  const starts = files.map(f => start(f.run));
  need(starts.every(isNumber) && new Set(starts).size === files.length, 'two files are from the same app launch, or a launch time is missing');

  const gates = files.filter(f => f.run.races.some(isLive)), launches = files.filter(f => !f.run.races.some(isLive));
  need(launches.length === LIMITS.launches, `${launches.length} cold-launch files without a Live run, ${LIMITS.launches} are needed`);
  if (need(gates.length === 1, `${gates.length} files with a Live run, exactly one is needed`)) checkRun(gates[0].run);

  launches.forEach(({ name, run }, i) => {
    need(run.launchTrace?.prewarmed === false, run.launchTrace ? `${name}: iOS prewarmed the app, so this is not a cold launch` : `${name}: no launch trace, so a prewarmed launch cannot be ruled out`);
    limit(`cold launch ${i + 1}`, run.launches?.[0]?.processToSceneReadyMs, v => v <= LIMITS.coldLaunchMs, `at most ${LIMITS.coldLaunchMs} ms`, `${run.launches?.[0]?.processToSceneReadyMs} ms`);
    const stable = measure(run);
    reported.push(`first stable frame ${i + 1}: ` + (stable.reasons.length ? 'unavailable, ' + stable.reasons.join('; ') : stable.firstStable.toFixed(1) + ' ms') + ` (${name})`);
  });
  return result;

  function checkRun(run) {
    const live = run.races.filter(isLive), race = live[0];
    need(live.length === 1, `the file holds ${live.length} Live runs; the gate is one uninterrupted run`);
    // Every Live run's races are looked at, so that stopping and starting again hides nothing.
    for (const r of live) checkRaces(r.simulation?.results ?? []);
    need(race.mode === `live-simulation-${CARS}` && race.cars === CARS, `the Live run is ${race.mode}, not four cars`);
    need(race.circuitId === 'snowy-tahoe', `the Live run is on ${race.circuitId}, not snowy-tahoe`);
    need(race.choice === 'Medium', `the graphics tier is ${race.choice}, not Medium`);
    need(race.refresh?.mode === 'capped-60' && race.refresh.targetFrameRate === 60, `the refresh mode is ${race.refresh?.mode}, not capped-60`);
    need(race.inProgress === false, 'the Live run was still going: use Export JSON, not the autosave');
    need(race.simulation?.results?.length > 0, 'no race ended in the Live run');
    const readings = [race.start, race.end, ...(run.probes ?? []).filter(p => p.epochMs >= race.start?.epochMs && p.epochMs <= race.end?.epochMs)];
    need(readings.every(p => p?.lowPowerMode === false), 'Low Power Mode was on, or was not reported');

    const p = race.presentation;
    if (need(p?.intervalSource === 'present-to-present', 'the run has no present-to-present data')) {
      need(isNumber(p.activeMs) && p.activeMs >= LIMITS.activeMs, `${(p.activeMs / 1000).toFixed(1)} s of active gameplay, ${LIMITS.activeMs / 1000} s are needed`);
      need(p.truncated === false && p.lostReports === 0, `the display data is incomplete (${p.lostReports} lost reports)`);
      const fps = isNumber(p.intervals) && p.activeMs > 0 ? p.intervals / (p.activeMs / 1000) : null;
      limit('effective FPS', fps, v => v >= LIMITS.fps, `at least ${LIMITS.fps}`, fps?.toFixed(3));
      limit('frame interval p95', p.frameP95Ms, v => v <= LIMITS.p95Ms, `at most ${LIMITS.p95Ms} ms`, `${p.frameP95Ms} ms`);
      limit('frame interval p99', p.frameP99Ms, v => v <= LIMITS.p99Ms, `at most ${LIMITS.p99Ms} ms`, `${p.frameP99Ms} ms`);
      reported.push(`gameplay: ${(p.activeMs / 1000).toFixed(1)} s active, ${p.intervals} intervals, longest ${p.frameMaxMs} ms, ${p.missedFrames} over ${p.missedThresholdMs} ms, ${p.stalls?.length} over 100 ms, ${p.notShown} never shown`);
      if (p.hiddenIntervals > 0) reported.push(`NOTE: the app lost focus during the run (${p.hiddenIntervals} intervals not measured)`);
    }

    const m = race.memory ?? {}, mib = bytes => isNumber(bytes) ? (bytes / MIB).toFixed(1) + ' MiB' : 'n/a';
    limit('sustained footprint', m.sustainedBytes, v => v <= LIMITS.sustainedMiB * MIB, `at most ${LIMITS.sustainedMiB} MiB`, mib(m.sustainedBytes));
    reported.push(`peak footprint: ${mib(m.peakBytes)}`);
    reported.push(`footprint growth, minutes 2-4 to 10-12: ${mib(m.growthBytes)}` + (m.growthFlagged ? ', FLAGGED as a possible leak (over 10 MiB)' : m.growthFlagged === false ? ', not flagged' : ''));
    // The whole launch counts, so a warning just before the run is not lost.
    limit('memory warnings', isNumber(m.memoryWarnings) && Array.isArray(run.memoryWarnings) ? Math.max(m.memoryWarnings, run.memoryWarnings.length) : null, v => v === 0, 'none');

    const states = readings.map(r => r?.thermalState).concat((run.thermalChanges ?? []).filter(c => c.epochMs >= race.start?.epochMs && c.epochMs <= race.end?.epochMs).map(c => c.state));
    const other = [...new Set(states.filter(s => s && s !== 'nominal'))];
    limit('thermal states other than nominal', states.every(Boolean) ? other.length : null, v => v === 0, 'none', other.join(', ') || '0');

    const s = race.simulation;
    if (s) reported.push(`simulation: ${s.results?.length} races, step p95 ${s.stepUs?.p95} us, p99 ${s.stepUs?.p99} us, ${s.droppedMs} ms dropped`);
  }

  function checkRaces(results) {
    let same = 0;
    results.forEach((r, i) => {
      const at = `race ${i + 1} (${r.id})`, expected = recorded[r.id], faults = [];
      if (!need(expected, `${at}: not one of the three recorded Tahoe races`)) return;
      if (!need(r.expectedHash === expected.hash && r.recordedTicks === expected.ticks, `${at}: the app holds another recording than this checkout`)) return;
      if (r.hash !== expected.hash) faults.push(`final hash ${r.hash}, recorded ${expected.hash}`);
      if (r.ticks !== expected.ticks) faults.push(`${r.ticks} ticks, recorded ${expected.ticks}`);
      if (r.match !== true || r.firstMismatchTick != null) faults.push(`a compared hash differs, first at tick ${r.firstMismatchTick}`);
      if (r.finishTimes?.length !== CARS || !r.finishTimes.every(t => isNumber(t) && t > 0)) faults.push(`a car did not finish or has no valid time (${JSON.stringify(r.finishTimes)})`);
      if (faults.length) raceFaults.push(`${at}: ${faults.join('; ')}`);
      else same++;
    });
    limits.push({ name: 'races equal to the recording', value: same, rule: 'all of them', text: `${same} of ${results.length}`, met: same === results.length });
  }
}

/** A race fault outranks an invalid recording, which outranks a missed limit. */
export const verdict = r => r.raceFaults.length ? 1 : r.invalid.length ? 2 : r.limits.every(l => l.met) ? 0 : 1;

function main(names) {
  if (names.length !== 1 + LIMITS.launches) { console.error('usage: gate-result.mjs GATE.json LAUNCH1.json LAUNCH2.json LAUNCH3.json (any order)'); return 2; }
  let files;
  try { files = names.map(name => ({ name: basename(name), run: JSON.parse(readFileSync(name, 'utf8')) })); }
  catch (error) { console.error('result: INVALID, ' + error.message); return 2; }
  const r = check(files, recordings()), code = verdict(r), { buildId, device } = files[0].run ?? {};
  console.log(`build ${buildId}, ${device?.machine}, iOS ${device?.systemVersion}`);
  for (const l of r.limits) console.log(`${l.met ? 'pass' : 'FAIL'}  ${l.name}: ${l.text} (${l.rule})`);
  console.log('\nreported, not gated:');
  for (const line of r.reported) console.log('  ' + line);
  if (r.raceFaults.length || r.invalid.length) console.log('');
  for (const line of r.raceFaults) console.log('DIFFERENT: ' + line);
  for (const line of r.invalid) console.log('INVALID: ' + line);
  const missed = r.limits.filter(l => !l.met).length;
  console.log('\nresult: ' + ['ALL LIMITS MET (the owner decides the gate)', 'LIMIT MISSED', 'INVALID RECORDING'][code]
    + (code === 2 && missed ? ` (and ${missed} limits missed in what was recorded)` : ''));
  return code;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) process.exitCode = main(process.argv.slice(2));
