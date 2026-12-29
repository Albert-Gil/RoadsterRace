// node --test unity/Tools/venue-bake.test.mjs
// The parts of the venue bake that need no browser, and the committed files themselves.
import test from 'node:test';
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { copyFileSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { cruise, decodePng, different, distances, encodePng, exclusion, gameServer, kinds, owners, placed, refuseCard, turnError, waveFronts } from './venue-bake.mjs';

const venues = new URL('../Assets/RoadsterRace/Art/Venues/Resources/Venues/', import.meta.url);
const circuits = readdirSync(venues, { withFileTypes: true }).filter(e => e.isDirectory() && e.name !== 'shared').map(e => e.name);

test('a picture survives the round trip, with and without transparency', () => {
  const pixels = Buffer.from([10, 20, 30, 255, 40, 50, 60, 128, 70, 80, 90, 0, 1, 2, 3, 77, 250, 251, 252, 255, 9, 8, 7, 6]);
  const back = decodePng(encodePng({ width: 3, height: 2, pixels, alpha: true }));
  assert.deepEqual([back.width, back.height], [3, 2]);
  const solid = decodePng(encodePng({ width: 3, height: 2, pixels, alpha: false }));
  // readPixels starts at the bottom and a PNG at the top.
  const row = (from, i, size) => [...from.subarray(i * 3 * size, (i + 1) * 3 * size)];
  assert.deepEqual(row(back.pixels, 0, 4), row(pixels, 1, 4));
  assert.deepEqual(row(back.pixels, 1, 4), row(pixels, 0, 4));
  assert.deepEqual([...solid.pixels.subarray(0, 3)], [1, 2, 3]);
});

test('wave fronts are recovered from three moments and disagreement is measured', () => {
  const motion = { speed: .13, fronts: 2 }, start = [1, 0, 2, 5, 0, 6], travel = [3, .1, -2, -1, .2, 4], strength = [.4, .7];
  const at = time => {
    const position = [], color = [];
    for (let v = 0; v < 2; v++) {
      const p = (time * motion.speed + v / 2) % 1;
      for (let k = 0; k < 3; k++) position.push(start[v * 3 + k] + travel[v * 3 + k] * p);
      color.push(1, 1, 1, strength[v] * Math.sin(p * Math.PI));
    }
    return { time, position, color };
  };
  const samples = [1.6, 3.2, 5].map(at), found = waveFronts(samples, motion);
  assert.ok(found.worst < 1e-5, String(found.worst));
  start.forEach((v, i) => assert.ok(Math.abs(found.start[i] - v) < 1e-5));
  travel.forEach((v, i) => assert.ok(Math.abs(found.travel[i] - v) < 1e-5));
  samples[2].position[1] += .5;
  assert.ok(waveFronts(samples, motion).worst > .4);
});

test('radars turn about the nearest axis, and a corner off its circle is measured', () => {
  const start = Float32Array.from([1, 5, 0, 10, 7, 12]), axes = owners(start, [{ x: 0, z: 0, speed: .45 }, { x: 10, z: 10, speed: 8 }]);
  assert.deepEqual([...axes].map(v => Math.round(v * 100) / 100), [0, 0, .45, 10, 10, 8]);
  // A quarter of a turn, seen from above: forward goes to the right, as for a car's heading.
  const quarter = Math.PI / 2 / 8, seen = Float32Array.from([Math.cos(.45 * quarter), 5, -Math.sin(.45 * quarter), 12, 7, 10]);
  assert.ok(turnError(start, axes, quarter, seen) < 1e-5);
  seen[3] += .05;
  assert.ok(Math.abs(turnError(start, axes, quarter, seen) - .05) < 1e-4);
});

test('a boat starts still and sails along its own heading', () => {
  const boat = { x: 130, y: -1.1, z: 95, phase: .4, rate: .02, bob: .05, bobRate: 1.3, roll: .03, rollRate: .9 };
  const still = cruise(boat, 0), a = cruise(boat, 20), b = cruise(boat, 20.01);
  assert.equal(still.y, boat.y);
  assert.equal(still.roll, 0);
  assert.ok(Math.abs(Math.atan2(b.x - a.x, b.z - a.z) - a.yaw) < .01);
});

test('only named things stay out of the scenery', () => {
  assert.match(exclusion('drawing-start-fill'), /start zone/);
  assert.match(exclusion('roadster-body'), /car/);
  for (const name of ['sandy-island_merged', 'grandstand-spectator-shirt_merged', 'solid-wall-coastal-gardens_merged']) assert.equal(exclusion(name), undefined);
});

for (const circuit of circuits) test(`${circuit}: the committed files agree with their own list`, () => {
  const folder = new URL(circuit + '/', venues), file = readFileSync(new URL('Venue.bytes', folder));
  const length = file.readInt32LE(0), header = JSON.parse(file.subarray(4, 4 + length).toString());
  assert.equal(header.circuit, circuit);
  const track = JSON.parse(readFileSync(new URL(`../../fixtures/reference/tracks/${circuit}.json`, import.meta.url))).track;
  assert.equal(header.version, track.version, 'the circuit has a newer version: bake again');
  let size = 4 + length;
  for (const m of header.meshes) size += m.vertices * (m.wave ? 36 : m.turn ? 32 : m.uv ? 28 : 20) + Math.ceil(m.indices * (m.vertices > 65535 ? 4 : 2) / 4) * 4;
  assert.equal(size, file.length);
  assert.deepEqual(readdirSync(folder).filter(n => n.endsWith('.png')).sort(), header.textures.map(t => `${t.name}.png`).sort());
  for (const t of header.textures) {
    const png = decodePng(readFileSync(new URL(`${t.name}.png`, folder)));
    assert.deepEqual([png.width, png.height, createHash('sha256').update(png.pixels).digest('hex').slice(0, 16)], [t.width, t.height, t.pixels], t.name);
  }
  // The grain sheet has one square for every kind that a finish may name.
  const grain = decodePng(readFileSync(new URL('shared/Grain.bytes', venues)));
  assert.equal(grain.height, grain.width * kinds.length);
  const { finishes } = JSON.parse(readFileSync(new URL('Finish.json', folder)));
  assert.ok(finishes.length >= 4);
  for (const f of finishes) assert.ok(kinds[f.kind] && f.scale > 0 && header.materials.some(m => m.name === f.name), f.name);
});

test('the distance to the shore is exact in every direction', () => {
  const width = 9, height = 7, marked = new Uint8Array(width * height); marked[3 * width + 4] = marked[0] = 1;
  const found = distances(marked, width, height, .5);
  for (let y = 0; y < height; y++) for (let x = 0; x < width; x++)
    assert.ok(Math.abs(found[y * width + x] - .5 * Math.min(Math.hypot(x - 4, y - 3), Math.hypot(x, y))) < 1e-9, `${x},${y}`);
});

test('a placed picture keeps its place in front of the PNG', () => {
  const file = placed([-115, -87, 238, 183, -12, 23], { width: 2, height: 1, pixels: Buffer.from([1, 2, 3, 255, 4, 5, 6, 255]), alpha: false });
  assert.deepEqual([0, 4, 8, 12, 16, 20].map(at => file.readFloatLE(at)), [-115, -87, 238, 183, -12, 23]);
  assert.deepEqual([...decodePng(file.subarray(24)).pixels], [1, 2, 3, 4, 5, 6]);
});

test('the game is served without watching a single file', async () => {
  // Vite drops a plain `watch: null` when vite.config.ts has its own watch setting. Thousands of watchers then hold up the browser (OI-29).
  const server = await gameServer(5198);
  try { assert.equal(server.config.server.watch, null); }
  finally { await server.close(); }
});

test('only the card that drew the committed pictures may bake or check', () => {
  assert.equal(refuseCard('ANGLE (Intel, Intel(R) UHD Graphics (0x00009A60) Direct3D11 vs_5_0 ps_5_0, D3D11)'), undefined);
  for (const other of ['ANGLE (NVIDIA, NVIDIA GeForce RTX 3060 Laptop GPU (0x00002520) Direct3D11 vs_5_0 ps_5_0, D3D11)',
    'ANGLE (Google, Vulkan 1.3.0 (SwiftShader Device (Subzero) (0x0000C0DE)), SwiftShader driver)', ''])
    assert.match(refuseCard(other), /OI-29/);
});

test('one changed corner, colour or pixel is found, and nothing else', () => {
  const from = fileURLToPath(new URL('coastal-launch/', venues)), folder = mkdtempSync(join(tmpdir(), 'venue-'));
  const fresh = () => {
    const files = new Map(readdirSync(from).filter(n => !n.endsWith('.meta')).map(n => [n, readFileSync(join(from, n))]));
    const venue = files.get('Venue.bytes'), length = venue.readInt32LE(0);
    return { files, venue, length, header: JSON.parse(venue.subarray(4, 4 + length).toString()) };
  };
  try {
    for (const name of readdirSync(from)) copyFileSync(join(from, name), join(folder, name));
    const same = fresh();
    assert.deepEqual(different(same.files, same.header, folder), []);

    const mesh = fresh(); mesh.venue[4 + mesh.length] ^= 1; // the lowest bit of the first corner
    assert.deepEqual(different(mesh.files, mesh.header, folder), ['Venue.bytes']);

    const colour = fresh(), at = colour.venue.indexOf('"color":[') + 9, digit = colour.venue.indexOf('.', at) + 1;
    colour.venue[digit] = colour.venue[digit] === 0x39 ? 0x38 : colour.venue[digit] + 1;
    assert.deepEqual(different(colour.files, colour.header, folder), ['Venue.bytes']);

    const picture = fresh(), name = 'newport-island.png', drawn = decodePng(picture.files.get(name)); drawn.pixels[1000] ^= 1;
    picture.header.textures.find(t => `${t.name}.png` === name).pixels = createHash('sha256').update(drawn.pixels).digest('hex').slice(0, 16);
    assert.deepEqual(different(picture.files, picture.header, folder), [name]);

    rmSync(join(folder, 'Finish.json'));
    writeFileSync(join(folder, 'unrelated.txt'), 'x');
    assert.deepEqual(different(same.files, same.header, folder), ['Finish.json']);
  } finally { rmSync(folder, { recursive: true, force: true }); }
});
