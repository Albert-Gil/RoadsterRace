// NET-02.2a first-divergence report, TypeScript side: the reference snapshot of one tick of a single-car corpus-2 race.
// From the repository root, with Node 24:
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Divergence/reference.mjs RACE-ID TICK OUT.json
// It replays the race from its stored lines and presses (fixtures/net/corpus-u2) in the isolated Q146 worker, after
// native track realization, exactly as the recorder did (net-corpus.ts runRace), checks every hash up to TICK against the
// recording and writes the encodeSnapshot JSON of the race at TICK. Compare it with the port's snapshot of the same tick:
//   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- compare OUT.json PORT.json
import { readFileSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync } from 'node:zlib';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';

export default async function twin(_context, { id, tick }) {
  const { decodeSnapshot, encodeSnapshot, raceSnapshot, runRace } = await import('../../tools/duel-audit/net-corpus.ts');
  const recorded = decodeSnapshot(JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/net/corpus-u2/${id}.json.gz`, import.meta.url)))));
  if (recorded.lines.length !== 1) throw new Error(`${id} is not a single-car race`);
  if (!(tick >= 0 && tick <= recorded.ticks)) throw new Error(`${id} has ticks 0 to ${recorded.ticks}`);
  let mismatch = null;
  const { race } = runRace(recorded.circuit, recorded.laps, recorded.gridRotation, recorded.lines, recorded.presses, (t, hash) => {
    if (mismatch === null && hash !== recorded.hashes.slice(t * 16, t * 16 + 16)) mismatch = t;
  }, tick);
  if (mismatch !== null) throw new Error(`the TypeScript replay itself differs from the recording at tick ${mismatch}`);
  if (race.tick !== tick) throw new Error(`the race finished at tick ${race.tick}`);
  return encodeSnapshot(raceSnapshot(race));
}

if (isMainThread) {
  const [id, tickText, out] = process.argv.slice(2);
  const tick = Number(tickText);
  if (!id || !Number.isInteger(tick) || !out) {
    console.error('usage: reference.mjs RACE-ID TICK OUT.json');
    process.exit(2);
  }
  const { result } = await runDeterministicTask(new URL(import.meta.url), { id, tick });
  writeFileSync(out, JSON.stringify(result, null, 2));
  console.log(`${id} tick ${tick}: ${out}`);
}
