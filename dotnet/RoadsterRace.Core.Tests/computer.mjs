// NET-02.5.2: vectors for the CPU planner beyond the route fixtures. Run from the repository root with Node 24,
// --experimental-transform-types and --import ./tools/duel-audit/register-source.mjs. Append --write only for intentional
// regeneration. CI only needs the resulting gzip. Everything runs in the isolated Q146 worker on the canonical tracks.
//
// profile   the constants of src/core/computer.ts and CPU_DRIVERS (src/core/session.ts).
// cases     for every NET-02.5.1 CPU route (ten circuits, easy/normal/hard, opponents 0-2, seed 20261213):
//             grip     the planned-grip profile plannedGrip builds (sampleSurface(sampleRoute(route, i / count * length))
//                      .grip for i = 0..count, count = ceil(length / gripSampleSpacing)); plannedGrip itself is private,
//                      so this is its expression, and the thrust decisions below exercise the real function;
//             thrust   shouldComputerThrust on a one-car race of that route (no traffic) with the car at every 6 m of the
//                      route at 12, 22 and 32 m/s, as a string of 0 and 1: horizon, burst prediction, curvature, the
//                      in-flight skip, the planned (lower-neighbour) grip and the per-circuit thrust share.
// lines    the same grip profile and decisions for every distinct drawn corpus-2 line (fixtures/net/corpus-u2), compiled
//           by compileRoute: unlike the CPU lines, some of them run onto sand, so the profile has surface transitions and
//           the lower-neighbour lookup matters.
// weave    per circuit, the practice line weaving 12 m either side of its course (four sine periods), stored as samples
//           ([x, z, time, inputTime, y, courseProgress, sectionId]) and compiled: many road-to-sand transitions, so the
//           lower-neighbour lookup decides real thrust outcomes.
// The generator also checks that every route equals its stored fixtures/net/cpu route.
import assert from 'node:assert/strict';
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

const CPU = new URL('../../fixtures/net/cpu/', import.meta.url);
const CORPUS = new URL('../../fixtures/net/corpus-u2/', import.meta.url);
const SPEEDS = [12, 22, 32], SPACING = 6;
// Signed zero and non-finite numbers survive as strings ("-0"), as in multi-car.mjs.
const encode = v => typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? (Object.is(v, -0) ? '-0' : String(v)) : v;

export default async function twin({ circuits }) {
  const { AI_DRIVING, AI_TUNING, COMPUTER_VERSION, TRACK_AI_TUNING, computerRoute, shouldComputerThrust } =
    await import('../../src/core/computer.ts');
  const { CPU_DRIVERS } = await import('../../src/core/session.ts');
  const { LocalRace } = await import('../../src/core/local-race.ts');
  const { compileRoute, createPracticeSamples, sampleRoute } = await import('../../src/core/route.ts');
  const { decodeSnapshot } = await import('../../tools/duel-audit/net-corpus.ts');
  const { sampleSurface } = await import('../../src/core/simulation.ts');
  const index = JSON.parse(readFileSync(new URL('index.json', CPU)));
  const vectors = (route, track) => {
    const count = Math.ceil(route.length / AI_DRIVING.gripSampleSpacing);
    const grip = Array.from({ length: count + 1 }, (_, i) => sampleSurface(sampleRoute(route, i / count * route.length), track).grip);
    const race = new LocalRace([route], track, 1);
    const s = race.racers[0].state;
    let thrust = '';
    for (const speed of SPEEDS) for (let d = 0; d < route.length; d += SPACING) {
      s.distance = d;
      s.speed = speed;
      thrust += shouldComputerThrust(race, 0) ? '1' : '0';
    }
    return { grip, thrust };
  };
  const cases = [];
  for (const entry of index.circuits) {
    const track = circuits.find(c => c.id === entry.id).track;
    const stored = JSON.parse(gunzipSync(readFileSync(new URL(entry.file, CPU))));
    for (const c of stored.cases) {
      const route = computerRoute(track, c.difficulty, c.opponent, c.seed);
      assert.equal(JSON.stringify(route), JSON.stringify(c.route), `${entry.id}/${c.difficulty}/${c.opponent}: stale CPU fixture`);
      cases.push({ circuit: entry.id, difficulty: c.difficulty, opponent: c.opponent, seed: c.seed, ...vectors(route, track) });
    }
  }
  const lines = [], seen = new Set();
  for (const file of readdirSync(CORPUS).filter(f => f.endsWith('.json.gz')).sort()) {
    const race = decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(file, CORPUS)))));
    const track = circuits.find(c => c.id === race.circuit).track;
    race.lines.forEach((line, seat) => {
      const key = race.circuit + JSON.stringify(line);
      if (seen.has(key)) return;
      seen.add(key);
      const compiled = compileRoute(line, track);
      assert.ok(compiled.ok, `${race.id} seat ${seat}`);
      lines.push({ race: race.id, seat, ...vectors(compiled.route, track) });
    });
  }
  const weave = circuits.map(({ id, track }) => {
    const raw = createPracticeSamples(track, 7, false);
    const samples = raw.map((p, i, a) => {
      const before = a[Math.max(0, i - 1)], after = a[Math.min(a.length - 1, i + 1)];
      const d = Math.hypot(after.x - before.x, after.z - before.z) || 1, offset = 12 * Math.sin(i / (a.length - 1) * Math.PI * 8);
      return { ...p, x: p.x - (after.z - before.z) / d * offset, z: p.z + (after.x - before.x) / d * offset };
    });
    const compiled = compileRoute(samples, track);
    assert.ok(compiled.ok, `${id} weave: ${compiled.message}`);
    const rows = samples.map(p => [p.x, p.z, p.time, p.inputTime ?? null, p.y ?? null, p.courseProgress ?? null, p.sectionId ?? null].map(encode));
    return { circuit: id, samples: rows, ...vectors(compiled.route, track) };
  });
  const profile = { computer: COMPUTER_VERSION, tuning: AI_TUNING, trackTuning: TRACK_AI_TUNING, driving: AI_DRIVING,
    drivers: CPU_DRIVERS.map(d => ({ name: d.name, paint: d.paint })) };
  return { profile, speeds: SPEEDS, spacing: SPACING, cases, lines, weave };
}

if (isMainThread) {
  const { result } = await runDeterministicTask(new URL(import.meta.url));
  const json = JSON.stringify({ version: 1, rules: 22, compiler: 21, ...result });
  const path = new URL('./computer.json.gz', import.meta.url);
  const all = [...result.cases, ...result.lines, ...result.weave];
  const ones = all.reduce((n, c) => n + [...c.thrust].filter(b => b === '1').length, 0);
  const decisions = all.reduce((n, c) => n + c.thrust.length, 0);
  const transitions = list => list.reduce((n, c) => n + c.grip.filter((g, i) => i && g !== c.grip[i - 1]).length, 0);
  assert.equal(result.cases.length, 90);
  assert.ok(ones > 0 && ones < decisions, 'the thrust decisions must include both outcomes');
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale computer vectors');
  assert.equal(transitions(result.cases), 0, 'the CPU lines stay on the road surface (recorded as a limit)');
  assert.ok(transitions(result.weave) > 100, 'the weaving lines must cross many surface transitions');
  console.log({ bytes: json.length, cases: result.cases.length, lines: result.lines.length,
    gripValues: all.reduce((n, c) => n + c.grip.length, 0), lineTransitions: transitions(result.lines), weaveTransitions: transitions(result.weave), decisions, thrustYes: ones });
}
