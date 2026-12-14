import { readFileSync } from "node:fs";

/**
 * Self time by function and by source file from a V8 `.cpuprofile` (node --cpu-prof), for plan B05 (§9 O1):
 * find the largest residual cost in the room step before changing anything.
 *
 *   node tools/duel-audit/summarize-cpu-profile.mjs <file.cpuprofile> [--top 15] [--within race]
 *     [--without warmUp,prepareRoutes,packTick] [--inclusive branchProjection,sampleSurface] [--wrapper race] [--json]
 *
 * `--within <function>` keeps only samples whose stack contains that function (for `bench-seats.mjs`, `race`), which
 * drops start-up work such as circuit modules building terrain at import time. `--without` drops samples whose stack
 * contains any of the listed functions (bench-seats' warm-up race, route compilation and frame packing), leaving the
 * measured `stepRacers` work. `--inclusive` reports each named function's inclusive time (itself and everything it
 * calls) against three stated denominators: all samples, the race wrapper (`--wrapper`, default `race`; `ofRace` is
 * null when no sample has that wrapper on its stack, e.g. `probe-car-contacts.mjs`, whose wrapper is `contactRace`), and
 * the kept (filtered) samples; the wrapper share counts only kept samples under the wrapper. The `split` block always
 * reports the wrapper's parts (`stepRacersMs` includes `stepRacersUsing`). Shares are of sampled CPU time; they
 * say nothing about how many calls (e.g. pair tests) produced it.
 *
 * Shares are of all sampled time, so idle, start-up and GC appear as their own rows ("(idle)", "(program)",
 * "(garbage collector)"); `simulation share` excludes idle and start-up module loading.
 */
const [file, ...rest] = process.argv.slice(2);
if (!file) { console.error("usage: summarize-cpu-profile.mjs <file.cpuprofile> [--top N] [--json]"); process.exit(1); }
const top = Number(rest[rest.indexOf("--top") + 1]) || 15, json = rest.includes("--json");
const within = rest.includes("--within") ? rest[rest.indexOf("--within") + 1] : undefined;
const list = flag => rest.includes(flag) ? rest[rest.indexOf(flag) + 1].split(",").filter(Boolean) : [];
const without = list("--without"), inclusive = list("--inclusive");
const wrapper = rest.includes("--wrapper") ? rest[rest.indexOf("--wrapper") + 1] : "race";
const profile = JSON.parse(readFileSync(file, "utf8"));
const byId = new Map(profile.nodes.map(n => [n.id, n])), parent = new Map();
for (const n of profile.nodes) for (const c of n.children ?? []) parent.set(c, n.id);
const stackHas = (id, name) => { for (let cur = id; cur !== undefined; cur = parent.get(cur)) if (byId.get(cur).callFrame.functionName === name) return true; return false; };
const inside = id => stackHas(id, within);
const self = new Map();
const deltas = profile.timeDeltas ?? [];
profile.samples.forEach((id, i) => self.set(id, (self.get(id) ?? 0) + (deltas[i] ?? 0)));
const fnTime = new Map(), fileTime = new Map();
let total = 0, idle = 0, all = 0, raceUs = 0;
const parts = Object.fromEntries(["warmUp", "prepareRoutes", "packTick", "stepRacers"].map(n => [n, 0]));
const incl = Object.fromEntries(inclusive.map(n => [n, 0])), inclWrapped = Object.fromEntries(inclusive.map(n => [n, 0]));
for (const [id, us] of self) {
  all += us;
  const inRace = stackHas(id, wrapper);
  // `stepRacers` also covers `stepRacersUsing` (O6), which probe-car-contacts.mjs calls directly.
  if (inRace) { raceUs += us; for (const n of Object.keys(parts)) if (stackHas(id, n) || (n === "stepRacers" && stackHas(id, "stepRacersUsing"))) { parts[n] += us; break; } }
  if (within && !inside(id)) continue;
  if (without.some(n => stackHas(id, n))) continue;
  // "a|b" counts a sample once when either function is on the stack (nested calls are not double counted).
  for (const n of inclusive) if (n.split("|").some(name => stackHas(id, name))) { incl[n] += us; if (inRace) inclWrapped[n] += us; }
  const { callFrame: f } = byId.get(id);
  total += us;
  if (f.functionName === "(idle)" || f.functionName === "(program)") idle += us;
  const src = f.url ? f.url.replace(/^.*\/RoadsterRace[^/]*\//, "").replace(/^file:\/\//, "") : f.functionName;
  const key = `${f.functionName || "(anonymous)"} ${src}${f.url ? `:${f.lineNumber + 1}` : ""}`;
  fnTime.set(key, (fnTime.get(key) ?? 0) + us);
  fileTime.set(src, (fileTime.get(src) ?? 0) + us);
}
const rows = map => [...map].sort((a, b) => b[1] - a[1]).slice(0, top).map(([name, us]) => ({ name, ms: Math.round(us / 1000), share: +(us / total * 100).toFixed(1), simulationShare: +(us / Math.max(1, total - idle) * 100).toFixed(1) }));
const pct = (a, b) => +(a / Math.max(1, b) * 100).toFixed(1);
const split = { wrapper, allMs: Math.round(all / 1000), raceMs: Math.round(raceUs / 1000), ...Object.fromEntries(Object.entries(parts).map(([n, us]) => [`${n}Ms`, Math.round(us / 1000)])) };
const inclusiveRows = inclusive.map(n => ({ name: n, ms: Math.round(incl[n] / 1000), ofAll: pct(incl[n], all), ofRace: raceUs > 0 ? pct(inclWrapped[n], raceUs) : null, ofKept: pct(incl[n], total) }));
const result = { file, within: within ?? null, without, split, inclusive: inclusiveRows, totalMs: Math.round(total / 1000), idleMs: Math.round(idle / 1000), functions: rows(fnTime), files: rows(fileTime) };
if (json) console.log(JSON.stringify(result));
else {
  console.log(`${file}: ${result.totalMs} ms kept${within ? ` (within ${within})` : ''}${without.length ? ` without ${without.join(', ')}` : ''}, ${result.idleMs} ms idle/program`);
  console.log(`split: all ${split.allMs} ms; race ${split.raceMs} ms = warm-up ${split.warmUpMs} + routes ${split.prepareRoutesMs} + packing ${split.packTickMs} + steps ${split.stepRacersMs} ms (+ runner)`);
  for (const r of inclusiveRows) console.log(`inclusive ${r.name}: ${r.ms} ms = ${r.ofKept} % of kept, ${r.ofRace ?? 'n/a'} % of ${wrapper}, ${r.ofAll} % of all samples`);
  for (const [title, list] of [["files", result.files], ["functions", result.functions]]) {
    console.log(`\nTop ${title} (self time, share of non-idle time):`);
    for (const r of list) console.log(`${String(r.simulationShare).padStart(5)} %  ${String(r.ms).padStart(6)} ms  ${r.name}`);
  }
}
