// Usage: node scan-math.mjs <repoRoot> <outJson>
// Closure of imports from (A) every src/core/**/*.ts and (B) the corpus generator, then Math.* usage per file.
import { readFileSync, readdirSync, statSync, existsSync, writeFileSync } from 'node:fs';
import { join, dirname, resolve, relative, extname } from 'node:path';

const root = resolve(process.argv[2]);
const out = process.argv[3];
const rel = (p) => relative(root, p).split('\\').join('/');

// Strip comments and string/template literal contents; keep code (incl. ${...}) and line structure.
function strip(src) {
  let o = '';
  const stack = []; // template nesting: counts of open braces inside ${}
  let i = 0;
  const n = src.length;
  let mode = 'code';
  let tdepth = [];
  while (i < n) {
    const c = src[i], d = src[i + 1];
    if (mode === 'code') {
      if (c === '/' && d === '/') { while (i < n && src[i] !== '\n') i++; continue; }
      if (c === '/' && d === '*') { i += 2; while (i < n && !(src[i] === '*' && src[i + 1] === '/')) { if (src[i] === '\n') o += '\n'; i++; } i += 2; continue; }
      if (c === '"' || c === "'") {
        const q = c; o += q; i++;
        while (i < n && src[i] !== q) { if (src[i] === '\\') i++; if (src[i] === '\n') break; i++; }
        o += q; i++; continue;
      }
      if (c === '`') { mode = 'tpl'; o += '`'; i++; continue; }
      if (c === '{' && tdepth.length) { tdepth[tdepth.length - 1]++; }
      if (c === '}' && tdepth.length) {
        if (tdepth[tdepth.length - 1] === 0) { tdepth.pop(); mode = 'tpl'; o += '}'; i++; continue; }
        tdepth[tdepth.length - 1]--;
      }
      o += c; i++; continue;
    }
    // template literal body
    if (c === '\\') { i += 2; continue; }
    if (c === '`') { mode = 'code'; o += '`'; i++; continue; }
    if (c === '$' && d === '{') { mode = 'code'; tdepth.push(0); o += '${'; i += 2; continue; }
    if (c === '\n') o += '\n';
    i++;
  }
  return o;
}

function importsOf(code) {
  const specs = new Set();
  const re = /(?:\bfrom\s*|\bimport\s*\(\s*|\bimport\s+|\brequire\s*\(\s*)(['"])([^'"\n]+)\1/g;
  let m;
  while ((m = re.exec(code))) specs.add(m[2]);
  return [...specs];
}

function resolveSpec(fromFile, spec) {
  if (!spec.startsWith('.')) return { external: spec };
  const base = resolve(dirname(fromFile), spec.split('?')[0]);
  const cands = [base, base + '.ts', base + '.tsx', base + '.mjs', base + '.js', base + '.json', join(base, 'index.ts')];
  for (const c of cands) if (existsSync(c) && statSync(c).isFile()) return { file: c };
  return { missing: spec };
}

// Raw source is needed for imports (strings kept); stripped source for scanning.
function closure(entries) {
  const seen = new Map(); // file -> {imports}
  const external = new Map();
  const missing = [];
  const queue = [...entries];
  while (queue.length) {
    const f = queue.pop();
    if (seen.has(f)) continue;
    const ext = extname(f);
    if (ext === '.json') { seen.set(f, { json: true }); continue; }
    const raw = readFileSync(f, 'utf8');
    // imports: scan with comments removed but strings kept
    const noComments = raw.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|[^:'"`])\/\/[^\n]*/g, '$1');
    const specs = importsOf(noComments);
    seen.set(f, { specs });
    for (const s of specs) {
      const r = resolveSpec(f, s);
      if (r.file) queue.push(r.file);
      else if (r.external) { if (!external.has(r.external)) external.set(r.external, new Set()); external.get(r.external).add(rel(f)); }
      else missing.push([rel(f), s]);
    }
  }
  return { files: [...seen.keys()].filter((f) => !seen.get(f).json), json: [...seen.keys()].filter((f) => seen.get(f).json), external, missing };
}

function walk(dir, acc = []) {
  for (const e of readdirSync(dir)) {
    const p = join(dir, e);
    if (statSync(p).isDirectory()) walk(p, acc);
    else if (/\.(ts|tsx|mjs|js)$/.test(p) && !/\.d\.ts$/.test(p)) acc.push(p);
  }
  return acc;
}

const coreFiles = walk(join(root, 'src/core'));
const genEntries = [join(root, 'tools/duel-audit/net-corpus.ts'), join(root, 'tools/duel-audit/record-net-corpus.mjs')];
const A = closure(coreFiles);
const B = closure(genEntries);

function scan(file) {
  const src = readFileSync(file, 'utf8');
  const code = strip(src);
  const lines = code.split('\n');
  const rawLines = src.split('\n');
  const calls = []; // {fn, line, text}
  const other = []; // aliasing, bare Math, **, etc.
  const re = /(^|[^\w$.])Math\s*(\.\s*([A-Za-z_$][\w$]*)|\[|(?![\w$]))/g;
  lines.forEach((ln, idx) => {
    let m;
    re.lastIndex = 0;
    while ((m = re.exec(ln))) {
      if (m[3]) calls.push({ fn: m[3], line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
      else other.push({ kind: m[2] === '[' ? 'Math[computed]' : 'bare Math', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    }
    // exponent operator (not in ** inside strings: stripped already)
    if (/\*\*/.test(ln)) other.push({ kind: 'operator **', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\.(toFixed|toPrecision|toExponential)\s*\(/.test(ln)) other.push({ kind: 'toFixed/toPrecision', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\b(parseFloat|parseInt)\s*\(/.test(ln)) other.push({ kind: 'parseFloat/parseInt', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\b(Float32Array|Float64Array|DataView)\b/.test(ln)) other.push({ kind: 'typed-array/DataView', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\b(Date\.now|performance\.now|new Date)\b/.test(ln)) other.push({ kind: 'clock', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\bglobalThis\b/.test(ln)) other.push({ kind: 'globalThis', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\bNumber\.(EPSILON|MIN_VALUE|MAX_VALUE|MAX_SAFE_INTEGER)\b/.test(ln)) other.push({ kind: 'Number constant', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\.sort\s*\(/.test(ln)) other.push({ kind: '.sort', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
    if (/\bJSON\.stringify\b/.test(ln)) other.push({ kind: 'JSON.stringify', line: idx + 1, text: rawLines[idx].trim().slice(0, 160) });
  });
  return { calls, other };
}

function report(set) {
  const perFile = {};
  const perFn = {};
  const otherAll = {};
  for (const f of set.files) {
    const r = scan(f);
    perFile[rel(f)] = r;
    for (const c of r.calls) perFn[c.fn] = (perFn[c.fn] || 0) + 1;
    for (const o of r.other) otherAll[o.kind] = (otherAll[o.kind] || 0) + 1;
  }
  return { files: set.files.map(rel).sort(), json: set.json.map(rel).sort(), external: Object.fromEntries([...set.external].map(([k, v]) => [k, [...v]])), missing: set.missing, perFn, otherAll, perFile };
}
const result = { A: report(A), B: report(B) };
writeFileSync(out, JSON.stringify(result, null, 1));
for (const k of ['A', 'B']) {
  const r = result[k];
  console.log(`== ${k}: ${r.files.length} files, ${r.json.length} json, external=${JSON.stringify(Object.keys(r.external))}, missing=${r.missing.length}`);
  console.log(' Math fns:', JSON.stringify(Object.fromEntries(Object.entries(r.perFn).sort((a, b) => b[1] - a[1]))));
  console.log(' other:', JSON.stringify(r.otherAll));
}
