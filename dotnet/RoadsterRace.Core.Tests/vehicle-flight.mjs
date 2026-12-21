// NET-02.2a.7: Hop, Thrust, flight, gravity and authored-jump vectors. Run from the repository root with Node 24,
// --experimental-transform-types and --import ./tools/duel-audit/register-source.mjs.
// Append --write only for intentional regeneration. CI only needs the resulting gzip.
//
// Owner decision 2026-12-20: the .7 gate checks every substep, as NET-02.2a.6 did (D1 A); per-tick hashes stay with the
// NET-02.2a integration row. The isolated Q146 worker runs single-car races and records car substeps:
//   - "corpus": the ten corpus-u2 races from their stored inputs (every tick hash must match the corpus). Only the
//     substeps that vehicle-ground.json.gz leaves out are recorded: a queued press, a Thrust burn, flight, or a launch
//     or fall during the call.
//   - "jump" and "hop": one line through each authored jump branch (and the San Diego Fleet main line with its four deck
//     crossings) and one line through each Hop lane. Every substep is recorded. A Hop lane race presses Hop at a
//     searched distance before the lane's obstacle (or before the Fleet support ramp) so the Hop clears it: every Hop
//     flight takes off before the obstacle, never touches a barrier, has the obstacle permitted and lands in the lane
//     beyond it (NET-02.2a.7 review F1; a Fleet support Hop must land on its deck crossing instead); every race
//     presses Thrust once per flight when it is ready, so Thrust burns in flight too (a lane where that Thrust crashes
//     the car keeps Thrust to its other flights). Each press repeats 30 ticks later for the "recharging" outcome.
//   - "hopmiss", "barrier" and "fall": a Hop whose manual flight hits the lane's named obstacle (a collision event on its
//     footprint edge; other collisions do not count, and a lane without such a Hop has no hopmiss race), the
//     NET-02.2a.6 barrier lines and, per circuit with physical support, a line that leaves support; only the
//     non-ground substeps are recorded.
// Substeps during a recovery hold are not recorded (NET-02.2a.8). A substep whose call starts a recovery is recorded
// with a null digest: the C# port must stop there with NotSupportedException until NET-02.2a.8.
//
// The encoding is NET-02.2a.6's: checkpoint fields that no recorded call reads or writes are listed in `excluded`; each
// step stores its input as the change from the previous step's result (or input, after a recovery step) and the result
// as a stateHash v1 digest of a one-car snapshot with tick 2 * tick + substep, the excluded fields masked and the returned
// point's y and courseProgress as the contact entries "returned.y" and "returned.courseProgress". A step is
// [tick, substep, input, digest | null, events | null, outcomes | null] without trailing nulls; outcomes are the press
// outcomes the call settled ({ thrust?, hop? }).
import assert from 'node:assert/strict';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

const CORPUS = new URL('../../fixtures/net/corpus-u2/', import.meta.url);
const PRIVATE = ['queuedThrust', 'queuedHop', 'lastSafeDistance', 'stuckTicks', 'lastCollisionTick', 'collisionNearbyUntil',
  'progressAnchor', 'invalidFlight', 'lastRecoveryDistance', 'gridPending', 'lapIncidents'];
const RACE_TICKS = 4800;
const DURATION = 7;
const MISS_LEADS = [2, 3, 4, 5, 1, 6, 8, 10, 14, 18, 22];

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
  const { cumulative, samplePolyline, projectToPolyline } = await import('../../src/core/geometry.ts');
  const { annotateRoad } = await import('../../src/core/elevation.ts');
  const { jumpCoordinates, supported } = await import('../../src/core/support.ts');
  const integrate = RaceSimulation.prototype.integrate;
  const allowedHopBarriers = RaceSimulation.prototype.allowedHopBarriers;
  const races = [], touched = new Set(), kinds = {};
  let current = null, permittedCalls = 0;

  // Counts flight sweeps that a permitted Hop obstacle or crest cliff face affected (search and summary only).
  RaceSimulation.prototype.allowedHopBarriers = function (to) {
    const result = allowedHopBarriers.call(this, to);
    if (result.length) permittedCalls++;
    return result;
  };

  RaceSimulation.prototype.integrate = function (dt, now) {
    const s = this.state;
    if (!current || s.finished || now < s.recoveringUntil || s.recoveryWaiting) return integrate.call(this, dt, now);
    const ground = s.movement === 'grounded' && !this.queuedThrust && !this.queuedHop && !(now < s.thrustUntil);
    assert.equal(this.paceLimit, Infinity);
    const before = this.checkpoint(), events = this.events.length, reads = new Set(), recoveries = s.recoveryCount;
    const target = this.state;
    this.state = new Proxy(target, { get: (t, k) => { reads.add('state.' + String(k)); return t[k]; } });
    const store = {};
    for (const key of PRIVATE) {
      store[key] = this[key];
      Object.defineProperty(this, key, { configurable: true, enumerable: true,
        get: () => { reads.add(key); return store[key]; }, set: v => { store[key] = v; } });
    }
    const savedOutcomes = this.outcomes, permittedBefore = permittedCalls;
    this.outcomes = {};
    let returned, settled;
    try {
      returned = integrate.call(this, dt, now);
    } finally {
      this.state = target;
      for (const key of PRIVATE) Object.defineProperty(this, key, { configurable: true, enumerable: true, writable: true, value: store[key] });
      settled = this.outcomes;
      this.outcomes = Object.assign(savedOutcomes, settled);
    }
    const recovered = this.state.recoveryCount > recoveries;
    // NET-02.2a.6 already checks a pure-ground substep that stays on the ground.
    if (current.mode === 'flight' && ground && this.state.movement === 'grounded' && !recovered) return returned;
    const after = this.checkpoint();
    const sub = Math.round((now - s.tick * RULES.dt) / dt);
    assert.ok((sub === 0 || sub === 1) && Object.is(now, s.tick * RULES.dt + sub * dt));
    const a = flatten(before);
    if (!recovered) {
      const b = flatten(after);
      for (const r of reads) touched.add(r);
      for (const [k, v] of Object.entries(b)) if (!(k in a) || !same(a[k], v)) touched.add(field(k));
      for (const k of Object.keys(a)) if (!(k in b)) touched.add(field(k));
      for (const [k, v] of Object.entries(after.state)) kinds['state.' + k] ??= v;
      for (const k of PRIVATE) kinds[k] ??= after[k];
    }
    const airborne = before.state.movement === 'airborne' || after.state.movement === 'airborne';
    current.steps.push({ tick: s.tick, sub, before: a, after: recovered ? null : after, returned, events: this.events.slice(events),
      outcomes: Object.keys(settled).length ? { ...settled } : null, airborne, permitted: permittedCalls > permittedBefore, recovered,
      collided: recovered || this.lapIncidents.barrierContacts !== before.lapIncidents.barrierContacts });
    return returned;
  };

  // A line through an authored branch (createPracticeSamples generalized from jumps[0] to any jump).
  const branchLine = (track, j) => {
    const a = track.distances.findIndex(d => d >= j.entryProgress), b = track.distances.findIndex(d => d >= j.exitProgress), ds = cumulative(j.branch);
    const branch = Array.from({ length: 78 }, (_, i) => samplePolyline(j.branch, ds, i / 77 * ds.at(-1)));
    const points = [...track.centerline.slice(0, a), ...branch, ...track.centerline.slice(b)], length = cumulative(points);
    return annotateRoad(points, track).map((p, i) => ({ ...p, time: length[i] / length.at(-1) * DURATION * 1000 }));
  };

  // The corpus hazard search (vehicle-ground.mjs barrierLine) for a line that leaves physical support.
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

  // A single-car race with per-tick presses: Hop from `hop(state)`, Thrust once per flight when ready. Each press is
  // repeated 30 ticks later, while that ability recharges, so the "recharging" outcome is covered too (such a press
  // changes nothing else).
  // `probe` ends the race 3 s after its first Hop flight starts (a quick miss search; the kept race runs in full).
  const drive = (track, route, hop, hopThrust = true, probe = false) => {
    const race = new LocalRace([route], track, 1, 0), s = race.racers[0].state;
    let thrusted = -1, repeatThrust = -1, repeatHop = -1;
    while (!race.finished && race.tick < RACE_TICKS && !(probe && s.hopCount > 0 && s.tick * RULES.dt > s.flightStartedAt + 3)) {
      if (s.movement === 'airborne' && (hopThrust || s.flightOrigin !== 'hop') && thrusted !== s.flightStartedAt && s.tick * RULES.dt + 1e-8 >= s.thrustReadyAt) {
        race.pressThrust(0);
        thrusted = s.flightStartedAt;
        repeatThrust = race.tick + 30;
      } else if (race.tick === repeatThrust) race.pressThrust(0);
      if (hop?.(s)) { race.pressHop(0); repeatHop = race.tick + 30; }
      else if (race.tick === repeatHop) race.pressHop(0);
      race.step();
    }
    return s;
  };

  const run = (id, circuit, source, mode, line, play) => {
    const track = circuits.find(c => c.id === circuit).track;
    const compiled = compileRoute(line, track);
    assert.ok(compiled.ok, id);
    current = { id, circuit, source, mode, route: fingerprint(summary(compiled)), steps: [] };
    if (source !== 'corpus') current.line = line.map(row);
    const permitted = permittedCalls;
    const state = play(track, compiled.route);
    current.permittedCalls = permittedCalls - permitted;
    if (state) current.result = { finished: state.finished, hops: state.hopCount, thrusts: state.thrustCount, recoveries: state.recoveryCount };
    const race = current;
    current = null;
    return race;
  };
  const keep = race => { races.push(race); console.error(race.id, race.steps.length, race.result ?? '', race.lead ?? '', race.flights ? JSON.stringify(race.flights) : ''); return race; };

  // A press policy for a Hop lane (as tests/unit/lax.test.ts): press once per lap when the car is in the lane, between
  // `lead` and `lead` - 4 metres of lane before the obstacle's centre.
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
  // Fleet support lanes: press on the approach to the Hop-activated ramp, `lead` metres before its foot.
  const rampPolicy = (jump, lead) => s => {
    const c = jumpCoordinates(s.position, jump);
    return s.movement === 'grounded' && c.along >= -lead - 0.5 && c.along <= -lead + 0.5 && Math.abs(c.across) < 5;
  };

  // NET-02.2a.7 review F1: each manual Hop flight of a lane race, from its recorded substeps. A flight hits the obstacle
  // when one of its collision events lies on the obstacle's footprint edge (within 1e-6 m) and on no other barrier's
  // edge. It clears the obstacle when it takes off before the obstacle's first footprint point along the lane, permits
  // it, touches no barrier at all and lands inside the lane's width beyond its last footprint point.
  const hopFlights = (race, lane, obstacle, barriers) => {
    const ds = cumulative(lane.branch), along = p => projectToPolyline(p, lane.branch, ds);
    const onEdge = (p, b) => { const ring = [...b.footprint, b.footprint[0]]; return projectToPolyline(p, ring, cumulative(ring)).distance < 1e-6; };
    const named = p => onEdge(p, obstacle) && !barriers.some(b => b !== obstacle && onEdge(p, b));
    const span = obstacle.footprint.map(p => along(p).progress), from = Math.min(...span), to = Math.max(...span);
    const flights = new Map();
    for (const st of race.steps) {
      const at = st.after?.state.flightOrigin === 'hop' ? st.after.state.flightStartedAt
        : st.before['state.flightOrigin'] === 'hop' ? st.before['state.flightStartedAt'] : null;
      if (at === null) continue;
      if (!flights.has(at)) flights.set(at, { tick: st.tick, start: along({ x: st.before['state.position.x'], z: st.before['state.position.z'] }).progress, steps: [] });
      flights.get(at).steps.push(st);
    }
    return [...flights.values()].map(f => {
      const last = f.steps.at(-1), end = last.after && last.after.state.movement === 'grounded' ? along(last.after.state.position) : null;
      const hit = f.steps.some(st => st.events.some(e => e.type === 'collision' && e.point && named(e.point)));
      const clear = !hit && f.start < from && !!end && end.progress > to && end.distance <= lane.width / 2
        && f.steps.some(st => st.permitted) && !f.steps.some(st => st.collided) && last.events.some(e => e.type === 'landing');
      return { tick: f.tick, hit, clear };
    });
  };
  const rampCleared = (race, ramp) => race.steps.some(st => st.events.some(e => e.type === 'landing' && e.crossingId === ramp.id && e.flightOrigin === 'hop'));

  try {
    for (const file of readdirSync(CORPUS).filter(f => f.endsWith('-1p-1l.json.gz')).sort()) {
      const recorded = decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS)))));
      assert.equal(recorded.lines.length, 1);
      keep(run(recorded.id, recorded.circuit, 'corpus', 'flight', recorded.lines[0], () => assert.equal(replayRace(recorded), null, recorded.id + ' corpus replay')));
    }
    for (const { id: circuit, track } of circuits) {
      const seen = new Set();
      const jumps = track.decks ? [null] : track.jumps ?? [];
      for (const jump of jumps) {
        const line = jump ? branchLine(track, jump) : createPracticeSamples(track, DURATION);
        const compiled = compileRoute(line, track);
        assert.ok(compiled.ok, circuit + ' ' + (jump?.id ?? 'main'));
        const print = fingerprint(summary(compiled));
        if (seen.has(print)) continue;
        seen.add(print);
        if (jump) assert.ok(compiled.route.jumps?.includes(jump.id), jump.id + ' approved');
        keep(run(circuit + '-jump-' + (jump?.id ?? 'main'), circuit, 'jump', 'all', line, (t, route) => drive(t, route)));
      }
      for (const lane of track.hopShortcuts ?? []) {
        const line = createPracticeSamples(track, DURATION, lane.id);
        const ramp = lane.crossings ? track.jumps.find(j => j.id === lane.crossings[0]) : null;
        const obstacle = lane.obstacleId ? track.barriers.find(b => b.id === lane.obstacleId) : null;
        assert.ok(ramp || obstacle, lane.id);
        const obstacleAt = obstacle && projectToPolyline(centroid(obstacle.footprint), lane.branch, cumulative(lane.branch)).progress;
        const attempt = (lead, kind, hopThrust = true, probe = false) => {
          const race = run(circuit + '-' + kind + '-' + lane.id, circuit, kind, 'all', line,
            (t, route) => drive(t, route, ramp ? rampPolicy(ramp, lead) : obstaclePolicy(lane, obstacleAt, lead), hopThrust, probe));
          race.lead = lead;
          race.hopThrust = hopThrust;
          if (obstacle) race.flights = hopFlights(race, lane, obstacle, track.barriers);
          return race;
        };
        const leads = Array.from({ length: 41 }, (_, i) => 12 + (i % 2 ? 1 : -1) * Math.ceil(i / 2) * 0.5).filter(l => l >= 2);
        let chosen = null, miss = null;
        // Thrust during the Hop flight can carry the car too fast past the lane's end (LAX center-way); then only the
        // other flights use Thrust.
        for (const hopThrust of [true, false]) {
          for (const lead of ramp ? [4.5, 4, 5, 3, 6, 2, 7, 8] : leads) {
            const race = attempt(lead, 'hop', hopThrust);
            const cleared = ramp ? rampCleared(race, ramp) : race.flights.length > 0 && race.flights.every(f => f.clear);
            if (cleared && race.result.finished && race.result.recoveries === 0) { chosen = race; break; }
          }
          if (chosen) break;
        }
        assert.ok(chosen, 'no clearing Hop on ' + lane.id);
        keep(chosen);
        // A Hop pressed too late or too early whose flight hits the named obstacle. Short probes search the leads; the
        // kept race reruns in full.
        if (!ramp) search: for (const hopThrust of [true, false]) for (const lead of MISS_LEADS) {
          if (attempt(lead, 'hopmiss', hopThrust, true).flights.some(f => f.hit)) {
            miss = attempt(lead, 'hopmiss', hopThrust);
            assert.ok(miss.flights.some(f => f.hit), lane.id + ' miss rerun');
            break search;
          }
        }
        if (miss) {
          miss.steps = miss.steps.filter(st => st.airborne || st.recovered || st.outcomes || st.events.length);
          keep(miss);
        }
      }
      const barrier = barrierLine(track, createPracticeSamples, compileRoute, barrierContact);
      if (barrier) {
        const race = run(circuit + '-barrier', circuit, 'barrier', 'flight', barrier, (t, route) => {
          const r = new LocalRace([route], t, 1, 0);
          while (!r.finished && r.tick < RACE_TICKS) r.step();
          return r.racers[0].state;
        });
        if (race.steps.length) keep(race);
      }
      const fall = supportLine(track);
      if (fall) {
        const race = run(circuit + '-fall', circuit, 'fall', 'flight', fall, (t, route) => drive(t, route));
        if (race.steps.length) keep(race);
      }
    }
  } finally {
    RaceSimulation.prototype.integrate = integrate;
    RaceSimulation.prototype.allowedHopBarriers = allowedHopBarriers;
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
      let digest = null;
      if (step.after) {
        const lastImpact = [];
        if (step.returned?.courseProgress !== undefined) lastImpact.push(['returned.courseProgress', step.returned.courseProgress]);
        if (step.returned?.y !== undefined) lastImpact.push(['returned.y', step.returned.y]);
        digest = hashSnapshot({ tick: step.tick * 2 + step.sub, contacts: { count: 0, lastImpact, lastScrape: [], ghostPairs: null }, cars: [mask(step.after)] });
        last = flatten(step.after);
      } else last = step.before;
      const record = [step.tick, step.sub, input, digest, step.after && step.events.length ? encodeDeep(step.events) : null, step.after ? step.outcomes : null];
      while (record.length > 4 && record.at(-1) === null) record.pop();
      return record;
    });
    const stats = {
      airborne: race.steps.filter(s => s.airborne && s.after).length,
      permitted: race.steps.filter(s => s.permitted && s.after).length,
      recoveries: race.steps.filter(s => s.recovered).length,
      launches: race.steps.filter(s => s.after && s.before['state.movement'] === 'grounded' && s.after.state.movement === 'airborne')
        .map(s => s.after.state.flightOrigin + ':' + (s.after.state.activeJump ?? '-')),
      // An airborne car acquiring an authored jump corridor (a manual Hop entering a ramp or crest in flight).
      entries: race.steps.filter(s => s.after && s.before['state.movement'] === 'airborne' && s.before['state.activeJump'] === null
        && s.after.state.movement === 'airborne' && s.after.state.activeJump !== null).map(s => s.after.state.flightOrigin + ':' + s.after.state.activeJump),
      landings: race.steps.filter(s => s.after).flatMap(s => s.events.filter(e => e.type === 'landing').map(e => (e.flightOrigin ?? '?') + ':' + (e.crossingId ?? '-'))),
      ...(race.flights ? { lane: { clears: race.flights.filter(f => f.clear).map(f => f.tick), hits: race.flights.filter(f => f.hit).map(f => f.tick) } } : {}),
    };
    return { id: race.id, circuit: race.circuit, source: race.source, route: race.route, ...(race.line ? { line: race.line } : {}),
      ...(race.lead !== undefined ? { lead: race.lead, hopThrust: race.hopThrust ?? true } : {}), ...(race.result ? { result: race.result } : {}), stats, steps };
  });
  return { excluded: encodeDeep(excluded), races: output };
}

// NET-02.2a.7 review F2: the branches the vectors exercise, observed from state transitions and events, are pinned before
// writing or comparing, so a regeneration that loses or changes a case fails here until these lines are updated on
// purpose. VehicleFlightTests pins the same totals (except permitted sweeps) from the C# port's own transitions.
// Fleet support Hops launch inside their ramp corridor (hop:support-*); the two in-flight corridor entries are corpus
// races that end in recovery.
const COVERAGE = {
  races: 48, steps: 97219, digests: 97201, recoveries: 18, airborne: 15518, permitted: 3556,
  launches: 'crest:cathedral-creek-crest 6, crest:sentinel-creek-crest 8, crest:south-rim-crossing 8, crest:valley-creek-crest 8, ' +
    'fall:- 11, hop:- 65, hop:support-a-hop 1, hop:support-b-hop 1, ramp:carrier-a-crossing 4, ramp:carrier-b-crossing 4, ' +
    'ramp:channel-crossing 1, ramp:destroyer-a-return 5, ramp:destroyer-b-return 5, ramp:pacific-hop 1, ramp:support-a-return 1, ' +
    'ramp:support-b-return 1, ski:- 17',
  entries: 'hop:destroyer-b-return 1, hop:valley-creek-crest 1',
  landings: 'crest:cathedral-creek-crest 6, crest:sentinel-creek-crest 8, crest:south-rim-crossing 8, crest:valley-creek-crest 7, ' +
    'hop:- 57, hop:support-a-hop 1, hop:support-b-hop 1, ramp:carrier-a-crossing 4, ramp:carrier-b-crossing 4, ramp:channel-crossing 1, ' +
    'ramp:destroyer-a-return 4, ramp:destroyer-b-return 5, ramp:pacific-hop 1, ramp:support-a-return 1, ramp:support-b-return 1, ski:- 17',
  // Lanes with a clearing Hop race and lanes with a Hop that hits the named obstacle (the Fleet support lanes are ramps).
  clears: 'backlot-alley, center-way, forestry-trail, juniper-saddle, quayside-hop, ranger-timber-trail, redwall-traverse, ' +
    'rocket-yard-tip-hop, service-hop, utility-wing-hop',
  hits: 'backlot-alley, center-way, forestry-trail, juniper-saddle, quayside-hop, ranger-timber-trail, redwall-traverse, ' +
    'rocket-yard-tip-hop, service-hop, utility-wing-hop',
};

const tallyText = list => Object.entries(list.reduce((m, k) => (m[k] = (m[k] ?? 0) + 1, m), {}))
  .sort(([a], [b]) => a < b ? -1 : a > b ? 1 : 0).map(([k, n]) => k + ' ' + n).join(', ');
function coverage(races) {
  const steps = races.flatMap(r => r.steps), lanes = (source, key) => races.filter(r => r.source === source && r.stats.lane?.[key].length)
    .map(r => r.id.slice(r.id.indexOf('-' + source + '-') + source.length + 2)).sort().join(', ');
  return {
    races: races.length, steps: steps.length, digests: steps.filter(s => s[3]).length, recoveries: steps.filter(s => !s[3]).length,
    airborne: races.reduce((n, r) => n + r.stats.airborne, 0), permitted: races.reduce((n, r) => n + r.stats.permitted, 0),
    launches: tallyText(races.flatMap(r => r.stats.launches)), entries: tallyText(races.flatMap(r => r.stats.entries)),
    landings: tallyText(races.flatMap(r => r.stats.landings)), clears: lanes('hop', 'clears'), hits: lanes('hopmiss', 'hits'),
  };
}

if (isMainThread) {
  const { result } = await runDeterministicTask(new URL(import.meta.url));
  const json = JSON.stringify({ version: 1, rules: 22, compiler: 21, ...result });
  const path = new URL('./vehicle-flight.json.gz', import.meta.url);
  assert.deepEqual(coverage(result.races), COVERAGE, 'Flight vector coverage changed');
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale flight vectors');
  const races = result.races, steps = races.flatMap(r => r.steps), events = steps.flatMap(s => s[4] ?? []);
  const tally = list => list.reduce((m, k) => (m[k] = (m[k] ?? 0) + 1, m), {});
  console.log({
    races: races.length, steps: steps.length, digests: steps.filter(s => s[3]).length, recoverySteps: steps.filter(s => !s[3]).length,
    airborne: races.reduce((n, r) => n + r.stats.airborne, 0), permitted: races.reduce((n, r) => n + r.stats.permitted, 0),
    events: tally(events.map(e => e.type)),
    launches: tally(races.flatMap(r => r.stats.launches)),
    landings: tally(events.filter(e => e.type === 'landing').map(e => (e.flightOrigin ?? '?') + ':' + (e.crossingId ?? '-'))),
    entries: tally(races.flatMap(r => r.stats.entries)),
    outcomes: tally(steps.flatMap(s => Object.entries(s[5] ?? {}).map(([k, v]) => k + ':' + v))),
    excluded: Object.keys(result.excluded), bytes: json.length,
    perRace: Object.fromEntries(races.map(r => [r.id, [r.steps.length, r.stats.airborne, r.stats.permitted, r.lead ?? null]])),
  });
}
