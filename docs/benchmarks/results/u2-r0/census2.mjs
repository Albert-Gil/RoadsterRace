// Dynamic Math.* census: counts calls by phase while the real corpus generator runs in memory (no file writes).
// Usage: node census.mjs <repoRoot> <outJson> [scenarioIdPrefix...]
import { registerHooks, stripTypeScriptTypes } from 'node:module';
import { readFileSync, writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { resolve } from 'node:path';

const root = resolve(process.argv[2]);
const outFile = process.argv[3];
const only = process.argv.slice(4);

registerHooks({
  resolve(specifier, context, next) {
    try { return next(specifier, context); }
    catch (error) { if (specifier.startsWith('.')) return next(`${specifier}.ts`, context); throw error; }
  },
  load(url, context, next) {
    if (url.endsWith('.json')) return { format: 'module', shortCircuit: true, source: `export default ${readFileSync(new URL(url), 'utf8')};` };
    if (!url.endsWith('.ts')) return next(url, context);
    return { format: 'module', shortCircuit: true, source: stripTypeScriptTypes(readFileSync(new URL(url), 'utf8'), { mode: 'transform', sourceUrl: url }) };
  },
});

// ---- instrumentation (installed before any src/core module is evaluated) ----
let phase = 'load';
const stats = {}; // fn -> { calls: {phase: n}, ...domain }
const isZero = (v) => v === 0;
const negZero = (v) => v === 0 && 1 / v < 0;
const abs0 = Math.abs, trunc0 = Math.trunc, isFinite0 = Number.isFinite;
const frac = (v) => abs0(v - trunc0(v));
const S = (fn) => (stats[fn] ||= { calls: {}, nan: 0, inf: 0, zero: 0, negZero: 0, min: Infinity, max: -Infinity, extra: {} });
const bump = (o, k, n = 1) => { o[k] = (o[k] || 0) + n; };
const orig = {};
Error.stackTraceLimit = 60;
let nCalls = 0;
const samples = {};
const classify = (st) => { const L = st.split("\n").slice(2); const first = L.find(l => /(src|tools)[\/]/.test(l) && !/census/.test(l)) || "?"; const m = /at (?:async )?([^ ]+) .*?((?:src|tools)[\/][^:)]+)/.exec(first); const top = m ? m[2].replace(/\\/g,"/") + " " + m[1] : first.trim(); const anc = []; for (const k of ["compileRoute","compile ","scenarioLines","hazardCandidates","LocalRace.step","LocalRace.pressThrust","LocalRace.pressHop","stateHash","raceSnapshot","new LocalRace","encodeSnapshot","circuits.ts","createStartFinish","gridRow","computer.ts"]) if (st.includes(k)) anc.push(k); return { top, anc: anc.join("+") || "none" }; };
const sample = (fn) => { const { top, anc } = classify(new Error().stack); const k = fn + " | " + anc; samples[k] = (samples[k] || 0) + 1; const t = fn + " | " + anc + " | " + top; samples["@" + t] = (samples["@" + t] || 0) + 1; };
const track = (s, v) => { if (v !== v) { s.nan++; return; } if (v === Infinity || v === -Infinity) { s.inf++; return; } if (v === 0) { s.zero++; if (negZero(v)) s.negZero++; } if (v < s.min) s.min = v; if (v > s.max) s.max = v; };
const wrap = (fn, body) => {
  orig[fn] = Math[fn];
  const o = orig[fn];
  Math[fn] = function (...a) { if (++nCalls % 4001 === 0) sample(fn); const s = S(fn); bump(s.calls, phase); body(s, a); return o.apply(Math, a); };
  Object.defineProperty(Math[fn], 'name', { value: fn });
};
for (const fn of ['sin', 'cos', 'tan', 'exp', 'sqrt', 'abs', 'floor', 'ceil', 'sign', 'imul']) wrap(fn, (s, a) => track(s, a[0]));
wrap('round', (s, a) => { track(s, a[0]); const v = a[0]; if (isFinite0(v) && frac(v) === 0.5) bump(s.extra, v < 0 ? 'exactTieNeg' : 'exactTiePos'); });
wrap('atan2', (s, a) => {
  const [y, x] = a; track(s, y);
  const e = s.extra;
  if (y === 0 && x === 0) bump(e, `bothZero y${negZero(y) ? '-' : '+'} x${negZero(x) ? '-' : '+'}`);
  else if (y === 0 && (x < 0 || negZero(x))) bump(e, `branchCut y${negZero(y) ? '-0' : '+0'} x<0`);
  else if (x === 0) bump(e, 'xZero yNonzero');
  if (x !== x || y !== y) bump(e, 'nanArg');
});
const variadic = (fn) => wrap(fn, (s, a) => {
  bump(s.extra, `arity${a.length}`);
  let pz = false, nz = false;
  for (const v of a) { if (v !== v) s.nan++; else if (v === 0) { if (negZero(v)) nz = true; else pz = true; } }
  if (pz && nz) bump(s.extra, 'oppositeSignedZeros');
  if (pz || nz) bump(s.extra, 'anyZeroArg');
  if (a.length === 0) bump(s.extra, 'emptyArgs');
  if (fn === 'hypot') { if (a.every((v) => v === 0)) bump(s.extra, 'allZero'); }
  for (const v of a) track(s, v);
});
variadic('min'); variadic('max'); variadic('hypot');

const url = (p) => pathToFileURL(resolve(root, p)).href;
const corpus = await import(url('tools/duel-audit/net-corpus.ts'));
const circuitsMod = await import(url('src/content/circuits.ts'));
// Realize lazy track fields so track-build calls land in the 'load' phase (build) and not in a race.
for (const c of circuitsMod.circuits) { const t = c.track; for (const k of Object.keys(t)) void t[k]; }
const { LocalRace } = await import(url('src/core/local-race.ts'));
let depth = 0;
for (const m of ['step', 'pressThrust', 'pressHop', 'clearCommands', 'drainEvents', 'standings', 'courseProgress']) {
  const o = LocalRace.prototype[m];
  LocalRace.prototype[m] = function (...a) { const prev = phase; phase = 'sim'; depth++; try { return o.apply(this, a); } finally { depth--; phase = prev; } };
}
const loadSnapshot = JSON.parse(JSON.stringify(Object.fromEntries(Object.entries(stats).map(([k, v]) => [k, v.calls]))));

phase = 'setup';
const index = JSON.parse(readFileSync(resolve(root, 'fixtures/net/corpus/index.json'), 'utf8'));
const byId = new Map(index.list.map((r) => [r.id, r]));
const scenarios = corpus.corpusScenarios().filter((s) => !only.length || only.some((p) => s.id.startsWith(p)));
const checks = [];
const t0 = performance.now();
for (const scenario of scenarios) {
  const t1 = performance.now();
  const before = JSON.stringify(Object.fromEntries(Object.entries(stats).map(([k, v]) => [k, v.calls])));
  const race = corpus.recordRace(scenario);
  const ref = byId.get(scenario.id);
  const same = ref && ref.ticks === race.ticks && JSON.stringify(ref.summary) === JSON.stringify(race.summary);
  checks.push({ id: scenario.id, ticks: race.ticks, matchesIndex: !!same, ms: Math.round(performance.now() - t1) });
  if (!same) console.log('MISMATCH vs corpus index (informational)', scenario.id, race.ticks, ref?.ticks);
}
const result = { samples, node: process.version, scenarios: scenarios.length, totalMs: Math.round(performance.now() - t0), loadSnapshot, checks, stats };
writeFileSync(outFile, JSON.stringify(result, null, 1));
console.log(`done: ${scenarios.length} scenarios, ${result.totalMs} ms, all match index: ${checks.every((c) => c.matchesIndex)}`);
