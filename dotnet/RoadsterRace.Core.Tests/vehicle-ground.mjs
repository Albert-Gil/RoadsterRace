// NET-02.2a.6: ground-dynamics vectors. Run from the repository root with Node 24,
// --experimental-transform-types and --import ./tools/duel-audit/register-source.mjs.
// Append --write only for intentional regeneration. CI only needs the resulting gzip.
//
// The isolated Q146 worker runs twenty single-car races: the ten corpus-u2 races from their stored inputs (every tick
// hash must match the corpus) and, per circuit, one line that cuts an inside corner into a barrier (the corpus
// recorder's hazard search, no presses). It records each car substep that is pure ground dynamics (owner D1 A, D2 A):
// before the call the car is not finished, not recovering, grounded, has no queued Hop or Thrust and no Thrust burn
// active; after it the car is still grounded. Hop, Thrust and flight (NET-02.2a.7) and recovery (NET-02.2a.8) are out.
//
// Checkpoint fields that no recorded call reads or writes are listed in `excluded` (reads are traced on every call).
// Each step stores the input as the change from the previous step's result over the other fields, and the result as
// a stateHash v1 digest of a one-car snapshot: tick = 2 * tick + substep, the excluded fields set to their `excluded`
// value, and the returned point's y and courseProgress as the contact entries "returned.y" and
// "returned.courseProgress". Events raised by the call are stored as they are.
import assert from 'node:assert/strict';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

const CORPUS = new URL('../../fixtures/net/corpus-u2/', import.meta.url);
const PRIVATE = ['queuedThrust', 'queuedHop', 'lastSafeDistance', 'stuckTicks', 'lastCollisionTick', 'collisionNearbyUntil',
  'progressAnchor', 'invalidFlight', 'lastRecoveryDistance', 'gridPending', 'lapIncidents'];
const BARRIER_TICKS = 4800, WINDOW = 60;

// Numbers that JSON cannot carry are strings, as in the corpus snapshots.
const encode = v => typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? (Object.is(v, -0) ? '-0' : String(v)) : v;
const encodeDeep = value => JSON.parse(JSON.stringify(value, (_, v) => encode(v)));
const value = v => v ?? null;
const row = p => [p.x, p.z, p.time, value(p.inputTime), value(p.y), value(p.courseProgress), value(p.sectionId)];

// A checkpoint as path -> leaf. Arrays are leaves (only state.lapTimes).
function flatten(object, prefix = '', out = {}) {
  for (const [key, child] of Object.entries(object)) {
    const path = prefix ? prefix + '.' + key : key;
    if (child !== null && typeof child === 'object' && !Array.isArray(child)) flatten(child, path, out);
    else out[path] = child;
  }
  return out;
}
const same = (a, b) => typeof a === 'number' && typeof b === 'number' ? Object.is(a, b) : JSON.stringify(a) === JSON.stringify(b);
// Top-level field of a path: "state.position.x" -> "state.position", "lapIncidents.recoveries" -> "lapIncidents".
const field = path => path.startsWith('state.') ? path.split('.').slice(0, 2).join('.') : path.split('.')[0];

// The corpus recorder's hazard search (tools/duel-audit/net-corpus.ts, hazardCandidates): first barrier hazard >= 5 m.
// A chord is compiled only if one of its points already touches a barrier (cheap filter; the hazard test decides).
function barrierLine(track, createPracticeSamples, compileRoute, barrierContact) {
  const base = createPracticeSamples(track, 7.15), n = base.length;
  for (let span = 8; span < n / 3; span += 4) for (let i = 2; i + span < n - 2; i += 3) {
    const a = base[i], b = base[i + span];
    const chord = Array.from({ length: span - 1 }, (_, k) => {
      const t = (k + 1) / span;
      return { x: a.x + (b.x - a.x) * t, z: a.z + (b.z - a.z) * t, time: a.time + (b.time - a.time) * t };
    });
    const heading = Math.atan2(b.x - a.x, b.z - a.z);
    if (!chord.some(p => barrierContact(p, heading, track))) continue;
    const samples = [...base.slice(0, i + 1), ...chord, ...base.slice(i + span)];
    const compiled = compileRoute(samples, track);
    if (compiled.ok && compiled.route.hazards?.some(h => h.kind === 'barrier' && h.to - h.from >= 5)) return samples;
  }
  return null;
}

// Runs in the isolated worker after native track realization and the Q146 install.
export default async function twin({ circuits }) {
  const { RaceSimulation } = await import('../../src/core/simulation.ts');
  const { LocalRace } = await import('../../src/core/local-race.ts');
  const { RULES } = await import('../../src/core/rules.ts');
  const { replayRace, decodeSnapshot, hashSnapshot } = await import('../../tools/duel-audit/net-corpus.ts');
  const { summary, fingerprint } = await import('./drawing-route.mjs');
  const { compileRoute, createPracticeSamples } = await import('../../src/core/route.ts');
  const { barrierContact } = await import('../../src/core/barriers.ts');
  const integrate = RaceSimulation.prototype.integrate;
  const races = [], touched = new Set(), kinds = {};
  let current = null;

  RaceSimulation.prototype.integrate = function (dt, now) {
    const s = this.state;
    const eligible = !s.finished && !(now < s.recoveringUntil || s.recoveryWaiting) && s.movement === 'grounded'
      && !this.queuedThrust && !this.queuedHop && !(now < s.thrustUntil);
    if (!eligible) return integrate.call(this, dt, now);
    assert.equal(this.paceLimit, Infinity);
    const before = this.checkpoint(), events = this.events.length, reads = new Set();
    // Trace reads of every state field and private checkpoint field during the call.
    const target = this.state;
    this.state = new Proxy(target, { get: (t, k) => { reads.add('state.' + String(k)); return t[k]; } });
    const store = {};
    for (const key of PRIVATE) {
      store[key] = this[key];
      Object.defineProperty(this, key, { configurable: true, enumerable: true,
        get: () => { reads.add(key); return store[key]; }, set: v => { store[key] = v; } });
    }
    let returned;
    try {
      returned = integrate.call(this, dt, now);
    } finally {
      this.state = target;
      for (const key of PRIVATE) Object.defineProperty(this, key, { configurable: true, enumerable: true, writable: true, value: store[key] });
    }
    if (this.state.movement !== 'grounded') { current.skippedFlight++; return returned; }
    const after = this.checkpoint();
    const sub = Math.round((now - s.tick * RULES.dt) / dt);
    assert.ok((sub === 0 || sub === 1) && Object.is(now, s.tick * RULES.dt + sub * dt));
    const a = flatten(before), b = flatten(after);
    for (const r of reads) touched.add(r);
    if (after.lapIncidents.barrierContacts > before.lapIncidents.barrierContacts) current.barrierSteps++;
    for (const [k, v] of Object.entries(b)) if (!(k in a) || !same(a[k], v)) touched.add(field(k));
    for (const k of Object.keys(a)) if (!(k in b)) touched.add(field(k));
    for (const [k, v] of Object.entries(after.state)) kinds['state.' + k] ??= v;
    for (const k of PRIVATE) kinds[k] ??= after[k];
    current.steps.push({ tick: s.tick, sub, before: a, after, returned, events: this.events.slice(events),
      contact: after.lapIncidents.barrierContacts > before.lapIncidents.barrierContacts });
    return returned;
  };

  const run = (id, circuit, line, play) => {
    const track = circuits.find(c => c.id === circuit).track;
    const compiled = compileRoute(line, track);
    assert.ok(compiled.ok, id);
    current = { id, circuit, route: fingerprint(summary(compiled)), skippedFlight: 0, barrierSteps: 0, steps: [] };
    play(track, compiled.route);
    races.push(current);
    console.error(id, current.steps.length, current.barrierSteps);
  };
  try {
    for (const file of readdirSync(CORPUS).filter(f => f.endsWith('.json.gz')).sort()) {
      const recorded = decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS)))));
      assert.equal(recorded.lines.length, 1);
      run(recorded.id, recorded.circuit, recorded.lines[0], () => assert.equal(replayRace(recorded), null, recorded.id + ' corpus replay'));
      current.source = 'corpus';
    }
    for (const { id: circuit, track } of circuits) {
      const line = barrierLine(track, createPracticeSamples, compileRoute, barrierContact);
      if (!line) { console.error('no barrier line on ' + circuit); continue; }
      run(circuit + '-barrier', circuit, line, (_, route) => {
        const race = new LocalRace([route], track, 1, 0);
        while (!race.finished && race.tick < BARRIER_TICKS) race.step();
      });
      current.source = 'barrier';
      current.line = line.map(row);
    }
  } finally {
    RaceSimulation.prototype.integrate = integrate;
  }

  // Fields never read or written by any recorded call, with the value the digest uses for them.
  const all = [...Object.keys(kinds)];
  const excluded = Object.fromEntries(all.filter(k => !touched.has(k)).sort().map(k => {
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
  // Barrier races keep only the substeps within WINDOW ticks of a barrier contact; the corpus races keep every one.
  const output = races.map(race => {
    const contacts = race.steps.filter(step => step.contact).map(step => step.tick);
    const chosen = race.source === 'corpus' ? race.steps : race.steps.filter(step => contacts.some(t => Math.abs(step.tick - t) <= WINDOW));
    return { ...race, steps: chosen };
  }).filter(race => race.steps.length).map(race => {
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
      const record = [step.tick, step.sub, input, digest];
      if (step.events.length) record.push(encodeDeep(step.events));
      return record;
    });
    return { id: race.id, circuit: race.circuit, source: race.source, route: race.route, ...(race.line ? { line: race.line } : {}), skippedFlight: race.skippedFlight, barrierSteps: race.barrierSteps, steps };
  });
  return { excluded: encodeDeep(excluded), races: output };
}

if (isMainThread) {
  const { result } = await runDeterministicTask(new URL(import.meta.url));
  const json = JSON.stringify({ version: 1, rules: 22, compiler: 21, ...result });
  const path = new URL('./vehicle-ground.json.gz', import.meta.url);
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale ground-dynamics vectors');
  const races = result.races, count = f => races.reduce((n, r) => n + f(r), 0);
  console.log({ races: races.length, steps: count(r => r.steps.length), collisionSteps: count(r => r.steps.filter(s => s[4]?.some(e => e.type === 'collision')).length),
    barrierSteps: count(r => r.barrierSteps), eventSteps: count(r => r.steps.filter(s => s[4]).length), skippedFlight: count(r => r.skippedFlight), excluded: Object.keys(result.excluded), bytes: json.length,
    perRace: Object.fromEntries(races.map(r => [r.id, r.steps.length])) });
}
