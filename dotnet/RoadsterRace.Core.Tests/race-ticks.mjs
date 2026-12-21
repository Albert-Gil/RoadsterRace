// NET-02.2a: per-tick vectors for the integrated single-car step beyond the corpus: the starting grid and the contact pass. Run from the repository root with Node 24,
// --experimental-transform-types and --import ./tools/duel-audit/register-source.mjs. Append --write only for intentional
// regeneration. CI only needs the resulting gzip.
//
// A single-car race has no grid (startingGrid runs for two or more cars), so the corpus never sets gridPending and
// commitMotion's grid hold is otherwise untested. In the isolated Q146 worker each race here is a one-car LocalRace on
// the circuit's corpus-u2 line whose car is then placed exactly as LocalRace places a multi-car grid: at gridPose(track,
// slot), heading along the gate, gridPending set. Per circuit:
//   grid-0, grid-1  the left and right front-row slots, with the corpus presses;
//   grid-held       slot 0 held still behind the line (pace limit 0 from tick 0, a car contact marked at tick 0, so
//                   stuck ticks count): the grid hold's stuck-tick recovery runs at tick 120, then the limit is lifted at
//                   tick 150.
// The multi-car grid allocation (startingGrid, rowLayout, staggeredGrid) is NET-02.2b.2 and is not exercised here.
//
// The contact pass: a single car's four passes per substep apply a zero correction, then separateBody's zero-length
// barrier sweep and the speed cap. In a race the sweep only moves a car that integrate left touching a barrier, which
// none of the 96 line variants below ever does; there the pass's only effect is recomputing a speed that a flight
// substep left stale, and commitMotion recomputes it again at once.
//   line races   CONTACT lists the NET-02.2a.6-.8 fixture lines on which that speed recomputation happens (found once by
//                counting, in the C# port, the passes that change position, velocity or speed over every distinct line
//                of those fixtures run for one lap with and without the corpus press schedule: eleven, all speed only, in
//                these nine races and none in the other 87), then pinned. They add flight, fall and recovery ticks.
//   passes       direct vectors of the pass itself, through the real stepRacers: a grounded car taken from the corpus
//                and .6 barrier races where it is within PASS_REACH of a barrier (only the barrier races come that close),
//                pushed PASS_REACH into it along the contact normal, with variants over the 43 m/s cap and with a -0
//                velocity component; and on the Hop lanes, a car in a permitted Hop above the lane's obstacle and the
//                same car in a ramp flight (see below). One substep is stepped with integrate replaced on that instance
//                by "no move" (it returns the position, as integrate returns the position before its move) and the car
//                is captured on entry to commitMotion, that is after the four passes.
//
// Each race records the stateHash v1 of every tick (index 0 before the first step).
import assert from 'node:assert/strict';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

const CORPUS = new URL('../../fixtures/net/corpus-u2/', import.meta.url);
const GRID_TICKS = 600, HOLD_UNTIL = 150, RACE_TICKS = 4800;
const FIXTURES = ['vehicle-ground', 'vehicle-flight', 'vehicle-recovery'];
const PASS_REACH = 0.3, PASS_PER_LINE = 4, PASS_SPACING = 90;
const encodeDeep = value => JSON.parse(JSON.stringify(value, (_, v) => encode(v)));
// [fixture, race id, corpus press schedule]
const CONTACT = [
  ['vehicle-ground', 'capitan-yosemite-barrier', false], ['vehicle-ground', 'capitan-yosemite-barrier', true],
  ['vehicle-flight', 'capitan-yosemite-fall', false], ['vehicle-flight', 'capitan-yosemite-jump-sentinel-creek-crest', true],
  ['vehicle-flight', 'san-diego-fleet-fall', false], ['vehicle-flight', 'san-diego-fleet-fall', true],
  ['vehicle-flight', 'san-diego-fleet-jump-main', true], ['vehicle-flight', 'snowy-tahoe-hop-forestry-trail', true],
  ['vehicle-recovery', 'san-diego-fleet-crash', false],
];
// The corpus schedule for seat 0 (net-corpus.ts pressesAt).
const scheduled = tick => [...(tick > 0 && tick % 300 === 0 ? ['thrust'] : []), ...(tick % 480 === 240 ? ['hop'] : [])];
const sample = r => Object.fromEntries([['x', r[0]], ['z', r[1]], ['time', r[2]], ['inputTime', r[3]], ['y', r[4]], ['courseProgress', r[5]], ['sectionId', r[6]]]
  .filter(([, v]) => v !== null));
const encode = v => typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? (Object.is(v, -0) ? '-0' : String(v)) : v;

export default async function twin({ circuits }) {
  const { LocalRace, gridPose } = await import('../../src/core/local-race.ts');
  const { RULES } = await import('../../src/core/rules.ts');
  const { compileRoute } = await import('../../src/core/route.ts');
  const { decodeSnapshot, stateHash } = await import('../../tools/duel-audit/net-corpus.ts');
  const { summary, fingerprint } = await import('./drawing-route.mjs');
  const { barrierContact } = await import('../../src/core/barriers.ts');
  const races = [];
  for (const file of readdirSync(CORPUS).filter(f => f.endsWith('-1p-1l.json.gz')).sort()) {
    const recorded = decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS)))));
    const track = circuits.find(c => c.id === recorded.circuit).track;
    const compiled = compileRoute(recorded.lines[0], track);
    assert.ok(compiled.ok, recorded.id);
    for (const [name, slot, held] of [['grid-0', 0, false], ['grid-1', 1, false], ['grid-held', 0, true]]) {
      const race = new LocalRace([compiled.route], track, recorded.laps, 0), car = race.racers[0];
      const pose = gridPose(track, slot);
      car.state.position = { x: pose.x, z: pose.z }; car.state.heading = pose.heading; car.gridPending = true;
      const script = held ? [[0, 'pace', 0], [0, 'contact'], [HOLD_UNTIL, 'pace', Infinity]] : [];
      const presses = recorded.presses.filter(p => p.tick < GRID_TICKS).map(p => [p.tick, p.ability]);
      const hashes = [stateHash(race)];
      const stats = { gridClearedAt: null, recoveries: [], finished: false };
      while (!race.finished && race.tick < GRID_TICKS) {
        for (const [tick, kind, value] of script) if (tick === race.tick) kind === 'pace' ? car.setPaceLimit(value) : car.markContact(race.tick * RULES.dt);
        for (const [tick, ability] of presses) if (tick === race.tick) ability === 'hop' ? race.pressHop(0) : race.pressThrust(0);
        race.step();
        for (const event of race.drainEvents()) if (event.type === 'recovery') stats.recoveries.push([race.tick, car.gridPending]);
        if (stats.gridClearedAt === null && !car.gridPending) stats.gridClearedAt = race.tick;
        hashes.push(stateHash(race));
      }
      stats.finished = race.finished;
      races.push({ id: `${recorded.circuit}-${name}`, kind: 'grid', circuit: recorded.circuit, corpus: recorded.id, laps: recorded.laps, slot,
        pose: [pose.x, pose.z, pose.heading].map(encode), script: script.map(s => s.map(encode)), presses, ticks: race.tick,
        hashes: hashes.join(''), stats });
    }
  }
  const fixtures = Object.fromEntries(FIXTURES.map(f => [f, JSON.parse(gunzipSync(readFileSync(new URL(`./${f}.json.gz`, import.meta.url))))]));
  for (const [fixture, source, pressing] of CONTACT) {
    const stored = fixtures[fixture].races.find(r => r.id === source);
    const track = circuits.find(c => c.id === stored.circuit).track;
    const compiled = compileRoute(stored.line.map(sample), track);
    assert.equal(fingerprint(summary(compiled)), stored.route, source + ' route');
    const race = new LocalRace([compiled.route], track, 1, 0), hashes = [stateHash(race)];
    while (!race.finished && race.tick < RACE_TICKS) {
      if (pressing) for (const ability of scheduled(race.tick)) ability === 'hop' ? race.pressHop(0) : race.pressThrust(0);
      race.step();
      race.drainEvents();
      hashes.push(stateHash(race));
    }
    races.push({ id: `${source}${pressing ? '-pressed' : ''}`, kind: 'contact', circuit: stored.circuit, fixture, source, route: stored.route,
      pressing, ticks: race.tick, hashes: hashes.join(''), stats: { finished: race.finished } });
  }
  const passes = [];
  // Hop lane obstacles per circuit: a car airborne in a Hop inside the lane may cross its obstacle.
  const pass = (id, route, track, laps, checkpoint, fixture, source) => {
    const race = new LocalRace([route], track, laps, 0), car = race.racers[0];
    car.restore(checkpoint);
    race.tick = checkpoint.state.tick;
    let captured = null;
    car.integrate = function () { return this.state.finished || this.state.tick * RULES.dt < this.state.recoveringUntil ? null : { ...this.state.position }; };
    const commit = car.commitMotion;
    car.commitMotion = function (...args) { if (!captured) captured = this.checkpoint(); return commit.apply(this, args); };
    race.step();
    assert.ok(captured, id + ' reaches commitMotion');
    passes.push({ id, circuit: track.id, fixture, source, laps, input: encodeDeep(checkpoint), output: encodeDeep(captured) });
  };
  for (const file of readdirSync(CORPUS).filter(f => f.endsWith('-1p-1l.json.gz')).sort()) {
    const recorded = decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS)))));
    const track = circuits.find(c => c.id === recorded.circuit).track;
    const lines = [['corpus', recorded.lines[0], recorded.laps, 'corpus-u2', recorded.id]];
    const barrier = fixtures['vehicle-ground'].races.find(r => r.id === `${recorded.circuit}-barrier`);
    if (barrier) lines.push(['barrier', barrier.line.map(sample), 1, 'vehicle-ground', barrier.id]);
    for (const [source, line, laps, fixture, lineId] of lines) {
      const route = compileRoute(line, track).route, race = new LocalRace([route], track, laps, 0), car = race.racers[0];
      const picked = [];
      while (!race.finished && race.tick < RACE_TICKS && picked.length < PASS_PER_LINE) {
        race.step();
        const st = car.state;
        if (st.movement !== 'grounded' || race.tick * RULES.dt < st.recoveringUntil || picked.length && race.tick - picked.at(-1) < PASS_SPACING) continue;
        const contact = barrierContact(st.position, st.heading, track, PASS_REACH, track.sections ? st.elevation : 0);
        if (!contact) continue;
        picked.push(race.tick);
        const base = car.checkpoint(), n = contact.normal, into = PASS_REACH;
        const moved = c => { c.state.position = { ...c.state.position, x: c.state.position.x - n.x * into, z: c.state.position.z - n.z * into }; return c; };
        const id = `${recorded.circuit}-${source}-${race.tick}`;
        pass(id, route, track, laps, moved(structuredClone(base)), fixture, lineId);
        const fast = moved(structuredClone(base)), v = fast.state.velocity, speed = Math.hypot(v.x, v.z) || 1;
        fast.state.velocity = { x: v.x / speed * 50, z: v.z / speed * 50 };
        pass(id + '-over-cap', route, track, laps, fast, fixture, lineId);
        const zero = moved(structuredClone(base));
        zero.state.velocity = { x: -0, z: zero.state.velocity.z };
        pass(id + '-negative-zero', route, track, laps, zero, fixture, lineId);
      }
    }
  }
  // Airborne states on every Hop lane race of vehicle-flight.json.gz: the car Hops 12 m before the lane's obstacle (the
  // first route distance inside the traversal whose capsule meets it) and is taken at its first substep airborne in that
  // Hop with the obstacle permitted (allowedHopBarriers) and within 2 m of it; it is set 0.25 m above the obstacle's top
  // (a permitted Hop clears an obstacle 0.15 m above it) and pushed PASS_REACH into its footprint. Variant: the same state
  // in a ramp flight, where the obstacle is a protected column at any height.
  const { sampleRoute } = await import('../../src/core/route.ts');
  let permittedStates = 0;
  for (const stored of fixtures['vehicle-flight'].races.filter(r => r.source === 'hop')) {
    const track = circuits.find(c => c.id === stored.circuit).track;
    const route = compileRoute(stored.line.map(sample), track).route;
    const traversal = route.hopShortcuts?.[0], shortcut = track.hopShortcuts?.find(h => h.id === traversal?.id);
    if (!shortcut?.obstacleId) continue;
    const obstacle = { ...track, barriers: track.barriers.filter(b => b.id === shortcut.obstacleId) };
    let at = null;
    for (let d = traversal.entryDistance; d <= traversal.exitDistance && at === null; d += 0.25) {
      const q = sampleRoute(route, d);
      if (barrierContact({ x: q.x, z: q.z }, q.heading, obstacle, 0, 0)) at = d;
    }
    if (at === null) continue;
    const race = new LocalRace([route], track, 1, 0), car = race.racers[0];
    let pressed = false, taken = null;
    while (!race.finished && race.tick < RACE_TICKS && !taken) {
      if (!pressed && car.state.distance >= at - 12) { race.pressHop(0); pressed = true; }
      race.step();
      const st = car.state;
      if (st.movement !== 'airborne' || st.flightOrigin !== 'hop') continue;
      if (!car.allowedHopBarriers().includes(shortcut.obstacleId)) continue;
      const contact = barrierContact(st.position, st.heading, obstacle, 2, 0);
      if (!contact) continue;
      taken = car.checkpoint();
      const push = 2 + PASS_REACH - contact.depth; // overlap at zero clearance becomes PASS_REACH
      const top = Math.max(...obstacle.barriers.map(b => (b.baseHeight ?? 0) + b.height));
      taken.state.elevation = top + 0.25;
      taken.state.position = { ...taken.state.position, x: taken.state.position.x - contact.normal.x * push, z: taken.state.position.z - contact.normal.z * push };
    }
    if (!taken) continue;
    permittedStates++;
    pass(`${stored.id}-hop`, route, track, 1, taken, 'vehicle-flight', stored.id);
    const ramp = structuredClone(taken);
    ramp.state.flightOrigin = 'ramp';
    pass(`${stored.id}-ramp`, route, track, 1, ramp, 'vehicle-flight', stored.id);
  }
  assert.ok(permittedStates > 0, 'no permitted Hop state');
  return { races, passes };
}

// Pinned: every grid race leaves the grid, and every held race recovers on the grid (back to the line) at tick 120.
function passCoverage(passes) {
  const moved = passes.filter(v => JSON.stringify(v.input.state.position) !== JSON.stringify(v.output.state.position));
  const capped = passes.filter(v => Math.hypot(v.output.state.velocity.x, v.output.state.velocity.z) <= 43 && Math.hypot(v.input.state.velocity.x, v.input.state.velocity.z) > 43);
  const zeroed = passes.filter(v => v.input.state.velocity.x === '-0' && v.output.state.velocity.x !== '-0');
  const hop = passes.filter(v => v.id.endsWith('-hop')), ramp = passes.filter(v => v.id.endsWith('-ramp'));
  const still = list => list.filter(v => JSON.stringify(v.input.state.position) === JSON.stringify(v.output.state.position)).length;
  return { passes: passes.length, moved: moved.length, capped: capped.length, zeroed: zeroed.length, hopStill: `${still(hop)}/${hop.length}`, rampStill: `${still(ramp)}/${ramp.length}` };
}

function coverage(all) {
  const races = all.filter(r => r.kind === 'grid'), contact = all.filter(r => r.kind === 'contact');
  assert.equal(races.length, 30);
  assert.equal(contact.length, CONTACT.length);
  for (const race of contact) assert.ok(race.stats.finished, race.id + ' finishes');
  for (const race of races) {
    assert.equal(race.ticks, GRID_TICKS, race.id + ' ticks');
    assert.ok(race.stats.gridClearedAt > 0, race.id + ' leaves the grid');
    if (race.id.endsWith('-held')) {
      assert.deepEqual(race.stats.recoveries[0], [120, false], race.id + ' recovers on the grid at tick 120');
      assert.equal(race.stats.gridClearedAt, 120, race.id + ' the recovery ends the grid hold');
    } else assert.ok(race.stats.gridClearedAt < HOLD_UNTIL, race.id + ' crosses the line under way');
  }
  return { gridClearedAt: [...new Set(races.map(r => r.stats.gridClearedAt))].sort(), contactTicks: Object.fromEntries(contact.map(r => [r.id, r.ticks])) };
}

if (isMainThread) {
  const { result } = await runDeterministicTask(new URL(import.meta.url));
  const json = JSON.stringify({ version: 1, rules: 22, compiler: 21, stateHash: 1, ...result });
  const path = new URL('./race-ticks.json.gz', import.meta.url);
  const cleared = coverage(result.races), passes = passCoverage(result.passes);
  // Pinned: seven grounded states on six circuits (three variants each) all pushed out, seven permitted Hops left alone
  // and the same seven states in a ramp flight pushed out.
  assert.deepEqual(passes, { passes: 35, moved: 28, capped: 6, zeroed: 7, hopStill: '7/7', rampStill: '0/7' }, 'Contact pass coverage changed');
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale race-tick vectors');
  console.log({ bytes: json.length, races: result.races.length, ...cleared, ...passes });
}
