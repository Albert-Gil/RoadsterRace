// NET-02.2a.8: recovery vectors. Run from the repository root with Node 24, --experimental-transform-types and
// --import ./tools/duel-audit/register-source.mjs. Append --write only for intentional regeneration. CI only needs the
// resulting gzip.
//
// Same gate as NET-02.2a.6 and .7 (owner decisions 2026-12-18 D1 A and 2026-12-20): every recorded substep or call must
// match; per-tick hashes stay with the NET-02.2a integration row, because crash detection by stuck ticks, the grid and
// lap crediting live in commitMotion. The isolated Q146 worker runs single-car races and records, with the same encoding
// as vehicle-flight.mjs, every call of these kinds:
//   "i"  an integrate substep that recovers the car (a flight crash, unapproved landing or splash): the whole substep,
//        recovery included. The 18 substeps vehicle-flight.json.gz records with a null digest are among them.
//   "r"  a recover() call made outside integrate: commitMotion's stuck-tick recovery in the races, and direct calls in
//        the probe races (the port exposes CarSimulation.Recover for NET-02.2a's commitMotion).
//   "h"  an integrate substep during a recovery hold (the car is frozen and queued presses are dropped).
//   "p"  the 30 integrate substeps after a hold ends (the ability refill: Thrust and Hop become ready exactly then).
// Each "i" and "r" record names the branch recover took: "hazard" (a drawn hazard at or just ahead of the car: reset
// past it, held for 1 s plus the skipped circuit distance / 20 m/s), "repeat" (a second recovery within 15 m of the
// previous one: reset to the next clear, supported point), "repeat-blocked" (the same search found no clear point) or
// "back" (the last safe position).
//
// Races (a race that records nothing is dropped): the ten corpus-u2 races (from their stored inputs, every tick hash
// must match the corpus); per circuit the NET-02.2a.6 barrier line, a "crash" line (the corpus hazard search's first chord
// whose car is recovered with a hazard penalty; LAX has none within 60 candidates) and the NET-02.2a.7 support-leaving
// line ("fall"), each also with presses mashed around every recovery ("mash"); an "edge" race that calls recover() with
// the route distance set around the first hazards' window (12 m before, to the reset point, one lap on); a "probe"
// race: the practice line with direct recover() calls at 20, 50 and 80 % of the lap, each with presses queued, followed
// by a second call a moment after the hold, then with the previous recovery 14.9, 15 and 15.1 m behind; and the three
// Hop-miss races of vehicle-flight.json.gz that end in a recovery (replayed from its recorded lead). The generator
// proves it covers the 18 .7 stops (same race, tick and substep).
import assert from 'node:assert/strict';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

const CORPUS = new URL('../../fixtures/net/corpus-u2/', import.meta.url);
const FLIGHT = new URL('./vehicle-flight.json.gz', import.meta.url);
const PRIVATE = ['queuedThrust', 'queuedHop', 'lastSafeDistance', 'stuckTicks', 'lastCollisionTick', 'collisionNearbyUntil',
  'progressAnchor', 'invalidFlight', 'lastRecoveryDistance', 'gridPending', 'lapIncidents'];
const RACE_TICKS = 4800;
// First chord (span, start index) of the corpus hazard search that crashes the car, per circuit (see chordLine).
const CRASH = {
  'coastal-launch': [60, 47], 'orbital-launchyard': [40, 77], 'golden-gate': [40, 71], 'santa-monica': [32, 68],
  'canyon-south-rim': [60, 116], 'la-nights': [36, 95], 'snowy-tahoe': [80, 83], 'capitan-yosemite': [124, 398],
  'san-diego-fleet': [44, 422],
};
const DURATION = 7;
const AFTER_HOLD = 0.25; // seconds of recorded "p" substeps after a hold: 30 substeps

const encode = v => typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? (Object.is(v, -0) ? '-0' : String(v)) : v;
const encodeDeep = value => JSON.parse(JSON.stringify(value, (_, v) => encode(v)));
const value = v => v ?? null;
const row = p => [p.x, p.z, p.time, value(p.inputTime), value(p.y), value(p.courseProgress), value(p.sectionId)];

function flatten(object, prefix = '', out = {}) {
  for (const [key, child] of Object.entries(object)) {
    const path = prefix ? prefix + '.' + key : key;
    if (child !== null && typeof child === 'object' && !Array.isArray(child)) flatten(child, path, out);
    else out[path] = child;
  }
  return out;
}
const same = (a, b) => typeof a === 'number' && typeof b === 'number' ? Object.is(a, b) : JSON.stringify(a) === JSON.stringify(b);
const field = path => path.startsWith('state.') ? path.split('.').slice(0, 2).join('.') : path.split('.')[0];
const centroid = points => ({ x: points.reduce((v, p) => v + p.x, 0) / points.length, z: points.reduce((v, p) => v + p.z, 0) / points.length });

export default async function twin({ circuits }) {
  const { RaceSimulation } = await import('../../src/core/simulation.ts');
  const { LocalRace } = await import('../../src/core/local-race.ts');
  const { RULES } = await import('../../src/core/rules.ts');
  const { replayRace, decodeSnapshot, hashSnapshot } = await import('../../tools/duel-audit/net-corpus.ts');
  const { summary, fingerprint } = await import('./drawing-route.mjs');
  const { barrierLine } = await import('./vehicle-ground.mjs');
  const { compileRoute, createPracticeSamples } = await import('../../src/core/route.ts');
  const { barrierContact } = await import('../../src/core/barriers.ts');
  const { cumulative, projectToPolyline } = await import('../../src/core/geometry.ts');
  const { supported } = await import('../../src/core/support.ts');
  const integrate = RaceSimulation.prototype.integrate, recover = RaceSimulation.prototype.recover;
  const hazardAhead = RaceSimulation.prototype.hazardAhead, clearAhead = RaceSimulation.prototype.clearAhead;
  const flight = JSON.parse(gunzipSync(readFileSync(FLIGHT)));
  const races = [], touched = new Set(), kinds = {};
  let current = null, inIntegrate = false, probe = null, lastBranch = null;

  // Which of recover's four branches ran, from the two searches it makes.
  RaceSimulation.prototype.hazardAhead = function (d) {
    const r = hazardAhead.call(this, d);
    probe.hazard = r !== null;
    return r;
  };
  RaceSimulation.prototype.clearAhead = function (from) {
    const r = clearAhead.call(this, from);
    probe.repeat = r === null ? 'none' : 'found';
    return r;
  };
  const branchOf = () => probe.hazard ? 'hazard' : probe.repeat === 'found' ? 'repeat' : probe.repeat === 'none' ? 'repeat-blocked' : 'back';

  // Runs `call` with every read and write of a state or private checkpoint field traced (a write of the value a field
  // already holds counts too: recover resets gridPending and stuckTicks unconditionally) and the press outcomes it settles
  // captured.
  const capture = (self, call) => {
    const before = self.checkpoint(), events = self.events.length, reads = new Set(), target = self.state;
    self.state = new Proxy(target, {
      get: (t, k) => { reads.add('state.' + String(k)); return t[k]; },
      set: (t, k, v) => { reads.add('state.' + String(k)); t[k] = v; return true; },
    });
    const store = {};
    for (const key of PRIVATE) {
      store[key] = self[key];
      Object.defineProperty(self, key, { configurable: true, enumerable: true,
        get: () => { reads.add(key); return store[key]; }, set: v => { reads.add(key); store[key] = v; } });
    }
    const savedOutcomes = self.outcomes;
    self.outcomes = {};
    let returned, settled;
    try {
      returned = call();
    } finally {
      self.state = target;
      for (const key of PRIVATE) Object.defineProperty(self, key, { configurable: true, enumerable: true, writable: true, value: store[key] });
      settled = self.outcomes;
      self.outcomes = Object.assign(savedOutcomes, settled);
    }
    return { before, after: self.checkpoint(), reads, returned, settled, events: self.events.slice(events) };
  };
  const record = (kind, tick, sub, now, c, branch) => {
    const a = flatten(c.before), b = flatten(c.after);
    for (const r of c.reads) touched.add(r);
    for (const [k, v] of Object.entries(b)) if (!(k in a) || !same(a[k], v)) touched.add(field(k));
    for (const k of Object.keys(a)) if (!(k in b)) touched.add(field(k));
    for (const [k, v] of Object.entries(c.after.state)) kinds['state.' + k] ??= v;
    for (const k of PRIVATE) kinds[k] ??= c.after[k];
    current.steps.push({ kind, tick, sub, now, before: a, after: c.after, returned: c.returned, events: c.events,
      outcomes: Object.keys(c.settled).length ? { ...c.settled } : null, branch });
  };

  RaceSimulation.prototype.integrate = function (dt, now) {
    const s = this.state;
    if (!current || s.finished || inIntegrate) return integrate.call(this, dt, now);
    const holding = now < s.recoveringUntil || s.recoveryWaiting;
    const after = !holding && s.recoveringUntil >= 0 && now < s.recoveringUntil + AFTER_HOLD;
    // Only a flight (or a Hop that starts one), a hold or the substeps after a hold can matter here.
    if (!(holding || after || s.movement === 'airborne' || this.queuedHop)) return integrate.call(this, dt, now);
    assert.equal(this.paceLimit, Infinity);
    const recoveries = s.recoveryCount, tick = s.tick;
    const c = capture(this, () => {
      inIntegrate = true;
      try { return integrate.call(this, dt, now); } finally { inIntegrate = false; }
    });
    const recovered = this.state.recoveryCount > recoveries;
    const kind = holding ? 'h' : recovered ? 'i' : after ? 'p' : null;
    if (!kind) return c.returned;
    const sub = Math.round((now - tick * RULES.dt) / dt);
    assert.ok((sub === 0 || sub === 1) && Object.is(now, tick * RULES.dt + sub * dt));
    record(kind, tick, sub, null, c, recovered ? lastBranch : null);
    return c.returned;
  };

  RaceSimulation.prototype.recover = function (now) {
    probe = { hazard: false, repeat: null };
    if (!current || inIntegrate) {
      const result = recover.call(this, now);
      lastBranch = branchOf();
      return result;
    }
    const tick = this.state.tick;
    const c = capture(this, () => recover.call(this, now));
    lastBranch = branchOf();
    record('r', tick, 0, now, c, lastBranch);
    return undefined;
  };

  // A line that leaves physical support (vehicle-flight.mjs supportLine).
  const supportLine = track => {
    if (!track.supports && !track.sections && !track.decks) return null;
    const base = createPracticeSamples(track, 7.15), n = base.length;
    for (let span = 8; span < n / 3; span += 4) for (let i = 2; i + span < n - 2; i += 3) {
      const a = base[i], b = base[i + span];
      const chord = Array.from({ length: span - 1 }, (_, k) => {
        const t = (k + 1) / span;
        return { x: a.x + (b.x - a.x) * t, z: a.z + (b.z - a.z) * t, time: a.time + (b.time - a.time) * t };
      });
      if (chord.every(p => supported(p, track))) continue;
      const samples = [...base.slice(0, i + 1), ...chord, ...base.slice(i + span)];
      const compiled = compileRoute(samples, track);
      if (compiled.ok && compiled.route.hazards?.some(h => h.kind === 'support' && h.to - h.from >= 5)) return samples;
    }
    return null;
  };

  // The corpus recorder's hazard line (tools/duel-audit/net-corpus.ts, hazardCandidates): a practice line with a straight
  // chord of `span` points across an inside corner, from point `i`. CRASH lists, per circuit, the first such line whose
  // route has a barrier hazard of at least 5 m and whose car really crashes there, that is, is recovered with a hazard
  // penalty by commitMotion's stuck-tick rule. The search was run once with native Math (it takes minutes under the twin);
  // the race below asserts that the crash still happens.
  const chordLine = (track, span, i) => {
    const base = createPracticeSamples(track, 7.15), a = base[i], b = base[i + span];
    const chord = Array.from({ length: span - 1 }, (_, k) => {
      const t = (k + 1) / span;
      return { x: a.x + (b.x - a.x) * t, z: a.z + (b.z - a.z) * t, time: a.time + (b.time - a.time) * t };
    });
    return [...base.slice(0, i + 1), ...chord, ...base.slice(i + span)];
  };

  // vehicle-flight.mjs drive, verbatim apart from `mash`: presses Thrust once per flight when ready, repeating each press
  // 30 ticks later. `mash` queues both abilities on every tick from a recovery until 0.1 s after its hold.
  const drive = (track, route, hop, hopThrust = true, mash = false) => {
    const race = new LocalRace([route], track, 1, 0), s = race.racers[0].state;
    let thrusted = -1, repeatThrust = -1, repeatHop = -1;
    while (!race.finished && race.tick < RACE_TICKS) {
      if (mash && s.tick * RULES.dt < s.recoveringUntil + 0.1) { race.pressThrust(0); race.pressHop(0); }
      else {
        if (s.movement === 'airborne' && (hopThrust || s.flightOrigin !== 'hop') && thrusted !== s.flightStartedAt && s.tick * RULES.dt + 1e-8 >= s.thrustReadyAt) {
          race.pressThrust(0);
          thrusted = s.flightStartedAt;
          repeatThrust = race.tick + 30;
        } else if (race.tick === repeatThrust) race.pressThrust(0);
        if (hop?.(s)) { race.pressHop(0); repeatHop = race.tick + 30; }
        else if (race.tick === repeatHop) race.pressHop(0);
      }
      race.step();
    }
    return s;
  };
  // vehicle-flight.mjs obstaclePolicy.
  const obstaclePolicy = (lane, obstacleAt, lead) => {
    const ds = cumulative(lane.branch);
    let armed = true;
    return s => {
      const q = projectToPolyline(s.position, lane.branch, ds);
      if (q.progress > obstacleAt) armed = true;
      if (!armed || s.movement !== 'grounded' || q.distance >= 3 || q.progress < obstacleAt - lead || q.progress > obstacleAt - lead + 4) return false;
      armed = false;
      return true;
    };
  };

  const run = (id, circuit, source, line, play) => {
    const track = circuits.find(c => c.id === circuit).track;
    const compiled = compileRoute(line, track);
    assert.ok(compiled.ok, id);
    current = { id, circuit, source, route: fingerprint(summary(compiled)), hazards: compiled.route.hazards?.length ?? 0, steps: [] };
    if (source !== 'corpus') current.line = line.map(row);
    const state = play(track, compiled.route);
    if (state) current.result = { finished: state.finished, hops: state.hopCount, thrusts: state.thrustCount, recoveries: state.recoveryCount };
    const race = current;
    current = null;
    if (race.steps.length) races.push(race);
    const tally = {};
    for (const st of race.steps) tally[st.kind + (st.branch ? ':' + st.branch : '')] = (tally[st.kind + (st.branch ? ':' + st.branch : '')] ?? 0) + 1;
    console.error(race.id, race.steps.length, race.result ?? '', JSON.stringify(tally));
    return race;
  };

  // A race that recovers directly: at 20, 50 and 80 % of the lap, with Thrust and Hop queued, then again a moment
  // after the hold (within 15 m of the first, so the second-recovery rule applies).
  const probes = (track, route) => {
    const race = new LocalRace([route], track, 1, 0), car = race.racers[0], s = car.state;
    const mash = () => { if (s.tick * RULES.dt < s.recoveringUntil + 0.1) { race.pressThrust(0); race.pressHop(0); } };
    const until = limit => { while (!race.finished && s.tick * RULES.dt < limit) { mash(); race.step(); } };
    for (const fraction of [0.2, 0.5, 0.8]) {
      while (!race.finished && s.distance < fraction * route.length) { mash(); race.step(); }
      if (race.finished) break;
      race.pressThrust(0);
      race.pressHop(0);
      car.recover(s.tick * RULES.dt);
      until(s.recoveringUntil + 0.7);
      race.pressHop(0);
      car.recover(s.tick * RULES.dt);
      until(s.recoveringUntil + 0.5);
    }
    // The second-recovery window (RULES.repeatRecoveryWindow, 15 m): the previous recovery 14.9, 15 and 15.1 m behind.
    for (const gap of [14.9, 15, 15.1]) {
      car.lastRecoveryDistance = s.distance - gap;
      car.recover(s.tick * RULES.dt);
      race.step();
    }
    return s;
  };

  // The hazard window (RULES.hazardApproach, 12 m before a hazard, to its reset point): recover() called with the car's
  // route distance set 0.5 m outside and inside the approach, in the middle, at the reset point, 0.01 m beyond it and one
  // lap later, for the first two hazards of the route. The previous recovery is forgotten each time, so a miss takes the
  // "back" branch.
  const edges = (track, route) => {
    const race = new LocalRace([route], track, 1, 0), car = race.racers[0], s = car.state, length = route.length;
    race.step();
    for (const h of route.hazards.slice(0, 2)) {
      for (const d of [h.from - 12.5, h.from - 11.5, (h.from + h.to) / 2, h.to, h.to + 0.01, h.from + length + 1]) {
        if (d < 0) continue;
        s.distance = d;
        car.lastRecoveryDistance = -Infinity;
        car.recover(s.tick * RULES.dt);
        race.step();
      }
    }
    return s;
  };

  try {
    for (const file of readdirSync(CORPUS).filter(f => f.endsWith('-1p-1l.json.gz')).sort()) {
      const recorded = decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS)))));
      assert.equal(recorded.lines.length, 1);
      run(recorded.id, recorded.circuit, 'corpus', recorded.lines[0], () => assert.equal(replayRace(recorded), null, recorded.id + ' corpus replay'));
    }
    for (const { id: circuit, track } of circuits) {
      const barrier = barrierLine(track, createPracticeSamples, compileRoute, barrierContact);
      if (barrier) {
        run(circuit + '-barrier', circuit, 'barrier', barrier, (t, route) => {
          const r = new LocalRace([route], t, 1, 0);
          while (!r.finished && r.tick < RACE_TICKS) r.step();
          return r.racers[0].state;
        });
        run(circuit + '-barrier-mash', circuit, 'barrier', barrier, (t, route) => drive(t, route, null, true, true));
      }
      const chord = CRASH[circuit];
      const crash = chord && chordLine(track, ...chord);
      if (crash) {
        const race = run(circuit + '-crash', circuit, 'crash', crash, (t, route) => {
          const r = new LocalRace([route], t, 1, 0);
          while (!r.finished && r.tick < RACE_TICKS) r.step();
          return r.racers[0].state;
        });
        assert.ok(race.steps.some(st => st.branch === 'hazard'), circuit + ' crash line no longer crashes');
        run(circuit + '-crash-mash', circuit, 'crash', crash, (t, route) => drive(t, route, null, true, true));
      }
      const fall = supportLine(track);
      if (fall) {
        run(circuit + '-fall', circuit, 'fall', fall, (t, route) => drive(t, route));
        run(circuit + '-fall-mash', circuit, 'fall', fall, (t, route) => drive(t, route, null, true, true));
      }
      const edgeLine = crash ?? fall ?? barrier;
      if (edgeLine) run(circuit + '-edge', circuit, 'edge', edgeLine, edges);
      run(circuit + '-probe', circuit, 'probe', createPracticeSamples(track, DURATION), probes);
    }
    // The Hop-miss races of vehicle-flight.json.gz that end in a recovery, replayed with their recorded lead.
    for (const old of flight.races.filter(r => r.source === 'hopmiss' && r.steps.some(st => st[3] === null))) {
      const { track } = circuits.find(c => c.id === old.circuit);
      const lane = track.hopShortcuts.find(l => old.id === old.circuit + '-hopmiss-' + l.id);
      assert.ok(lane?.obstacleId, old.id);
      const obstacle = track.barriers.find(b => b.id === lane.obstacleId);
      const obstacleAt = projectToPolyline(centroid(obstacle.footprint), lane.branch, cumulative(lane.branch)).progress;
      run(old.id, old.circuit, 'hopmiss', createPracticeSamples(track, DURATION, lane.id),
        (t, route) => drive(t, route, obstaclePolicy(lane, obstacleAt, old.lead), old.hopThrust));
    }
  } finally {
    RaceSimulation.prototype.integrate = integrate;
    RaceSimulation.prototype.recover = recover;
    RaceSimulation.prototype.hazardAhead = hazardAhead;
    RaceSimulation.prototype.clearAhead = clearAhead;
  }

  // Every substep vehicle-flight.json.gz records with a null digest (a recovery the .7 port stopped at) is an "i" record here.
  const stops = flight.races.flatMap(r => r.steps.filter(st => st[3] === null).map(st => [r.id, st[0], st[1]]));
  assert.equal(stops.length, 18);
  for (const [id, tick, sub] of stops) {
    const race = races.find(r => r.id === id);
    assert.ok(race?.steps.some(st => st.kind === 'i' && st.tick === tick && st.sub === sub), `.7 recovery ${id} ${tick}/${sub} not covered`);
  }

  const excluded = Object.fromEntries(Object.keys(kinds).filter(k => !touched.has(k)).sort().map(k => {
    const v = kinds[k];
    return [k, typeof v === 'number' ? 0 : typeof v === 'boolean' ? false : Array.isArray(v) ? [] :
      v !== null && typeof v === 'object' ? Object.fromEntries(Object.keys(v).map(key => [key, 0])) : null];
  }));
  const kept = path => !(field(path) in excluded);
  const mask = checkpoint => {
    const copy = structuredClone(checkpoint);
    for (const [k, v] of Object.entries(excluded)) {
      if (k.startsWith('state.')) copy.state[k.slice(6)] = structuredClone(v); else copy[k] = structuredClone(v);
    }
    return copy;
  };
  const output = races.map(race => {
    let last = {};
    const steps = race.steps.map(step => {
      const input = {};
      for (const [k, v] of Object.entries(step.before)) if (kept(k) && (!(k in last) || !same(last[k], v))) input[k] = v === undefined ? null : Array.isArray(v) ? v.map(encode) : encode(v);
      for (const k of Object.keys(last)) if (kept(k) && !(k in step.before)) input[k] = null;
      const lastImpact = [];
      if (step.returned?.courseProgress !== undefined) lastImpact.push(['returned.courseProgress', step.returned.courseProgress]);
      if (step.returned?.y !== undefined) lastImpact.push(['returned.y', step.returned.y]);
      const digest = hashSnapshot({ tick: step.tick * 2 + step.sub, contacts: { count: 0, lastImpact, lastScrape: [], ghostPairs: null }, cars: [mask(step.after)] });
      last = flatten(step.after);
      const rec = [step.kind, step.tick, step.sub, step.now, input, digest, step.events.length ? encodeDeep(step.events) : null, step.outcomes, step.branch];
      while (rec.length > 6 && rec.at(-1) === null) rec.pop();
      return rec;
    });
    return { id: race.id, circuit: race.circuit, source: race.source, route: race.route, hazards: race.hazards,
      ...(race.line ? { line: race.line } : {}), ...(race.result ? { result: race.result } : {}), steps };
  });
  return { excluded: encodeDeep(excluded), races: output };
}

const tallyText = list => Object.entries(list.reduce((m, k) => (m[k] = (m[k] ?? 0) + 1, m), {}))
  .sort(([a], [b]) => a < b ? -1 : a > b ? 1 : 0).map(([k, n]) => k + ' ' + n).join(', ');
export function coverage(races) {
  const steps = races.flatMap(r => r.steps);
  return {
    races: races.length, steps: steps.length,
    kinds: tallyText(steps.map(s => s[0])),
    branches: tallyText(steps.filter(s => s[8]).map(s => s[0] + ':' + s[8])),
    events: tallyText(steps.flatMap(s => s[6] ?? []).map(e => e.type)),
    outcomes: tallyText(steps.flatMap(s => Object.entries(s[7] ?? {}).map(([k, v]) => k + ':' + v))),
    hazardRaces: races.filter(r => r.hazards > 0).map(r => r.id).join(', '),
    recoveryCircuits: [...new Set(races.filter(r => r.steps.some(s => s[8])).map(r => r.circuit))].sort().join(', '),
  };
}

// The cases the vectors exercise, observed from the recorded calls, are pinned before writing or comparing, so a
// regeneration that loses or changes one fails here until these values are updated on purpose. VehicleRecoveryTests pins
// the same totals from the C# port's own branches.
const COVERAGE = {
  races: 55,
  steps: 21929,
  kinds:
    'h 18639, i 33, p 3091, r 166',
  branches:
    'i:back 11, i:hazard 20, i:repeat 2, r:back 75, r:hazard 51, r:repeat 40',
  events:
    'collision 15, hop 74, recovery 199, splash 18, thrust 73',
  outcomes:
    'hop:fired 74, hop:recharging 371, hop:unavailable 6154, thrust:fired 73, thrust:recharging 371, ' +
    'thrust:unavailable 6130',
  hazardRaces:
    'coastal-launch-crash, coastal-launch-crash-mash, coastal-launch-edge, orbital-launchyard-crash, ' +
    'orbital-launchyard-crash-mash, orbital-launchyard-edge, golden-gate-crash, ' +
    'golden-gate-crash-mash, golden-gate-edge, santa-monica-crash, santa-monica-crash-mash, ' +
    'santa-monica-edge, canyon-south-rim-barrier, canyon-south-rim-barrier-mash, ' +
    'canyon-south-rim-crash, canyon-south-rim-crash-mash, canyon-south-rim-fall, ' +
    'canyon-south-rim-fall-mash, canyon-south-rim-edge, la-nights-crash, la-nights-crash-mash, ' +
    'la-nights-fall, la-nights-fall-mash, la-nights-edge, snowy-tahoe-crash, snowy-tahoe-edge, ' +
    'capitan-yosemite-crash, capitan-yosemite-crash-mash, capitan-yosemite-edge, ' +
    'san-diego-fleet-crash, san-diego-fleet-crash-mash, san-diego-fleet-fall, ' +
    'san-diego-fleet-fall-mash, san-diego-fleet-edge, lax-fall, lax-fall-mash, lax-edge',
  recoveryCircuits:
    'canyon-south-rim, capitan-yosemite, coastal-launch, golden-gate, la-nights, lax, ' +
    'orbital-launchyard, san-diego-fleet, santa-monica, snowy-tahoe',
};

if (isMainThread) {
  const { result } = await runDeterministicTask(new URL(import.meta.url));
  const json = JSON.stringify({ version: 1, rules: 22, compiler: 21, ...result });
  const path = new URL('./vehicle-recovery.json.gz', import.meta.url);
  const found = coverage(result.races);
  assert.deepEqual(found, COVERAGE, 'Recovery vector coverage changed');
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale recovery vectors');
  console.log({ bytes: json.length, ...found, perRace: Object.fromEntries(result.races.map(r => [r.id, r.steps.length])), excluded: Object.keys(result.excluded) });
}
