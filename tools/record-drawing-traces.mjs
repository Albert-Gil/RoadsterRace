import { registerHooks, stripTypeScriptTypes } from 'node:module';
import { mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { gzipSync } from 'node:zlib';
// U0.4: record drawing traces and the compiler output they must reproduce in fixtures/reference/drawing/, without a
// bundler (same loader as tools/export-tracks.mjs). Keeps the hand-written README; removes stale circuit files.
// Run `node tools/reference-manifest.mjs` afterwards so the manifest hashes the new set.
registerHooks({
  resolve(specifier, context, next) {
    try { return next(specifier, context); }
    catch (error) { if (specifier.startsWith('.')) return next(`${specifier}.ts`, context); throw error; }
  },
  load(url, context, next) {
    if (!url.endsWith('.ts')) return next(url, context);
    // themes.ts reaches presentation/urls.ts, which reads Vite's import.meta.env; only the sector settings are used here.
    const source = readFileSync(new URL(url), 'utf8').replaceAll('import.meta.env.BASE_URL', "'/'");
    return { format: 'module', shortCircuit: true, source: stripTypeScriptTypes(source, { mode: 'transform', sourceUrl: url }) };
  },
});
const { DRAWING_DIR, DRAWING_TRACE_VERSION, coverage, drawingSettings, recordCircuit, registeredTracks } = await import('./drawing-traces.ts');
const { sectorDrawingAppearance } = await import('../src/presentation/themes.ts');
const { COMPILER_VERSION } = await import('../src/core/route.ts');
const { RULES } = await import('../src/core/rules.ts');

const dir = new URL(`../${DRAWING_DIR}`, import.meta.url);
mkdirSync(dir, { recursive: true });
const settings = drawingSettings(sectorDrawingAppearance.zoomPerSector, sectorDrawingAppearance.retakeMetres);
const written = new Set(['index.json', 'README.md']), circuitsIndex = [];
let bytes = 0;
for (const track of registeredTracks()) {
  const started = Date.now(), file = recordCircuit(track, settings), name = `${track.id}.json.gz`;
  const gz = gzipSync(JSON.stringify(file, (_, v) => Object.is(v, -0) ? '__NEG_ZERO__' : v).replaceAll('"__NEG_ZERO__"', '-0'), { level: 9 });
  writeFileSync(new URL(name, dir), gz); written.add(name); bytes += gz.length;
  circuitsIndex.push({ id: track.id, version: track.version, file: name, bytes: gz.length, cases: coverage(file) });
  console.log(`${track.id}: ${file.cases.length} cases, ${(gz.length / 1024).toFixed(1)} KiB, ${Date.now() - started} ms`);
}
const index = { traceVersion: DRAWING_TRACE_VERSION, compilerVersion: COMPILER_VERSION, rulesVersion: RULES.version, settings, circuits: circuitsIndex };
writeFileSync(new URL('index.json', dir), `${JSON.stringify(index, null, 2)}\n`);
for (const name of readdirSync(dir)) if (!written.has(name)) rmSync(new URL(name, dir));
console.log(`Wrote ${written.size - 1} files to ${DRAWING_DIR} (${(bytes / 1024).toFixed(1)} KiB gzipped circuit files)`);
