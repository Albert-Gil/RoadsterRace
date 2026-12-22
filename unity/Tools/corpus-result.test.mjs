// node --test unity/Tools/corpus-result.test.mjs
// Runs the checker on copies of the committed Editor export. The math probe it needs is taken from the same export, so no .NET is
// needed here; the check against a fresh .NET probe is in unity/README.md, "NET-02.3.2 full-corpus run".
import test, { after } from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = fileURLToPath(new URL('../../', import.meta.url)), DIR = mkdtempSync(join(tmpdir(), 'corpus-'));
const TOOL = fileURLToPath(new URL('./corpus-result.mjs', import.meta.url));
const EDITOR = readFileSync(join(ROOT, 'docs/benchmarks/results/net-02-3-2/editor-mono-2026-12-22.json'), 'utf8');
after(() => rmSync(DIR, { recursive: true }));

function result(change = () => {}) {
  const run = JSON.parse(EDITOR), { probe, operations } = JSON.parse(EDITOR), file = join(DIR, 'export.json'), probeFile = join(DIR, 'probe.json');
  change(run);
  writeFileSync(file, JSON.stringify(run));
  writeFileSync(probeFile, JSON.stringify({ probeVersion: probe.version, blockSize: probe.blockSize, operations }));
  // The tool reads fixtures/ from the repository root.
  const { status, stdout } = spawnSync(process.execPath, [TOOL, file, probeFile, '--any-runtime'], { cwd: ROOT, encoding: 'utf8' });
  return { status, stdout, last: stdout.trimEnd().split('\n').at(-1) };
}

test('the committed Editor export has no divergence', () => {
  const r = result();
  assert.deepEqual([r.status, r.last], [0, 'result: 0 DIVERGENCES'], r.stdout);
});

// AUD-01.1 F5: a missing count was read as zero.
for (const [name, change] of Object.entries({
  absent: run => { delete run.vectors.mismatches; }, null: run => { run.vectors.mismatches = null; }, negative: run => { run.vectors.mismatches = -1; },
  fraction: run => { run.vectors.mismatches = .5; }, text: run => { run.vectors.mismatches = '0'; }, 'no vectors at all': run => { delete run.vectors; },
})) test(`a mismatch count that is no count is invalid: ${name}`, () => {
  const r = result(change);
  assert.deepEqual([r.status, r.last], [2, 'result: INVALID'], r.stdout);
  assert.match(r.stdout, /INVALID: the math vectors have no valid mismatch count/);
});

test('a positive count is a difference, not an invalid run', () => {
  const r = result(run => { run.vectors.mismatches = 3; run.vectors.first = 'sin row 7'; });
  assert.deepEqual([r.status, r.last], [1, 'result: DIFFERENCES'], r.stdout);
  assert.match(r.stdout, /DIFFERENT: Q146 vectors: 3 mismatches, first sin row 7/);
});

test('a missing race, a changed hash and a changed math result still fail', () => {
  assert.equal(result(run => { run.races.splice(10, 1); }).status, 2);
  assert.equal(result(run => { run.races[10].hashesSha256 = 'f'.repeat(64); }).status, 2);
  assert.equal(result(run => { const o = run.operations.find(o => o.id.startsWith('q146')); o.blocks = (o.blocks[0] === '0' ? '1' : '0') + o.blocks.slice(1); }).status, 1);
});
