import { registerHooks, stripTypeScriptTypes } from 'node:module';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
// U0.2: regenerate fixtures/reference/manifest.json from the TypeScript source, without a bundler
// (same loader as tools/write-current-rules.mjs). Refuses to write while a storage key is unlisted.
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
const { manifestJson, saveInventoryProblems } = await import('./reference-manifest.ts');
const problems = saveInventoryProblems();
if (problems.length) {
  console.error(`Save inventory is out of date; edit tools/reference-manifest.ts:\n${problems.join('\n')}`);
  process.exit(1);
}
mkdirSync(new URL('../fixtures/reference/', import.meta.url), { recursive: true });
writeFileSync(new URL('../fixtures/reference/manifest.json', import.meta.url), manifestJson());
console.log('Wrote fixtures/reference/manifest.json');
