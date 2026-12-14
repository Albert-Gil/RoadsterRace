import "./register-source.mjs";
import { resolve } from "node:path";
import { pathToFileURL } from "node:url";

/**
 * CI run #333 open question: in the duel latency spec the host's car moved back about 9 m along its own line for 1.5 s
 * (room truth, no recovery). Both seats draw the coastal-launch centreline (55 points over 6 s), race one lap, and the
 * host presses Hop + Thrust about 1.5 s into the race, then Thrust six times 400 ms apart. This replays that race in the
 * room's own LocalRace over a sweep of press timings and reports every interval where a car's distance along its own
 * line falls by more than 1.5 m, with the contacts around it.
 *
 *   node --experimental-transform-types tools/duel-audit/replay-latency-reversal.mjs [--sweep 40]
 */
const get = path => import(pathToFileURL(resolve(".", path)));
const [{ findCircuit }, { compileRoute }, { LocalRace }, { projectToPolyline, cumulative }] = await Promise.all(
  ["src/content/circuits.ts", "src/core/route.ts", "src/core/local-race.ts", "src/core/geometry.ts"].map(get));
const args = Object.fromEntries(process.argv.slice(2).reduce((p, v, i, a) => v.startsWith("--") ? [...p, [v.slice(2), a[i + 1]]] : p, []));
const track = findCircuit("coastal-launch").track, step = Math.max(1, Math.floor(track.centerline.length / 54));
const samples = track.centerline.flatMap((p, i) => i % step === 0 || i === track.centerline.length - 1 ? [{ x: p.x, z: p.z, time: track.distances[i] / track.length * 6000 }] : []);
const compiled = compileRoute(samples, track);
if (!compiled.ok) throw Error(compiled.message);
const route = compiled.route, pts = route.points.map(p => ({ x: p.x, z: p.z })), dists = cumulative(pts);
const sweep = Number(args.sweep ?? 40);
let found = 0;
const affected = new Set();
for (let k = 0; k < sweep; k++) {
  // Press ticks: first pair at 90 ± jitter after the start; six Thrusts from 2 s later, 24 ticks apart (± jitter).
  const jitter = t => t + Math.round(((k * 7919 + t * 104729) % 25) - 12);
  const first = jitter(90 + k * 3), presses = new Map([[first, ["hop", "thrust"]]]);
  for (let i = 0; i < 6; i++) presses.set(jitter(first + 180 + i * 24), ["thrust"]);
  const race = new LocalRace([route, route], track, 1, 0);
  const history = race.racers.map(() => []);
  for (let tick = 0; tick < 60 * 45 && !race.racers.every(r => r.state.finished); tick++) {
    for (const ability of presses.get(tick) ?? []) ability === "hop" ? race.pressHop(0) : race.pressThrust(0);
    race.step();
    race.racers.forEach((r, seat) => {
      const s = r.state, prior = history[seat].at(-1)?.d;
      history[seat].push({ tick, d: projectToPolyline(s.position, pts, dists, prior === undefined ? undefined : prior).progress, speed: s.speed, rec: s.recoveryCount, contacts: race.contactCount, fin: s.finished });
    });
  }
  for (const [seat, h] of history.entries()) {
    // Worst fall over any 1.5 s window without a recovery.
    for (let i = 0, j = 0; i < h.length; i++) {
      while (h[i].tick - h[j].tick > 90) j++;
      const fall = h[j].d - h[i].d;
      if (fall > 1.5 && h[i].rec === h[j].rec && !h[i].fin && h[j].d < track.length - 20) {
        found++;
        affected.add(k);
        console.log(JSON.stringify({ sweep: k, seat, from: h[j].tick, to: h[i].tick, fromD: +h[j].d.toFixed(2), toD: +h[i].d.toFixed(2), speed: +h[i].speed.toFixed(2), contacts: [h[j].contacts, h[i].contacts], presses: [...presses.keys()] }));
        i += 90; j = i; if (i >= h.length) break;
      }
    }
  }
}
console.log(`reversals over 1.5 m: ${found} episodes across ${affected.size} of ${sweep} replays`);
