// U2.1-G: checks the gate run and its three cold launches against the Q157 limits, at the repository root with Node 24:
//   node unity/Tools/gate-result.mjs --build unity-0.1.0-95cb5762 GATE.json LAUNCH1.json LAUNCH2.json LAUNCH3.json
// The files are Stats exports, in any order. --build is the full ID of the named gate build; a file from another build is refused.
// Limits and meanings: docs/plans/pending/unity-u2-delivery.md, "U2.1-G gate". This tool adds none and does not decide the
// gate: the owner does. The app's own hash verdicts are not trusted, each race is compared with its recording in fixtures/.
// Each file is judged on its own (Q217 A), so a fault in one never hides a limit that another one missed.
// Exit code: 0 every limit met, 1 a limit missed in a valid file, 2 a file is not a valid recording (wrong setup, a figure or a
// race is missing, or the files do not belong together) and no valid file missed a limit. A race that differs from its
// recording or has a car that did not finish is always 1, also in an invalid file, so it cannot be taken for a recording fault.
// Known limit: the app compares its state at tick 0, every 60th tick and the final tick, so nothing here proves every tick.
import { readFileSync } from 'node:fs';
import { basename } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { parseArgs } from 'node:util';
import { pathToFileURL } from 'node:url';
import { measure } from './first-stable-frame.mjs';

const MIB = 1024 * 1024, DEVICE = 'iPhone17,2'; // iPhone 16 Pro Max
export const LIMITS = { fps: 59, p95Ms: 18, p99Ms: 20, sustainedMiB: 400, coldLaunchMs: 3000, activeMs: 720_000, launches: 3 };
/** The app runs these in this order, again and again, from the first one. */
const RACES = ['easy', 'normal', 'hard'].map(d => `solo-${d}-snowy-tahoe-1l`), CARS = 4, HASH_EVERY = 60;
const BUILD = /^unity-\d+\.\d+\.\d+-[0-9a-f]{8}$/;

const isNumber = v => typeof v === 'number' && Number.isFinite(v);
const isCount = v => Number.isInteger(v) && v >= 0;
const isLive = race => /^live-simulation-/.test(race?.mode ?? '');
const start = run => Date.parse(run.launches?.[0]?.at) - run.launches?.[0]?.processToSceneReadyMs;

/** The recorded length and final hash of the three Tahoe races, and how many hashes the app compares in each. */
export function recordings() {
  return Object.fromEntries(RACES.map(id => {
    const { ticks, hashes } = JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/net/solo-u2/${id}.json.gz`, import.meta.url))));
    return [id, { ticks, hash: hashes.slice(-16), compared: Math.floor(ticks / HASH_EVERY) + 1 + (ticks % HASH_EVERY ? 1 : 0) }];
  }));
}

/**
 * `files` is [{ name, run }], or [{ name, error }] for one that cannot be read; `build` is the full ID of the gate build.
 * Returns the files with their own invalid reasons, limits and race faults, the same three over all files, and what is only reported.
 */
export function check(files, recorded, build) {
  const judged = files.map(f => ({ ...f, gate: false, invalid: [], limits: [], raceFaults: [] })), together = [], reported = [];
  for (const file of judged) guard(file, () => identify(file));

  const known = judged.filter(f => f.known), gates = known.filter(f => f.gate), launches = known.filter(f => !f.gate);
  // A file that cannot be used has its own reason; which kind is missing is only certain without one.
  if (known.length === judged.length) {
    if (gates.length !== 1) together.push(`${gates.length} files with a Live run, exactly one is needed`);
    if (launches.length !== LIMITS.launches) together.push(`${launches.length} cold-launch files without a Live run, ${LIMITS.launches} are needed`);
  }
  // The gate run comes first, so that a launch is the file to record again and the long run stands.
  const seen = [];
  for (const file of [...gates, ...launches]) {
    const same = seen.find(f => start(f.run) === start(file.run));
    if (same) file.invalid.push(`from the same app launch as ${same.name}`);
    const ios = file.run.device?.systemVersion, first = seen[0]?.run.device?.systemVersion;
    if (seen.length && ios !== first) file.invalid.push(`recorded on iOS ${ios}, ${seen[0].name} on iOS ${first}`);
    seen.push(file);
  }
  for (const file of gates) guard(file, () => checkGate(file));
  launches.forEach((file, i) => guard(file, () => checkLaunch(file, i + 1)));

  return { files: judged, together, reported, limits: judged.flatMap(f => f.limits),
    invalid: [...judged.flatMap(f => f.invalid.map(reason => `${f.name}: ${reason}`)), ...together],
    raceFaults: judged.flatMap(f => f.raceFaults.map(fault => `${f.name}: ${fault}`)) };

  /** A damaged file is that file's fault and never ends the check of the others. */
  function guard(file, step) {
    try { step(); } catch (error) { file.invalid.push(`damaged, ${error.message}`); }
  }
  function need(file, ok, reason) { if (!ok) file.invalid.push(reason); return ok; }
  // A missing figure never counts as met: in JavaScript null <= 18 is true.
  function limit(file, name, value, met, rule, text = String(value)) {
    if (need(file, isNumber(value), `${name}: no figure in the export`)) file.limits.push({ name, value, rule, text, met: met(value) });
  }

  function identify(file) {
    const { run, error } = file;
    if (!need(file, !error, `cannot be read, ${error}`)) return;
    if (!need(file, run?.schema === 1 && run.source === 'unity-u1.3' && Array.isArray(run.races), 'not a Stats export')) return;
    file.known = true;
    file.gate = run.races.some(isLive);
    need(file, run.device?.machine === DEVICE && run.device.scriptingBackend === 'il2cpp', `not the iPhone 16 Pro Max app (${run.device?.machine}, ${run.device?.scriptingBackend})`);
    need(file, run.device?.systemVersion, 'no iOS version');
    need(file, typeof run.buildId === 'string' && run.buildId === build, `from build ${run.buildId ?? '(no build ID)'}, not ${build}`);
    if (!need(file, run.launches?.length === 1, 'does not hold exactly one app launch')) return;
    const { at, processToSceneReadyMs: ms } = run.launches[0];
    need(file, isNumber(ms) && ms > 0 && isNumber(Date.parse(at)), `an impossible launch time (${ms} ms, at ${at})`);
  }

  function checkLaunch(file, n) {
    const { name, run } = file, ms = run.launches?.[0]?.processToSceneReadyMs, race = run.races[0], state = race?.start?.thermalState;
    // Q221 A: only a setup that was wrong from the start makes a launch invalid. Otherwise its launch time counts (but see clock below).
    need(file, run.launchTrace?.prewarmed === false, run.launchTrace ? 'iOS prewarmed the app, so this is not a cold launch' : 'no launch trace, so a prewarmed launch cannot be ruled out');
    need(file, race?.refresh?.mode === 'capped-60' && race.refresh.targetFrameRate === 60, `the refresh mode is ${race?.refresh?.mode}, not capped-60`);
    need(file, state === 'nominal', `the thermal state at the start was ${state ?? 'not reported'}, not nominal`);
    if (isNumber(ms) && ms > 0) limit(file, `cold launch ${n}`, ms, v => v <= LIMITS.coldLaunchMs, `at most ${LIMITS.coldLaunchMs} ms`, `${ms} ms`);
    const stable = measure(run), clock = stable.reasons.find(r => /wall clock was adjusted/.test(r));
    reported.push(`first stable frame ${n}: ` + (stable.reasons.length ? 'unavailable, ' + stable.reasons.join('; ') : stable.firstStable.toFixed(1) + ' ms') + ` (${name})`);
    if (clock) {
      // Q223 A: the launch time is a wall-clock difference, so an adjustment may be in it. It counts unless that could change the result.
      const { loaded, ready } = run.launchTrace.clocks, other = ms - ((ready.epochMs - ready.hostMs) - (loaded.epochMs - loaded.hostMs));
      const [low, high] = [ms, other].sort((a, b) => a - b), took = `took between ${low.toFixed(0)} and ${high.toFixed(0)} ms`;
      reported.push(`NOTE: ${clock}, so cold launch ${n} ${took} (${name})`);
      need(file, high <= LIMITS.coldLaunchMs || low > LIMITS.coldLaunchMs, `${clock}, so it ${took}, on both sides of ${LIMITS.coldLaunchMs} ms`);
    }
    reportWindow(race, `cold launch ${n}`);
  }

  function reportWindow(race, what) {
    if (race?.frames?.resized) reported.push(`NOTE: the window changed size or was turned during ${what}`);
  }

  function checkGate(file) {
    const { run } = file, live = run.races.filter(isLive), race = live[0];
    const single = need(file, live.length === 1, `holds ${live.length} Live runs; the gate is one uninterrupted run`);
    // Every Live run's races are looked at, so that stopping and starting again hides nothing.
    for (const r of live) checkRaces(file, r.simulation?.results ?? []);
    if (single) checkSequence(file, race.simulation);
    need(file, race.mode === `live-simulation-${CARS}` && race.cars === CARS, `the Live run is ${race.mode}, not four cars`);
    need(file, race.circuitId === 'snowy-tahoe', `the Live run is on ${race.circuitId}, not snowy-tahoe`);
    need(file, race.choice === 'Medium', `the graphics tier is ${race.choice}, not Medium`);
    need(file, race.orientation === 'portrait', `the Live run is in ${race.orientation}, not portrait`);
    need(file, race.refresh?.mode === 'capped-60' && race.refresh.targetFrameRate === 60, `the refresh mode is ${race.refresh?.mode}, not capped-60`);
    need(file, race.inProgress === false, 'the Live run was still going: use Export JSON, not the autosave');
    const readings = [race.start, race.end, ...(run.probes ?? []).filter(p => p.epochMs >= race.start?.epochMs && p.epochMs <= race.end?.epochMs)];
    need(file, readings.every(p => p?.lowPowerMode === false), 'Low Power Mode was on, or was not reported');

    const p = race.presentation;
    if (need(file, p?.intervalSource === 'present-to-present', 'the run has no present-to-present data')) {
      need(file, isNumber(p.activeMs) && p.activeMs >= LIMITS.activeMs, `${(p.activeMs / 1000).toFixed(1)} s of active gameplay, ${LIMITS.activeMs / 1000} s are needed`);
      need(file, p.truncated === false && p.lostReports === 0, `the display data is incomplete (${p.lostReports} lost reports)`);
      const fps = isNumber(p.intervals) && p.activeMs > 0 ? p.intervals / (p.activeMs / 1000) : null;
      limit(file, 'effective FPS', fps, v => v >= LIMITS.fps, `at least ${LIMITS.fps}`, fps?.toFixed(3));
      limit(file, 'frame interval p95', p.frameP95Ms, v => v <= LIMITS.p95Ms, `at most ${LIMITS.p95Ms} ms`, `${p.frameP95Ms} ms`);
      limit(file, 'frame interval p99', p.frameP99Ms, v => v <= LIMITS.p99Ms, `at most ${LIMITS.p99Ms} ms`, `${p.frameP99Ms} ms`);
      reported.push(`gameplay: ${(p.activeMs / 1000).toFixed(1)} s active, ${p.intervals} intervals, longest ${p.frameMaxMs} ms, ${p.missedFrames} over ${p.missedThresholdMs} ms, ${p.stalls?.length} over 100 ms, ${p.notShown} never shown`);
      if (p.hiddenIntervals > 0) reported.push(`NOTE: the app lost focus during the run (${p.hiddenIntervals} intervals not measured)`);
      if (p.outOfOrder > 0) reported.push(`NOTE: ${p.outOfOrder} display times were not later than the one before (not measured)`);
    }
    reportWindow(race, 'the Live run');

    const m = race.memory ?? {}, mib = bytes => isNumber(bytes) ? (bytes / MIB).toFixed(1) + ' MiB' : 'n/a';
    limit(file, 'sustained footprint', m.sustainedBytes, v => v <= LIMITS.sustainedMiB * MIB, `at most ${LIMITS.sustainedMiB} MiB`, mib(m.sustainedBytes));
    reported.push(`peak footprint: ${mib(m.peakBytes)}`);
    reported.push(`footprint growth, minutes 2-4 to 10-12: ${mib(m.growthBytes)}` + (m.growthFlagged ? ', FLAGGED as a possible leak (over 10 MiB)' : m.growthFlagged === false ? ', not flagged' : ''));
    // The whole launch counts, so a warning just before the run is not lost.
    limit(file, 'memory warnings', isNumber(m.memoryWarnings) && Array.isArray(run.memoryWarnings) ? Math.max(m.memoryWarnings, run.memoryWarnings.length) : null, v => v === 0, 'none');

    const states = readings.map(r => r?.thermalState).concat((run.thermalChanges ?? []).filter(c => c.epochMs >= race.start?.epochMs && c.epochMs <= race.end?.epochMs).map(c => c.state));
    const other = [...new Set(states.filter(s => s && s !== 'nominal'))];
    limit(file, 'thermal states other than nominal', states.every(Boolean) ? other.length : null, v => v === 0, 'none', other.join(', ') || '0');

    const s = race.simulation;
    if (s) reported.push(`simulation: ${s.results?.length} races, ${s.ticks} ticks, ${s.results?.reduce((n, r) => n + r.hashesCompared, 0)} compared hashes, step p95 ${s.stepUs?.p95} us, p99 ${s.stepUs?.p99} us, ${s.droppedMs} ms dropped`);
  }

  /** Each race against its recording: a real difference is a fault of the app, a missing figure one of the recording. */
  function checkRaces(file, results) {
    let same = 0, different = 0;
    results.forEach((r, i) => {
      const at = `race ${i + 1} (${r.id})`, expected = recorded[r.id], faults = [];
      if (!need(file, expected, `${at}: not one of the three recorded Tahoe races`)) return;
      if (!need(file, r.expectedHash === expected.hash && r.recordedTicks === expected.ticks, `${at}: the app holds another recording than this checkout`)) return;
      if (!need(file, r.hash && isCount(r.ticks), `${at}: no final hash or no length in the export`)) return;
      if (r.hash !== expected.hash) faults.push(`final hash ${r.hash}, recorded ${expected.hash}`);
      if (r.ticks !== expected.ticks) faults.push(`${r.ticks} ticks, recorded ${expected.ticks}`);
      if (r.firstMismatchTick != null) faults.push(`a compared hash differs, first at tick ${r.firstMismatchTick}`);
      else if (r.match !== true && r.hashesCompared === expected.compared) faults.push('the app reports a difference');
      if (r.finishTimes?.length !== CARS || !r.finishTimes.every(t => isNumber(t) && t > 0)) faults.push(`a car did not finish or has no valid time (${JSON.stringify(r.finishTimes)})`);
      if (faults.length) { different++; file.raceFaults.push(`${at}: ${faults.join('; ')}`); }
      // The app also says match: false when it compared too few, without a tick that differed. That is missing evidence.
      else if (need(file, r.hashesCompared === expected.compared, `${at}: ${r.hashesCompared} of ${expected.compared} hashes compared`)) same++;
    });
    // Like any other missing figure: a race that could not be judged is an invalid reason, never a pass.
    if (different || same === results.length && same) file.limits.push({ name: 'races equal to the recording', value: same, rule: 'all of them', text: `${same} of ${results.length}`, met: !different });
  }

  /** No race may be missing: the finished ones follow the app's order and add up to the simulated ticks. */
  function checkSequence(file, simulation) {
    const results = simulation?.results ?? [];
    if (!need(file, results.length > 0, 'no race ended in the Live run')) return;
    let due = 0;
    results.forEach((r, i) => {
      if (!RACES.includes(r.id)) return;
      need(file, r.id === RACES[due % RACES.length], `race ${i + 1} is ${r.id}, but ${RACES[due % RACES.length]} was due: a race is missing or repeated`);
      due = RACES.indexOf(r.id) + 1;
    });
    if (!need(file, isCount(simulation.ticks), 'no number of simulated ticks in the export') || !results.every(r => isCount(r.ticks))) return;
    const left = simulation.ticks - results.reduce((sum, r) => sum + r.ticks, 0), next = RACES[due % RACES.length], length = recorded[next].ticks;
    // A race that ran its whole length has ended and is listed, so only a shorter rest can be a race still going.
    if (left > 0 && left < length) reported.push(`unfinished race at the end: ${left} of ${length} ticks of ${next}, not compared`);
    else need(file, left === 0, left < 0 ? `the listed races have ${-left} more ticks than were simulated: a race is repeated`
      : `${left} simulated ticks are in no listed race: a race is missing, or one ran past its recorded length`);
  }
}

/** A race fault outranks everything, then a limit missed in a valid file, then an invalid recording. */
export const verdict = r => r.raceFaults.length || r.files.some(f => !f.invalid.length && f.limits.some(l => !l.met)) ? 1 : r.invalid.length ? 2 : 0;

const USAGE = 'usage: gate-result.mjs --build unity-<version>-<8 characters> GATE.json LAUNCH1.json LAUNCH2.json LAUNCH3.json (files in any order)';

function main(args) {
  let build, names;
  try { ({ values: { build }, positionals: names } = parseArgs({ args, options: { build: { type: 'string' } }, allowPositionals: true })); }
  catch (error) { console.error(`${error.message}\n${USAGE}`); return 2; }
  if (!BUILD.test(build ?? '')) { console.error(`--build needs the full ID the app exports, such as unity-0.1.0-95cb5762, not ${build ?? 'nothing'}\n${USAGE}`); return 2; }
  if (names.length !== 1 + LIMITS.launches) { console.error(USAGE); return 2; }
  const files = names.map(path => {
    const name = basename(path);
    try { return { name, run: JSON.parse(readFileSync(path, 'utf8')) }; } catch (error) { return { name, error: error.message }; }
  });
  const r = check(files, recordings(), build), code = verdict(r), valid = f => !f.invalid.length;
  console.log(`build ${build}`);
  for (const f of r.files) {
    console.log(`\n${f.name}: ${f.gate ? 'gate run' : f.known ? 'cold launch' : 'not usable'}, ${f.run?.device?.machine ?? 'no device'}, iOS ${f.run?.device?.systemVersion ?? 'unknown'}${valid(f) ? '' : ', NOT VALID'}`);
    for (const l of f.limits) console.log(`  ${l.met ? 'pass' : 'FAIL'}  ${l.name}: ${l.text} (${l.rule})`);
  }
  console.log('\nreported, not gated:');
  for (const line of r.reported) console.log('  ' + line);
  if (r.raceFaults.length || r.invalid.length) console.log('');
  for (const line of r.raceFaults) console.log('DIFFERENT: ' + line);
  for (const line of r.invalid) console.log('INVALID: ' + line);
  // Q217 A: every valid result stands and only the invalid file is replaced. A race fault is a result, never a reason to repeat.
  for (const f of r.files.filter(f => !valid(f))) console.log(f.raceFaults.length ? `do not repeat: ${f.name} holds a race that differs`
    : f.gate ? `ask the agent before repeating anything: ${f.name} is the gate run` : f.known ? `record again: ${f.name}, only this cold launch, on build ${build} and the same iOS version`
    : `ask the agent: ${f.name} cannot be used, so save it from the phone again first`);
  const missed = r.files.filter(f => !valid(f)).flatMap(f => f.limits).filter(l => !l.met).length, bad = r.files.filter(f => !valid(f)).length;
  console.log('\nresult: ' + ['ALL LIMITS MET (the owner decides the gate)', 'LIMIT MISSED', 'INVALID RECORDING'][code]
    + (code === 1 && bad ? ` (and ${bad} of the files not valid)` : '') + (code === 2 && missed ? ` (and ${missed} limits missed in what was recorded)` : ''));
  return code;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) process.exitCode = main(process.argv.slice(2));
