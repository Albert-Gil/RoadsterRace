import "./register-source.mjs";
import { resolve } from "node:path";
import { pathToFileURL } from "node:url";

/**
 * Candidate counts for the surface's centre-line query (plan B05 change 3; review
 * docs/reviews/2026-11-29-codex-b05-barriers.md finding 4), on the positions cars actually occupy in a race.
 *
 *   node --experimental-transform-types tools/duel-audit/count-centre-line-candidates.mjs --circuits golden-gate,la-nights,coastal-launch,lax --seats 6
 *
 * For each car position (every tick of a pack-start race, after the grid) it counts, per query:
 * - original: rings visited and segments scored by `nearbySegments`, plus the second projection pass over the same
 *   candidates in `projectToPolylineNear` (so each candidate is projected twice);
 * - reuse: the same rings and candidates, each projected once (`polylineDistanceNear`);
 * - seeded: the same rings and candidates, starting from the car's previous winning segment, with candidates whose
 *   planar box is already farther than the best skipped before projecting.
 * It also checks that all three give the same distance. Counts come from a copy of the loops with counters, run on
 * the current source's grid; timing is measured separately with bench-seats.mjs.
 */
const args = Object.fromEntries(process.argv.slice(2).reduce((pairs, value, i, all) => (value.startsWith("--") ? [...pairs, [value.slice(2), all[i + 1]]] : pairs), []));
const circuits = (args.circuits ?? "golden-gate,la-nights,coastal-launch,lax").split(","), seats = Number(args.seats ?? 6), laps = Number(args.laps ?? 1);
const get = path => import(pathToFileURL(resolve(".", path)));
const [{ findCircuit }, { compileRoute, createPracticeSamples }, { RaceSimulation }, { stepRacers, createContactLog }, { RULES }, { gridPose }, nearest, geometry] = await Promise.all(
  ["src/content/circuits.ts", "src/core/route.ts", "src/core/simulation.ts", "src/core/stepping.ts", "src/core/rules.ts", "src/core/local-race.ts", "src/core/nearest.ts", "src/core/geometry.ts"].map(get));
const { clamp, lerp } = geometry, CELL = 16;

function segmentDistance(p, a, b) {
  const dx = b.x - a.x, dz = b.z - a.z, t = clamp(((p.x - a.x) * dx + (p.z - a.z) * dz) / (dx * dx + dz * dz || 1), 0, 1);
  return Math.hypot(p.x - lerp(a.x, b.x, t), p.z - lerp(a.z, b.z, t));
}
/** The ring search with counters; `seed` (index) and `boxes` enable the seeded pruning. */
function search(p, points, g, seed, boxes) {
  let best = Infinity, winner = -1, rings = 0, candidates = 0, projected = 0;
  const count = g.stamp.length;
  if (seed >= 0) { best = segmentDistance(p, points[seed], points[seed + 1]); winner = seed; projected++; }
  const score = i => {
    candidates++;
    if (boxes && best < Infinity) {
      const ex = Math.max(boxes[i * 4] - p.x, 0, p.x - boxes[i * 4 + 1]), ez = Math.max(boxes[i * 4 + 2] - p.z, 0, p.z - boxes[i * 4 + 3]);
      if (ex * ex + ez * ez > (best + 1e-6) * (best + 1e-6)) return;
    }
    projected++;
    const d = segmentDistance(p, points[i], points[i + 1]);
    if (d < best || (d === best && i < winner)) { best = d; winner = i; }
  };
  const ix = Math.floor((p.x - g.minX) / CELL), iz = Math.floor((p.z - g.minZ) / CELL), visit = ++g.visit;
  for (let r = 0; ; r++) {
    rings++;
    for (let z = iz - r; z <= iz + r; z++) {
      if (z < 0 || z >= g.rows) continue;
      const step = z === iz - r || z === iz + r ? 1 : 2 * r || 1;
      for (let x = ix - r; x <= ix + r; x += step) { if (x < 0 || x >= g.cols) continue; for (const i of g.cells[z * g.cols + x]) { if (g.stamp[i] === visit) continue; g.stamp[i] = visit; score(i); } }
    }
    if (best < r * CELL - 1e-6 || (ix - r <= 0 && iz - r <= 0 && ix + r >= g.cols - 1 && iz + r >= g.rows - 1)) break;
    if ((2 * r + 3) ** 2 > count) { for (let i = 0; i < count; i++) if (g.stamp[i] !== visit) score(i); break; }
  }
  return { best, winner, rings, candidates, projected };
}

for (const circuit of circuits) {
  const track = findCircuit(circuit).track, points = track.centerline;
  if (track.sections) { console.log(JSON.stringify({ circuit, note: "sections: surface uses locateRoad, unchanged" })); continue; }
  const routes = Array.from({ length: seats }, () => { const c = compileRoute(createPracticeSamples(track), track); if (!c.ok) throw Error(c.message); return c.route; });
  const racers = routes.map(route => new RaceSimulation(route, track, laps));
  racers.forEach((racer, i) => { const pose = gridPose(track, 0, ((i % 4) - 1.5) * (track.carWidth + 0.45), Math.floor(i / 4)); racer.state.position = { x: pose.x, z: pose.z }; racer.state.heading = pose.heading; racer.gridPending = true; });
  const g = nearest.segmentGrid(points.length - 1, i => [points[i], points[i + 1]]), boxes = new Float64Array((points.length - 1) * 4);
  for (let i = 0; i < points.length - 1; i++) boxes.set([Math.min(points[i].x, points[i + 1].x), Math.max(points[i].x, points[i + 1].x), Math.min(points[i].z, points[i + 1].z), Math.max(points[i].z, points[i + 1].z)], i * 4);
  const seeds = racers.map(() => -1), log = createContactLog(), totals = { queries: 0, rings: 0, candidates: 0, originalProjections: 0, reuseProjections: 0, seededProjections: 0, mismatches: 0 };
  for (let tick = 0; tick < 60 * 60 * 15 && !racers.every(r => r.state.finished); tick++) {
    stepRacers(racers, track, tick * RULES.dt, log); log.events.length = 0;
    racers.forEach((r, k) => {
      if (r.state.finished) return;
      const p = r.state.position, plain = search(p, points, g, -1), seeded = search(p, points, g, seeds[k], boxes);
      const reference = nearest.projectToPolylineNear(p, points, track.distances).distance;
      seeds[k] = seeded.winner;
      totals.queries++; totals.rings += plain.rings; totals.candidates += plain.candidates;
      totals.originalProjections += 2 * plain.candidates; totals.reuseProjections += plain.projected; totals.seededProjections += seeded.projected;
      if (plain.best !== reference || seeded.best !== reference || seeded.rings !== plain.rings || seeded.candidates !== plain.candidates) totals.mismatches++;
    });
  }
  const per = k => +(totals[k] / totals.queries).toFixed(2);
  console.log(JSON.stringify({ circuit, seats, laps, queries: totals.queries, ringsPerQuery: per("rings"), candidatesPerQuery: per("candidates"), projectionsPerQuery: { original: per("originalProjections"), reuse: per("reuseProjections"), seeded: per("seededProjections") }, mismatches: totals.mismatches }));
}
