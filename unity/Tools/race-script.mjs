// U2.2 and NET-02.3.2. Run at the repository root with Node 24: --bake writes the race packs, --check compares them.
// Race/Tahoe.bytes holds the scripted Tahoe races, one hash a second. Corpus/<circuit>.bytes hold all 80 races of both
// U2 sets with every tick hash. Corpus/Q146.bytes holds the edge and corpus sections of the Q146 vectors.
// Inputs are the committed U0.5 track contracts and the U2 corpora (Q146 twin). No simulation runs here: the hashes and
// finish times are the recorded ones, which the .NET tests on Linux reproduce tick by tick.
import { readFileSync, readdirSync, mkdirSync, writeFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { gunzipSync, gzipSync } from 'node:zlib';
import assert from 'node:assert/strict';

const RESOURCES = 'unity/Assets/RoadsterRace/Art/Resources/';
const SETS = { 'corpus-u2': 46, 'solo-u2': 34 };
const TAHOE = [
  ['corpus-u2', 'snowy-tahoe-1p-1l'],
  ['solo-u2', 'solo-easy-snowy-tahoe-1l'],
  ['solo-u2', 'solo-normal-snowy-tahoe-1l'],
  ['solo-u2', 'solo-hard-snowy-tahoe-1l'],
];
const mode = process.argv[2];
assert(['--bake', '--check'].includes(mode), 'use --bake or --check');
const text = path => readFileSync('fixtures/' + path, 'utf8').replaceAll('\r\n', '\n');

const trackIndex = JSON.parse(text('reference/tracks/index.json'));
const indexes = Object.fromEntries(Object.keys(SETS).map(set => [set, JSON.parse(text(`net/${set}/index.json`))]));

function load(set, id) {
  const race = JSON.parse(gunzipSync(readFileSync(`fixtures/net/${set}/${id}.json.gz`)));
  const solo = set === 'solo-u2', lines = solo ? [race.line] : race.lines, cars = race.summary.finishTimes.length;
  assert.equal(race.id, id);
  assert.equal(cars, solo ? 4 : lines.length);
  assert.equal(race.hashes.length, 16 * (race.ticks + 1));
  if (solo) assert(race.presses.every(p => p.source === 'human' || p.source === 'computer'));
  return { ...race, set, solo, cars, lines,
    presses: race.presses.filter(p => !solo || p.source === 'human'),
    computer: solo ? race.presses.filter(p => p.source === 'computer') : null };
}

// Little endian. Text is a byte count and UTF-8, numbers that feed the simulation are float64 bits (NaN is "absent").
function pack(circuit, races, every) {
  const chunks = [];
  const write = (size, method) => v => { const b = Buffer.alloc(size); b[method](v); chunks.push(b); };
  const int = write(4, 'writeInt32LE'), num = write(8, 'writeDoubleLE'), u64 = write(8, 'writeBigUInt64LE'), byte = write(1, 'writeUInt8');
  const string = s => { const b = Buffer.from(s, 'utf8'); int(b.length); chunks.push(b); };
  const presses = list => {
    int(list.length);
    for (const p of list) {
      assert(['hop', 'thrust'].includes(p.ability));
      int(p.tick);
      byte(p.seat);
      byte(p.ability === 'hop' ? 0 : 1);
    }
  };

  const contract = text(`reference/tracks/${circuit}.json`);
  const checksum = createHash('sha256').update(contract).digest('hex');
  const index = { ...trackIndex, circuits: trackIndex.circuits.filter(c => c.id === circuit) };
  assert.equal(index.circuits.length, 1);
  for (const set of Object.values(indexes)) assert.equal(set.trackChecksums[circuit], checksum, 'the races were recorded on another contract');
  const { rules, compiler, contact, stateHash, track } = races[0].versions;
  const computer = races.find(r => r.solo).versions.computer;
  for (const { circuit: raced, versions: v, solo } of races) {
    assert.equal(raced, circuit);
    assert.deepEqual([v.rules, v.compiler, v.contact, v.stateHash, v.track], [rules, compiler, contact, stateHash, track]);
    if (solo) assert.equal(v.computer, computer);
  }
  chunks.push(Buffer.from('RRS2'));
  for (const v of [rules, compiler, contact, computer, stateHash, every]) int(v);
  string(circuit);
  string(checksum);
  string(JSON.stringify(index));
  string(contract);

  const keys = races.map(r => r.lines.map(line => JSON.stringify(line)));
  const lines = [...new Set(keys.flat())];
  const sections = [...new Set(races.flatMap(r => r.lines.flat()).map(p => p.sectionId).filter(s => s !== undefined))];
  int(sections.length);
  sections.forEach(string);
  int(lines.length);
  for (const line of lines) {
    const samples = JSON.parse(line);
    int(samples.length);
    for (const p of samples) {
      assert(Object.keys(p).every(k => ['x', 'z', 'y', 'sectionId', 'courseProgress', 'time'].includes(k)), 'a sample field would be lost');
      for (const v of [p.x, p.z, p.y ?? NaN, p.courseProgress ?? NaN, p.time]) num(v);
      int(p.sectionId === undefined ? -1 : sections.indexOf(p.sectionId));
    }
  }
  int(races.length);
  races.forEach((r, i) => {
    string(r.set);
    string(r.id);
    int(r.lines.length);
    for (const key of keys[i]) int(lines.indexOf(key));
    int(r.cars);
    string(r.solo ? r.difficulty : '');
    for (const v of [r.solo ? r.seed : 0, r.laps, r.gridRotation, r.ticks]) int(v);
    assert(r.presses.every(p => p.seat < r.lines.length));
    presses(r.presses);
    if (r.solo) presses(r.computer);
    for (const t of r.summary.finishTimes) num(t);
    // Tick 0, each `every`-th tick and the final tick.
    const ticks = [];
    for (let t = 0; t < r.ticks; t += every) ticks.push(t);
    ticks.push(r.ticks);
    int(ticks.length);
    for (const t of ticks) u64(BigInt('0x' + r.hashes.slice(t * 16, t * 16 + 16)));
  });
  return Buffer.concat(chunks);
}

// The first two sections of the vectors, byte for byte. The seeded sweep (15 MB) stays with the .NET and Node tests (Q184 A).
function vectors() {
  const all = gunzipSync(readFileSync('fixtures/net/math-vectors/q146-v1.bin.gz'));
  assert.equal(all.toString('latin1', 0, 8), 'Q146VEC1');
  let at = 8, rows = 0;
  for (let section = 0; section < 2; section++) {
    const count = all.readUInt32LE(at);
    at += 4;
    rows += count;
    for (let i = 0; i < count; i++) at += 3 + 8 * (all.readUInt16LE(at + 1) + 1);
  }
  assert.equal(rows, 11328);
  return all.subarray(0, at);
}

const outputs = new Map([['Race/Tahoe', pack('snowy-tahoe', TAHOE.map(([set, id]) => load(set, id)), 60)]]);
const all = Object.entries(SETS).flatMap(([set, count]) => {
  const ids = indexes[set].list.map(e => e.id);
  assert.equal(new Set(ids).size, count, `${set} does not hold its ${count} races`);
  return ids.map(id => load(set, id));
});
for (const { id } of trackIndex.circuits) outputs.set('Corpus/' + id, pack(id, all.filter(r => r.circuit === id), 1));
assert.equal(all.length, all.filter(r => outputs.has('Corpus/' + r.circuit)).length);
outputs.set('Corpus/Q146', vectors());

let bytes = 0;
for (const [name, raw] of outputs) {
  const path = RESOURCES + name + '.bytes';
  if (mode === '--bake') {
    mkdirSync(path.slice(0, path.lastIndexOf('/')), { recursive: true });
    writeFileSync(path, gzipSync(raw, { level: 9 }));
  } else assert(gunzipSync(readFileSync(path)).equals(raw), 'stale: ' + path);
  const size = readFileSync(path).length;
  if (name.startsWith('Corpus/')) bytes += size;
  console.log(mode.slice(2), path, 'bytes', size, 'unpacked', raw.length);
}
const extra = readdirSync(RESOURCES + 'Corpus').filter(f => f.endsWith('.bytes') && !outputs.has('Corpus/' + f.slice(0, -6)));
assert.deepEqual(extra, [], 'files that no fixture produces');
console.log('corpus races', all.length, 'hashes', all.reduce((n, r) => n + r.ticks + 1, 0),
  'CPU presses', all.reduce((n, r) => n + (r.computer?.length ?? 0), 0), 'bytes', bytes);
