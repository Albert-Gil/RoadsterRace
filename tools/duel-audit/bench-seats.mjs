import "./register-source.mjs";
import { getMessageBytes, Protocol } from "@colyseus/core";
import { execSync } from "node:child_process";
import { createHash } from "node:crypto";
import { appendFileSync, readdirSync, readFileSync, statSync, writeFileSync } from "node:fs";
import { cpus, platform, release, totalmem } from "node:os";
import { relative, resolve, sep } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

/**
 * Room simulation cost for 2–8 seats (plan docs/plans/pending/private-multiplayer-2.md, backlog B01).
 *
 *   node --experimental-transform-types tools/duel-audit/bench-seats.mjs [options]
 *     --circuits coastal-launch,golden-gate,snowy-tahoe,lax   circuits to measure
 *     --seats 2-8                                              seat range (or a list: 2,4,6)
 *     --start pack|varied|spread|both|<list>                   pack: every car on the same practice line (contact-heavy);
 *                                                              varied: lines of 7 + 0.15 × seat s as in the audit;
 *                                                              spread: lines of 7 + 0.75 × seat s (the pack separates
 *                                                              after ghosting; probe-car-contacts.mjs); both = pack,varied
 *     --laps 3 --reps 3                                        laps per race, measured repetitions
 *     --base ../RoadsterRace-base                              optional baseline checkout: both builds alternate in one process
 *     --out results.jsonl                                      JSON lines (first line: machine and commits)
 *
 * It calls the shared fixed step (`stepRacers`) directly, so it runs more than four cars before `LocalRace` allows it;
 * cars start four abreast in rows 7.38 m apart, as the plan's two-row grid. Every third tick it packs a frame with the
 * real protocol and Colyseus encoder. Compare ratios across machines, not absolute times.
 */
const args = Object.fromEntries(process.argv.slice(2).reduce((pairs, value, i, all) => (value.startsWith("--") ? [...pairs, [value.slice(2), all[i + 1]]] : pairs), []));
const circuits = (args.circuits ?? "coastal-launch,golden-gate,snowy-tahoe,lax").split(",");
const seats = (args.seats ?? "2-8").includes("-") ? (([a, b]) => Array.from({ length: b - a + 1 }, (_, i) => a + i))(args.seats?.split("-").map(Number) ?? [2, 8]) : args.seats.split(",").map(Number);
const starts = args.start === "both" || !args.start ? ["pack", "varied"] : args.start.split(",");
const laps = Number(args.laps ?? 3), reps = Number(args.reps ?? 3), out = args.out;

/**
 * Exact source identity of a build (review docs/reviews/2026-11-29-codex-b05-branch-b28b-follow-up.md finding 1): a
 * SHA-256 over every file under src/, sorted, the checkout's commit (short and full) and whether src/ has uncommitted
 * changes, so a working-tree candidate is distinguishable from its parent commit.
 * Conventions (review docs/reviews/2026-11-29-codex-b05-barriers.md finding 3), so the same tree hashes the same on any
 * OS: each file contributes its path relative to the checkout with "/" separators and a leading "/" (e.g.
 * "/src/core/barriers.ts"), then its bytes, with CRLF read as LF for text files (no NUL byte), since a Windows
 * checkout may convert line endings. Linux checkouts of this repository (LF) hash identically to earlier records.
 */
function sourceIdentity(root) {
  const files = [];
  const walk = dir => { for (const name of readdirSync(dir)) { const path = resolve(dir, name); if (statSync(path).isDirectory()) walk(path); else files.push(path); } };
  walk(resolve(root, "src"));
  const hash = createHash("sha256"), base = resolve(root);
  const keyed = files.map(path => ["/" + relative(base, path).split(sep).join("/"), path]).sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0));
  for (const [key, path] of keyed) {
    const bytes = readFileSync(path);
    hash.update(key); hash.update(bytes.includes(0) ? bytes : Buffer.from(bytes.toString("latin1").replace(/\r\n/g, "\n"), "latin1"));
  }
  let commit = "unknown", commitFull = "unknown", dirty = null;
  try {
    const git = args => execSync(`git ${args}`, { cwd: root, stdio: ["ignore", "pipe", "ignore"] }).toString().trim();
    commitFull = git("rev-parse HEAD"); commit = commitFull.slice(0, 7); dirty = git("status --porcelain -- src").length > 0;
  } catch { /* not a checkout (e.g. a source archive) */ }
  return { commit, commitFull, dirty, sourceSha256: hash.digest("hex").slice(0, 16) };
}
const runnerSha256 = createHash("sha256").update(readFileSync(fileURLToPath(import.meta.url))).digest("hex").slice(0, 16);
async function build(root) {
  const get = path => import(pathToFileURL(resolve(root, path)));
  const [content, route, simulation, stepping, localRace, protocol] = await Promise.all(["src/content/circuits.ts", "src/core/route.ts", "src/core/simulation.ts", "src/core/stepping.ts", "src/core/local-race.ts", "src/duels/protocol.ts"].map(get));
  return { root, identity: sourceIdentity(root), ...content, ...route, ...simulation, ...stepping, ...localRace, ...protocol };
}
const builds = { candidate: await build(".") };
if (args.base) builds.baseline = await build(args.base);

// Named wrappers (prepareRoutes, packTick, warmUp) let a CPU profile separate measured steps (`stepRacers`) from route
// compilation, frame packing and the warm-up race (`summarize-cpu-profile.mjs --without warmUp,prepareRoutes,packTick`).
function prepareRoutes(b, track, circuit, n, start) {
  return Array.from({ length: n }, (_, seat) => {
    const compiled = b.compileRoute(b.createPracticeSamples(track, start === "pack" ? undefined : 7 + seat * (start === "spread" ? 0.75 : 0.15)), track);
    if (!compiled.ok) throw Error(`${circuit}: ${compiled.message}`);
    return compiled.route;
  });
}
function packTick(b, racers, log, tick) {
  return getMessageBytes.raw(Protocol.ROOM_DATA, "frame", b.packFrame({ round: 1, tick, countdown: 0, cars: racers.map(r => r.state), events: log.events.splice(0),
    order: racers.map((r, player) => ({ player, rank: player + 1, progress: r.state.distance, finished: r.state.finished, finishTime: r.state.finishTime })) })).byteLength;
}
function race(b, circuit, n, start) {
  const track = b.findCircuit(circuit).track;
  const routes = prepareRoutes(b, track, circuit, n, start);
  const racers = routes.map(route => new b.RaceSimulation(route, track, laps));
  racers.forEach((racer, i) => {
    const pose = b.gridPose(track, 0, ((i % 4) - 1.5) * (track.carWidth + 0.45), Math.floor(i / 4));
    racer.state.position = { x: pose.x, z: pose.z }; racer.state.heading = pose.heading; racer.gridPending = true;
  });
  const log = b.createContactLog(), steps = [];
  let bytes = 0, frames = 0, pack = 0;
  for (let tick = 0; tick < 60 * 60 * 15 && !racers.every(r => r.state.finished); tick++) {
    const t0 = performance.now(); b.stepRacers(racers, track, tick * b.RULES.dt, log); steps.push(performance.now() - t0);
    if (tick % 3 === 0) {
      const p0 = performance.now();
      bytes += packTick(b, racers, log, tick); pack += performance.now() - p0; frames++;
    }
  }
  return { steps, contacts: log.count, bytes, frames, pack, finished: racers.filter(r => r.state.finished).length };
}
const q = (sorted, p) => +sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * p))].toFixed(3);

const header = { type: "machine", cpu: cpus()[0]?.model, cores: cpus().length, memoryGiB: +(totalmem() / 2 ** 30).toFixed(1), os: `${platform()} ${release()}`, node: process.version,
  builds: Object.fromEntries(Object.entries(builds).map(([name, b]) => [name, b.identity])), runnerSha256, laps, reps, date: new Date().toISOString() };
console.log(JSON.stringify(header)); if (out) writeFileSync(out, JSON.stringify(header) + "\n");
for (const circuit of circuits) {
  const warmUp = b => race(b, circuit, 2, "varied"); // JIT and per-track caches
  for (const b of Object.values(builds)) warmUp(b);
  for (const start of starts) for (const n of seats) {
    const pooled = Object.fromEntries(Object.keys(builds).map(name => [name, { steps: [], contacts: 0, bytes: 0, frames: 0, pack: 0, finished: 0 }]));
    for (let rep = 0; rep < reps; rep++) {
      const order = Object.keys(builds); if (rep % 2) order.reverse(); // alternate builds to cancel drift
      for (const name of order) { const r = race(builds[name], circuit, n, start), p = pooled[name]; p.steps.push(...r.steps); p.contacts += r.contacts; p.bytes += r.bytes; p.frames += r.frames; p.pack += r.pack; p.finished += r.finished; }
    }
    for (const [name, p] of Object.entries(pooled)) {
      const sorted = p.steps.sort((a, b) => a - b), mean = sorted.reduce((s, v) => s + v, 0) / sorted.length;
      const row = { type: "seats", build: name, circuit, seats: n, start, ticks: sorted.length, meanMs: +mean.toFixed(3), p50Ms: q(sorted, .5), p95Ms: q(sorted, .95), p99Ms: q(sorted, .99), maxMs: q(sorted, 1),
        contactsPerRace: +(p.contacts / reps).toFixed(1), finishedPerRace: +(p.finished / reps).toFixed(1), frameBytes: Math.round(p.bytes / p.frames), clientKbps: +(p.bytes / p.frames * 8 * 20 / 1000).toFixed(1), packUs: +(p.pack / p.frames * 1000).toFixed(1) };
      console.log(JSON.stringify(row)); if (out) appendFileSync(out, JSON.stringify(row) + "\n");
    }
  }
}
