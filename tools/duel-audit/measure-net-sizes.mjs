// NET-03.1.1: message sizes for protocol version 2 (docs/benchmarks/2026-12-23-net-03-1-1-sizes.md).
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/measure-net-sizes.mjs --output <new dir>
// 1. Replays all 46 corpus-u2 races from the version 2 line form (gate: every hash matches).
// 2. Writes lines.json: bytes of the drawn lines per race, as JSON (version 1), in the version 2 form and in a packed
//    form that was measured and declined, plus the same for the recorded hand-drawn-style lines.
// 3. Writes races/*.json.gz: six-car, six-lap races with presses on every circuit, for
//      dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- checkpoints --in <dir>/races --json <dir>/checkpoints.json
import { existsSync, mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { gunzipSync, gzipSync } from 'node:zlib';
import { runDeterministicTask } from '../determinism/harness.ts';
import { decodeEvents } from '../drawing-traces.ts';
import { encodeLine, wireSamples } from './net-lines.ts';
import { DRAFT_TIMING } from './net-trace.ts';

const { values } = parseArgs({ options: { output: { type: 'string' } } });
if (!values.output || existsSync(values.output)) throw new Error('--output must be a new directory');
const out = resolve(values.output);
mkdirSync(join(out, 'races'), { recursive: true });
const root = new URL('../../', import.meta.url);
const readGz = path => JSON.parse(gunzipSync(readFileSync(new URL(path, root))).toString('utf8'));
const task = new URL('./net-sizes.ts', import.meta.url);

const races = JSON.parse(readFileSync(new URL('fixtures/net/corpus-u2/index.json', root), 'utf8')).list.map(entry => readGz(`fixtures/net/corpus-u2/${entry.file}`));
const { result: differing } = await runDeterministicTask(task, { mode: 'lines', races });
if (differing.length) throw new Error(`the version 2 line form changes ${differing.length} races: ${JSON.stringify(differing)}`);
console.log(`${races.length} races replayed from the version 2 line form: every hash matches`);

// The declined form: per value, the zigzag second difference of the float64 bits, in its used bytes, with a 4-bit length.
const bits = new DataView(new ArrayBuffer(8));
function packedChars(samples) {
  let bytes = 2;
  for (const column of [0, 1, 2]) {
    let a = 0n, b = 0n;
    for (const sample of samples) {
      bits.setFloat64(0, sample[column]);
      const u = bits.getBigUint64(0), d = BigInt.asUintN(64, u - 2n * a + b);
      const zigzag = d >> 63n ? BigInt.asUintN(64, ~(d << 1n)) : d << 1n;
      b = a; a = u;
      if (zigzag) bytes += Math.ceil(zigzag.toString(2).length / 8);
    }
    bytes += Math.ceil(samples.length / 2);
  }
  return 4 * Math.ceil(bytes / 3);
}
const measure = lines => {
  const seats = lines.map((samples, seat) => ({ seat, samples }));
  return { points: lines.reduce((sum, line) => sum + line.length, 0), json: Buffer.byteLength(JSON.stringify(seats)),
    float64: Buffer.byteLength(JSON.stringify(seats.map(line => ({ ...line, samples: encodeLine(line.samples) })))),
    packed: Buffer.byteLength(JSON.stringify(seats.map(line => ({ ...line, samples: 'x'.repeat(packedChars(line.samples)) })))) };
};
const start = (race, lines) => Buffer.byteLength(JSON.stringify({ ns: 'rr-native', v: 2, t: 'start', round: 1, circuit: race.circuit, laps: race.laps,
  countdownTicks: 180, gridRotation: race.gridRotation, timing: DRAFT_TIMING, lines }));
const corpus = races.map(race => {
  const wire = race.lines.map(wireSamples);
  return { id: race.id, seats: wire.length, seconds: race.ticks / 60, ...measure(wire),
    startJson: start(race, wire.map((samples, seat) => ({ seat, samples }))), startFloat64: start(race, wire.map((samples, seat) => ({ seat, samples: encodeLine(samples) }))) };
});
// The recorded drawings hold whole millimetres and hundredths of a millisecond; a device sends full float64 values, whose
// JSON is longer. Their float64 and packed sizes do not depend on that.
const drawn = readdirSync(new URL('fixtures/reference/drawing/', root)).filter(f => f.endsWith('.json.gz')).sort().flatMap(file => {
  const { trackId, cases } = readGz(`fixtures/reference/drawing/${file}`);
  return cases.filter(c => ['loose-human', 'pauses-resting-finger'].includes(c.id)).map(c => {
    const samples = decodeEvents(c.events).filter(e => Number.isFinite(e.x)).map(e => [e.x, e.z, e.time]);
    return { id: `${trackId} ${c.id}`, ...measure([samples]) };
  });
});
writeFileSync(join(out, 'lines.json'), `${JSON.stringify({ corpus, drawn }, null, 1)}\n`);

const middle = values => values.slice().sort((a, b) => a - b)[Math.ceil(values.length / 2) - 1];
console.log('drawn lines of one start or rejoin, bytes (p50 / maximum)');
for (const seats of [1, 2, 3, 4, 5, 6]) {
  const group = corpus.filter(race => race.seats === seats);
  const cell = key => `${middle(group.map(race => race[key]))} / ${Math.max(...group.map(race => race[key]))}`;
  console.log(`${seats} seats, ${group.length} races: JSON ${cell('json')}, float64 ${cell('float64')}, packed ${cell('packed')}; start message JSON ${cell('startJson')}, version 2 ${cell('startFloat64')}`);
}
for (const id of ['loose-human', 'pauses-resting-finger']) {
  const group = drawn.filter(line => line.id.endsWith(id)), sum = key => group.reduce((n, line) => n + line[key], 0);
  console.log(`${group.length} drawings ${id}: ${sum('points')} points, float64 ${sum('float64')}, packed ${sum('packed')} (${Math.round(100 * (1 - sum('packed') / sum('float64')))}% less)`);
}

const sixCars = races.filter(race => race.lines.length === 6 && race.laps === 1);
const { result: long } = await runDeterministicTask(task, { mode: 'six-laps', races: sixCars });
for (const race of long) {
  writeFileSync(join(out, 'races', `${race.id}.json.gz`), gzipSync(JSON.stringify(race), { level: 9 }));
  console.log(`${race.id}: ${race.ticks} ticks, ${race.checkpoints.length} checkpoints`, JSON.stringify(race.summary));
}
