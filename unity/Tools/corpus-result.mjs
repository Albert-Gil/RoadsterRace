// NET-02.3.2: checks the Corpus export of the app against fixtures/, at the repository root with Node 24:
//   node unity/Tools/corpus-result.mjs EXPORT.json PROBE.json [--any-runtime]
// PROBE.json is the same math probe on .NET: dotnet run -c Release --project unity/Tools/MathProbe -- PROBE.json
// The app's own verdicts are not trusted: each race's SHA-256 of all computed hashes is recomputed from the recording.
// --any-runtime accepts an export that did not come from an IL2CPP ARM64 app (Editor or .NET).
// Exit code: 0 every race and math result matches, 1 a valid run with differences, 2 the export is not a valid full run.
import { readFileSync, readdirSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { gunzipSync } from 'node:zlib';

const SETS = { 'corpus-u2': 46, 'solo-u2': 34 }, PACKS = 'unity/Assets/RoadsterRace/Art/Resources/Corpus/';
// 'Q146' operations and exact IEEE ones must match. The rest use the platform's own functions or may be fused, and are only reported.
const EXACT = ['add', 'sub', 'mul', 'div', 'rem', 'sqrt', 'floor', 'ceil'];
const args = process.argv.slice(2), any = args.includes('--any-runtime');
const [file, probeFile] = args.filter(a => !a.startsWith('--'));
if (!file || !probeFile) { console.error('usage: corpus-result.mjs EXPORT.json PROBE.json [--any-runtime]'); process.exit(2); }

const invalid = [], different = [], notes = [];
const need = (ok, message) => { if (!ok) invalid.push(message); return ok; };
const sha = data => createHash('sha256').update(data).digest('hex');
const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);
const recorded = (set, id) => JSON.parse(gunzipSync(readFileSync(`fixtures/net/${set}/${id}.json.gz`)));

let run, probe;
try {
  run = JSON.parse(readFileSync(file, 'utf8'));
  probe = JSON.parse(readFileSync(probeFile, 'utf8'));
} catch (error) { console.error('INVALID: ' + error.message); process.exit(2); }

need(run.source === 'net-02.3.2-corpus' && run.schema === 1, 'not a Corpus export');
need(run.complete === true, 'the run did not finish');
need(run.filtered === false, 'the run was limited to some races');
for (const p of run.problems ?? ['no problem list']) need(false, 'reported by the app: ' + p);
const { scriptingBackend, architecture } = run.runtime ?? {};
if (!any) need(scriptingBackend === 'il2cpp' && architecture === 'Arm64', `ran on ${scriptingBackend} ${architecture}, not il2cpp Arm64`);
const packs = Object.fromEntries(readdirSync(PACKS).filter(f => f.endsWith('.bytes')).sort().map(f => [f.slice(0, -6), sha(readFileSync(PACKS + f))]));
need(same(Object.entries(run.packs ?? {}).sort(), Object.entries(packs).sort()), 'the app holds other packs than this checkout');

// The negative control: exactly these four, with the altered hash at tick 100.
const control = run.negativeControl ?? [], coastal = set => JSON.parse(readFileSync(`fixtures/net/${set}/index.json`, 'utf8')).list.filter(e => e.circuit === 'coastal-launch').map(e => e.id);
const [first] = coastal('corpus-u2'), [solo, pressed] = coastal('solo-u2');
need(same(control.map(c => [c.set, c.id, c.status]), [['corpus-u2', first, 'divergence'], ['solo-u2', solo, 'divergence'],
  ['solo-u2', pressed, 'cpu-presses'], ['corpus-u2', 'negative-control-missing', 'error']]), 'the negative control did not list its four cases');
for (const c of control.slice(0, 2)) {
  const hash = recorded(c.set, c.id).hashes.slice(1600, 1616);
  need(c.tick === 100 && c.actual === hash && c.expected !== hash, `negative control ${c.id}: not the altered hash at tick 100`);
}

const ran = new Map((run.races ?? []).map(r => [r.set + '/' + r.id, r]));
need(ran.size === (run.races ?? []).length, 'a race is listed twice');
let races = 0, hashes = 0, presses = 0;
for (const [set, count] of Object.entries(SETS)) {
  const { list } = JSON.parse(readFileSync(`fixtures/net/${set}/index.json`, 'utf8'));
  need(list.length === count, `${set}: the index lists ${list.length} races`);
  for (const { id } of list) {
    const key = set + '/' + id, r = ran.get(key);
    ran.delete(key);
    if (!need(r, key + ': missing from the export')) continue;
    const race = recorded(set, id), cpu = race.presses.filter(p => p.source === 'computer').length;
    const matches = r.hashesSha256 === sha(race.hashes) && r.finalHash === race.hashes.slice(-16)
      && r.tickHashes === race.ticks + 1 && r.computerPresses === cpu;
    if (r.status === 'match') need(matches, `${key}: the app reports a match, but its hashes are not the recorded ones`);
    else {
      if (r.status === 'divergence') need(!matches, `${key}: the app reports a divergence, but its hashes are the recorded ones`);
      different.push(`${key}: ${r.status}` + (r.tick === undefined ? '' : ` at tick ${r.tick}`) + (r.expected ? ` (expected ${r.expected}, actual ${r.actual})` : '')
        + (r.detail ? ` ${r.detail}` : '') + (r.checkpoint ? ' [checkpoints in the export]' : ''));
    }
    if (matches && r.status === 'match') races++;
    hashes += r.tickHashes;
    presses += r.computerPresses;
  }
}
for (const key of ran.keys()) need(false, key + ': not a recorded race');

need(run.vectors?.rows === 11328, `${run.vectors?.rows} math vector rows, expected 11328`);
// A missing count is no result: only a whole number says how many rows differ.
const { mismatches } = run.vectors ?? {};
if (need(Number.isInteger(mismatches) && mismatches >= 0, `the math vectors have no valid mismatch count (${mismatches})`) && mismatches > 0) different.push(`Q146 vectors: ${mismatches} mismatches, first ${run.vectors.first}`);
need(run.probe?.version === probe.probeVersion && run.probe?.blockSize === probe.blockSize, 'the math probes have different versions');
need(run.operations?.length === probe.operations.length, 'the math probes have different operations');
let exact = 0;
for (const reference of probe.operations) {
  const o = run.operations?.find(x => x.id === reference.id);
  if (!need(o && o.inputHash === reference.inputHash && o.blocks?.length === reference.blocks.length, `probe ${reference.id}: missing or run on other inputs`)) continue;
  const gated = EXACT.includes(o.id) || o.id.startsWith('q146');
  if (o.blocks === reference.blocks) exact += gated ? 1 : 0;
  else (gated ? different : notes).push(`probe ${o.id}: differs from .NET`);
}

console.log(`runtime: ${Object.entries(run.runtime ?? {}).map(([k, v]) => `${k} ${v}`).join(', ')}`);
if (run.end) console.log(`end: ${Object.entries(run.end).map(([k, v]) => `${k} ${v}`).join(', ')}`);
console.log(`races matching the recordings: ${races} of 80; tick hashes ${hashes}; CPU presses ${presses}`);
console.log(`math: ${run.vectors?.rows} vectors, ${run.vectors?.mismatches} mismatches; ${exact} exact probe operations match .NET`);
for (const n of notes) console.log('note (not gated): ' + n);
for (const d of different) console.log('DIFFERENT: ' + d);
for (const i of invalid) console.log('INVALID: ' + i);
if (!invalid.length && !different.length && (races !== 80 || hashes !== 194615 || presses !== 195)) invalid.push('totals');
console.log(invalid.length ? 'result: INVALID' : different.length ? 'result: DIFFERENCES' : 'result: 0 DIVERGENCES');
process.exit(invalid.length ? 2 : different.length ? 1 : 0);
