// B33.4 matched Linux replay (review 2026-12-06 finding 2). One host, same build, same dense lines; the room server
// runs alone in a cgroup-v1 CPU group pinned to one core, the SDK clients run outside it on another core. Arms
// alternate per repetition: capped (cpu.cfs_quota_us 15000 / period 100000 = 0.15 CPU, the Render limit) and uncapped.
// Needs root, cgroup v1 `cpu`, taskset and a built server (`pnpm duel:build`).
//   node tools/duel-audit/bench-cgroup-replay.mjs --reps 3 --ticks 3300 --out docs/benchmarks/results/<file>.jsonl
import { spawn } from "node:child_process";
import { appendFileSync, mkdirSync, readFileSync, writeFileSync, rmSync, existsSync } from "node:fs";
import { setTimeout as sleep } from "node:timers/promises";
const arg = (name, fallback) => { const i = process.argv.indexOf("--" + name); return i > 0 ? process.argv[i + 1] : fallback; };
const reps = Number(arg("reps", 3)), ticks = Number(arg("ticks", 3300)), seats = Number(arg("seats", 4));
const circuit = arg("circuit", "canyon-south-rim"), quota = Number(arg("quota", 15000)), out = arg("out", "cgroup-replay.jsonl");
const linesKind = arg("lines", "same"), traceGc = process.argv.includes("--trace-gc"), nodeFlags = arg("node-flags", ""), only = arg("arms", "capped,uncapped").split(","), profileDir = arg("profile", ""), port = arg("port", "2701"), group = "/sys/fs/cgroup/cpu/rr-replay";
const serverCpu = arg("server-cpu", "0"), clientCpu = arg("client-cpu", "1"), root = new URL("../../", import.meta.url).pathname;
const stat = () => Object.fromEntries(readFileSync(group + "/cpu.stat", "utf8").trim().split("\n").map(l => l.split(" ")).map(([k, v]) => [k, Number(v)]));
const usage = () => Number(readFileSync(group.replace("/cpu/", "/cpuacct/") + "/cpuacct.usage", "utf8").trim());

async function arm(capped, rep) {
  mkdirSync(group, { recursive: true }); mkdirSync(group.replace("/cpu/", "/cpuacct/"), { recursive: true });
  writeFileSync(group + "/cpu.cfs_period_us", "100000"); writeFileSync(group + "/cpu.cfs_quota_us", capped ? String(quota) : "-1");
  const tag = `${capped ? "capped" : "uncapped"}-r${rep}`, clientLog = `/tmp/replay-${tag}-clients.jsonl`, summaryLog = `/tmp/replay-${tag}-summary.jsonl`;
  for (const f of [clientLog, summaryLog]) rmSync(f, { force: true });
  const prof = (profileDir && capped && rep === 0 ? `--cpu-prof --cpu-prof-dir=${profileDir} ` : "") + (traceGc ? "--trace-gc " : "") + (nodeFlags ? nodeFlags + " " : "");
  // The shell joins both groups, then becomes the server: nothing else runs in them.
  const server = spawn("sh", ["-c", `echo $$ > ${group}/cgroup.procs; echo $$ > ${group.replace("/cpu/", "/cpuacct/")}/cgroup.procs; exec taskset -c ${serverCpu} node ${prof}dist-server/index.js`], {
    cwd: root, stdio: ["ignore", "pipe", "pipe"],
    env: { ...process.env, PORT: port, VOICE_PROVIDER: "off", DUEL_EXTRA_VENUES: circuit, DUEL_MAX_SEATS: String(Math.max(4, seats)), DUEL_ALLOW_EIGHT_SEATS: seats > 6 ? "1" : "", ...(seats > 4 ? { DUEL_SEAT_BUDGET: "100", DUEL_LARGE_ROOMS: "8" } : {}) },
  });
  const logs = [], gc = []; let buffer = "";
  // --trace-gc lines: "[pid:isolate]   12345 ms: Scavenge 10.1 (12.0) -> 8.0 (12.0) MB, pooled: 0 MB, 1.25 / 0.00 ms ..."
  const gcLine = /^\[\d+:(0x[0-9a-f]+)[^\]]*\]\s+(\d+) ms: ([A-Za-z-]+(?: \([^)]*\))?) .*? MB, (?:pooled: [\d.]+ MB, )?([\d.]+) \/ ([\d.]+) ms/;
  server.stdout.on("data", d => { buffer += d; let i; while ((i = buffer.indexOf("\n")) >= 0) { const line = buffer.slice(0, i); buffer = buffer.slice(i + 1);
    const m = gcLine.exec(line); if (m) { gc.push({ isolate: m[1], atMs: Number(m[2]), kind: m[3], pauseMs: Number(m[4]) }); continue; }
    try { logs.push(JSON.parse(line)); } catch {} } });
  server.stderr.on("data", () => {});
  for (const start = Date.now(); ; await sleep(200)) {
    try { if ((await fetch(`http://127.0.0.1:${port}/health`)).ok) break; } catch {}
    if (Date.now() - start > 30_000) throw Error("server did not start");
  }
  await sleep(2000); // let the boot (and line-worker warm-up) settle before the room exists
  const before = stat(), cpuBefore = usage(), began = performance.now();
  const clients = spawn("taskset", ["-c", clientCpu, "node", "--experimental-transform-types", "tools/duel-audit/profile-duel-rooms.mjs"], {
    cwd: root, stdio: ["ignore", "ignore", "inherit"],
    env: { ...process.env, DUEL_AUDIT_LINES: linesKind, DUEL_AUDIT_PORT: port, DUEL_AUDIT_MATRIX: `${circuit}:${seats}`, DUEL_AUDIT_TICKS: String(ticks), DUEL_CLIENT_LOG: clientLog, DUEL_SUMMARY_LOG: summaryLog },
  });
  const code = await new Promise(resolve => clients.on("exit", resolve));
  const wall = (performance.now() - began) / 1000, after = stat(), cpuMs = (usage() - cpuBefore) / 1e6;
  server.kill("SIGTERM"); await new Promise(resolve => { server.on("exit", resolve); setTimeout(resolve, 30_000); });
  if (code !== 0 || !existsSync(clientLog)) return { tag, capped, rep, ok: false, code };
  const { traces } = JSON.parse(readFileSync(clientLog, "utf8").trim().split("\n").at(-1));
  // Discarded clock per client: race wall time beyond ticks/60, between its first and last snapshot. Report the minimum.
  const discarded = traces.map(t => { const [a, b] = [t.frames[0], t.frames.at(-1)]; return (b[1] - a[1]) - (b[0] - a[0]) * 1000 / 60; });
  // Shared gap: per snapshot tick seen by every client, the smallest of their arrival gaps; report the largest.
  const gapAt = traces.map(t => new Map(t.frames.slice(1).map((f, i) => [f[0], f[1] - t.frames[i][1]])));
  let shared = 0, sharedTick = null;
  for (const [tick, gap] of gapAt[0]) { const all = gapAt.map(m => m.get(tick)); if (all.every(Number.isFinite)) { const g = Math.min(...all); if (g > shared) { shared = g; sharedTick = tick; } } }
  const stalls = logs.filter(l => l.type === "duel-stall"), steps = logs.filter(l => l.type === "duel-steps" && l.circuit === circuit);
  const summary = JSON.parse(readFileSync(summaryLog, "utf8").trim().split("\n").at(-1));
  const periods = after.nr_periods - before.nr_periods, throttled = after.nr_throttled - before.nr_throttled;
  return { tag, capped, rep, ok: true, circuit, seats, lines: linesKind, ticks, racers: Math.min(...traces.map(t => t.racers ?? 0)), wallSeconds: +wall.toFixed(1),
    discardedMs: +Math.min(...discarded).toFixed(1), discardedMsPerClient: discarded.map(d => +d.toFixed(1)),
    sharedGapMs: +shared.toFixed(1), sharedGapTick: sharedTick, receiveGapMs: summary.receiveGapMs,
    serverCpuMsPerSecond: +(cpuMs / wall).toFixed(1), throttledShare: periods ? +(throttled / periods).toFixed(3) : null, periods, throttled,
    behindMsLogged: steps.reduce((s, l) => s + (l.behindMs || 0), 0), stepP95MaxMs: Math.max(0, ...steps.map(l => l.p95 ?? 0)),
    stalls: stalls.map(({ type, ...s }) => s), ...(traceGc ? { gc: gcReport(gc, stalls) } : {}) };
}

// Main-thread GC (the first isolate to log) around each stall: pauses inside [start − 100 ms, start + elapsed], the CFS
// period in which a burst could have spent the 15 ms quota, against the same window share over all pauses.
function gcReport(gc, stalls) {
  const main = gc[0]?.isolate, events = gc.filter(e => e.isolate === main), worker = gc.filter(e => e.isolate !== main);
  const near = s => events.filter(e => e.atMs + e.pauseMs >= s.startedAtMs - 100 && e.atMs <= s.startedAtMs + s.elapsedMs);
  const pauses = events.map(e => e.pauseMs).sort((a, b) => a - b), q = p => pauses.length ? pauses[Math.min(pauses.length - 1, Math.floor(pauses.length * p))] : null;
  return { mainEvents: events.length, mainPauseTotalMs: +pauses.reduce((a, b) => a + b, 0).toFixed(1), mainPauseP50Ms: q(0.5), mainPauseP99Ms: q(0.99), mainPauseMaxMs: q(1),
    mainPausesOver15Ms: pauses.filter(p => p > 15).length, mainLongPauses: events.filter(e => e.pauseMs > 5), workerEvents: worker.length, workerPauseTotalMs: +worker.reduce((a, e) => a + e.pauseMs, 0).toFixed(1),
    stalls: stalls.map(s => ({ kind: s.kind, tick: s.tick, startedAtMs: s.startedAtMs, elapsedMs: s.elapsedMs, threadCpuMs: s.threadCpuMs, gcNear: near(s) })) };
}

for (let rep = 0; rep < reps; rep++) {
  for (const capped of (rep % 2 ? [false, true] : [true, false]).filter(c => only.includes(c ? "capped" : "uncapped"))) {
    const result = await arm(capped, rep);
    appendFileSync(out, JSON.stringify({ at: new Date().toISOString(), ...result }) + "\n");
    console.log(result.tag, result.ok ? `discarded ${result.discardedMs} ms, shared gap ${result.sharedGapMs} ms, cpu ${result.serverCpuMsPerSecond} ms/s, throttled ${result.throttledShare}` : "failed " + result.code);
    await sleep(3000);
  }
}
