// NET-02.2b.2-.3: vectors for the multi-car fixed step beyond what the corpus-2 races reach. Run from the repository root
// with Node 24, --experimental-transform-types and --import ./tools/duel-audit/register-source.mjs. Append --write only for
// intentional regeneration. CI only needs the resulting gzip. Everything runs in the isolated Q146 worker on the canonical
// tracks, from the multi-car corpus-2 lines (fixtures/net/corpus-u2).
//
// grid      startingGrid poses (src/core/local-race.ts), bit for bit:
//             corpus   every multi-car corpus line set at every grid rotation;
//             same     two to six copies of one line (identical anchors: ties follow the rotated slot) at every rotation;
//             narrow   the corpus 4- and 6-car line sets with the authored gate narrowed to two car widths plus 1 m, so no
//                      row fits and staggeredGrid places them; and five copies of one line on a gate 0.4 m wider than a car,
//                      where staggeredGrid finds no safe space and throws.
// ghost     per circuit, two races on the 2-car corpus lines, every tick's stateHash v1:
//             held     both cars on the first car's grid pose, held still (pace limit 0) until tick 240: the pair overlaps
//                      when contacts first apply, so it is seeded as ghosted in the step of tick 180 and skipped until it
//                      separates (stats record the tick of the step);
//             edge     the second car held still on its grid pose, then at the start of tick 180 moved (at rest, aligned)
//                      just ahead of the first car by part of its substep move, so they first touch during substep 0 of
//                      tick 180: with contact v3 (3 s, time = tick * dt) that contact is resolved at
//                      once (a resolved pair "3:0:0:1"); a ghost ending one substep later would seed it as ghosted instead.
// pairs     vehicleContact, sweptContact and contactImpulse (src/core/vehicle-contact.ts) on 200 seeded body pairs per
//           circuit near its gate (headings, heights, airborne or grounded, velocities), plus coincident, parallel and
//           crossing capsules.
// races     every multi-car corpus-2 race stepped with the solver counters: the ordered resolved pairs (time, pass, i, j),
//           the car-impact and scrape events, and the counter totals.
import assert from 'node:assert/strict';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

const CORPUS = new URL('../../fixtures/net/corpus-u2/', import.meta.url);
const GHOST_TICKS = 420, HOLD_UNTIL = 240, PAIRS = 200;
const encode = v => typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? (Object.is(v, -0) ? '-0' : String(v)) : v;
const encodeDeep = value => JSON.parse(JSON.stringify(value, (_, v) => encode(v)));
// mulberry32: integer-only, so the seeded inputs do not depend on the shared math (they are stored anyway).
const random = seed => () => {
  seed = (seed + 0x6D2B79F5) >>> 0;
  let t = seed;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};

export default async function twin({ circuits }) {
  const { LocalRace, startingGrid } = await import('../../src/core/local-race.ts');
  const { startGate } = await import('../../src/core/start-finish.ts');
  const { stepRacersUsing } = await import('../../src/core/stepping.ts');
  const { vehicleContact, sweptContact, contactImpulse } = await import('../../src/core/vehicle-contact.ts');
  const { RULES } = await import('../../src/core/rules.ts');
  const { compileRoute } = await import('../../src/core/route.ts');
  const { decodeSnapshot, stateHash } = await import('../../tools/duel-audit/net-corpus.ts');
  const corpus = readdirSync(CORPUS).filter(f => f.endsWith('.json.gz')).sort()
    .map(file => decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS))))))
    .filter(race => race.lines.length > 1);
  assert.equal(corpus.length, 36);
  const trackOf = id => circuits.find(c => c.id === id).track;
  const routesOf = new Map(corpus.map(race => [race.id, race.lines.map((line, seat) => {
    const compiled = compileRoute(line, trackOf(race.circuit));
    assert.ok(compiled.ok, `${race.id} seat ${seat}`);
    return compiled.route;
  })]));
  const pose = p => [p.x, p.z, p.heading];

  // Grid allocation.
  const grid = [];
  const allocate = (kind, race, seats, rotation, track) => {
    const routes = seats.map(seat => routesOf.get(race.id)[seat]);
    const entry = { kind, race: race.id, seats, rotation };
    if (track !== trackOf(race.circuit)) entry.width = startGate(track).width;
    try { entry.poses = startingGrid(track, routes, rotation).map(pose); }
    catch (error) { entry.error = error.message; }
    grid.push(entry);
  };
  for (const race of corpus) {
    const seats = race.lines.map((_, seat) => seat), track = trackOf(race.circuit);
    for (let rotation = 0; rotation < seats.length; rotation++) allocate('corpus', race, seats, rotation, track);
  }
  for (const race of corpus.filter(r => r.id.endsWith('-2p-1l'))) {
    const track = trackOf(race.circuit);
    for (let n = 2; n <= 6; n++) for (let rotation = 0; rotation < n; rotation++) allocate('same', race, Array(n).fill(0), rotation, track);
  }
  for (const race of corpus.filter(r => r.id.endsWith('-4p-1l') || r.id.endsWith('-6p-1l'))) {
    const track = trackOf(race.circuit);
    assert.ok(track.startFinish, `${race.circuit} has an authored gate`);
    const narrow = { ...track, startFinish: { ...startGate(track), width: track.carWidth * 2 + 1 } };
    const seats = race.lines.map((_, seat) => seat);
    for (let rotation = 0; rotation < seats.length; rotation++) allocate('narrow', race, seats, rotation, narrow);
    if (race.id.endsWith('-4p-1l')) {
      const cramped = { ...track, startFinish: { ...startGate(track), width: track.carWidth + 0.4 } };
      allocate('narrow', race, Array(5).fill(0), 0, cramped);
    }
  }

  // Ghost races.
  const ghost = [];
  const contactsOf = race => race.contacts;
  const runGhost = (id, race, kind, setup, script = () => {}) => {
    const track = race.track, counters = { occupancyTests: 0, eligiblePairs: 0, broadRejects: 0, sweptTests: 0, narrowTests: 0, accepted: 0, acceptedPairs: [] };
    const placed = setup(race);
    const hashes = [stateHash(race)], stats = { seededAt: null, clearedAt: null, firstContact: null }, inject = [];
    while (!race.finished && race.tick < GHOST_TICKS) {
      if (race.tick === HOLD_UNTIL) race.racers.forEach(car => car.setPaceLimit(Infinity));
      const tick = race.tick;
      script(race, inject);
      stepRacersUsing('boxes', race.racers, track, race.time, contactsOf(race), counters);
      race.tick++;
      race.drainEvents();
      const pairs = contactsOf(race).ghostPairs;
      if (stats.seededAt === null && pairs?.has('0:1')) stats.seededAt = tick;
      if (stats.seededAt !== null && stats.clearedAt === null && !pairs.has('0:1')) stats.clearedAt = tick;
      hashes.push(stateHash(race));
    }
    stats.firstContact = counters.acceptedPairs[0] ?? null;
    ghost.push({ id, kind, circuit: track.id, race: race.id, placed: placed.map(p => p.map(encode)), inject: inject.map(p => p.map(encode)), ticks: race.tick, hashes: hashes.join(''), stats });
  };
  for (const recorded of corpus.filter(r => /-2p-1l$/.test(r.id))) {
    const track = trackOf(recorded.circuit), routes = routesOf.get(recorded.id);
    const fresh = () => Object.assign(new LocalRace(routes, track, 1, 0), { id: recorded.id });
    runGhost(`${recorded.circuit}-held`, fresh(), 'held', race => {
      const [a, b] = race.racers;
      b.state.position = { ...a.state.position }; b.state.heading = a.state.heading;
      a.setPaceLimit(0); b.setPaceLimit(0);
      return race.racers.map(car => [car.state.position.x, car.state.position.z, car.state.heading, car.gridPending ? 1 : 0]);
    });
    // At the start of tick 180 the second car (held still on its grid pose until then) is moved just ahead of the first,
    // aligned with it and at rest, so the first car's substep-0 move closes the gap.
    let found = false;
    for (const share of [0.5, 0.25, 0.125]) {
      const before = ghost.length;
      runGhost(`${recorded.circuit}-edge`, fresh(), 'edge', r => {
        r.racers[1].setPaceLimit(0);
        return [];
      }, (r, inject) => {
        if (r.tick !== 180) return;
        const a = r.racers[0].state, b = r.racers[1], move = Math.hypot(a.velocity.x, a.velocity.z) * RULES.dt / 2;
        const ahead = track.carLength + move * share, x = a.position.x + Math.sin(a.heading) * ahead, z = a.position.z + Math.cos(a.heading) * ahead;
        b.state.position = { x, z }; b.state.heading = a.heading; b.state.velocity = { x: 0, z: 0 }; b.state.speed = 0; b.gridPending = false;
        inject.push([180, 1, x, z, a.heading]);
      });
      const result = ghost[ghost.length - 1];
      if (result.stats.firstContact === '3:0:0:1' && result.stats.seededAt === null) { result.share = share; found = true; break; }
      ghost.length = before;
    }
    assert.ok(found, `${recorded.circuit}: no edge placement touches at tick 180, substep 0`);
  }

  // Contact functions.
  const pairs = [];
  circuits.forEach((circuit, index) => {
    const track = circuit.track, gate = startGate(track), next = random(1000 + index);
    const r = (lo, hi) => lo + (hi - lo) * next();
    const heights = [0, 0, 0, 0.3, 1.2, 1.5, -0.4];
    const body = (cx, cz, spread) => ({ position: { x: cx + r(-spread, spread), z: cz + r(-spread, spread) }, velocity: { x: r(-25, 25), z: r(-25, 25) },
      heading: r(-Math.PI, Math.PI), elevation: heights[Math.floor(next() * heights.length)], movement: next() < 0.25 ? 'airborne' : 'grounded' });
    const cases = [];
    for (let k = 0; k < PAIRS; k++) {
      const a = body(gate.center.x, gate.center.z, 10), b = body(a.position.x, a.position.z, 7);
      cases.push([a, b]);
    }
    const c = gate.center, h = Math.atan2(gate.forward.x, gate.forward.z), still = { x: 0, z: 0 };
    const at = (dx, dz, heading, v = still) => ({ position: { x: c.x + dx, z: c.z + dz }, velocity: { ...v }, heading, elevation: 0, movement: 'grounded' });
    cases.push([at(0, 0, h), at(0, 0, h)]); // coincident: the normal falls back to the first heading
    cases.push([at(0, 0, h), at(Math.cos(h) * 2, -Math.sin(h) * 2, h, { x: -3, z: 1 })]); // parallel, side by side
    cases.push([at(0, 0, h), at(0, 0, h + Math.PI / 2, { x: 5, z: -5 })]); // crossing at the centre
    cases.push([at(0, 0, h), at(Math.sin(h) * 6.5, Math.cos(h) * 6.5, h, { x: -8, z: -8 })]); // nose to tail
    for (const [a, b] of cases) {
      // The swept test interpolates from a start pose up to 3 m and 0.6 rad away.
      const a0 = { ...a, position: { x: a.position.x + r(-3, 3), z: a.position.z + r(-3, 3) }, heading: a.heading + r(-0.6, 0.6), elevation: a.elevation + r(-0.2, 0.2) };
      const b0 = { ...b, position: { x: b.position.x + r(-3, 3), z: b.position.z + r(-3, 3) }, heading: b.heading + r(-0.6, 0.6), elevation: b.elevation };
      const contact = vehicleContact(a, b, track), sweep = sweptContact(a0, a, b0, b, track);
      let impulse = null;
      if (contact) {
        const ia = { ...a, velocity: { ...a.velocity } }, ib = { ...b, velocity: { ...b.velocity } };
        const value = contactImpulse(ia, ib, contact.normal);
        impulse = [value, ia.velocity.x, ia.velocity.z, ib.velocity.x, ib.velocity.z];
      }
      const flat = q => [q.position.x, q.position.z, q.velocity.x, q.velocity.z, q.heading, q.elevation, q.movement === 'airborne' ? 1 : 0];
      pairs.push(encodeDeep({ circuit: track.id, a: flat(a), b: flat(b), a0: flat(a0), b0: flat(b0),
        contact: contact && [contact.normal.x, contact.normal.z, contact.depth, contact.point.x, contact.point.z],
        sweep: sweep && [sweep.normal.x, sweep.normal.z, sweep.depth, sweep.point.x, sweep.point.z, sweep.t, sweep.a.x, sweep.a.z, sweep.b.x, sweep.b.z],
        impulse }));
    }
  });

  // Resolved pairs and events of the corpus races.
  const races = [];
  for (const recorded of corpus) {
    const track = trackOf(recorded.circuit);
    const race = new LocalRace(routesOf.get(recorded.id), track, recorded.laps, recorded.gridRotation);
    const counters = { occupancyTests: 0, eligiblePairs: 0, broadRejects: 0, sweptTests: 0, narrowTests: 0, accepted: 0, acceptedPairs: [] };
    const byTick = new Map();
    for (const p of recorded.presses) byTick.set(p.tick, [...(byTick.get(p.tick) ?? []), p]);
    const hashes = [stateHash(race)], events = [];
    while (!race.finished && race.tick < recorded.ticks) {
      for (const p of byTick.get(race.tick) ?? []) p.ability === 'hop' ? race.pressHop(p.seat) : race.pressThrust(p.seat);
      stepRacersUsing('boxes', race.racers, track, race.time, contactsOf(race), counters);
      race.tick++;
      for (const e of race.drainEvents()) if (e.type === 'car-impact' || e.type === 'scrape')
        events.push([e.type === 'car-impact' ? 1 : 0, e.player, e.otherPlayer, e.time, e.intensity, e.point?.x ?? null, e.point?.z ?? null]);
      hashes.push(stateHash(race));
    }
    assert.equal(hashes.join(''), recorded.hashes, `${recorded.id}: the counted step must be LocalRace.step`);
    const accepted = counters.acceptedPairs.map(key => key.split(':').map(Number));
    delete counters.acceptedPairs;
    races.push(encodeDeep({ id: recorded.id, accepted, events, counters }));
  }
  return { grid, ghost, pairs, races };
}

function coverage({ grid, ghost, pairs, races }) {
  const count = (list, f) => list.filter(f).length;
  return {
    grid: grid.length, gridErrors: count(grid, g => g.error), narrowPlaced: count(grid, g => g.kind === 'narrow' && g.poses),
    ghost: ghost.length, seededAt: [...new Set(ghost.filter(g => g.kind === 'held').map(g => g.stats.seededAt))],
    edgeFirst: [...new Set(ghost.filter(g => g.kind === 'edge').map(g => g.stats.firstContact))],
    pairs: pairs.length, contacts: count(pairs, p => p.contact), sweeps: count(pairs, p => p.sweep), impulses: count(pairs, p => p.impulse && p.impulse[0] !== 0),
    races: races.length, accepted: races.reduce((n, r) => n + r.accepted.length, 0), events: races.reduce((n, r) => n + r.events.length, 0),
  };
}

if (isMainThread) {
  const { result } = await runDeterministicTask(new URL(import.meta.url));
  const json = JSON.stringify({ version: 1, rules: 22, compiler: 21, contact: 3, stateHash: 1, ...result });
  const path = new URL('./multi-car.json.gz', import.meta.url);
  const summary = coverage(result);
  assert.deepEqual(summary.seededAt, [180], 'every held pair is seeded as ghosted at tick 180');
  assert.deepEqual(summary.edgeFirst, ['3:0:0:1'], 'every edge pair first touches at tick 180, substep 0, pass 0');
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale multi-car vectors');
  console.log({ bytes: json.length, ...summary });
}
