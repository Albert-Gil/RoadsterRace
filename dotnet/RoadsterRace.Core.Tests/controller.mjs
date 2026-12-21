// NET-02.5.3: vectors for the CPU controller in real traffic. Run from the repository root with Node 24,
// --experimental-transform-types and --import ./tools/duel-audit/register-source.mjs. Append --write only for intentional
// regeneration. CI only needs the resulting gzip. Everything runs in the isolated Q146 worker on the canonical tracks.
//
// The Solo races exercise the controller only along the CPU's own path, where it Hops rarely. Here every multi-car
// corpus-2 race (fixtures/net/corpus-u2: drawn lines, scripted presses, contacts and overtakes) is replayed tick by
// tick, and before each tick's presses the controller is asked, for every seat, what it would decide:
//   hop      shouldComputerHop, a string of 0 and 1 (tick-major, seat-minor);
//   thrust   shouldComputerThrust, likewise;
//   pace     computerPaceLimit, as the SHA-256 of the little-endian doubles (Infinity included), with the count of
//            finite limits and of limits set by traffic (the traffic gap rule binding).
// The decisions are only asked: the races run exactly as recorded, and the generator checks every tick hash.
//
// hop       a synthetic set for the Hop flight prediction, which real traffic reaches rarely: on every circuit, for the
//           opponent-0 CPU line of each difficulty (seed 20261213), a two-car race on that line past the starting ghost
//           (tick 600) with car 0 grounded on the line every 8 m at 14, 24 and 34 m/s (position, heading and velocity
//           from the line, elevation from groundHeight) and car 1 grounded 9.9 m further along it, 2 m/s slower (at the
//           edge of the blocking range and closing speed, so the landing spot is about 8 m clear on straights):
//           shouldComputerHop(race, 0) as a string of 0 and 1 (landing time, support, slope, curvature, heading,
//           barriers and the landing spot).
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

const CORPUS = new URL('../../fixtures/net/corpus-u2/', import.meta.url);

export default async function twin({ circuits }) {
  const { LocalRace } = await import('../../src/core/local-race.ts');
  const { compileRoute } = await import('../../src/core/route.ts');
  const { computerPaceLimit, computerRoute, computerTraffic, shouldComputerHop, shouldComputerThrust } = await import('../../src/core/computer.ts');
  const { sampleRoute } = await import('../../src/core/route.ts');
  const { groundHeight } = await import('../../src/core/support.ts');
  const { decodeSnapshot, stateHash } = await import('../../tools/duel-audit/net-corpus.ts');
  const corpus = readdirSync(CORPUS).filter(f => f.endsWith('.json.gz')).sort()
    .map(file => decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS))))))
    .filter(race => race.lines.length > 1);
  assert.equal(corpus.length, 36);
  const races = [];
  for (const recorded of corpus) {
    const track = circuits.find(c => c.id === recorded.circuit).track;
    const routes = recorded.lines.map(line => { const c = compileRoute(line, track); assert.ok(c.ok); return c.route; });
    const race = new LocalRace(routes, track, recorded.laps, recorded.gridRotation);
    const byTick = new Map();
    for (const p of recorded.presses) byTick.set(p.tick, [...(byTick.get(p.tick) ?? []), p]);
    const hashes = [stateHash(race)];
    let hop = '', thrust = '', finite = 0, traffic = 0;
    const pace = createHash('sha256'), buffer = Buffer.alloc(8);
    while (!race.finished && race.tick < recorded.ticks) {
      for (let seat = 0; seat < race.racers.length; seat++) {
        hop += shouldComputerHop(race, seat) ? '1' : '0';
        thrust += shouldComputerThrust(race, seat) ? '1' : '0';
        const limit = computerPaceLimit(race, seat);
        buffer.writeDoubleLE(limit); pace.update(buffer);
        if (Number.isFinite(limit)) finite++;
        if (computerTraffic(race, seat) && race.racers[seat].state.movement === 'grounded') traffic++;
      }
      for (const p of byTick.get(race.tick) ?? []) p.ability === 'hop' ? race.pressHop(p.seat) : race.pressThrust(p.seat);
      race.step();
      race.drainEvents();
      hashes.push(stateHash(race));
    }
    assert.equal(hashes.join(''), recorded.hashes, `${recorded.id}: asking the controller must not change the race`);
    races.push({ id: recorded.id, seats: race.racers.length, ticks: race.tick, hop, thrust, pace: pace.digest('hex'), finite, traffic });
  }
  const hop = [];
  for (const { id, track } of circuits) for (const difficulty of ['easy', 'normal', 'hard']) {
    const route = computerRoute(track, difficulty, 0, 20261213);
    const race = new LocalRace([route, route], track, 1, 0);
    race.tick = 600;
    const place = (state, distance, speed) => {
      const p = sampleRoute(route, distance);
      state.position = { x: p.x, z: p.z };
      state.heading = p.heading;
      state.velocity = { x: Math.sin(p.heading) * speed, z: Math.cos(p.heading) * speed };
      state.speed = speed;
      state.distance = distance;
      state.movement = 'grounded';
      state.elevation = groundHeight(state.position, track);
    };
    let bits = '';
    for (const speed of [14, 24, 34]) for (let d = 0; d < route.length; d += 8) {
      place(race.racers[0].state, d, speed);
      place(race.racers[1].state, d + 9.9, speed - 2);
      bits += shouldComputerHop(race, 0) ? '1' : '0';
    }
    hop.push({ circuit: id, difficulty, bits });
  }
  return { races, hop };
}

if (isMainThread) {
  const { result } = await runDeterministicTask(new URL(import.meta.url));
  const json = JSON.stringify({ version: 1, rules: 22, compiler: 21, contact: 3, computer: 4, ...result });
  const path = new URL('./controller.json.gz', import.meta.url);
  const count = (key, bit) => result.races.reduce((n, r) => n + [...r[key]].filter(b => b === bit).length, 0);
  const summary = { races: result.races.length, decisions: result.races.reduce((n, r) => n + r.hop.length, 0), hopYes: count('hop', '1'),
    thrustYes: count('thrust', '1'), finitePace: result.races.reduce((n, r) => n + r.finite, 0), trafficPace: result.races.reduce((n, r) => n + r.traffic, 0) };
  summary.syntheticHops = result.hop.reduce((n, h) => n + h.bits.length, 0);
  summary.syntheticHopYes = result.hop.reduce((n, h) => n + [...h.bits].filter(b => b === '1').length, 0);
  assert.ok(summary.hopYes > 0 && summary.thrustYes > 0 && summary.trafficPace > 0, 'the vectors must reach every decision');
  assert.ok(summary.syntheticHopYes > 0 && summary.syntheticHopYes < summary.syntheticHops, 'the Hop set must include both outcomes');
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale controller vectors');
  console.log({ bytes: json.length, ...summary });
}
