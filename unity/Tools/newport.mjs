// U1.4. Run at the repository root with Node 24. No files outside the Unity project are generated.
import { readFileSync, mkdirSync, writeFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { registerHooks, stripTypeScriptTypes } from 'node:module';
import { gunzipSync, gzipSync } from 'node:zlib';
import assert from 'node:assert/strict';
import { groundBelow, tracedRace } from './visual-compare/races.mjs';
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
const drawing = fixture('drawing/coastal-launch.json.gz', '557aa97b49e803544883fa5fd10449078187d7301f9b45176a34c323cbd1ca2c');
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
const { sceneTuning, paintFinishes, vehicleMaterials: mats } = await import('../../src/presentation/themes.ts');
const { RULES } = await import('../../src/core/rules.ts');
const { FLIGHT_RULES } = await import('../../src/core/support.ts');
const { NEWPORT } = await import('../../src/presentation/newport-landscape.ts');
const { newportLayout } = await import('../../src/presentation/newport.ts');
const { islets } = newportLayout(NEWPORT.water, []);
function course(file, { id, version, roadWidth, startFinish, barriers }, [left,right], race, scenery) {
  assert.deepEqual(race.versions.track, { id, version });
  assert.equal(race.positions.cars.length, 4);
  emit(file, JSON.stringify({
    id, version, roadWidth, startFinish, barriers, gateRules, left, right, ...scenery, camera: scenery.camera ?? sceneTuning.camera,
    envelope: RULES.hopLaunchSpeed**2/(2*FLIGHT_RULES.hopGravity) + FLIGHT_RULES.carHeight + .3,
    paints: paintFinishes.slice(0,4).map(p=>p.color), scale: sceneTuning.vehicle.racingScale, lift: sceneTuning.vehicle.groundLift,
    ticks: race.ticks, ...race.positions,
  // JsonUtility can leave an omitted Vector3 component uninitialized in a player.
  }, (_, v) => v && typeof v.x === 'number' && typeof v.z === 'number' ? { y: 0, ...v } : v));
}
course('Course.bytes', track, derived.roadEdges, race, { island: NEWPORT.island, islets, water: NEWPORT.water });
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
await bakeTahoe();
await raised('Fleet.bytes', 'san-diego-fleet');
await raised('Lax.bytes', 'lax');
emit('Barlow-SemiBold.ttf',readFileSync('public/assets/fonts/Barlow-SemiBold.ttf'));
for (const license of ['RoadsterLAB','Barlow']) emit(license+'.bytes',readFileSync('public/licenses/'+license+'.txt','utf8').replaceAll('\r\n','\n'));

/** A circuit with roads above each other: the heights of its road edges, and of the road below every car of the replay. */
async function raised(file, circuit) {
  const { circuits } = await import('../../src/content/circuits.ts');
  const { fleetCamera, laxAppearance, laxFramingAppearance } = await import('../../src/presentation/themes.ts');
  const { deckPlanningHeight } = await import('../../src/core/decks.ts');
  const { roadHeight, supportBelow } = await import('../../src/core/elevation.ts');
  const { roadEdges } = await import('../../src/core/road-geometry.ts');
  const { decodePositions } = await import('../../tools/reference-races.ts');
  const { track } = circuits.find(c => c.id === circuit) ?? assert.fail(circuit), race = await tracedRace(circuit), below = await groundBelow(circuit);
  const mm = n => Math.round(n * 1000) / 1000;
  const edges = (path, closed) => roadEdges(path, track.roadWidth, closed).map(side => side.map((p, i) =>
    ({ x: p.x, y: mm(track.decks ? deckPlanningHeight(p, track) ?? 0 : roadHeight(track, path[i].courseProgress ?? 0)), z: p.z })));
  const { center } = track.startFinish, gate = { ...track.startFinish, center: { ...center, y: track.decks ? deckPlanningHeight(center, track) : supportBelow(center, 100, track) } };
  // The web's fixed view of each circuit (resize in scene.ts), for the test scene's upright phone. The app's own screens use CourseFit.
  const view = circuit === 'lax' ? { elevationDegrees: laxAppearance.cameraElevation, compactElevationDegrees: laxFramingAppearance.portraitElevation }
    : { elevationDegrees: fleetCamera.desktopElevation, compactElevationDegrees: fleetCamera.portraitElevation, azimuthDegrees: fleetCamera.portraitAzimuth, azimuthStep: 0 };
  course(file, { ...track, startFinish: gate }, edges(track.centerline, true), race, {
    name: track.name, water: track.decks ? -1.6 : 0, camera: { ...sceneTuning.camera, ...view },
    branch: [...track.jumps ?? [], ...track.hopShortcuts ?? []].flatMap(j => edges(j.branch, false).flat()),
    floor: decodePositions(race.positions).flatMap(c => c.x.map((x, i) => mm(below(x / 100, c.z[i] / 100, c.y[i] / 100)))),
  });
}

async function bakeTahoe() {
  const contract = fixture('tracks/snowy-tahoe.json','45cd7994947d9efe2b307e8db3c7cb512ec757d878a808968fc067990acaa3ad');
  const race = fixture('races/solo-normal-snowy-tahoe-1l.json.gz','51f3953e376d347af66d5cbd95e7fce63f37cf96443e54415da0bd21fa470a56');
  const { contractToTrack } = await import('../../tools/track-contract.ts');
  const { terrainElevation, terrainSurface } = await import('../../src/core/elevation.ts');
  const { decodePositions } = await import('../../tools/reference-races.ts');
  const { fitVehicleToSurface } = await import('../../src/presentation/vehicle-grounding.ts');
  const { buildTahoe } = await import('../../src/presentation/tahoe.ts');
  const { sceneryPalettes } = await import('../../src/presentation/themes.ts');
  const { NullEngine } = await import('@babylonjs/core/Engines/nullEngine.js');
  const { Scene } = await import('@babylonjs/core/scene.js');
  const { Mesh } = await import('@babylonjs/core/Meshes/mesh.js');
  const { Color3 } = await import('@babylonjs/core/Maths/math.color.js');
  const track = contractToTrack(contract);
  const engine = new NullEngine();
  // Only geometry and vertex colours are imported. No canvas or GPU textures in Node.
  engine.createCanvas = (width,height) => ({width,height,getContext:()=>({
    putImageData(){}, fillRect(){}, createRadialGradient:()=>({addColorStop(){}}),
  })});
  engine.updateDynamicTexture = () => {};
  globalThis.ImageData = class { constructor(w,h) { this.data = new Uint8ClampedArray(w*h*4); } };
  const scene = new Scene(engine), palette = sceneryPalettes.alpine;
  const venue = buildTahoe(scene,track,{scene:palette},new Map());
  scene.onAfterRenderObservable.notifyObservers(scene);
  await venue.lateShadowCasters;
  venue.update(0,true);
  assert(scene.getMeshByName('tahoe-snow-hills') && scene.getMeshByName('snow-laden-fir-forest'));
  // The trace has absolute Y but no attitude. Bake the web tyre fit against the actual snow
  // triangles at the same sample times. Keep airborne height and the raw trace independent.
  const v = sceneTuning.vehicle, s = factor*v.racingScale;
  const tyres = car.mounts.flatMap(m=>[-1,1].map(side=>({x:m.z*side*s,y:(m.y-m.r)*s,z:m.x*s})));
  const fits = [], suspension = [];
  const mm = n=>Math.round(n*1000)/1000;
  for (const c of decodePositions(race.positions)) {
    for (let i=0; i<c.x.length; i++) {
      const pose = { x:c.x[i]/100, z:c.z[i]/100, heading:c.yaw[i]/1000 };
      const fit = fitVehicleToSurface(pose,tyres,(x,z)=>venue.groundSurface.height(x,z),v.contactGap,v.suspensionTravel);
      assert(fit);
      const air = c.y[i]/100 > terrainElevation(pose,track)+.03;
      fits.push({x:mm(-fit.pitch),y:mm(air ? v.groundLift : fit.y-c.y[i]/100),z:mm(fit.roll),w:mm(fit.surfaceY)});
      const [x,y,z,w] = air ? [0,0,0,0] : fit.suspension.map(mm);
      suspension.push({x,y,z,w});
    }
  }
  const groups = [[],[],[]], lake = Color3.FromHexString(palette.water), packed = Color3.FromHexString(palette.asphalt);
  for (const mesh of scene.meshes) {
    if (!mesh.isEnabled() || !mesh.getTotalVertices()) continue;
    const m = mesh.material;
    // The two translucent lake overlays are coplanar. Flatten the shallows onto the
    // lake colour and omit the competing depth decal in the opaque U1 material.
    if (m.name === 'water-depth-alpine') continue;
    const rgb = palette[m.name] ? Color3.FromHexString(palette[m.name]) : m.diffuseColor;
    const shoulder = m.name === 'shoulder' && mesh.getVerticesData('position');
    const colors = mesh.getVerticesData('color') ?? new Float32Array(mesh.getTotalVertices()*4).fill(1);
    for (let i=0; i<colors.length; i+=4) {
      // On steep bends the wider shoulder ribbon intersects the road. Match the packed
      // snow inside its width without displacing either surface or the fitted tyres.
      const j = i/4*3;
      const tint = shoulder && terrainSurface({x:shoulder[j],z:shoulder[j+2]},track).roadDistance < track.roadWidth/2
        ? packed : rgb;
      colors[i] *= tint.r; colors[i+1] *= tint.g; colors[i+2] *= tint.b;
      if (m.name === 'tahoe-shallows') {
        const a = colors[i+3];
        colors[i] = a*colors[i]+(1-a)*lake.r;
        colors[i+1] = a*colors[i+1]+(1-a)*lake.g;
        colors[i+2] = a*colors[i+2]+(1-a)*lake.b;
      }
    }
    mesh.setVerticesData('color',colors);
    if (!mesh.isVerticesDataPresent('uv')) mesh.setVerticesData('uv',new Float32Array(mesh.getTotalVertices()*2));
    const group = ['asphalt','shoulder','tahoe-ruts','tahoe-course-dye'].includes(m.name) ? 0
      : ['terrain','water','tahoe-fir'].includes(m.name) ? 1 : 2;
    groups[group].push(mesh);
  }
  const blocks = groups.map(group=>{
    const mesh = Mesh.MergeMeshes(group,false,true);
    return pack({positions:mesh.getVerticesData('position'), normals:mesh.getVerticesData('normal'),
      colors:mesh.getVerticesData('color'), indices:mesh.getIndices()});
  });
  emit('Alpine.bytes',gzipSync(Buffer.concat(blocks)));
  const elevated = p => ({...p,y:terrainElevation(p,track)});
  course('Tahoe.bytes',track,contract.derived.roadEdges.map(edge=>edge.map(elevated)),race,{
    branch: Object.values(contract.derived.branchEdges).flat(2).map(elevated), fits, suspension,
  });
  scene.dispose();
  engine.dispose();
}
