import "./register-source.mjs";
import { resolve } from "node:path";
import { pathToFileURL } from "node:url";

/**
 * Car-to-car workload of a room step, before deciding on the deferred broad phase (plan §9 O6; review
 * docs/reviews/2026-11-29-codex-b05-barriers.md finding 5).
 *
 *   node --experimental-transform-types tools/duel-audit/probe-car-contacts.mjs --circuits golden-gate,la-nights,coastal-launch --seats 6,8 --starts pack,varied,spread [--laps 3]
 *
 * Starts: `pack` = every car on the same practice line from the four-abreast grid (contact-heavy); `varied` = lines of
 * 7 + 0.15 × seat s (the benchmark's varied mode, same grid); `spread` = lines of 7 + 0.75 × seat s, a controlled
 * spread: the pace gap grows each lap, so the pack separates after ghosting. For each race it reports, after the
 * starting ghost period (CONTACT_RULES): the mean distance from each car to its nearest other car, the share of car pairs per substep whose
 * centres are within 2 car lengths (the only pairs a narrow test can touch), car impacts and scrapes, and the step time.
 * With --count it also reports the solver's own counters (`stepRacersUsing(..., counters)` in src/core/stepping.ts):
 * recovery occupancy tests, eligible pairs per pass, broad-phase rejects, swept tests, narrow tests and accepted pair
 * contacts; counting adds work, so time with a separate run without --count. --mode all-pairs|boxes picks the
 * broad phase (default: the build's BROAD_PHASE).
 * Profile it with --cpu-prof and `summarize-cpu-profile.mjs --within stepRacersUsing --without warmUp --wrapper contactRace --inclusive "vehicleContact|sweptContact"`
 * for the car-to-car share without double counting the nested calls.
 */
const args = Object.fromEntries(process.argv.slice(2).reduce((pairs, value, i, all) => (value.startsWith("--") ? [...pairs, [value.slice(2), all[i + 1]]] : pairs), []));
const circuits = (args.circuits ?? "golden-gate,la-nights,coastal-launch").split(","), seats = (args.seats ?? "6,8").split(",").map(Number);
const starts = (args.starts ?? "pack,varied,spread").split(","), laps = Number(args.laps ?? 3), count = process.argv.includes("--count");
const get = path => import(pathToFileURL(resolve(".", path)));
const [{ findCircuit }, { compileRoute, createPracticeSamples }, { RaceSimulation }, { stepRacersUsing, BROAD_PHASE, createContactLog }, { RULES }, { CONTACT_RULES }, { gridPose }] = await Promise.all(
  ["src/content/circuits.ts", "src/core/route.ts", "src/core/simulation.ts", "src/core/stepping.ts", "src/core/rules.ts", "src/core/vehicle-contact.ts", "src/core/local-race.ts"].map(get));

function contactRace(circuit, n, start) {
  const track = findCircuit(circuit).track;
  const routes = Array.from({ length: n }, (_, seat) => {
    const seconds = start === "pack" ? undefined : start === "varied" ? 7 + seat * 0.15 : 7 + seat * 0.75;
    const compiled = compileRoute(createPracticeSamples(track, seconds), track);
    if (!compiled.ok) throw Error(`${circuit}: ${compiled.message}`);
    return compiled.route;
  });
  const racers = routes.map(route => new RaceSimulation(route, track, laps));
  racers.forEach((racer, i) => {
    const pose = gridPose(track, 0, ((i % 4) - 1.5) * (track.carWidth + 0.45), Math.floor(i / 4));
    racer.state.position = { x: pose.x, z: pose.z }; racer.state.heading = pose.heading; racer.gridPending = true;
  });
  const log = createContactLog(), near = 2 * track.carLength;
  const mode = args.mode ?? BROAD_PHASE, counters = count ? { occupancyTests: 0, eligiblePairs: 0, broadRejects: 0, sweptTests: 0, narrowTests: 0, accepted: 0 } : undefined;
  let ticks = 0, nearest = 0, nearestSamples = 0, pairs = 0, closePairs = 0, scrapes = 0, stepMs = 0;
  for (let tick = 0; tick < 60 * 60 * 15 && !racers.every(r => r.state.finished); tick++) {
    const time = tick * RULES.dt;
    const t0 = performance.now();
    stepRacersUsing(mode, racers, track, time, log, counters);
    stepMs += performance.now() - t0; ticks++;
    scrapes += log.events.filter(e => e.type === "scrape").length; log.events.length = 0;
    if (time < CONTACT_RULES.ghostStartSeconds) continue;
    const live = racers.filter(r => !r.state.finished).map(r => r.state.position);
    for (let i = 0; i < live.length; i++) {
      let best = Infinity;
      for (let j = 0; j < live.length; j++) if (j !== i) {
        const d = Math.hypot(live[i].x - live[j].x, live[i].z - live[j].z); best = Math.min(best, d);
        if (j > i) { pairs++; if (d < near) closePairs++; }
      }
      if (best < Infinity) { nearest += best; nearestSamples++; }
    }
  }
  return { circuit, seats: n, start, ticks, meanStepMs: +(stepMs / ticks).toFixed(3), meanNearestM: +(nearest / Math.max(1, nearestSamples)).toFixed(1),
    closePairShare: +(closePairs / Math.max(1, pairs) * 100).toFixed(1), mode, impacts: log.count, scrapes, ...(counters ?? {}), finished: racers.filter(r => r.state.finished).length };
}
const warmUp = circuit => contactRace(circuit, 2, "varied"); // JIT and per-track caches; excluded from profiles with --without warmUp
for (const circuit of circuits) { warmUp(circuit); for (const start of starts) for (const n of seats) console.log(JSON.stringify(contactRace(circuit, n, start))); }
