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
 * five-second ghost: the mean distance from each car to its nearest other car, the share of car pairs per substep whose
 * centres are within 2 car lengths (the only pairs a narrow test can touch), car impacts and scrapes, and the step time.
 * It also counts, over the whole race, the pair tests the all-pairs loop attempts (enabled pairs × contact passes, with
 * `enabled` rebuilt from the state at the start of each substep, so a car that enters water recovery during that
 * substep's integration is still counted), the swept tests (enabled pairs on pass 0) and the surviving contacts
 * (resolved pair contacts, from `markContact`, two calls per contact).
 * Profile it with --cpu-prof and `summarize-cpu-profile.mjs --within stepRacers --inclusive "vehicleContact|sweptContact"`
 * for the car-to-car share without double counting the nested calls.
 */
const args = Object.fromEntries(process.argv.slice(2).reduce((pairs, value, i, all) => (value.startsWith("--") ? [...pairs, [value.slice(2), all[i + 1]]] : pairs), []));
const circuits = (args.circuits ?? "golden-gate,la-nights,coastal-launch").split(","), seats = (args.seats ?? "6,8").split(",").map(Number);
const starts = (args.starts ?? "pack,varied,spread").split(","), laps = Number(args.laps ?? 3);
const get = path => import(pathToFileURL(resolve(".", path)));
const [{ findCircuit }, { compileRoute, createPracticeSamples }, { RaceSimulation }, { stepRacers, createContactLog }, { RULES }, { CONTACT_RULES }, { gridPose }] = await Promise.all(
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
  let markCalls = 0, attempted = 0, swept = 0;
  for (const racer of racers) { const mark = racer.markContact.bind(racer); racer.markContact = now => { markCalls++; mark(now); }; }
  let ticks = 0, nearest = 0, nearestSamples = 0, pairs = 0, closePairs = 0, scrapes = 0, stepMs = 0;
  for (let tick = 0; tick < 60 * 60 * 15 && !racers.every(r => r.state.finished); tick++) {
    const time = tick * RULES.dt;
    for (let sub = 0; sub < 2; sub++) {
      const now = time + sub * RULES.dt / 2;
      if (now < CONTACT_RULES.ghostStartSeconds) continue;
      const k = racers.filter(r => !r.state.finished && now >= r.state.recoveringUntil && !r.state.recoveryWaiting).length, p = k * (k - 1) / 2;
      swept += p; attempted += p * CONTACT_RULES.passes;
    }
    const t0 = performance.now();
    stepRacers(racers, track, time, log);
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
    closePairShare: +(closePairs / Math.max(1, pairs) * 100).toFixed(1), impacts: log.count, scrapes,
    attemptedPairs: attempted, sweptTests: swept, contacts: markCalls / 2, contactShare: +(markCalls / 2 / Math.max(1, attempted) * 100).toFixed(2), finished: racers.filter(r => r.state.finished).length };
}
const warmUp = circuit => contactRace(circuit, 2, "varied"); // JIT and per-track caches; excluded from profiles with --without warmUp
for (const circuit of circuits) { warmUp(circuit); for (const start of starts) for (const n of seats) console.log(JSON.stringify(contactRace(circuit, n, start))); }
