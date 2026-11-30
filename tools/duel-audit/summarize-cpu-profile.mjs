import { readFileSync } from "node:fs";

/**
 * Self time by function and by source file from a V8 `.cpuprofile` (node --cpu-prof), for plan B05 (§9 O1):
 * find the largest residual cost in the room step before changing anything.
 *
 *   node tools/duel-audit/summarize-cpu-profile.mjs <file.cpuprofile> [--top 15] [--within race] [--json]
 *
 * `--within <function>` keeps only samples whose stack contains that function (for `bench-seats.mjs`, `race`), which
 * drops start-up work such as circuit modules building terrain at import time.
 *
 * Shares are of all sampled time, so idle, start-up and GC appear as their own rows ("(idle)", "(program)",
 * "(garbage collector)"); `simulation share` excludes idle and start-up module loading.
 */
const [file, ...rest] = process.argv.slice(2);
if (!file) { console.error("usage: summarize-cpu-profile.mjs <file.cpuprofile> [--top N] [--json]"); process.exit(1); }
const top = Number(rest[rest.indexOf("--top") + 1]) || 15, json = rest.includes("--json");
const within = rest.includes("--within") ? rest[rest.indexOf("--within") + 1] : undefined;
const profile = JSON.parse(readFileSync(file, "utf8"));
const byId = new Map(profile.nodes.map(n => [n.id, n])), parent = new Map();
for (const n of profile.nodes) for (const c of n.children ?? []) parent.set(c, n.id);
const inside = id => { for (let cur = id; cur !== undefined; cur = parent.get(cur)) if (byId.get(cur).callFrame.functionName === within) return true; return false; };
const self = new Map();
const deltas = profile.timeDeltas ?? [];
profile.samples.forEach((id, i) => self.set(id, (self.get(id) ?? 0) + (deltas[i] ?? 0)));
const fnTime = new Map(), fileTime = new Map();
let total = 0, idle = 0;
for (const [id, us] of self) {
  if (within && !inside(id)) continue;
  const { callFrame: f } = byId.get(id);
  total += us;
  if (f.functionName === "(idle)" || f.functionName === "(program)") idle += us;
  const src = f.url ? f.url.replace(/^.*\/RoadsterRace[^/]*\//, "").replace(/^file:\/\//, "") : f.functionName;
  const key = `${f.functionName || "(anonymous)"} ${src}${f.url ? `:${f.lineNumber + 1}` : ""}`;
  fnTime.set(key, (fnTime.get(key) ?? 0) + us);
  fileTime.set(src, (fileTime.get(src) ?? 0) + us);
}
const rows = map => [...map].sort((a, b) => b[1] - a[1]).slice(0, top).map(([name, us]) => ({ name, ms: Math.round(us / 1000), share: +(us / total * 100).toFixed(1), simulationShare: +(us / Math.max(1, total - idle) * 100).toFixed(1) }));
const result = { file, within: within ?? null, totalMs: Math.round(total / 1000), idleMs: Math.round(idle / 1000), functions: rows(fnTime), files: rows(fileTime) };
if (json) console.log(JSON.stringify(result));
else {
  console.log(`${file}: ${result.totalMs} ms sampled, ${result.idleMs} ms idle/program`);
  for (const [title, list] of [["files", result.files], ["functions", result.functions]]) {
    console.log(`\nTop ${title} (self time, share of non-idle time):`);
    for (const r of list) console.log(`${String(r.simulationShare).padStart(5)} %  ${String(r.ms).padStart(6)} ms  ${r.name}`);
  }
}
