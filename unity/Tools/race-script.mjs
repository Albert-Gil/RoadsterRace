// U2.2. Run at the repository root with Node 24: --bake writes the scripted Tahoe races, --check compares them.
// Inputs are the committed U0.5 track contract and the U2 corpora (Q146 twin). No simulation runs here: the hashes and
// finish times are the recorded ones, which the .NET tests on Linux reproduce tick by tick.
import { readFileSync, mkdirSync, writeFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { gunzipSync, gzipSync } from 'node:zlib';
import assert from 'node:assert/strict';

const CIRCUIT = 'snowy-tahoe', EVERY = 60;
const OUTPUT = 'unity/Assets/RoadsterRace/Art/Resources/Race/Tahoe.bytes';
const RACES = [
  ['corpus-u2', 'snowy-tahoe-1p-1l'],
  ['solo-u2', 'solo-easy-snowy-tahoe-1l'],
  ['solo-u2', 'solo-normal-snowy-tahoe-1l'],
  ['solo-u2', 'solo-hard-snowy-tahoe-1l'],
];
const mode = process.argv[2];
assert(['--bake', '--check'].includes(mode), 'use --bake or --check');
const text = path => readFileSync('fixtures/' + path, 'utf8').replaceAll('\r\n', '\n');

// Little endian. Text is a byte count and UTF-8, numbers that feed the simulation are float64 bits (NaN is "absent").
const chunks = [];
const write = (size, method) => v => { const b = Buffer.alloc(size); b[method](v); chunks.push(b); };
const int = write(4, 'writeInt32LE'), num = write(8, 'writeDoubleLE'), u64 = write(8, 'writeBigUInt64LE'), byte = write(1, 'writeUInt8');
const string = s => { const b = Buffer.from(s, 'utf8'); int(b.length); chunks.push(b); };

const contract = text(`reference/tracks/${CIRCUIT}.json`);
const checksum = createHash('sha256').update(contract).digest('hex');
const index = JSON.parse(text('reference/tracks/index.json'));
index.circuits = index.circuits.filter(c => c.id === CIRCUIT);
assert.equal(index.circuits.length, 1);
const indexes = Object.fromEntries(['corpus-u2', 'solo-u2'].map(set => [set, JSON.parse(text(`net/${set}/index.json`))]));
for (const set of Object.values(indexes)) assert.equal(set.trackChecksums[CIRCUIT], checksum, 'the races were recorded on another contract');

const races = RACES.map(([set, id]) => {
  const race = JSON.parse(gunzipSync(readFileSync(`fixtures/net/${set}/${id}.json.gz`)));
  const solo = set === 'solo-u2', cars = race.summary.finishTimes.length;
  assert.equal(race.id, id);
  assert.equal(race.circuit, CIRCUIT);
  assert.equal(cars, solo ? 4 : 1);
  assert.equal(race.hashes.length, 16 * (race.ticks + 1));
  return { ...race, solo, cars, line: solo ? race.line : race.lines[0],
    presses: race.presses.filter(p => !solo || p.source === 'human') };
});
const { rules, compiler, contact, stateHash, track } = races[0].versions;
for (const { versions: v } of races) {
  assert.deepEqual([v.rules, v.compiler, v.contact, v.stateHash, v.track], [rules, compiler, contact, stateHash, track]);
}
chunks.push(Buffer.from('RRS1'));
for (const v of [rules, compiler, contact, races.at(-1).versions.computer, stateHash, EVERY]) int(v);
string(CIRCUIT);
string(checksum);
string(JSON.stringify(index));
string(contract);
const lines = [...new Set(races.map(r => JSON.stringify(r.line)))];
int(lines.length);
for (const line of lines) {
  const samples = JSON.parse(line);
  int(samples.length);
  for (const p of samples) {
    assert(Object.keys(p).every(k => ['x', 'z', 'y', 'courseProgress', 'time'].includes(k)), 'a sample field would be lost');
    for (const v of [p.x, p.z, p.y ?? NaN, p.courseProgress ?? NaN, p.time]) num(v);
  }
}
int(races.length);
for (const r of races) {
  string(r.id);
  int(lines.indexOf(JSON.stringify(r.line)));
  int(r.cars);
  string(r.solo ? r.difficulty : '');
  for (const v of [r.solo ? r.seed : 0, r.laps, r.gridRotation, r.ticks, r.presses.length]) int(v);
  for (const p of r.presses) {
    assert(p.seat === 0 && ['hop', 'thrust'].includes(p.ability));
    int(p.tick);
    byte(p.ability === 'hop' ? 0 : 1);
  }
  for (const t of r.summary.finishTimes) num(t);
  // Ticks 0, 60, 120, ... and the final tick.
  const ticks = [];
  for (let t = 0; t < r.ticks; t += EVERY) ticks.push(t);
  ticks.push(r.ticks);
  int(ticks.length);
  for (const t of ticks) u64(BigInt('0x' + r.hashes.slice(t * 16, t * 16 + 16)));
}

const raw = Buffer.concat(chunks);
if (mode === '--bake') {
  mkdirSync(OUTPUT.slice(0, OUTPUT.lastIndexOf('/')), { recursive: true });
  writeFileSync(OUTPUT, gzipSync(raw, { level: 9 }));
} else assert(gunzipSync(readFileSync(OUTPUT)).equals(raw), 'stale: ' + OUTPUT);
console.log(mode.slice(2), OUTPUT, 'bytes', readFileSync(OUTPUT).length, 'unpacked', raw.length, 'lines', lines.length,
  'races', races.map(r => `${r.id}:${r.ticks}`).join(' '));
