import { registerHooks, stripTypeScriptTypes } from 'node:module';
import { mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
// U0.5: regenerate the track contract in fixtures/reference/tracks/ from the registered tracks, without a bundler
// (same loader as tools/reference-manifest.mjs). Keeps the hand-written schema and README; removes stale track files.
// Run `node tools/reference-manifest.mjs` afterwards so the manifest hashes the new set.
registerHooks({
  resolve(specifier, context, next) {
    try { return next(specifier, context); }
    catch (error) { if (specifier.startsWith('.')) return next(`${specifier}.ts`, context); throw error; }
  },
  load(url, context, next) {
    if (!url.endsWith('.ts')) return next(url, context);
    return { format: 'module', shortCircuit: true, source: stripTypeScriptTypes(readFileSync(new URL(url), 'utf8'), { mode: 'transform', sourceUrl: url }) };
  },
});
const { SCHEMA_FILE, TRACKS_DIR, trackContractFiles } = await import('./track-contract.ts');
const dir = new URL(`../${TRACKS_DIR}`, import.meta.url);
mkdirSync(dir, { recursive: true });
const files = trackContractFiles();
for (const name of readdirSync(dir)) if (name.endsWith('.json') && name !== SCHEMA_FILE && !(name in files)) rmSync(new URL(name, dir));
for (const [name, text] of Object.entries(files)) writeFileSync(new URL(name, dir), text);
console.log(`Wrote ${Object.keys(files).length} files to ${TRACKS_DIR}`);
