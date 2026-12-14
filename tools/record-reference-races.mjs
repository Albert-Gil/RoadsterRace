// U0.3: records the offline reference races into fixtures/reference/races/ (see tools/reference-races.ts and the README there).
// Usage (re-record after any rules, compiler, contact, checkpoint, computer or track version change, then update the manifest):
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/record-reference-races.mjs [--estimate]
//   node tools/reference-manifest.mjs
// --estimate runs every race and prints the gzipped size without writing anything. It exits 2 above the Q60 A stop line
// (about 1.1 MB) so the owner decides before anything is committed.
import { mkdirSync, readdirSync, unlinkSync, writeFileSync } from 'node:fs';
import { gzipSync } from 'node:zlib';
import { SIZE_LIMIT_BYTES, RULE_CASES, REFERENCE_RACES_VERSION, playRuleCase, playTournament, ruleCaseProblems, referenceScenarios, runReference } from './reference-races.ts';

const estimate = process.argv.includes('--estimate');
const out = new URL('../fixtures/reference/races/', import.meta.url);
const scenarios = referenceScenarios();

const races = [], files = [];
for (const scenario of scenarios) {
  const started = performance.now();
  const race = runReference(scenario);
  const gz = gzipSync(JSON.stringify(race), { level: 9 });
  races.push(race);
  files.push({ file: `${scenario.id}.json.gz`, bytes: gz.length, gz });
  console.log(`${scenario.id}: ${race.ticks} ticks, ${gz.length} bytes, ${Math.round(performance.now() - started)} ms`, JSON.stringify({ ...race.summary, lapTimes: undefined, standings: undefined, finishTimes: undefined }));
}

// Championship rule cases: the live code must agree with the hand-derived expectations before anything is written.
const ruleCases = RULE_CASES.map(entry => {
  const outcomes = playRuleCase(entry.case), problems = ruleCaseProblems(entry, outcomes);
  if (problems.length) throw new Error(problems.join('; '));
  return { ...entry.case, outcomes };
});

const tournament = playTournament(races.filter(r => r.round !== undefined));
const tournamentJson = JSON.stringify({ version: REFERENCE_RACES_VERSION, tournament, ruleCases }, null, 1) + '\n';

const sum = key => races.reduce((n, r) => n + r.summary[key], 0);
const coverage = Object.fromEntries(['contacts', 'recoveries', 'hazardCrashes', 'hops', 'thrusts', 'takeoffs', 'landings', 'splashes'].map(k => [k, sum(k)]));
const index = {
  version: REFERENCE_RACES_VERSION, stateHash: 1, versions: races[0].versions, totalBytes: files.reduce((n, f) => n + f.bytes, 0) + Buffer.byteLength(tournamentJson),
  limitBytes: SIZE_LIMIT_BYTES, coverage,
  multiplayer: { source: 'fixtures/net/corpus', note: 'Local multiplayer (1, 2, 4 and 6 seats on all ten circuits, 3 and 5 on two, contact ghosting) is the NET corpus; it is not recorded again.' },
  races: races.map((r, i) => ({ id: r.id, file: files[i].file, bytes: files[i].bytes, kind: r.kind, circuit: r.circuit, difficulty: r.difficulty, seed: r.seed, laps: r.laps,
    gridRotation: r.gridRotation, round: r.round ?? null, ticks: r.ticks, positions: !!r.positions, summary: { ...r.summary, lapTimes: undefined, standings: undefined, finishTimes: undefined, winner: r.summary.standings[0].player } })),
  tournamentFile: 'tournament.json', ruleCases: ruleCases.map(c => c.name),
};
console.log(`${races.length} races, ${index.totalBytes} bytes (${(index.totalBytes / 1024 / 1024).toFixed(2)} MB of about ${(SIZE_LIMIT_BYTES / 1024 / 1024).toFixed(1)} MB)`, JSON.stringify(coverage));
if (index.totalBytes > SIZE_LIMIT_BYTES) { console.error('over the stop line: ask the owner before committing (Q60 A)'); process.exit(2); }
if (estimate) { console.log('estimate only: nothing written'); process.exit(0); }

mkdirSync(out, { recursive: true });
const keep = new Set([...files.map(f => f.file), 'index.json', 'tournament.json', 'README.md']);
for (const name of readdirSync(out)) if (!keep.has(name)) unlinkSync(new URL(name, out));
for (const f of files) writeFileSync(new URL(f.file, out), f.gz);
writeFileSync(new URL('tournament.json', out), tournamentJson);
writeFileSync(new URL('index.json', out), JSON.stringify(index, null, 2) + '\n');
console.log('written to fixtures/reference/races/ (README.md is kept; update the manifest next)');
