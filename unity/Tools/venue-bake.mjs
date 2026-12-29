// U3.1.4. Bakes a circuit's scenery from the running web game into files Unity loads as they are.
//
//   node unity/Tools/venue-bake.mjs coastal-launch --bake     writes Art/Venues/Resources/Venues/<circuit>/
//   node unity/Tools/venue-bake.mjs coastal-launch --check    bakes again and compares; writes nothing
//   node unity/Tools/venue-bake.mjs all --report              what each circuit would give; writes nothing
//
// It opens the real game at Medium in the installed Chromium, waits for the late props, holds motion at time zero and
// reads the finished scene: meshes, materials and the pixels of every texture as the graphics card holds them. For each
// blended surface it also measures the colour behind it, which the Unity shader needs. The web game stays the only place
// where scenery is designed.
//
// Beside Venue.bytes and the pictures, Unity's light and sea need (U3.2.4, GFX-01.1):
//   Finish.json      the game's own surface table: kind of grain, relief, tone and mirror of each material
//   Skyline.bytes    how high things stand around each point, from public/assets/venue-light
//   Shore.bytes      how far each point is from the edge of the sand; only for circuits listed in `shores`
//   shared/Grain.bytes  one square of surface grain for each kind, for all circuits
//
// Anything it does not know stops the bake: a warning, a failed download, a hidden mesh, a new material feature, or a
// part that moves and is not listed in `motions`. Signs are drawn with this computer's fonts and graphics card, so
// --check of the textures is only expected to pass on the computer that baked them. That computer has two cards, which
// draw some pictures a step or two apart, so the bake names its card and refuses any other (OI-29).
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { crc32, deflateSync, inflateSync } from 'node:zlib';

const root = fileURLToPath(new URL('../../', import.meta.url));
const shared = 'shared', output = circuit => resolve(root, 'unity/Assets/RoadsterRace/Art/Venues/Resources/Venues', circuit);
export const circuits = ['coastal-launch', 'orbital-launchyard', 'golden-gate', 'santa-monica', 'canyon-south-rim',
  'la-nights', 'snowy-tahoe', 'capitan-yosemite', 'san-diego-fleet', 'lax'];

/** Web meshes that are not scenery, each with the reason it stays out. */
export const exclusions = [
  [/^(template:|roadster-|machined-wheel-|fixed-brakes$|car-shadow$)/, 'the car: VehicleView draws it'],
  [/^(tire-trails|sand-puff-cloud|pooled-jump-feedback|pooled-thrust-vapor|four-.*-cores)$/, 'race effects (U3.2.4)'],
  [/^best-lap-/, 'the lap ghost (U3.2.2)'],
  [/^(start-finish-gate|drawing-start-fill|drawing-approach-zone)$/, 'the drawing start zone: the app draws and hides its own'],
  [/^(route-error|ramp-warning|hop-cue)$/, 'route markers for drawing and racing, hidden until needed (U3.2)'],
];
export const exclusion = name => exclusions.find(([pattern]) => pattern.test(name))?.[1];

/** Browser messages that cannot change a mesh or a texture. Everything else stops the bake. */
const harmless = [
  // Seen on some runs: the engine asks whether a shader is ready after the menu's scene has already deleted it.
  /GL_INVALID_VALUE: glGetProgramiv: Program object expected\.$/,
];

/** What moves, by circuit. Each entry is checked against the live scene at several times; see `readMotion`. */
const motions = {
  'coastal-launch': ({ newportHarbour: H, shoreComposition: shore, waterY }) => [
    { kind: 'scroll', mesh: 'open-water' },
    { kind: 'pulse', mesh: 'coherent-shore-surf', middle: .62, swing: .12, rate: .8 },
    { kind: 'wave', mesh: 'coherent-shore-surf', speed: shore.speed, fronts: 3 },
    ...H.underWay.map((boat, i) => {
      const x = 85 * H.shoreScale * boat.ring, z = 62 * H.shoreScale * boat.ring;
      return { kind: 'cruise', mesh: `newport-boat-under-way-${i}`, x, z, y: waterY - H.draft * H.boatScale, phase: boat.phase,
        rate: boat.speed / Math.sqrt((x * x + z * z) / 2), bob: .05, bobRate: 1.3, roll: .03, rollRate: .9 };
    }),
  ],
  // Search radars turn slowly over each command tower, and the rescue helicopters' rotors fast (buildFleet in fleet.ts).
  'san-diego-fleet': ({ barriers }) => [
    { kind: 'scroll', mesh: 'fleet-harbor-water' },
    { kind: 'turn', mesh: 'fleet-radars', centers: barriers
      .filter(b => !b.deckSurfaceId && !b.equipmentKind && (b.id.includes('island') || b.id.includes('bridge') || b.id.includes('aircraft') && b.id.endsWith('-92')))
      .map(b => ({ x: b.footprint.reduce((sum, p) => sum + p.x, 0) / b.footprint.length, z: b.footprint.reduce((sum, p) => sum + p.z, 0) / b.footprint.length,
        speed: b.id.includes('aircraft') ? 8 : .45 })) },
  ],
};

// ---------------------------------------------------------------- in the page

/** Runs in the browser. Returns plain data; typed arrays travel as base64. */
async function readScene({ patterns, times }) {
  const world = window.__roadster.getWorld(), { scene, sceneryRuntime: runtime } = world;
  const base64 = array => {
    const bytes = new Uint8Array(array.buffer, array.byteOffset, array.byteLength); let text = '';
    for (let i = 0; i < bytes.length; i += 32768) text += String.fromCharCode(...bytes.subarray(i, i + 32768));
    return btoa(text);
  };
  const rgb = c => [c.r, c.g, c.b];
  const problems = [], excluded = patterns.map(p => new RegExp(p));
  const kept = scene.meshes.filter(m => m.getTotalVertices() && !excluded.some(p => p.test(m.name)));
  const matrixOf = mesh => { mesh.computeWorldMatrix(true); return [...mesh.getWorldMatrix().m]; };
  const uvOf = material => { const t = material.diffuseTexture; return t ? [...t.getTextureMatrix().m] : null; };
  const pose = (time, reduced) => {
    runtime.update(time, reduced);
    return kept.map(m => ({ world: matrixOf(m), alpha: m.material.alpha, uv: uvOf(m.material),
      position: m.metadata?.dynamicScenery ? base64(new Float32Array(m.getVerticesData('position'))) : null,
      color: m.metadata?.dynamicScenery && m.getVerticesData('color') ? base64(new Float32Array(m.getVerticesData('color'))) : null,
      look: JSON.stringify([rgb(m.material.diffuseColor), rgb(m.material.emissiveColor), m.isEnabled(), m.isVisible, m.visibility]) }));
  };
  const moving = times.map(t => pose(t, false)), still = pose(0, true);
  const known = new Set(['reflectionTexture']);
  const materials = [], textures = [], meshes = [];
  const textureIndex = new Map(), materialIndex = new Map();
  for (const [index, mesh] of kept.entries()) {
    const m = mesh.material, at = `${mesh.name} (${m?.name})`, t = m?.diffuseTexture;
    const refuse = (when, why) => { if (when) problems.push(`${at}: ${why}`); };
    refuse(!mesh.isEnabled() || !mesh.isVisible || mesh.visibility !== 1, 'hidden or faded, and not listed as excluded');
    if (m?.getClassName() !== 'StandardMaterial') { refuse(true, `material class ${m?.getClassName()}`); continue; }
    for (const slot of ['ambientTexture', 'opacityTexture', 'emissiveTexture', 'specularTexture', 'bumpTexture', 'lightmapTexture', 'refractionTexture', 'reflectionTexture'])
      refuse(m[slot] && !known.has(slot), `uses ${slot}`);
    refuse(mesh.thinInstanceCount || mesh.instances?.length || mesh.skeleton || mesh.morphTargetManager, 'instances, bones or morphs');
    refuse(m.useEmissiveAsIllumination || m.linkEmissiveWithDiffuse, 'a different emissive mode');
    refuse(m.zOffset || m.zOffsetUnits || m.wireframe || m.pointsCloud, 'a depth offset or a wireframe');
    refuse(rgb(scene.ambientColor).some(Boolean) && rgb(m.ambientColor).some(Boolean), 'ambient colour');
    refuse(m.alphaMode !== 2, `blend mode ${m.alphaMode}`);
    refuse(mesh.subMeshes.length !== 1, `${mesh.subMeshes.length} parts`);
    const blend = m.needAlphaBlendingForMesh(mesh);
    refuse(!blend && m.needAlphaTesting(), 'cut-out alpha');
    refuse(blend && m.useSpecularOverAlpha && rgb(m.specularColor).some(Boolean), 'sheen that changes opacity');
    refuse(t && (t.level !== 1 || t.coordinatesIndex || t.isCube || t.getInternalTexture()._useSRGBBuffer), 'a texture level, second UV set or sRGB buffer');
    if (!materialIndex.has(m)) {
      let texture = -1;
      if (t) {
        if (!textureIndex.has(t)) {
          const size = t.getSize(), pixels = await t.readPixels();
          textureIndex.set(t, textures.length);
          textures.push({ name: t.name, width: size.width, height: size.height, pixels: base64(pixels), wrap: [t.wrapU, t.wrapV], aniso: t.anisotropicFilteringLevel, alpha: false });
        }
        texture = textureIndex.get(t);
        if (m.useAlphaFromDiffuseTexture) textures[texture].alpha = true;
      }
      materialIndex.set(m, materials.length);
      materials.push({ name: m.name, color: rgb(m.diffuseColor), glow: rgb(m.emissiveColor), shine: rgb(m.specularColor), gloss: m.specularPower, alpha: m.alpha, lit: !m.disableLighting,
        twoSided: m.twoSidedLighting && !m.backFaceCulling, cull: m.backFaceCulling, texture, usesAlpha: !!m.useAlphaFromDiffuseTexture, reflects: !!m.reflectionTexture });
    }
    const determinant = mesh.getWorldMatrix().determinant();
    meshes.push({ name: mesh.name, material: materialIndex.get(m), blend, order: 0, behind: [0, 0, 0], cast: world.shadowCasters.has(mesh), dynamic: !!mesh.metadata?.dynamicScenery,
      vertexAlpha: mesh.hasVertexAlpha, world: still[index].world, uvMatrix: still[index].uv,
      // Both engines are left-handed and see the same side of a triangle, unless the material or a mirrored transform turns it.
      flip: (m.sideOrientation === 1) !== (determinant > 0),
      position: base64(new Float32Array(mesh.getVerticesData('position'))), normal: base64(new Float32Array(mesh.getVerticesData('normal'))),
      uv: mesh.getVerticesData('uv') && base64(new Float32Array(mesh.getVerticesData('uv'))),
      color: mesh.getVerticesData('color') && base64(new Float32Array(mesh.getVerticesData('color'))),
      index: base64(new Uint32Array(mesh.getIndices())) });
  }
  // Blended surfaces draw from the lowest up, after any order the web game sets itself. The web mixes display values and
  // Unity mixes linear light, so the shader needs the colour each one covers: read it from a picture without that surface.
  const placed = kept.filter((m, i) => meshes[i]?.blend).map(mesh => {
    const p = mesh.getVerticesData('position'), c = mesh.hasVertexAlpha && mesh.getVerticesData('color'), index = mesh.getIndices();
    const V = scene.activeCamera.position.constructor, points = [], corners = []; let y = 0;
    for (let i = 0; i < p.length; i += 3) { corners.push(V.TransformCoordinates(new V(p[i], p[i + 1], p[i + 2]), mesh.getWorldMatrix())); y += corners.at(-1).y; }
    for (let i = 0; i < index.length; i += 3) {
      // The middle of each triangle counts by its area and by how much both surfaces show there.
      const t = [index[i], index[i + 1], index[i + 2]], [a, b, d] = t.map(k => corners[k]);
      const alpha = mesh.material.alpha * (c ? t.reduce((n, k) => n + c[k * 4 + 3], 0) / 3 : 1), area = V.Cross(b.subtract(a), d.subtract(a)).length();
      points.push([a.add(b).add(d).scale(1 / 3), area * alpha * (1.01 - alpha)]);
    }
    return { mesh, y: y / corners.length, points };
  }).sort((a, b) => a.mesh.alphaIndex - b.mesh.alphaIndex || a.y - b.y);
  const engine = scene.getEngine(), away = scene.meshes.filter(m => m.isVisible && (excluded.some(p => p.test(m.name)) || placed.some(b => b.mesh === m)));
  for (const m of away) m.isVisible = false;
  for (const [i, { mesh, points }] of placed.entries()) {
    scene.render();
    const width = engine.getRenderWidth(), high = engine.getRenderHeight(), seen = await engine.readPixels(0, 0, width, high), sum = [0, 0, 0]; let weight = 0;
    for (const [at, alpha] of points) {
      const q = at.constructor.TransformCoordinates(at, scene.getTransformMatrix()), x = Math.floor((q.x + 1) / 2 * width), y = Math.floor((q.y + 1) / 2 * high);
      if (x < 0 || y < 0 || x >= width || y >= high) continue;
      weight += alpha; for (let k = 0; k < 3; k++) sum[k] += seen[(y * width + x) * 4 + k] / 255 * alpha;
    }
    const entry = meshes[kept.indexOf(mesh)];
    entry.order = i + 1; entry.behind = sum.map(v => weight ? v / weight : .5);
    mesh.isVisible = true;
  }
  for (const m of away) m.isVisible = true;
  const grade = scene.imageProcessingConfiguration, curve = {};
  grade.colorCurves.constructor.Bind(grade.colorCurves, { setFloat4: (name, ...v) => { curve[name] = v; } }, 'positive', 'neutral', 'negative');
  const on = scene.lights.filter(l => l.isEnabled()), sun = on.find(l => l.name === 'sun'), sky = on.find(l => l.name === 'ambient');
  if (on.length !== 2 || !sun || !sky) problems.push(`lights: ${on.map(l => l.name)}`);
  if (scene.fogMode || scene.particleSystems.length) problems.push('fog or particles');
  if (grade.toneMappingType !== 1 || !grade.toneMappingEnabled || !grade.colorCurvesEnabled) problems.push('a different picture finish');
  if (world.graphicsLevel !== 'medium') problems.push(`tier ${world.graphicsLevel}`);
  const themes = await import('/src/presentation/themes.ts');
  const core = await import('/src/core/tracks/newport-layout.ts');
  runtime.update(0, true);
  return { problems, meshes, materials, textures, moving, still,
    excluded: scene.meshes.filter(m => m.getTotalVertices() && excluded.some(p => p.test(m.name))).map(m => m.name),
    version: world.track.version, settings: { newportHarbour: { ...themes.newportHarbour, shoreScale: core.NEWPORT_WORLD_SCALE }, shoreComposition: themes.shoreComposition, waterY: null,
      barriers: world.track.barriers.map(({ id, deckSurfaceId, equipmentKind, footprint }) => ({ id, deckSurfaceId, equipmentKind, footprint })) },
    light: { sun: sun?.direction.asArray(), sunColor: sun && rgb(sun.diffuse).map(v => v * sun.intensity), sky: sky && rgb(sky.diffuse).map(v => v * sky.intensity),
      ground: sky && rgb(sky.groundColor).map(v => v * sky.intensity), sunShine: sun && rgb(sun.specular).map(v => v * sun.intensity), skyShine: sky && rgb(sky.specular).map(v => v * sky.intensity),
      shade: world.shadows.getDarkness(), exposure: grade.exposure, contrast: grade.contrast, ...curve } };
}

// ---------------------------------------------------------------- numbers

const times = [0, 1.6, 3.9, 4.7, 61];
const floats = text => { const b = Buffer.from(text, 'base64'); return new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + b.length)); };
const point = (m, x, y, z, w) => [m[0] * x + m[4] * y + m[8] * z + m[12] * w, m[1] * x + m[5] * y + m[9] * z + m[13] * w, m[2] * x + m[6] * y + m[10] * z + m[14] * w];
const near = (a, b, tolerance) => a.every((v, i) => Math.abs(v - b[i]) <= tolerance);
const round = v => Math.round(v * 1e6) / 1e6;
const byte = v => Math.round(Math.min(1, Math.max(0, v)) * 255);

/** Babylon's rotation order: roll, then pitch, then yaw. Only yaw and roll are used here. */
export function cruise(motion, t) {
  const angle = motion.phase + t * motion.rate, next = angle + .01;
  return { x: Math.cos(angle) * motion.x, y: motion.y + (t ? Math.sin(t * motion.bobRate + motion.phase) * motion.bob : 0), z: Math.sin(angle) * motion.z,
    yaw: Math.atan2((Math.cos(next) - Math.cos(angle)) * motion.x, (Math.sin(next) - Math.sin(angle)) * motion.z),
    roll: t ? Math.sin(t * motion.rollRate + motion.phase * 2) * motion.roll : 0 };
}

/** Straight line and fade per vertex: position = start + travel x phase, alpha = weight x sin(pi x phase). */
export function waveFronts(samples, { speed, fronts }) {
  const count = samples[0].position.length / 3, each = count / fronts;
  const phase = (t, vertex) => (t * speed + Math.floor(vertex / each) / fronts) % 1;
  const [a, b, ...others] = samples, start = new Float32Array(count * 3), travel = new Float32Array(count * 3), timing = new Float32Array(count * 2);
  let worst = 0;
  for (let v = 0; v < count; v++) {
    const pa = phase(a.time, v), pb = phase(b.time, v);
    timing[v * 2] = Math.floor(v / each) / fronts;
    timing[v * 2 + 1] = b.color[v * 4 + 3] / Math.sin(pb * Math.PI);
    for (let k = v * 3; k < v * 3 + 3; k++) { travel[k] = (b.position[k] - a.position[k]) / (pb - pa); start[k] = a.position[k] - travel[k] * pa; }
    for (const s of others) {
      const p = phase(s.time, v);
      for (let k = v * 3; k < v * 3 + 3; k++) worst = Math.max(worst, Math.abs(start[k] + travel[k] * p - s.position[k]));
      worst = Math.max(worst, Math.abs(timing[v * 2 + 1] * Math.sin(p * Math.PI) - s.color[v * 4 + 3]));
    }
  }
  return { start, travel, timing, worst };
}

/** Parts that turn about upright axes: each corner belongs to the nearest one. Three numbers a corner: x and z of its axis, radians per second. */
export function owners(position, centers) {
  const axes = new Float32Array(position.length);
  for (let i = 0; i < position.length; i += 3) {
    const away = c => Math.hypot(position[i] - c.x, position[i + 2] - c.z), own = centers.reduce((best, c) => away(c) < away(best) ? c : best);
    axes.set([own.x, own.z, own.speed], i);
  }
  return axes;
}
/** The largest distance in metres between where the axes put the corners and where they are. */
export function turnError(start, axes, time, seen) {
  let worst = 0;
  for (let i = 0; i < start.length; i += 3) {
    const [cx, cz, speed] = axes.subarray(i, i + 3), c = Math.cos(time * speed), s = Math.sin(time * speed), x = start[i] - cx, z = start[i + 2] - cz;
    worst = Math.max(worst, Math.hypot(cx + x * c + z * s - seen[i], start[i + 1] - seen[i + 1], cz - x * s + z * c - seen[i + 2]));
  }
  return worst;
}

function readMotion(scene, circuit) {
  const problems = [], declared = motions[circuit]?.({ ...scene.settings, waterY: scene.waterY }) ?? [];
  const samples = scene.moving, first = samples[0];
  scene.meshes.forEach((mesh, i) => {
    const mine = declared.filter(d => d.mesh === mesh.name), has = kind => mine.find(d => d.kind === kind);
    const all = [...samples.map(s => s[i]), scene.still[i]], differs = key => all.some(s => JSON.stringify(s[key]) !== JSON.stringify(all[0][key]));
    if (differs('world') !== !!has('cruise')) problems.push(`${mesh.name}: ${has('cruise') ? 'is listed as moving but stands still' : 'moves and is not listed'}`);
    if (differs('uv') !== !!has('scroll')) problems.push(`${mesh.name}: texture movement and the list disagree`);
    if (differs('alpha') !== !!has('pulse')) problems.push(`${mesh.name}: opacity changes and the list disagree`);
    if ((differs('position') || differs('color')) !== !!(has('wave') || has('turn'))) problems.push(`${mesh.name}: changes shape and the list disagrees`);
    if (differs('look')) problems.push(`${mesh.name}: colour or visibility changes`);
  });
  for (const motion of declared) {
    const i = scene.meshes.findIndex(m => m.name === motion.mesh);
    if (i < 0) { problems.push(`${motion.mesh}: listed as moving but not in the scene`); continue; }
    const at = samples.map((s, k) => ({ time: times[k], ...s[i] }));
    if (motion.kind === 'scroll') {
      motion.perSecond = [0, 1].map(k => (at[3].uv[8 + k] - first[i].uv[8 + k]) / at[3].time);
      if (at.some(s => !near([0, 1].map(k => first[i].uv[8 + k] + motion.perSecond[k] * s.time), [s.uv[8], s.uv[9]], 1e-4))) problems.push(`${motion.mesh}: texture does not scroll evenly`);
    }
    if (motion.kind === 'pulse' && at.some(s => Math.abs(motion.middle + Math.sin(s.time * motion.rate) * motion.swing - s.alpha) > 1e-6)) problems.push(`${motion.mesh}: opacity does not follow its formula`);
    if (motion.kind === 'cruise') for (const s of at.slice(1)) {
      const p = cruise(motion, s.time), cy = Math.cos(p.yaw), sy = Math.sin(p.yaw), cr = Math.cos(p.roll), sr = Math.sin(p.roll);
      const expected = [cy * cr, sr, -sy * cr, p.x, p.y, p.z], m = s.world;
      if (!near(expected, [m[0], m[1], m[2], m[12], m[13], m[14]], 1e-3)) problems.push(`${motion.mesh}: at ${s.time} s it is at ${m.slice(12, 15)}, not ${[p.x, p.y, p.z]}`);
    }
    if (motion.kind === 'turn') {
      const start = floats(first[i].position); motion.axes = owners(start, motion.centers);
      if (!near(scene.meshes[i].world, [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1], 1e-9)) problems.push(`${motion.mesh}: turns, but is not at the origin`);
      for (const s of at.slice(1)) { const off = turnError(start, motion.axes, s.time, floats(s.position)); if (off > .002) problems.push(`${motion.mesh}: at ${s.time} s a corner is ${off.toFixed(3)} m from its circle`); }
    }
    if (motion.kind === 'wave') {
      const front = waveFronts([1, 2, 3].map(k => ({ time: at[k].time, position: floats(at[k].position), color: floats(at[k].color) })), motion);
      if (front.worst > .01) problems.push(`${motion.mesh}: a front does not move in a straight line (${front.worst.toFixed(3)} m)`);
      Object.assign(motion, front);
    }
  }
  return { declared, problems };
}

// ---------------------------------------------------------------- files

/** Eight-bit RGB or RGBA. `pixels` has its first row at v = 0, as WebGL keeps it; a PNG starts at the top. */
export function encodePng({ width, height, pixels, alpha }) {
  const channels = alpha ? 4 : 3, stride = width * channels, raw = Buffer.alloc((stride + 1) * height);
  let above = Buffer.alloc(stride);
  for (let y = 0; y < height; y++) {
    const row = Buffer.alloc(stride), from = (height - 1 - y) * width * 4;
    for (let x = 0; x < width; x++) for (let c = 0; c < channels; c++) row[x * channels + c] = pixels[from + x * 4 + c];
    // Up or left differences, whichever is smaller: enough for painted ground and grain.
    const up = Buffer.alloc(stride), left = Buffer.alloc(stride); let upSum = 0, leftSum = 0;
    for (let i = 0; i < stride; i++) {
      up[i] = row[i] - above[i]; left[i] = row[i] - (i < channels ? 0 : row[i - channels]);
      upSum += Math.abs(up.readInt8(i)); leftSum += Math.abs(left.readInt8(i));
    }
    const at = y * (stride + 1); raw[at] = upSum < leftSum ? 2 : 1; (upSum < leftSum ? up : left).copy(raw, at + 1); above = row;
  }
  const chunk = (type, data) => { const body = Buffer.concat([Buffer.from(type), data]), out = Buffer.alloc(body.length + 8); out.writeUInt32BE(data.length); body.copy(out, 4); out.writeUInt32BE(crc32(body), body.length + 4); return out; };
  const head = Buffer.alloc(13); head.writeUInt32BE(width); head.writeUInt32BE(height, 4); head.set([8, alpha ? 6 : 2, 0, 0, 0], 8);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', head), chunk('IDAT', deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}

/** Reads back what encodePng writes, for --check. Rows come out from the top. */
export function decodePng(file) {
  const width = file.readUInt32BE(16), height = file.readUInt32BE(20), channels = file[25] === 6 ? 4 : 3, stride = width * channels, data = [];
  for (let at = 8; at < file.length;) { const length = file.readUInt32BE(at); if (file.toString('latin1', at + 4, at + 8) === 'IDAT') data.push(file.subarray(at + 8, at + 8 + length)); at += length + 12; }
  const raw = inflateSync(Buffer.concat(data)), pixels = Buffer.alloc(stride * height);
  for (let y = 0; y < height; y++) {
    const filter = raw[y * (stride + 1)];
    if (filter !== 1 && filter !== 2) throw Error(`PNG filter ${filter}`);
    for (let i = 0; i < stride; i++) {
      const k = y * stride + i, before = filter === 2 ? (y ? pixels[k - stride] : 0) : (i < channels ? 0 : pixels[k - channels]);
      pixels[k] = raw[y * (stride + 1) + 1 + i] + before;
    }
  }
  return { width, height, channels, pixels };
}

/** A picture with its place on the ground: left, near edge, width, depth, then two numbers of its own; and a PNG. */
export function placed([left, bottom, width, depth, low, range], picture) {
  const at = Buffer.alloc(24); [left, bottom, width, depth, low, range].forEach((v, i) => at.writeFloatLE(v, i * 4));
  return Buffer.concat([at, encodePng(picture)]);
}

/** Metres to the nearest marked cell, for every cell of a grid (Felzenszwalb and Huttenlocher, one row and then one column). */
export function distances(marked, width, height, cell) {
  const far = 1e12, field = Float64Array.from(marked, v => v ? 0 : far), size = Math.max(width, height);
  const line = new Float64Array(size), v = new Int32Array(size), z = new Float64Array(size + 1);
  const pass = (start, step, n) => {
    for (let i = 0; i < n; i++) line[i] = field[start + i * step];
    let k = 0; v[0] = 0; z[0] = -Infinity; z[1] = Infinity;
    for (let q = 1; q < n; q++) {
      let s;
      do { const p = v[k]; s = (line[q] + q * q - line[p] - p * p) / (2 * q - 2 * p); } while (s <= z[k] && --k >= 0);
      v[++k] = q; z[k] = s; z[k + 1] = Infinity;
    }
    for (let q = 0, i = 0; q < n; q++) { while (z[i + 1] < q) i++; field[start + q * step] = (q - v[i]) ** 2 + line[v[i]]; }
  };
  for (let y = 0; y < height; y++) pass(y * width, 1, width);
  for (let x = 0; x < width; x++) pass(x, width, height);
  return field.map(d => Math.sqrt(d) * cell);
}

/** Where the shore is, for the sea of the Unity game: metres from the water's edge, below zero on land. */
const shores = { 'coastal-launch': { land: ['sandy-island_merged'], frame: [-184, -148, 368, 296], width: 640, height: 515, low: -8, range: 72 } };
function shore(circuit, scene, problems) {
  const plan = shores[circuit]; if (!plan) return null;
  const { width, height, frame: [left, bottom, across, depth], low, range } = plan, cell = across / width, land = new Uint8Array(width * height);
  for (const name of plan.land) {
    const mesh = scene.meshes.find(m => m.name === name); if (!mesh) { problems.push(`${name}: the shore needs it`); return null; }
    const position = floats(mesh.position), index = new Uint32Array(floats(mesh.index).buffer);
    const at = i => { const p = point(mesh.world, ...position.subarray(i * 3, i * 3 + 3), 1); return [(p[0] - left) / cell - .5, (p[2] - bottom) / depth * height - .5]; };
    for (let t = 0; t < index.length; t += 3) {
      const [a, b, c] = [at(index[t]), at(index[t + 1]), at(index[t + 2])], area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]);
      if (!area) continue;
      const clamp = (v, top) => Math.max(0, Math.min(top, v));
      for (let y = clamp(Math.ceil(Math.min(a[1], b[1], c[1])), height); y <= clamp(Math.floor(Math.max(a[1], b[1], c[1])), height - 1); y++)
        for (let x = clamp(Math.ceil(Math.min(a[0], b[0], c[0])), width); x <= clamp(Math.floor(Math.max(a[0], b[0], c[0])), width - 1); x++) {
          const u = ((x - a[0]) * (c[1] - a[1]) - (y - a[1]) * (c[0] - a[0])) / area, w = ((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0])) / area;
          if (u >= -1e-6 && w >= -1e-6 && u + w <= 1 + 1e-6) land[y * width + x] = 1;
        }
    }
  }
  const out = distances(land, width, height, cell), inside = distances(land.map(v => 1 - v), width, height, cell), pixels = Buffer.alloc(width * height * 4);
  // A square root keeps the first metres exact and still reaches the open sea.
  for (let i = 0; i < land.length; i++) pixels[i * 4] = Math.round(Math.sqrt(Math.max(0, Math.min(1, ((land[i] ? .5 * cell - inside[i] : out[i] - .5 * cell) - low) / range))) * 255);
  return placed([left, bottom, across, depth, low, range], { width, height, pixels, alpha: false });
}

const hash = data => createHash('sha256').update(data).digest('hex').slice(0, 16);

/** Turns the scene into one binary file and its pictures. Positions keep all their bits; normals and colours take eight. */
function pack(circuit, scene) {
  const { declared, problems } = readMotion(scene, circuit);
  const blob = [], header = { circuit, version: scene.version, light: Object.fromEntries(Object.entries(scene.light).map(([k, v]) => [k, Array.isArray(v) ? v.map(round) : round(v)])), textures: [], materials: [], meshes: [], cruises: [] };
  const files = new Map(), names = new Set();
  for (const t of scene.textures) {
    let name = t.name.split('/').at(-1).replace(/\.\w+$/, '').replace(/[^\w-]/g, '-') || 'texture';
    while (names.has(name)) name += '-2';
    names.add(name);
    const png = encodePng({ ...t, pixels: Buffer.from(t.pixels, 'base64') });
    if (t.wrap.some(w => w > 1)) problems.push(`${name}: mirrored wrapping`);
    files.set(`${name}.png`, png);
    header.textures.push({ name, width: t.width, height: t.height, repeatU: t.wrap[0] === 1, repeatV: t.wrap[1] === 1, aniso: t.aniso, pixels: hash(decodePng(png).pixels) });
  }
  const users = scene.materials.map(() => []);
  for (const mesh of scene.meshes) {
    const material = scene.materials[mesh.material], find = kind => declared.find(d => d.kind === kind && d.mesh === mesh.name);
    const moves = find('cruise'), wave = find('wave'), turn = find('turn'), position = floats(mesh.position), normal = floats(mesh.normal), color = mesh.color && floats(mesh.color);
    const uv = material.texture >= 0 ? mesh.uv && floats(mesh.uv) : null, index = new Uint32Array(floats(mesh.index).buffer);
    if (material.texture >= 0 && !uv) problems.push(`${mesh.name}: a texture without coordinates`);
    if (turn && uv) problems.push(`${mesh.name}: turns and has a texture, which Unity cannot show together`);
    const count = position.length / 3, stride = wave ? 36 : turn ? 32 : uv ? 28 : 20, vertices = Buffer.alloc(count * stride);
    let range = 1; if (color) for (let i = 0; i < color.length; i++) if (i % 4 !== 3) range = Math.max(range, color[i]);
    const place = moves ? [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1] : mesh.world, low = [Infinity, Infinity, Infinity], high = [-Infinity, -Infinity, -Infinity];
    let facing = 0;
    for (let v = 0; v < count; v++) {
      const at = v * stride, p = wave ? [...wave.start.subarray(v * 3, v * 3 + 3)] : point(place, position[v * 3], position[v * 3 + 1], position[v * 3 + 2], 1);
      const ends = wave ? [p, p.map((c, k) => c + wave.travel[v * 3 + k])] : [p];
      // Room for the whole circle.
      if (turn) { const [x, z] = turn.axes.subarray(v * 3), reach = Math.hypot(p[0] - x, p[2] - z); ends.push([x - reach, p[1], z - reach], [x + reach, p[1], z + reach]); }
      for (const e of ends) for (let k = 0; k < 3; k++) { low[k] = Math.min(low[k], e[k]); high[k] = Math.max(high[k], e[k]); }
      p.forEach((c, k) => vertices.writeFloatLE(c, at + k * 4));
      let next = at + 12;
      if (!wave) {
        const n = point(place, normal[v * 3], normal[v * 3 + 1], normal[v * 3 + 2], 0), length = Math.hypot(...n) || 1;
        n.forEach((c, k) => vertices.writeInt8(Math.round(c / length * 127), next + k)); next += 4;
      }
      for (let k = 0; k < 3; k++) vertices[next + k] = color ? byte(color[v * 4 + k] / range) : 255;
      vertices[next + 3] = wave || !mesh.vertexAlpha || !color ? 255 : byte(color[v * 4 + 3]); next += 4;
      if (wave) {
        vertices.writeFloatLE(wave.timing[v * 2], next); vertices.writeFloatLE(wave.timing[v * 2 + 1], next + 4);
        for (let k = 0; k < 3; k++) vertices.writeFloatLE(wave.travel[v * 3 + k], next + 8 + k * 4);
      }
      else if (turn) for (let k = 0; k < 3; k++) vertices.writeFloatLE(turn.axes[v * 3 + k], next + k * 4);
      else if (uv) { const m = mesh.uvMatrix, a = uv[v * 2], b = uv[v * 2 + 1]; vertices.writeFloatLE(m[0] * a + m[4] * b + m[8], next); vertices.writeFloatLE(m[1] * a + m[5] * b + m[9], next + 4); }
    }
    const wide = count > 65535, indices = Buffer.alloc(Math.ceil(index.length * (wide ? 4 : 2) / 4) * 4);
    for (let i = 0; i < index.length; i += 3) {
      const triangle = mesh.flip ? [index[i], index[i + 2], index[i + 1]] : [index[i], index[i + 1], index[i + 2]];
      triangle.forEach((v, k) => wide ? indices.writeUInt32LE(v, (i + k) * 4) : indices.writeUInt16LE(v, (i + k) * 2));
      if (wave) continue;
      const [a, b, c] = triangle.map(v => [0, 4, 8].map(k => vertices.readFloatLE(v * stride + k))), e = b.map((x, k) => x - a[k]), f = c.map((x, k) => x - a[k]);
      const cross = [e[1] * f[2] - e[2] * f[1], e[2] * f[0] - e[0] * f[2], e[0] * f[1] - e[1] * f[0]], n = [0, 1, 2].map(k => vertices.readInt8(triangle[0] * stride + 12 + k));
      facing += Math.sign(cross[0] * n[0] + cross[1] * n[1] + cross[2] * n[2]);
    }
    // One Unity material per web material, unless meshes that share it need a different order, range or movement.
    const scroll = find('scroll'), pulse = find('pulse'), key = JSON.stringify([mesh.order, range, !!wave, !!turn]);
    let user = users[mesh.material].find(u => u.key === key);
    if (!user) {
      user = { key, index: header.materials.length }; users[mesh.material].push(user);
      header.materials.push({ name: material.name, color: material.color.map(round), glow: material.glow.map(round), shine: material.shine.map(round), gloss: round(material.gloss), alpha: round(material.alpha), lit: material.lit, twoSided: material.twoSided, cull: material.cull,
        order: mesh.order, behind: mesh.behind.map(v => Math.round(v * 20) / 20), texture: material.texture, range: round(range), wave: wave ? wave.speed : 0, scroll: (scroll?.perSecond ?? [0, 0]).map(round), pulse: pulse ? [pulse.middle, pulse.swing, pulse.rate] : [0, 0, 0], ...(turn ? { turn: true } : {}) });
    }
    const cruiseIndex = moves ? header.cruises.push(Object.fromEntries(['x', 'y', 'z', 'phase', 'rate', 'bob', 'bobRate', 'roll', 'rollRate'].map(k => [k, round(moves[k])]))) - 1 : -1;
    header.meshes.push({ name: mesh.name, material: user.index, vertices: count, indices: index.length, uv: !!uv && !wave, wave: !!wave, cast: mesh.cast, cruise: cruiseIndex, low: low.map(round), high: high.map(round), ...(turn ? { turn: true } : {}) });
    mesh.facing = facing / (index.length / 3);
    blob.push(vertices, indices);
  }
  const text = JSON.stringify(header), json = Buffer.from(text + ' '.repeat((4 - Buffer.byteLength(text) % 4) % 4)), size = Buffer.alloc(4); size.writeUInt32LE(json.length);
  files.set('Venue.bytes', Buffer.concat([size, json, ...blob]));
  // Two pictures for the Unity shaders alone: how high the surroundings stand (public/assets/venue-light), and the shore.
  if (scene.skyline) { const { frame: f, ...picture } = scene.skyline; files.set('Skyline.bytes', placed([f.left, f.bottom, f.width, f.depth, f.floor, f.range], { ...picture, pixels: Buffer.from(picture.pixels, 'base64'), alpha: false })); }
  files.set('Finish.json', Buffer.from(JSON.stringify({ finishes: scene.finishes.map(f => ({ name: f.name, kind: kinds.indexOf(f.kind), scale: f.scale, normal: f.normal, variation: f.variation, walls: !!f.walls, mirror: f.reflection ?? 0, rough: f.roughness ?? .2 })) }, null, 1) + '\n'));
  if (scene.finishes.some(f => !kinds.includes(f.kind))) problems.push('a surface kind without a grain');
  const edge = shore(circuit, scene, problems); if (edge) files.set('Shore.bytes', edge);
  return { header, files, problems: [...scene.problems, ...problems] };
}

// ---------------------------------------------------------------- the browser

/** The card that drew the committed pictures. Without the flag, Windows chooses one of the two, and not always the same. */
const card = { args: ['--use-angle=d3d11', '--ignore-gpu-blocklist', '--force-low-power-gpu'], name: /^ANGLE \(Intel, Intel\(R\) UHD Graphics .*Direct3D11/ };
export const refuseCard = renderer => card.name.test(renderer) ? undefined
  : `Chrome draws with "${renderer}", but the committed pictures were drawn with Intel UHD Graphics. Another card gives other pixels (OI-29).`;

/** The web game without file watching. It must be switched off after vite.config.ts is merged in: a plain `watch: null`
 *  is dropped there, and thousands of watchers then hold up the first page for some 15 seconds (OI-29). */
export async function gameServer(port) {
  const { createServer } = await import('vite');
  return createServer({ root, logLevel: 'warn', server: { host: '127.0.0.1', port, strictPort: true },
    plugins: [{ name: 'no-file-watching', config(settings) { settings.server.watch = null; } }] });
}

export async function withGame(port, use) {
  const { chromium } = await import('@playwright/test');
  const { browserOptions } = await import('../../tools/browser-options.mjs');
  const server = await gameServer(port), browser = await chromium.launch({ ...browserOptions(), args: card.args });
  try { await server.listen(); return await use(browser, `http://127.0.0.1:${port}/`); }
  finally { await browser.close(); await server.close(); }
}

const renderer = async browser => {
  const page = await browser.newPage();
  try {
    return await page.evaluate(() => {
      const gl = document.createElement('canvas').getContext('webgl2'), info = gl?.getExtension('WEBGL_debug_renderer_info');
      return info ? gl.getParameter(info.UNMASKED_RENDERER_WEBGL) : '';
    });
  } finally { await page.close(); }
};

async function read(browser, address, circuit) {
  const page = await browser.newPage({ viewport: { width: 428, height: 926 }, isMobile: true, hasTouch: true, deviceScaleFactor: 3, reducedMotion: 'reduce' });
  page.setDefaultTimeout(180000);
  const problems = [];
  page.on('console', m => { if (['warning', 'error'].includes(m.type()) && !harmless.some(h => h.test(m.text()))) problems.push(`${m.type()}: ${m.text()}`); });
  page.on('pageerror', e => problems.push(`page error: ${e.message}`));
  page.on('requestfailed', r => problems.push(`not downloaded: ${r.url()}`));
  page.on('response', r => { if (r.status() >= 400) problems.push(`${r.status()}: ${r.url()}`); });
  await page.goto(`${address}?circuit=${circuit}&graphics=medium`, { waitUntil: 'domcontentloaded' });
  await page.getByRole('button', { name: 'Time Trial', exact: true }).click();
  await page.getByRole('button', { name: 'Draw racing line', exact: true }).click();
  await page.waitForFunction(id => { const w = window.__roadster.getWorld(); return w.track.id === id && window.__roadster.getGraphics().renderReady && w.scene.getWaitingItemsCount() === 0; }, circuit);
  // The props arrive in batches after the first picture: wait for them, then for the shadow list to include them.
  await page.evaluate(() => window.__roadster.getWorld().sceneryRuntime.lateShadowCasters);
  await page.waitForTimeout(500);
  const scene = await page.evaluate(readScene, { patterns: exclusions.map(([p]) => p.source), times });
  const frame = JSON.parse(readFileSync(resolve(root, 'src/presentation/venue-light-frames.json')))[circuit];
  scene.skyline = frame && { frame, ...await page.evaluate(async id => {
    const file = await fetch(`assets/venue-light/${id}.webp`), picture = await createImageBitmap(await file.blob(), { colorSpaceConversion: 'none', premultiplyAlpha: 'none' });
    const { width, height } = picture, pen = new OffscreenCanvas(width, height).getContext('2d'); pen.drawImage(picture, 0, 0);
    const pixels = pen.getImageData(0, 0, width, height).data; let text = '';
    for (let i = 0; i < pixels.length; i += 32768) text += String.fromCharCode(...pixels.subarray(i, i + 32768));
    return { width, height, pixels: btoa(text) };
  }, circuit) };
  // The game's own table of surface detail, for the names in this scene.
  scene.finishes = await page.evaluate(async ({ circuit, names }) => {
    const { finishFor } = await import('/src/presentation/surface-detail.ts'), { circuits } = await import('/src/content/circuits.ts');
    const scenery = circuits.find(c => c.id === circuit).scenery;
    return names.map(name => ({ name, ...finishFor(name, scenery) })).filter(f => f.kind);
  }, { circuit, names: scene.materials.map(m => m.name) });
  scene.problems.push(...problems);
  const water = scene.meshes.find(m => m.name === 'open-water');
  scene.waterY = water ? point(water.world, ...floats(water.position).subarray(0, 3), 1)[1] : null;
  await page.close();
  return scene;
}

/** Grain of each kind of surface, one square below the other: slope in red and green, tone in alpha (surface-maps.ts). */
export const kinds = ['asphalt', 'sand', 'dirt', 'concrete', 'grass', 'rock', 'water', 'wood', 'snow', 'brick'];
async function grain(browser, address) {
  const page = await browser.newPage(), size = 128;
  await page.goto(address, { waitUntil: 'domcontentloaded' });
  const pixels = await page.evaluate(async ({ kinds, size }) => {
    const { detailMap } = await import('/src/presentation/surface-maps.ts'); let text = '';
    for (const kind of kinds) { const map = detailMap(kind, size); for (let i = 0; i < map.length; i += 32768) text += String.fromCharCode(...map.subarray(i, i + 32768)); text += '|'; }
    return text.length === kinds.length * (size * size * 4 + 1) ? btoa(text) : '';
  }, { kinds, size });
  await page.close();
  const data = Buffer.from(pixels, 'base64'), square = size * size * 4;
  if (data.length !== kinds.length * (square + 1)) throw Error('The surface grain could not be read');
  return encodePng({ width: size, height: size * kinds.length, pixels: Buffer.concat(kinds.map((_, i) => data.subarray(i * (square + 1), i * (square + 1) + square))), alpha: true });
}

/** The same place and the same pixels: how a PNG is packed may differ between computers. */
const pictured = /^(Skyline|Shore)\.bytes$/, samePlaced = (a, b) => a.subarray(0, 24).equals(b.subarray(0, 24)) && hash(decodePng(a.subarray(24)).pixels) === hash(decodePng(b.subarray(24)).pixels);

/** The names of the files in `folder` that are missing or not the same as the ones just baked. */
export function different(files, header, folder) {
  return [...files].filter(([name, data]) => {
    const path = resolve(folder, name);
    if (!existsSync(path)) return true;
    const kept = readFileSync(path);
    if (name.endsWith('.png')) return hash(decodePng(kept).pixels) !== header.textures.find(t => `${t.name}.png` === name).pixels;
    return !(pictured.test(name) ? samePlaced(kept, data) : kept.equals(data));
  }).map(([name]) => name);
}

async function main(args) {
  const mode = args.find(a => a.startsWith('--')), wanted = args.filter(a => !a.startsWith('--'));
  const list = wanted[0] === 'all' ? circuits : wanted;
  if (!['--bake', '--check', '--report'].includes(mode) || !list.length || list.some(c => !circuits.includes(c)))
    throw Error(`Use: venue-bake.mjs <circuit or all> --bake | --check | --report. Circuits: ${circuits.join(', ')}`);
  let failed = false;
  await withGame(5195, async (browser, address) => {
    if (mode !== '--report') {
      const wrong = refuseCard(await renderer(browser)); if (wrong) throw Error(wrong);
      const path = resolve(output(shared), 'Grain.bytes'), data = await grain(browser, address);
      if (mode === '--bake') { mkdirSync(output(shared), { recursive: true }); writeFileSync(path, data); }
      else if (!existsSync(path) || hash(decodePng(readFileSync(path)).pixels) !== hash(decodePng(data).pixels)) { failed = true; console.log('  DIFFERENT shared/Grain.bytes'); }
    }
    for (const circuit of list) {
      const scene = await read(browser, address, circuit), { header, files, problems } = pack(circuit, scene), folder = output(circuit);
      const total = key => header.meshes.reduce((n, m) => n + m[key], 0), size = [...files.values()].reduce((n, f) => n + f.length, 0);
      console.log(`${circuit}: ${header.meshes.length} meshes, ${total('indices') / 3} triangles, ${total('vertices')} vertices, ${header.materials.length} materials, ${header.textures.length} textures, ${(size / 1048576).toFixed(1)} MB`);
      if (mode === '--report') {
        for (const [pattern, why] of exclusions) { const names = scene.excluded.filter(n => pattern.test(n)); if (names.length) console.log(`  left out ${names.length}: ${why}`); }
        const shiny = scene.materials.filter(m => m.reflects).map(m => m.name); if (shiny.length) console.log(`  reflections not carried: ${shiny.join(', ')}`);
        const odd = scene.meshes.filter(m => m.facing < .5 && (scene.materials[m.material].cull || scene.materials[m.material].twoSided)).map(m => `${m.name} ${m.facing.toFixed(2)}`); if (odd.length) console.log(`  faces and normals disagree: ${odd.join(', ')}`);
      }
      for (const p of problems) console.log(`  PROBLEM ${p.slice(0, 300)}`);
      if (problems.length) { failed ||= mode !== '--report'; continue; }
      if (mode === '--bake') {
        mkdirSync(folder, { recursive: true });
        for (const old of readdirSync(folder)) if (!files.has(old.replace(/\.meta$/, ''))) rmSync(resolve(folder, old));
        for (const [name, data] of files) writeFileSync(resolve(folder, name), data);
      }
      if (mode === '--check') for (const name of different(files, header, folder)) { failed = true; console.log(`  DIFFERENT ${name}`); }
    }
  });
  if (failed) process.exitCode = 1;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) await main(process.argv.slice(2));
