import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { readFile, mkdir, writeFile } from 'node:fs/promises';
import { posix } from 'node:path';
import { stripTypeScriptTypes } from 'node:module';
import { SourceTextModule } from 'node:vm';

// Run with `pnpm test:legacy` (node --experimental-vm-modules). Compares the working tree
// against a Git revision on identical course geometry, for changes that must not alter
// race results (refactors, presentation work). Baseline files are read with `git show`;
// neither checkout nor working files are switched or modified.
// LEGACY_BASELINE selects the revision (default HEAD). Behaviour-changing work bumps
// RULES.version/COMPILER_VERSION and is expected to differ; this check is not for it.
const baseline = process.env.LEGACY_BASELINE || 'HEAD', records = [];
async function runtime(ref) {
  const cache = new Map();
  async function module(path) {
    if (!cache.has(path)) cache.set(path, (async () => {
      const text = ref ? execFileSync('git', ['show', `${ref}:${path}`], { encoding: 'utf8' }) : await readFile(path, 'utf8');
      return new SourceTextModule(stripTypeScriptTypes(text, { mode: 'transform' }), { identifier: path });
    })());
    return cache.get(path);
  }
  const linker = (specifier, parent) => module(posix.normalize(posix.join(posix.dirname(parent.identifier), `${specifier}.ts`)));
  const entries = [];
  for (const path of ['src/content/circuits.ts', 'src/core/route.ts', 'src/core/local-race.ts']) {
    const m = await module(path); if (m.status === 'unlinked') await m.link(linker); if (m.status !== 'evaluated') await m.evaluate(); entries.push(m.namespace);
  }
  return { circuits: entries[0].circuits, ...entries[1], ...entries[2] };
}
const old = await runtime(baseline), current = await runtime();
// A layout revision can explicitly select the unchanged venues; the default still audits every course.
const selected=process.env.LEGACY_CIRCUITS?.split(',');if(selected)for(const id of selected)assert.ok(old.circuits.some(c=>c.id===id),`Unknown legacy circuit: ${id}`);
const unchanged=old.circuits.filter(c=>!selected||selected.includes(c.id));assert.ok(unchanged.length,'No legacy circuits selected');
for(const circuit of unchanged){const present=current.circuits.find(c=>c.id===circuit.id);assert.ok(present,`${circuit.id}: original venue removed`);assert.deepEqual(JSON.parse(JSON.stringify(present.track)),JSON.parse(JSON.stringify(circuit.track)),`${circuit.id}: baseline geometry/version changed`);}

// LEGACY_COUNTS limits the car counts (default 1,2,4): a contact-rule change checks solo handling with LEGACY_COUNTS=1.
const counts = (process.env.LEGACY_COUNTS || '1,2,4').split(',').map(Number);
for (const circuit of unchanged) for (const count of counts) {
  const run = runtime => {
    const track = old.circuits.find(c => c.id === circuit.id).track;
    const compiled = runtime.compileRoute(runtime.createPracticeSamples(track), track); assert.equal(compiled.ok, true);
    const race = new runtime.LocalRace(Array(count).fill(compiled.route), track, 2);
    for (let tick = 0; tick < 18000 && !race.finished; tick++) {
      for (let p = 0; p < count; p++) { if ((tick + p * 63) % 300 === 0) race.pressThrust(p); if ((tick + p * 97) % 480 === 240) race.pressHop(p); }
      race.step();
    }
    assert.equal(race.finished, true); return race.racers.map(r => ({ finish: r.state.finishTime, laps: r.state.lapTimes, drifts: r.state.driftCount, collisions: r.state.collisionCount, recoveries: r.state.recoveryCount, hops: r.state.hopCount }));
  };
  const before = run(old), after = run(current);
  for (let p = 0; p < count; p++) {
    assert.ok(Math.abs(before[p].finish - after[p].finish) < 1e-8, `${circuit.id}/${count}/${p}: finish ${before[p].finish} vs ${after[p].finish}`);
    before[p].laps.forEach((time, i) => assert.ok(Math.abs(time - after[p].laps[i]) < 1e-8));
    for (const key of ['drifts', 'collisions', 'recoveries', 'hops']) assert.equal(before[p][key], after[p][key], `${circuit.id}/${count}/${p}: ${key}`);
  }
  records.push({ circuit: circuit.id, count, before, after });
}
await mkdir('artifacts/legacy-handling', { recursive: true });
await writeFile('artifacts/legacy-handling/report.json', JSON.stringify({ baseline, circuits:unchanged.map(c=>c.id), passed: true, records }, null, 2));
console.log(`All ${records.length} handling fixtures (${counts.join("/")} cars, every circuit) match ${baseline}.`);
