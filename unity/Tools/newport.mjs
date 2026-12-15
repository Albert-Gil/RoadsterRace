// U1.4. Run at the repository root with Node 24. No files outside the Unity project are generated.
import { readFileSync, mkdirSync, writeFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { registerHooks, stripTypeScriptTypes } from 'node:module';
import { gunzipSync, gzipSync } from 'node:zlib';
import assert from 'node:assert/strict';
import { buildRoadsterGeometry } from '../../src/presentation/roadster-geometry.js';

// Same in-process TS loader as tools/record-drawing-traces.mjs, plus Babylon's extensionless imports.
registerHooks({
  resolve(id, ctx, next) {
    try { return next(id, ctx); }
    catch (error) {
      if (id.startsWith('@babylonjs/')) return next(id + '.js', ctx);
      if (id.startsWith('.')) return next(id + '.ts', ctx);
      throw error;
    }
  },
  load(url, ctx, next) {
    if (!url.endsWith('.ts')) return next(url, ctx);
    const source = readFileSync(new URL(url), 'utf8').replaceAll('import.meta.env.BASE_URL', "'/'");
    return { format: 'module', shortCircuit: true, source: stripTypeScriptTypes(source, { mode: 'transform', sourceUrl: url }) };
  },
});

function fixture(path, hash) {
  const bytes = readFileSync('fixtures/reference/' + path);
  const data = path.endsWith('.gz') ? bytes : Buffer.from(bytes.toString().replaceAll('\r\n', '\n'));
  assert.equal(createHash('sha256').update(data).digest('hex'), hash, path);
  return JSON.parse(path.endsWith('.gz') ? gunzipSync(data) : data);
}
const { track, derived } = fixture('tracks/coastal-launch.json', '707bdc0b74feb1883fdc9b0329ba7deb35a245cbafa06dce1e4bba9c1e42871a');
const { gateRules } = fixture('tracks/index.json', '4b560c6133eeced1ffdfc8c8051137c42f0effba9a499a9c7cfff72aeae9230c');
const race = fixture('races/solo-normal-coastal-launch-1l.json.gz', '7054170878be882cd9b3c0fd0f5e871db257925b917273b9fb9e2589a442b79c');
const drawing = fixture('drawing/coastal-launch.json.gz', '2ce9c61fb027678252ff5299a689e8ac1f24dad93168b9e211714b445554cbe4');
const clean = drawing.cases.find(c => c.id === 'clean').events;
const mode = process.argv[2];
if (mode === '--trace') {
  const { replay, decodeEvents, encodeEvents } = await import('../../tools/drawing-traces.ts');
  const encoded = JSON.parse(readFileSync(process.argv[3]));
  const events = decodeEvents(encoded);
  assert.deepEqual(encodeEvents(events), encoded);
  assert.match(encoded.op, /^bm+e$/);
  assert.equal(new Set(encoded.pointer).size, 1);
  assert(events.every((e, i) => Number.isFinite(e.time) && (!i || e.time >= events[i-1].time)));
  const compile = replay(track, drawing.settings, { sectors: 1, events }, true).at(-1);
  assert(compile.kind === 'compile' && compile.result.ok, compile.result?.message ?? compile.kind);
  if (process.argv.includes('--clean')) {
    assert.deepEqual(encoded, clean);
    const baseline = replay(track, drawing.settings, { sectors: 1, events: decodeEvents(clean) }, true);
    assert.deepEqual(compile, baseline.at(-1));
  }
  console.log('U0.4 compiled', events.length, 'events, input SHA-256', compile.input.sha256);
  process.exit(0);
}
assert(['--bake', '--check'].includes(mode), 'use --bake, --check or --trace <path> [--clean]');
const root = 'unity/Assets/RoadsterRace/';
const resources = root + 'Art/Resources/Newport/';
function emit(path, bytes) {
  const file = path.startsWith('Tests/') ? root + path : resources + path;
  const data = Buffer.from(bytes);
  if (mode === '--bake') {
    mkdirSync(file.slice(0, file.lastIndexOf('/')), { recursive: true });
    writeFileSync(file, data);
  } else {
    const stored = readFileSync(file);
    const normalized = ['Barlow.bytes','RoadsterLAB.bytes'].includes(path)
      ? Buffer.from(stored.toString().replaceAll('\r\n','\n')) : stored;
    assert(normalized.equals(data), 'stale: ' + file);
  }
  console.log(path, data.length);
}
const { sceneTuning, paintFinishes, vehicleMaterials: mats, newportHarbour } = await import('../../src/presentation/themes.ts');
const { RULES } = await import('../../src/core/rules.ts');
const { FLIGHT_RULES } = await import('../../src/core/support.ts');
const { NEWPORT, newportLandscapeLayout } = await import('../../src/presentation/newport-landscape.ts');
const { newportLayout } = await import('../../src/presentation/newport.ts');
const { parseProps, propVertexData } = await import('../../src/presentation/props.ts');
const { newportClubhouse } = await import('../../src/presentation/venue-landmarks.ts');
const { plantGeometry } = await import('../../src/presentation/landscape/plants.ts');
const { looseRocks } = await import('../../src/presentation/landscape/rocks.ts');
const { projectToPolyline } = await import('../../src/core/geometry.ts');
const { NEWPORT_WORLD_SCALE: scale } = await import('../../src/core/tracks/newport-layout.ts');
const palms = [];
for (const [i, [x,z]] of [[-77,-13],[-77,8],[-50,46],[-32,54],[-10,55],[12,55],[48,33],[72,11],[78,-19],[48,-50],[-17,-54],[-46,-49],[-28,3],[-21,8],[-13,4]].entries()) {
  const point = { x: x * scale, z: z * scale };
  if ((x > -30 && x < 7 && z > 48) || projectToPolyline(point, track.centerline, track.distances).distance <= 27) continue;
  palms.push({ ...point, y: 0, heading: i*1.7, scale: (5.2+i%3*.6)/4.25*1.25,
    key: i*1.7%2 < 1 ? 'palm-detailed-bend' : 'palm-detailed-straight' });
}
const { placements, boxes, islets } = newportLayout(NEWPORT.water, palms);
const { id, version, roadWidth, startFinish, barriers } = track;
assert.deepEqual(race.versions.track, { id, version });
emit('Course.bytes', JSON.stringify({
  id, version, roadWidth, startFinish, barriers, gateRules, left: derived.roadEdges[0], right: derived.roadEdges[1],
  island: NEWPORT.island, islets, water: NEWPORT.water, camera: sceneTuning.camera,
  envelope: RULES.hopLaunchSpeed**2/(2*FLIGHT_RULES.hopGravity) + FLIGHT_RULES.carHeight + .3,
  paints: paintFinishes.slice(0,4).map(p=>p.color), scale: sceneTuning.vehicle.racingScale, lift: sceneTuning.vehicle.groundLift,
  ticks: race.ticks, ...race.positions,
// JsonUtility can leave an omitted Vector3 component uninitialized in a player.
}, (_, v) => v && typeof v.x === 'number' && typeof v.z === 'number' ? { y: 0, ...v } : v));
emit('Tests/EditMode/Clean.bytes', JSON.stringify(clean));

// Compressed native mesh streams. Each block contains pivot XYZ, radius, vertex/index counts,
// XYZ float32, signed normal bytes, sRGB + paint mask and uint32 indices, little endian.
function pack({positions, normals, colors, indices}, pivot = [0,0,0,0], mask = []) {
  const n = positions.length/3, data = Buffer.alloc(24 + n*20 + indices.length*4);
  pivot.forEach((v,i)=>data.writeFloatLE(v,i*4));
  data.writeUInt32LE(n,16);
  data.writeUInt32LE(indices.length,20);
  for (let i=0; i<n; ++i) {
    const p = 24+i*20;
    for (let k=0; k<3; ++k) {
      data.writeFloatLE(positions[i*3+k],p+k*4);
      data.writeInt8(Math.round(Math.min(1,Math.max(-1,normals[i*3+k]))*127),p+12+k);
      data[p+16+k] = Math.round(Math.max(0,Math.min(1,colors[i*4+k]))*255);
    }
    data[p+19] = mask[i] ?? 0;
  }
  indices.forEach((v,i)=>data.writeUInt32LE(v,24+n*20+i*4));
  return data;
}
const layout = newportLandscapeLayout(track, newportHarbour.piers.map(p=>p.angle));
const { plants, loose } = layout.scatter();
const props = parseProps(Uint8Array.from(readFileSync('public/assets/models/newport-props.bin')).buffer);
emit('Island.bytes', gzipSync(Buffer.concat([
  pack(propVertexData(props, placements, boxes)), pack(newportClubhouse(track).toVertexData()),
  pack(plantGeometry([...plants,...layout.grovePlants],NEWPORT.plants).toVertexData()),
  pack(looseRocks(loose,NEWPORT.rock,null).toVertexData()),
])));

// Same axis swap and mirrored wheel winding as VehicleView. Leave the brake discs fixed.
const car = buildRoadsterGeometry('race'), factor = 2.2 / 2.0201642066907674;
const geometry = () => ({ positions: [], normals: [], colors: [], indices: [], mask: [] });
const body = geometry(), brakes = geometry(), wheels = [];
function append(mesh, part, rgb, side=1, mount={x:0,y:0,z:0}, paint=false) {
  const { p, n } = part;
  for (let i=0; i<p.length; i+=3) {
    const index = mesh.positions.length/3;
    mesh.positions.push((p[i+2]+mount.z)*factor*side,(p[i+1]+mount.y)*factor,(p[i]+mount.x)*factor);
    mesh.normals.push(n[i+2]*side,n[i+1],n[i]);
    const shade = paint ? mats.sillShade+(1-mats.sillShade)*Math.min(1,Math.max(0,(p[i+1]-.26)/.56)) : 1;
    mesh.colors.push(...rgb.map(v=>v*shade),1);
    mesh.mask.push(paint ? 255 : 0);
    if (i%9===0) mesh.indices.push(index,index+(side===1?1:2),index+(side===1?2:1));
  }
}
for (const [key,part] of Object.entries(car.body)) {
  append(body,part,key==='paint' ? [1,1,1] : car.materials[key].c,1,undefined,key==='paint');
}
car.mounts.forEach((m,i)=>{
  for (const side of [-1,1]) {
    const wheel = geometry();
    for (const [key,part] of Object.entries(car.wheels[i].spin)) append(wheel,part,car.wheelMaterials[key].c,side);
    for (const [key,part] of Object.entries(car.wheels[i].fixed)) append(brakes,part,car.wheelMaterials[key].c,side,m);
    wheels.push(pack(wheel,[m.z*side,m.y,m.x,m.r].map(v=>v*factor)));
  }
});
emit('Roadster.bytes',gzipSync(Buffer.concat([pack(body,undefined,body.mask),pack(brakes),...wheels])));
for (const clip of ['electric_motor','forward_thrust','hop_thrusters']) emit(clip+'.mp3',readFileSync('public/audio/'+clip+'.mp3'));
emit('Barlow-SemiBold.ttf',readFileSync('public/assets/fonts/Barlow-SemiBold.ttf'));
for (const license of ['RoadsterLAB','Barlow']) emit(license+'.bytes',readFileSync('public/licenses/'+license+'.txt','utf8').replaceAll('\r\n','\n'));
