// U1.6: the JavaScript twin and the comparer of the C# math probe
// (unity/Assets/RoadsterRace/Core/Determinism/; change both together and raise the probe version).
//
//   node tools/duel-audit/math-probe.mjs run OUTPUT.json [LABEL]     V8's answers on the same inputs
//   node tools/duel-audit/math-probe.mjs compare REFERENCE.json OTHER.json...   Markdown tables; --strict exits 1 on any difference
//   node tools/duel-audit/math-probe.mjs selftest                    breaks one thing at a time and checks the comparer reports it
import { readFileSync, writeFileSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { sharedMath } from '../determinism/shared-math.ts';

const VERSION = 2, BLOCK = 4096, BLOCKS = 64, SAMPLE = 2048;
const view = new DataView(new ArrayBuffer(8));
const fromWords = (hi, lo) => { view.setUint32(0, hi); view.setUint32(4, lo); return view.getFloat64(0); };
const fromHex = hex => fromWords(parseInt(hex.slice(0, 8), 16), parseInt(hex.slice(8), 16));
const hex8 = word => (word >>> 0).toString(16).padStart(8, '0');
/** Leaves the bits in `view`, with every NaN made canonical. */
const store = value => { if (Number.isNaN(value)) { view.setUint32(0, 0x7ff80000); view.setUint32(4, 0); } else view.setFloat64(0, value); };
const toHex = value => { store(value); return hex8(view.getUint32(0)) + hex8(view.getUint32(4)); };

class Hash {
  a = 0x811c9dc5 | 0; b = 0x9747b28c | 0;
  word(w) { this.a = Math.imul(this.a ^ w, 16777619); this.b = Math.imul(((this.b << 13) | (this.b >>> 19)) ^ w, 0x85ebca6b); }
  add(value) { store(value); this.word(view.getUint32(4)); this.word(view.getUint32(0)); }
  toString() { return hex8(this.a) + hex8(this.b); }
}

const [S1, S2, S3, S4, S5, S6] = [-1.66666666666666324348e-01, 8.33333333332248946124e-03, -1.98412698298579493134e-04, 2.75573137070700676789e-06, -2.50507602534068634195e-08, 1.58969099521155010221e-10];
const [C1, C2, C3, C4, C5, C6] = [4.16666666666666019037e-02, -1.38888888888741095749e-03, 2.48015872894767294178e-05, -2.75573143513906633035e-07, 2.08757232129817482790e-09, -1.13596475577881948265e-11];
const HIGH = 1.57079632673412561417e+00, LOW = 6.07710050650619224932e-11, TWO_OVER_PI = 6.36619772367581382433e-01;
const CONSTANTS = [Math.PI, 1 / 60, 0.1, 45, 0.12, S1, S2, S3, S4, S5, S6, C1, C2, C3, C4, C5, C6, HIGH, LOW, TWO_OVER_PI];
const EDGES = ['0000000000000000', '8000000000000000', '3ff0000000000000', 'bff0000000000000', '3fe0000000000000', 'bfe0000000000000',
  '3ff921fb54442d18', '400921fb54442d18', 'c00921fb54442d18', '0000000000000001', '3ff0000000000001', '7fe0000000000000', '7ff0000000000000',
  '7ff8000000000000'].map(fromHex);
const Q146_EDGES = [...EDGES, ...[
  '8000000000000001', '3fdfffffffffffff', 'bfdfffffffffffff', 'bfe0000000000001', '3ff8000000000000',
  'bff8000000000000', 'fff0000000000000', '7fefffffffffffff', '0010000000000000', '3fe921fb54442d18',
].map(fromHex), 1647098.9999999998, 1647099, -745.1332191019411, 709.782712893384];

const angleDelta = (from, to) => { const v = to - from + Math.PI, n = Math.PI * 2; return ((v % n) + n) % n - Math.PI; };
const sharedSin = x => {
  if (!(Math.abs(x) < 100000)) return NaN;
  const n = Math.floor(x * TWO_OVER_PI + 0.5), r = x - n * HIGH - n * LOW, z = r * r, quadrant = n & 3;
  const value = (quadrant & 1) === 0
    ? r + r * z * (S1 + z * (S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)))))
    : 1 - 0.5 * z + z * z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
  return (quadrant & 2) === 0 ? value : -value;
};
const madd = (a, b, c) => a * b + c, lerp = (a, b, t) => a + (b - a) * t, dot = (a, b, c, d) => a * b + c * d;
const root = (a, b) => Math.sqrt(a * a + b * b);
/** id, arity, exponent range and formula, in the C# order (the position seeds the inputs). */
const LEGACY_OPERATIONS = [
  ['add', 2, -12, 12, (a, b) => a + b], ['sub', 2, -12, 12, (a, b) => a - b], ['mul', 2, -12, 12, (a, b) => a * b], ['div', 2, -12, 12, (a, b) => a / b],
  ['rem', 2, -8, 9, (a, b) => a % b], ['sqrt', 1, -20, 20, a => Math.sqrt(Math.abs(a))], ['floor', 1, -4, 20, Math.floor], ['ceil', 1, -4, 20, Math.ceil],
  ['round', 1, -4, 20, Math.round], ['min', 2, -12, 12, (a, b) => Math.min(a, b)], ['max', 2, -12, 12, (a, b) => Math.max(a, b)],
  ['madd', 3, -8, 8, madd], ['maddCast', 3, -8, 8, madd], ['maddCall', 3, -8, 8, madd], ['lerp', 3, -8, 8, lerp], ['dot', 4, -8, 8, dot],
  ['angleDelta', 2, -8, 5, angleDelta], ['hypotSqrt', 2, -8, 9, root], ['hypot', 2, -8, 9, (a, b) => Math.hypot(a, b)],
  ['sin', 1, -12, 5, Math.sin], ['cos', 1, -12, 5, Math.cos], ['atan2', 2, -8, 9, Math.atan2], ['exp', 1, -12, 2, Math.exp],
  ['sinShared', 1, -12, 5, sharedSin], ['sinSharedStrict', 1, -12, 5, sharedSin],
];
const OPERATIONS = [
  ...LEGACY_OPERATIONS,
  ['q146Sin', 1, -1022, 1023, sharedMath.sin], ['q146Cos', 1, -1022, 1023, sharedMath.cos],
  ['q146Atan2', 2, -1022, 1023, sharedMath.atan2], ['q146Exp', 1, -12, 9, sharedMath.exp],
  ['q146Hypot', 2, -1022, 1023, sharedMath.hypot], ['q146Round', 1, -52, 52, sharedMath.round],
  ['q146Min', 2, -12, 12, sharedMath.min], ['q146Max', 2, -12, 12, sharedMath.max],
  ['q146MinArray', 5, -12, 12, sharedMath.min], ['q146MaxArray', 5, -12, 12, sharedMath.max],
  ['q146MinEmpty', 0, 0, 0, sharedMath.min], ['q146MaxEmpty', 0, 0, 0, sharedMath.max],
];

function runOperation([id, arity, min, max, fn], index) {
  let seed = Math.imul(0x9e3779b9, index + 1);
  const next = () => { seed ^= seed << 13; seed ^= seed >>> 17; seed ^= seed << 5; return seed >>> 0; };
  const draw = () => {
    const first = next(), high = next(), low = next();
    const exponent = 1023 + min + (first & 0x7fffffff) % (max - min + 1);
    return fromWords(((first & 0x80000000) | (exponent << 20) | (high & 0xfffff)) >>> 0, low);
  };
  const q146 = id.startsWith('q146'), edges = q146 ? Q146_EDGES : EDGES;
  const edgeCases = arity === 1 ? edges.length : arity === 2 || (q146 && arity > 2) ? edges.length * edges.length : 0;
  const v = new Array(arity), inputs = new Hash();
  let blocks = '', sample = '', n = 0;
  for (let block = 0; block < BLOCKS; block++) {
    const outputs = new Hash();
    for (let i = 0; i < BLOCK; i++, n++) {
      for (let k = 0; k < arity; k++) {
        if (n < edgeCases) {
          // Array tails are signed zeros, exposing mixed-zero pairs in the first two slots.
          v[k] = k === 0 ? edges[n % edges.length] : k === 1 ? edges[Math.floor(n / edges.length)] : edges[k % 2];
        } else {
          v[k] = draw();
        }
        inputs.add(v[k]);
      }
      const result = fn(...v);
      outputs.add(result);
      if (n < SAMPLE) sample += toHex(result);
    }
    blocks += outputs;
  }
  return { id, arity, inputHash: `${inputs}`, blocks, sample };
}

function drift() {
  const X = [0, 60, 110, 90, 30, 50, 10, -30], Z = [0, 10, 60, 120, 110, 70, 60, 30], dt = 1 / 60;
  const clamp = (v, lo, hi) => Math.max(lo, Math.min(hi, v));
  let states = '';
  for (let run = 0; run < 16; run++) {
    let x = run * 0.1, z = run * -0.07, vx = 0, vz = 0, heading = 0, speed = 0, rate = 0, passed = 0;
    for (let tick = 1; tick <= 3600; tick++) {
      let dx = X[(passed + 1) & 7] - x, dz = Z[(passed + 1) & 7] - z;
      if (Math.sqrt(dx * dx + dz * dz) < 12) { passed++; dx = X[(passed + 1) & 7] - x; dz = Z[(passed + 1) & 7] - z; }
      const acceleration = clamp((18 + 4 * (passed & 3) - speed) * 2.5, -16, 9);
      const wantedRate = clamp(angleDelta(heading, Math.atan2(dx, dz)) * 4.8, -2.8, 2.8);
      rate += (wantedRate - rate) * (1 - Math.exp(-7 * dt));
      heading += rate * dt;
      let travel = speed > 0.05 ? Math.atan2(vx, vz) : heading;
      const slip = angleDelta(travel, heading), limit = 45 / Math.max(2, speed);
      travel += clamp(slip * 6, -limit, limit) * dt;
      const saturation = Math.min(1, Math.abs(slip));
      const next = Math.max(0, speed + acceleration * dt) * Math.exp(-(0.12 * saturation * saturation) * dt);
      const nx = Math.sin(travel) * next, nz = Math.cos(travel) * next;
      speed = Math.sqrt(nx * nx + nz * nz);
      x += (vx + nx) / 2 * dt; z += (vz + nz) / 2 * dt; vx = nx; vz = nz;
      if (tick % 60 === 0) states += [x, z, heading, speed, passed].map(toHex).join('');
    }
  }
  return { runs: 16, seconds: 60, fields: 5, states };
}

export function runProbe(label = 'v8') {
  const m = fromHex('3ff0000002000000'), minus = fromHex('bff0000004000000'), end = fromHex('be40000000000000');
  return {
    schema: 1, source: 'u1.6-math-probe', probeVersion: VERSION,
    runtime: { label, framework: `Node ${process.version}, V8 ${process.versions.v8}`, os: process.platform, architecture: process.arch },
    blockSize: BLOCK, constants: CONSTANTS.map(toHex).join(''),
    witnesses: Object.fromEntries(Object.entries({ madd: madd(m, m, minus), maddCast: madd(m, m, minus), maddCall: madd(m, m, minus),
      lerp: lerp(minus, end, m), dotFirst: dot(m, m, 1, minus), dotSecond: dot(1, minus, m, m) }).map(([k, v]) => [k, toHex(v)])),
    operations: OPERATIONS.map(runOperation), drift: drift(),
  };
}

const words = hex => hex.match(/.{16}/g) ?? [];
/** Position of a double on the number line, so a difference counts representable values (ulp). */
const order = hex => { const bits = BigInt(`0x${hex}`); return bits >> 63n ? -(bits & 0x7fffffffffffffffn) : bits; };
const WITNESS = { '0000000000000000': 'rounded', '3c90000000000000': 'FUSED' };

/** Everything that differs between two exports; `equal` only when no bit does. */
export function compare(reference, other) {
  const version = reference.probeVersion;
  const ids = (version === 1 ? LEGACY_OPERATIONS : OPERATIONS).map(o => o[0]).join();
  for (const p of [reference, other]) {
    if ((version !== 1 && version !== VERSION) || p.schema !== 1 || p.source !== 'u1.6-math-probe' || p.probeVersion !== version || p.blockSize !== BLOCK) throw new Error(`${p.runtime?.label}: incompatible math probe version ${p.probeVersion} (reference ${version})`);
    if (p.operations.map(o => o.id).join() !== ids) throw new Error(`${p.runtime.label}: different operations`);
    for (const o of p.operations) if (o.blocks.length !== BLOCKS * 16 || o.sample.length !== SAMPLE * 16) throw new Error(`${p.runtime.label}: ${o.id} is incomplete`);
    if (p.drift.states.length !== 16 * 60 * 5 * 16) throw new Error(`${p.runtime.label}: drift is incomplete`);
  }
  const operations = reference.operations.map((a, i) => {
    const b = other.operations[i], ab = words(a.blocks), bb = words(b.blocks), as = words(a.sample), bs = words(b.sample);
    let differ = 0, maxUlp = 0n, maxError = 0, special = 0;
    as.forEach((h, k) => {
      if (h === bs[k]) return;
      differ++;
      const x = fromHex(h), y = fromHex(bs[k]);
      // Infinity, NaN, or zeros of opposite sign: an ulp count would hide what changed.
      if (!Number.isFinite(x) || !Number.isFinite(y) || x === y) { special++; return; }
      const gap = order(h) - order(bs[k]), ulp = gap < 0n ? -gap : gap;
      if (ulp > maxUlp) maxUlp = ulp;
      maxError = Math.max(maxError, Math.abs(x - y));
    });
    return { id: a.id, inputsEqual: a.inputHash === b.inputHash, blocksDiffer: ab.filter((h, k) => h !== bb[k]).length, differ, special, maxUlp, maxError };
  });
  const a = words(reference.drift.states), b = words(other.drift.states), seconds = Array.from({ length: 60 }, () => 0);
  let passesDiffer = 0;
  for (let i = 0; i < a.length; i += 5) {
    const gap = Math.hypot(fromHex(a[i]) - fromHex(b[i]), fromHex(a[i + 1]) - fromHex(b[i + 1])), s = (i / 5) % 60;
    seconds[s] = Number.isNaN(gap) ? Infinity : Math.max(seconds[s], gap);
    if (a[i + 4] !== b[i + 4]) passesDiffer++;
  }
  const driftEqual = reference.drift.states === other.drift.states;
  const constantsEqual = reference.constants === other.constants, witnessesEqual = JSON.stringify(reference.witnesses) === JSON.stringify(other.witnesses);
  return { operations, constantsEqual, witnessesEqual, driftEqual, seconds, passesDiffer,
    equal: constantsEqual && witnessesEqual && driftEqual && operations.every(o => o.inputsEqual && o.blocksDiffer === 0 && o.differ === 0) };
}

function report(reference, others) {
  const results = others.map(o => compare(reference, o)), out = [];
  const row = cells => out.push(`| ${cells.join(' | ')} |`);
  const head = (first, labels) => { row([first, ...labels]); row(['---', ...labels.map(() => '---')]); };
  const labels = others.map(o => o.runtime.label);
  out.push(`Reference: **${reference.runtime.label}**. Cells: \`=\` is bit-identical over ${BLOCK * BLOCKS} inputs; otherwise blocks that differ of ${BLOCKS}, outputs that differ of the ${SAMPLE} sampled, and the largest sampled difference.`, '');
  head('Operation', labels);
  reference.operations.forEach((o, i) => row([`\`${o.id}\``, ...results.map(r => {
    const d = r.operations[i];
    if (!d.inputsEqual) return 'INPUTS DIFFER';
    if (d.blocksDiffer === 0 && d.differ === 0) return '=';
    return `${d.blocksDiffer}/${BLOCKS}, ${d.differ}/${SAMPLE}, ${d.maxUlp} ulp (${d.maxError.toExponential(1)})${d.special ? `, ${d.special} zero-sign/NaN/infinity` : ''}`;
  })]));
  row(['Constants', ...results.map(r => r.constantsEqual ? '=' : 'DIFFER')]);
  out.push('');
  head('Multiply then add', [reference, ...others].map(p => p.runtime.label));
  for (const name of Object.keys(reference.witnesses)) row([`\`${name}\``, ...[reference, ...others].map(p => WITNESS[p.witnesses[name]] ?? `other (${p.witnesses[name]})`)]);
  out.push('');
  head('Drift, largest of 16 runs (m)', labels);
  for (const s of [1, 10, 30, 60]) row([`after ${s} s`, ...results.map(r => r.seconds[s - 1] === 0 ? '0' : r.seconds[s - 1].toExponential(2))]);
  row(['largest in the minute', ...results.map(r => r.driftEqual ? '0 (=)' : Math.max(...r.seconds).toExponential(2))]);
  row(['waypoint count differs (of 960 readings)', ...results.map(r => r.passesDiffer)]);
  return { text: out.join('\n'), equal: results.every(r => r.equal) };
}

function selftest() {
  const base = runProbe('base'), copy = () => structuredClone(base), checks = [];
  const check = (name, ok) => { checks.push(ok); console.log(`${ok ? 'ok  ' : 'FAIL'} ${name}`); };
  const flip = (hex, at) => hex.slice(0, at) + (parseInt(hex[at], 16) ^ 1).toString(16) + hex.slice(at + 1);
  const broken = change => { const p = copy(); change(p); return compare(base, p); };
  const throws = change => { try { broken(change); return false; } catch { return true; } };
  check('identical exports are equal', compare(base, copy()).equal);
  const ulp = broken(p => { p.operations[19].sample = flip(p.operations[19].sample, 16 * 100 + 15); });
  check('one last-bit sample change is 1 ulp', !ulp.equal && ulp.operations[19].differ === 1 && ulp.operations[19].maxUlp === 1n);
  const block = broken(p => { p.operations[3].blocks = flip(p.operations[3].blocks, 16 * 63); });
  check('a difference outside the sample is reported', !block.equal && block.operations[3].blocksDiffer === 1 && block.operations[3].differ === 0);
  const zero = broken(p => { p.operations[0].sample = '8' + p.operations[0].sample.slice(1); });
  check('a zero-sign change is special, not 0 ulp', !zero.equal && zero.operations[0].special === 1);
  check('different inputs are reported', broken(p => { p.operations[5].inputHash = flip(p.operations[5].inputHash, 0); }).operations[5].inputsEqual === false);
  check('a constant change is reported', !broken(p => { p.constants = flip(p.constants, 15); }).equal);
  check('a fused witness is reported', !broken(p => { p.witnesses.madd = '3c90000000000000'; }).equal);
  const moved = broken(p => { p.drift.states = flip(p.drift.states, p.drift.states.length - 16 * 5 + 10); });
  check('a drift change is measured in its second', !moved.equal && moved.seconds[59] > 0 && moved.seconds[58] === 0);
  check('a truncated export is refused', throws(p => { p.operations[1].sample = p.operations[1].sample.slice(16); }));
  check('another probe version is refused', throws(p => { p.probeVersion = 1; }));
  const legacy = { ...base, probeVersion: 1, operations: base.operations.slice(0, LEGACY_OPERATIONS.length) };
  check('version 1 exports still compare', compare(legacy, structuredClone(legacy)).equal);
  check('V8 rounds between multiply and add', Object.values(base.witnesses).every(w => w === '0000000000000000'));
  return checks.every(Boolean);
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? '').href) {
  const [command, ...rest] = process.argv.slice(2), strict = rest.includes('--strict'), files = rest.filter(a => a !== '--strict');
  if (command === 'run' && files.length >= 1) writeFileSync(files[0], `${JSON.stringify(runProbe(files[1] ?? `v8-${process.platform}-${process.arch}`), null, 1)}\n`);
  else if (command === 'compare' && files.length >= 2) {
    const [reference, ...others] = files.map(f => JSON.parse(readFileSync(f, 'utf8')));
    const { text, equal } = report(reference, others);
    console.log(text);
    if (strict && !equal) process.exitCode = 1;
  } else if (command === 'selftest') process.exitCode = selftest() ? 0 : 1;
  else { console.error('usage: math-probe.mjs run OUTPUT.json [LABEL] | compare REFERENCE.json OTHER.json... [--strict] | selftest'); process.exitCode = 2; }
}
