// Makes the 25 button pictures of Home (the game's own car, placed in the scenery of the five Home paintings) and the car in its 10 paints.
// 1. python plates.py   (cuts the scenery; needs numpy, scipy and Pillow)   2. node render.mjs   (writes ../pictures/tile-*.webp and car-*.webp)
import * as THREE from 'three';
import { RoomEnvironment } from '/three/examples/jsm/environments/RoomEnvironment.js';
import { buildRoadsterGeometry } from '/geo.js';
const PAINTS = { crimson: '#d8142a', cobalt: '#2f6fe8', solar: '#f5b81f', verdant: '#2fa56c' }, D = Math.PI / 180;
const canvas = (w, h, draw) => { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h); const t = new THREE.CanvasTexture(c); t.anisotropy = 16; return t; };
let seed = 7; const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

/* ---------- the game's car ---------- */
const data = buildRoadsterGeometry('showcase');
const geo = p => { const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(p.p, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(p.n, 3)); return g; };
function car(paint, override, lamps = 3) {
  const root = new THREE.Group(), mat = (name, d) => { if (override) return override; const c = new THREE.Color().setRGB(...d.c), glass = name.startsWith('glass');
    if (name === 'paint') return new THREE.MeshPhysicalMaterial({ color: paint, metalness: .55, roughness: .3, clearcoat: 1, clearcoatRoughness: .03, side: 2 });
    return new THREE.MeshPhysicalMaterial({ color: c, metalness: d.metal || 0, roughness: d.rough ?? .5, emissive: d.emit ? c : 0, emissiveIntensity: d.emit ? d.emit * (name === 'light' ? lamps : 1.4) : 0, clearcoat: glass ? 1 : 0, clearcoatRoughness: .12, side: 2 }); };
  const add = (to, parts, mats) => { for (const [k, v] of Object.entries(parts)) { const m = new THREE.Mesh(geo(v), mat(k, mats[k])); m.castShadow = m.receiveShadow = !override; to.add(m); } };
  add(root, data.body, data.materials);
  data.mounts.forEach((w, i) => { for (const s of [1, -1]) { const g = new THREE.Group(); g.position.set(w.x, w.y, s * w.z); g.scale.z = s; add(g, data.wheels[i].spin, data.wheelMaterials); add(g, data.wheels[i].fixed, data.wheelMaterials); root.add(g); } });
  return root;
}

/* ---------- studio ---------- */
const SIZE = { w: 1600, h: 1000 };
const renderer = new THREE.WebGLRenderer({ antialias: false, preserveDrawingBuffer: true, powerPreference: 'high-performance' });
renderer.setSize(SIZE.w, SIZE.h, false); renderer.shadowMap.enabled = true; renderer.shadowMap.type = THREE.PCFSoftShadowMap; document.body.append(renderer.domElement);
const key = (scene, color, power, pos, size, target = [0, 0, 0]) => { const l = new THREE.SpotLight(color, power, 0, .6, .8, 2); l.position.set(...pos); l.userData = { pos: new THREE.Vector3(...pos), size }; l.target.position.set(...target); l.castShadow = true; l.shadow.mapSize.set(2048, 2048); l.shadow.bias = -.0004; l.shadow.normalBias = .02; l.shadow.camera.near = 1; l.shadow.camera.far = 40; scene.add(l, l.target); return l; };
const mirror = (scene, object, y) => { const h = new THREE.Group(); h.add(object.clone()); h.scale.y = -1; h.position.y = 2 * y; h.traverse(o => { if (o.isMesh) o.castShadow = false; }); h.userData.wobble = y; scene.add(h); };
const SCENES = {};

/* ---------- the four modes, placed in each of the five Home paintings ---------- */
// left: how far left of the view the sun stands (degrees); high: its height; the plate is the painting's own scenery without cars
const HEROES = {
  'drivers-grid': { left: 38, high: 17, sun: '#ffad5c', power: 9, fill: '#e6dcd6', fillPower: 1.9, ground: 'asphalt', tint: '#4a4543', wet: 0, wall: 'quay', env: 1.15 },
  'door-to-door': { left: 40, high: 34, sun: '#ffb163', power: 4.2, fill: '#e6e9ef', fillPower: 3.0, ground: 'asphalt', tint: '#1b1a1d', wet: .62, wall: 'fence', env: 2.1 },
  'water-jump': { left: 58, high: 26, sun: '#ffdca6', power: 8, fill: '#eaf0fa', fillPower: 2.4, ground: 'planks', tint: '#8a6a4c', wet: 0, wall: 'rail', env: 1.0 },
  'canyon-jump': { left: -44, high: 19, sun: '#ffb070', power: 9, fill: '#f0e2d8', fillPower: 2.2, ground: 'dirt', tint: '#a98058', wet: 0, wall: 'rocks', env: 1.1 },
  'thruster-hop': { left: 44, high: 18, sun: '#ffbd74', power: 9, fill: '#e4e2e2', fillPower: 2.0, ground: 'asphalt', tint: '#59524d', wet: 0, wall: 'guard', env: 1.15 },
};
const PLATES = {}; for (const k in HEROES) { const t = await new THREE.TextureLoader().loadAsync(`/plates/${k}.png`); t.colorSpace = THREE.NoColorSpace; t.anisotropy = 16; PLATES[k] = t; }
const lin = v => v <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4, unfilm = v => { v = Math.min(v, .96); const a = 2.51 - 2.43 * v, b = .03 - .59 * v; return (-b + Math.sqrt(b * b + 4 * a * .14 * v)) / (2 * a) / .92; }; // undo the tone curve, so the painting keeps its own colours
const rowColor = (k, from, to, gain = 1) => { const im = PLATES[k].image, c = document.createElement('canvas'); c.width = 64; c.height = 64; const x = c.getContext('2d'); x.drawImage(im, 0, from * im.height, im.width, (to - from) * im.height, 0, 0, 64, 64); const d = x.getImageData(0, 0, 64, 64).data, s = [0, 0, 0]; for (let i = 0; i < d.length; i += 4) for (let j = 0; j < 3; j++) s[j] += unfilm(lin(d[i + j] / 255)); return new THREE.Color(...s.map(v => v / 4096 * gain)); };
const plateMaterial = (k, gain = 1, wrap = false) => new THREE.ShaderMaterial({ side: 2, fog: false, uniforms: { t: { value: PLATES[k] }, g: { value: gain }, w: { value: wrap ? 1 : 0 } }, vertexShader: 'varying vec2 u;void main(){u=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}', fragmentShader: 'uniform sampler2D t;uniform float g,w;varying vec2 u;void main(){vec2 q=u;if(w>.5)q.x=1.-abs(1.-mod(q.x*4.,2.));vec3 v=texture2D(t,clamp(q,.002,.998)).rgb;v=mix(v/12.92,pow((v+.055)/1.055,vec3(2.4)),step(.04045,v));v=min(v,vec3(.96));vec3 a=2.51-2.43*v,b=.03-.59*v;v=(-b+sqrt(b*b+.56*a*v))/(2.*a)/.92;gl_FragColor=vec4(v*g,1.);}' });
const GROUND = {}; // a 12 m tile, repeated
function groundMap(kind, tint) { const id = kind + tint; if (GROUND[id]) return GROUND[id]; const S = 2048, t = canvas(S, S, c => { c.fillStyle = tint; c.fillRect(0, 0, S, S); const dot = (n, a, r, l) => { for (let i = 0; i < n; i++) { c.fillStyle = `rgba(${rnd() > .5 ? l : '0,0,0'},${rnd() * a})`; const q = r * (.4 + rnd()), x = rnd() * S, y = rnd() * S; c.beginPath(); c.ellipse(x, y, q * (1 + rnd()), q, 0, 0, 7); c.fill(); } };
    if (kind === 'planks') { const n = 48; for (let i = 0; i < n; i++) { const x = i * S / n, v = rnd(); c.fillStyle = v > .5 ? `rgba(255,226,190,${(v - .5) * .34})` : `rgba(20,10,4,${(.5 - v) * .5})`; c.fillRect(x, 0, S / n, S); for (let j = 0; j < 26; j++) { c.fillStyle = `rgba(${rnd() > .5 ? '255,230,200' : '30,14,6'},${rnd() * .13})`; c.fillRect(x + rnd() * S / n, rnd() * S, 1 + rnd() * 2, 200 + rnd() * 900); } c.fillStyle = 'rgba(16,8,3,.85)'; c.fillRect(x, 0, 4, S); } }
    else if (kind === 'dirt') { dot(240, .10, 130, '255,205,160'); dot(5000, .16, 9, '255,210,170'); dot(60000, .30, 2, '255,215,180'); }
    else { dot(150, .06, 150, '255,240,225'); dot(120000, .26, 1.6, '255,240,225'); } });
  t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(14, 14); return GROUND[id] = t; }
const decal = (scene, w, d, x, z, draw, turn = 0, rough = .7, y = .006) => { const k = 90, t = canvas(Math.round(w * k), Math.round(d * k), draw); t.colorSpace = THREE.SRGBColorSpace; const m = new THREE.Mesh(new THREE.PlaneGeometry(w, d), new THREE.MeshPhysicalMaterial({ map: t, transparent: true, roughness: rough, envMapIntensity: .5, depthWrite: false })); m.rotation.set(-Math.PI / 2, 0, turn); m.position.set(x, y, z); m.receiveShadow = true; m.renderOrder = 1; scene.add(m); return m; };
const wear = (c, w, h, n = 900) => { c.globalCompositeOperation = 'destination-out'; for (let i = 0; i < n; i++) { c.fillStyle = `rgba(0,0,0,${rnd() * .5})`; c.fillRect(rnd() * w, rnd() * h, 1 + rnd() * 5, 1 + rnd() * 3); } c.globalCompositeOperation = 'source-over'; };
const kerb = (scene, length, x, z, turn = 0, width = .9) => decal(scene, length, width, x, z, (c, w, h) => { const n = Math.round(length / 1.5); for (let i = 0; i < n; i++) { c.fillStyle = i % 2 ? '#e9e2d8' : '#b81d26'; c.fillRect(i * w / n, 0, w / n + 1, h); } wear(c, w, h, 1500); }, turn);
const checks = (scene, x, z, long, turn = 0) => decal(scene, 2.4, long, x, z, (c, w, h) => { const n = 4, q = w / n; for (let i = 0; i < n; i++) for (let j = 0; j * q < h; j++) { c.fillStyle = (i + j) % 2 ? '#ece6dc' : '#1b191a'; c.fillRect(i * q, j * q, q + 1, q + 1); } wear(c, w, h, 2600); }, turn);
const box = (scene, x, z) => decal(scene, 6.2, 2.75, x, z, (c, w, h) => { c.fillStyle = 'rgba(240,234,224,.92)'; c.fillRect(w - 13, 0, 13, h); c.fillRect(w * .52, 0, w * .48, 11); c.fillRect(w * .52, h - 11, w * .48, 11); wear(c, w, h, 500); });
function wall(scene, kind, dist, F, turn = 0) { // the low edge that the painting has between road and scenery
  if (kind === 'rocks') { for (let i = 0; i < 46; i++) { const g = new THREE.IcosahedronGeometry(.35 + rnd() * .8, 2), p = g.attributes.position, a = rnd() * 9; for (let j = 0; j < p.count; j++) { const x = p.getX(j), y = p.getY(j), z = p.getZ(j), n = 1 + .22 * Math.sin(x * 4 + a) * Math.cos(z * 5 - a) + .12 * Math.sin(y * 9 + a); p.setXYZ(j, x * n * 1.4, y * n * .62, z * n); } g.computeVertexNormals(); const m = new THREE.Mesh(g, new THREE.MeshStandardMaterial({ color: new THREE.Color('#9a5c3a').offsetHSL(0, 0, (rnd() - .5) * .1), roughness: .95 })); m.castShadow = m.receiveShadow = true; m.position.copy(F.f).multiplyScalar(dist + rnd() * 9).addScaledVector(F.r, (rnd() - .5) * 38).setY(.05); m.rotation.y = rnd() * 6; scene.add(m); } return; }
  const g = new THREE.Group(), add = (geo, color, y, z = 0, x = 0, rough = .7, metal = 0) => { const m = new THREE.Mesh(geo, new THREE.MeshStandardMaterial({ color, roughness: rough, metalness: metal })); m.position.set(x, y, z); m.castShadow = m.receiveShadow = true; g.add(m); }, L = 70;
  if (kind === 'quay') { add(new THREE.BoxGeometry(L, .62, .5), '#b9ab9c', .31); add(new THREE.BoxGeometry(L, .1, .62), '#d3c6b6', .66); for (let i = -14; i < 15; i++) add(new THREE.BoxGeometry(.05, .5, .52), '#6f655c', .3, 0, i * 2.4); }
  if (kind === 'fence') { add(new THREE.BoxGeometry(L, .8, .4), '#77716c', .4); for (let i = 0; i < L / 1.6; i++) add(new THREE.BoxGeometry(1.6, .3, .42), i % 2 ? '#d9d4ce' : '#a81c26', .66, .01, -L / 2 + i * 1.6 + .8); }
  if (kind === 'rail') { for (let i = -20; i < 21; i++) add(new THREE.BoxGeometry(.24, 1.05, .24), '#7a5a3e', .52, 0, i * 2.1); add(new THREE.BoxGeometry(L, .16, .30), '#94704e', 1.02); add(new THREE.BoxGeometry(L, .13, .12), '#876444', .56); add(new THREE.BoxGeometry(L, .24, .4), '#7a5a3e', .12); }
  if (kind === 'guard') { for (let i = -20; i < 21; i++) add(new THREE.BoxGeometry(.12, .8, .12), '#6c6a68', .4, -.1, i * 2.2); for (const y of [.50, .72]) add(new THREE.CapsuleGeometry(.09, L, 6, 10).rotateZ(Math.PI / 2), '#b8b4b0', y, 0, 0, .35, .8); }
  g.position.copy(F.f).multiplyScalar(dist); g.rotation.y = Math.atan2(-F.r.z, F.r.x) + turn; scene.add(g); return g;
}
function stage(k, view, { edge = 15, turn = 0, zoom = 1, shift = 0, noWall = false } = {}) { // everything around the cars
  const H = HEROES[k], s = new THREE.Scene(), E = new THREE.Vector3(...view.eye), f = new THREE.Vector3(...view.at).sub(E).setY(0).normalize(), r = new THREE.Vector3(-f.z, 0, f.x), F = { f, r }, im = PLATES[k].image, far = edge - E.clone().setY(0).dot(f) + (HEROES[k].wall === 'rocks' ? 11 : 2.5);
  const w = 2 * far * Math.tan(view.fov * D / 2) * 1.6 * 1.04 * zoom, h = w * im.height / im.width, plate = new THREE.Mesh(new THREE.PlaneGeometry(w, h), plateMaterial(k)); plate.position.copy(E).setY(0).addScaledVector(f, far).addScaledVector(r, shift * w).setY(h / 2 - .2); plate.lookAt(plate.position.clone().sub(f)); s.add(plate);
  const horizon = rowColor(k, .86, 1); s.fog = new THREE.Fog(horizon, 24, 80);
  const a = H.left * D, sun = f.clone().multiplyScalar(Math.cos(a)).addScaledVector(r, -Math.sin(a)).multiplyScalar(Math.cos(H.high * D)).setY(Math.sin(H.high * D));
  const es = new THREE.Scene(), ew = 2 * Math.PI * 40 / 4, eh = ew * im.height / im.width, cyl = new THREE.Mesh(new THREE.CylinderGeometry(40, 40, eh * .8, 128, 1, true), plateMaterial(k, H.env, true)); cyl.position.y = eh * .4 - 1; es.add(cyl);
  es.background = rowColor(k, 0, .06, H.env * .55); const under = new THREE.Mesh(new THREE.CircleGeometry(39, 48), new THREE.MeshBasicMaterial({ color: new THREE.Color(H.tint).multiplyScalar(.55) })); under.rotation.x = -Math.PI / 2; under.position.y = -1; es.add(under);
  const ball = new THREE.Mesh(new THREE.SphereGeometry(k === 'door-to-door' ? 1.2 : 2.2, 24, 16), new THREE.MeshBasicMaterial({ color: new THREE.Color(H.sun).multiplyScalar(k === 'door-to-door' ? 26 : 2.5) })); ball.position.copy(sun).multiplyScalar(36); es.add(ball);
  const strip = new THREE.Mesh(new THREE.PlaneGeometry(16, 3), new THREE.MeshBasicMaterial({ color: new THREE.Color(H.fill).multiplyScalar(k === 'door-to-door' ? 2.4 : 1.5), side: 2 })); strip.position.copy(f).multiplyScalar(-9).setY(13); strip.lookAt(0, 0, 0); es.add(strip);
  s.environment = new THREE.PMREMGenerator(renderer).fromScene(es, .004, .1, 100, { size: 1024 }).texture;
  const reach = 62, p = sun.clone().multiplyScalar(reach), day = key(s, H.sun, H.power * reach * reach * .42, [p.x, p.y, p.z], 1.3); day.angle = .52; day.penumbra = .05; day.shadow.mapSize.set(4096, 4096); day.shadow.camera.near = 20; day.shadow.camera.far = 130; const q = f.clone().multiplyScalar(-13).addScaledVector(r, H.left > 0 ? 5 : -5).setY(10), soft = key(s, H.fill, H.fillPower * 280 * .62, [q.x, q.y, q.z], 3.2); soft.angle = 1.0;
  const mat = new THREE.MeshPhysicalMaterial({ map: groundMap(H.ground, H.tint), roughness: H.wet > .3 ? .34 : .72, envMapIntensity: H.wet > .3 ? .55 : .7, transparent: H.wet > 0, bumpMap: groundMap(H.ground, H.tint), bumpScale: H.wet > .3 ? .6 : 1.6 }), g = new THREE.Mesh(new THREE.PlaneGeometry(168, 168), mat); g.rotation.x = -Math.PI / 2; g.receiveShadow = true; s.add(g);
  if (H.wet) { mat.onBeforeCompile = c => { c.fragmentShader = c.fragmentShader.replace('#include <opaque_fragment>', `diffuseColor.a=1.-${H.wet.toFixed(2)}*(1.-clamp(dot(normalize(vViewPosition),vec3(0.,0.,1.))*0.+dot(normalize(vViewPosition),normal)*1.7,0.,.85));\n#include <opaque_fragment>`); }; mirror(s, plate, 0); }
  if (!noWall) { const W = wall(s, H.wall, edge, F, turn); if (W && H.wet) mirror(s, W, 0); }
  return { s, H, F, sun, k, add: (o, reflect = true) => { s.add(o); if (H.wet && reflect) mirror(s, o, 0); return o; } };
}
const puffMap = canvas(256, 256, (c, w) => { for (let i = 0; i < 90; i++) { const a = rnd() * 7, d = Math.sqrt(rnd()) * 78, r = 16 + rnd() * 34, g = c.createRadialGradient(128 + Math.cos(a) * d, 128 + Math.sin(a) * d, 0, 128 + Math.cos(a) * d, 128 + Math.sin(a) * d, r); g.addColorStop(0, 'rgba(255,255,255,.13)'); g.addColorStop(1, 'rgba(255,255,255,0)'); c.fillStyle = g; c.fillRect(0, 0, w, w); } });
const dust = (S, x, z, n, spread, size, alpha, back = 5) => { if (!['canyon-jump', 'thruster-hop', 'door-to-door'].includes(S.k)) return; const col = S.k === 'canyon-jump' ? new THREE.Color('#e0a070').multiplyScalar(1.15) : S.k === 'door-to-door' ? new THREE.Color('#8c8078').multiplyScalar(.6) : new THREE.Color('#d9c5ae'); const A = S.k === 'canyon-jump' ? alpha : alpha * .38; for (let i = 0; i < n; i++) { const t = rnd(), m = new THREE.Sprite(new THREE.SpriteMaterial({ map: puffMap, color: col, transparent: true, opacity: A * (1 - t * .6), depthWrite: false, rotation: rnd() * 6 })); const q = size * (.5 + t * 1.3); m.scale.set(q * 1.5, q, 1); m.position.set(x - t * back, q * .30, z + (rnd() - .5) * spread * (.6 + t)); m.renderOrder = 3; S.s.add(m); } };
const blueGhost = new THREE.ShaderMaterial({ transparent: true, depthWrite: false, side: 0, vertexShader: 'varying vec3 n,v;void main(){vec4 m=modelViewMatrix*vec4(position,1.);n=normalMatrix*normal;v=-m.xyz;gl_Position=projectionMatrix*m;}', fragmentShader: 'varying vec3 n,v;void main(){float f=1.-abs(dot(normalize(n),normalize(v)));vec3 c=mix(vec3(.02,.20,.62),vec3(.35,1.15,2.1),pow(f,1.6));gl_FragColor=vec4(c,.34+.55*pow(f,1.2));}' });
const racer = p => { const c = car(PAINTS[p], null, 1.5); c.traverse(o => { if (o.material?.metalness === .55) { o.material.metalness = .22; o.material.roughness = .34; } }); return c; };
/** The winner's cup: turned gold on a dark foot, 1.6 m tall in this scene so that it reads at button size. */
const trophy = () => { const g = new THREE.Group(), gold = new THREE.MeshPhysicalMaterial({ color: '#ffc94a', metalness: .72, roughness: .24, clearcoat: 1, clearcoatRoughness: .06, emissive: '#6b3d00', emissiveIntensity: .55, side: 2 }), dark = new THREE.MeshPhysicalMaterial({ color: '#15161a', metalness: .1, roughness: .28, clearcoat: 1 }), add = (geometry, m, y = 0) => { const o = new THREE.Mesh(geometry, m); o.position.y = y; o.castShadow = o.receiveShadow = true; g.add(o); return o; };
  add(new THREE.CylinderGeometry(.36, .42, .24, 64), dark, .12); add(new THREE.CylinderGeometry(.425, .425, .03, 64), gold, .015);
  const p = [[.30, .24], [.30, .28], [.20, .33], [.10, .42], [.075, .52], [.13, .56], [.075, .60], [.09, .68], [.22, .76], [.38, .90], [.47, 1.08], [.52, 1.30], [.545, 1.50], [.575, 1.53], [.575, 1.56], [.53, 1.56], [.50, 1.30], [.44, 1.08], [.33, .92], [.02, .82]].map(([x, y]) => new THREE.Vector2(x, y)); add(new THREE.LatheGeometry(new THREE.SplineCurve(p).getPoints(160), 128), gold);
  for (const s of [1, -1]) add(new THREE.TubeGeometry(new THREE.CatmullRomCurve3([[.50, 1.42], [.70, 1.47], [.84, 1.34], [.80, 1.12], [.62, .96], [.40, .93]].map(([x, y]) => new THREE.Vector3(0, y, s * x))), 80, .042, 16), gold); return g; };
const PLACE = {
  solo(k) { const view = { eye: [7.7, 1.35, 3.1], at: [-.15, .80, .10], fov: 27 }, S = stage(k, view, { edge: 14, zoom: 1.2, shift: .02 });
    S.add(racer('crimson')); if (S.H.ground === 'asphalt') { checks(S.s, 3.9, 0, 15); kerb(S.s, 60, -10, -4.2); } if (S.H.ground === 'planks') kerb(S.s, 60, -10, -4.2, 0, .5); dust(S, -2.6, 0, 34, 2.4, 1.5, .34, 7);
    return { ...view, s: S.s, focus: 6.2, lens: .03, bloom: .22 }; },
  multi(k) { const view = { eye: [15, 2.35, 0], at: [-.6, 1.02, 0], fov: 28.5 }, S = stage(k, view, { edge: 13, zoom: 1.05 }), cars = new THREE.Group();
    [['crimson', -.2, 4.05], ['cobalt', .55, 1.35], ['solar', .55, -1.35], ['verdant', -.2, -4.05]].forEach(([p, x, z]) => { const c = racer(p); c.position.set(x, 0, z); cars.add(c); if (S.H.ground !== 'dirt') box(S.s, x - .2, z); dust(S, x - 2.4, z, 9, 1.8, 1.5, .30, 4); }); S.add(cars);
    if (S.H.ground === 'asphalt') checks(S.s, 5.2, 0, 24); return { ...view, s: S.s, focus: 13.2, lens: .04, bloom: .22 }; },
  cup(k) { const view = { eye: [6.4, 1.30, 1.5], at: [-.1, .84, -.08], fov: 21 }, S = stage(k, view, { edge: 14, zoom: 1.2, shift: .02 });
    const g = trophy(); g.scale.setScalar(.88); g.position.set(.6, 0, -.62); S.add(g); const lamp = new THREE.PointLight('#ffe9c4', k === 'door-to-door' ? 10 : 16, 9, 1.6); lamp.position.set(3.6, 1.9, .7); S.s.add(lamp); const c = racer('crimson'); c.position.set(-2.6, 0, 1.0); S.add(c); if (S.H.ground === 'asphalt') checks(S.s, 1.3, 0, 15); dust(S, -5.0, 1.0, 16, 2.0, 1.3, .24, 6);
    return { ...view, s: S.s, focus: 5.9, lens: .05, bloom: .30 }; },
  trial(k) { const view = { eye: [5.9, 1.75, 8.2], at: [-.12, .80, .1], fov: 29.5 }, S = stage(k, view, { edge: 14, zoom: 1.2, shift: -.06 });
    const c = racer('crimson'); c.position.set(1.35, 0, -.2); S.add(c); const g = car('', blueGhost); g.position.set(-2.0, 0, .75); g.traverse(o => { o.renderOrder = 4; }); S.add(g, false); dust(S, -1.4, -.4, 26, 2.2, 1.3, .30, 7); if (S.H.ground !== 'dirt') kerb(S.s, 70, 0, 3.1);
    return { ...view, s: S.s, focus: 8.2, lens: .03, bloom: .22 }; },
  tutorial(k) { const view = { eye: [0, 6.4, 15], at: [.4, 2.85, 0], fov: 37 }, S = stage(k, view, { edge: 15, zoom: 1.04 }), pts = [[-12, 11], [-8, 7.2], [-6, 2.6], [-3.6, -2.0], [.4, -3.4], [3.4, -1.2], [6.0, 2.2], [10, 3.6], [19, 2.4]].map(([x, z]) => new THREE.Vector3(x, 0, z)), curve = new THREE.CatmullRomCurve3(pts), P = curve.getSpacedPoints(700), R = 4096, X = x => (x + 20) / 40 * R, m = v => v / 40 * R;
    const path = (c, off = 0) => { c.beginPath(); P.forEach((p, i) => { const q = P[Math.min(i + 1, 700)], o = P[Math.max(i - 1, 0)], dx = q.x - o.x, dz = q.z - o.z, l = Math.hypot(dx, dz) || 1, x = X(p.x - dz / l * off), z = X(p.z + dx / l * off); i ? c.lineTo(x, z) : c.moveTo(x, z); }); }, W = 4.8, base = S.H.ground === 'planks' ? '#4b4642' : S.H.ground === 'dirt' ? '#5a3d2c' : new THREE.Color(S.H.tint).multiplyScalar(.45).getStyle();
    const t = canvas(R, R, c => { c.lineWidth = m(W); c.strokeStyle = base; path(c); c.stroke(); c.save(); c.globalCompositeOperation = 'source-atop'; for (let i = 0; i < 160000; i++) { c.fillStyle = `rgba(${rnd() > .5 ? '255,235,215' : '0,0,0'},${rnd() * .12})`; c.fillRect(rnd() * R, rnd() * R, 1 + rnd() * 3, 1 + rnd() * 3); } c.restore(); for (const o of [W / 2, -W / 2]) { c.lineWidth = m(.72); c.setLineDash([]); c.strokeStyle = '#ece5da'; path(c, o); c.stroke(); c.setLineDash([m(1.25), m(1.25)]); c.strokeStyle = '#c01f2a'; path(c, o); c.stroke(); } }); t.colorSpace = THREE.SRGBColorSpace;
    const g = new THREE.Mesh(new THREE.PlaneGeometry(40, 40), new THREE.MeshPhysicalMaterial({ map: t, transparent: true, roughness: .72, envMapIntensity: .6, depthWrite: false })); g.rotation.x = -Math.PI / 2; g.position.y = .01; g.receiveShadow = true; S.s.add(g);
    const line = new THREE.CatmullRomCurve3(curve.getSpacedPoints(240).slice(0, 146).map(p => p.clone().setY(.10))), tube = new THREE.Mesh(new THREE.TubeGeometry(line, 600, .30, 16), new THREE.MeshBasicMaterial({ color: new THREE.Color(.06, 1.5, .42), fog: false })); S.s.add(tube); const tip = line.getPoint(1);
    const dot = new THREE.Mesh(new THREE.SphereGeometry(.72, 48, 24), new THREE.MeshBasicMaterial({ color: new THREE.Color(1.5, 1.7, 1.6), fog: false })); dot.scale.y = .3; dot.position.copy(tip).setY(.25); S.s.add(dot);
    for (const [r, w, v] of [[1.25, .12, 2.1], [1.95, .06, 1.3]]) { const o = new THREE.Mesh(new THREE.TorusGeometry(r, w, 14, 100), new THREE.MeshBasicMaterial({ color: new THREE.Color(v * .6, v, v * .8), fog: false })); o.rotation.x = Math.PI / 2; o.position.copy(tip).setY(.16); S.s.add(o); }
    for (let i = 1; i < 9; i++) { const l = new THREE.PointLight('#2dff80', k === 'door-to-door' ? 26 : 16, 7, 1.7); l.position.copy(line.getPoint(i / 8)).setY(1.2); S.s.add(l); }
    return { ...view, s: S.s, focus: 15, lens: .04, bloom: .4 }; },
};
for (const k in HEROES) for (const m in PLACE) SCENES[`${m}-${k}`] = () => PLACE[m](k);

/* ---------- many soft samples, averaged ---------- */
const quad = (frag, uniforms) => { const m = new THREE.ShaderMaterial({ uniforms, vertexShader: 'varying vec2 u;void main(){u=uv;gl_Position=vec4(position.xy,0.,1.);}', fragmentShader: frag, depthTest: false, depthWrite: false }), s = new THREE.Scene(); s.add(new THREE.Mesh(new THREE.PlaneGeometry(2, 2), m)); return { m, s }; }, flat = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
const target = (type, w = SIZE.w, h = SIZE.h, samples = 0) => new THREE.WebGLRenderTarget(w, h, { type, samples });
window.shoot = (name, samples = 96) => {
  seed = 7; const { s, eye, at, fov, focus, lens, bloom = 1.1 } = SCENES[name](), cam = new THREE.PerspectiveCamera(fov, SIZE.w / SIZE.h, .1, 100), E = new THREE.Vector3(...eye), A = new THREE.Vector3(...at), dir = A.clone().sub(E).normalize(), right = dir.clone().cross(new THREE.Vector3(0, 1, 0)).normalize(), up = right.clone().cross(dir), F = E.clone().addScaledVector(dir, focus);
  const one = target(THREE.HalfFloatType, SIZE.w, SIZE.h, 4), sum = target(THREE.FloatType), add = quad('uniform sampler2D t;varying vec2 u;void main(){gl_FragColor=vec4(min(texture2D(t,u).rgb,vec3(40.)),1.);}', { t: { value: one.texture } });
  add.m.blending = THREE.CustomBlending; add.m.blendSrc = add.m.blendDst = THREE.OneFactor; renderer.toneMapping = THREE.NoToneMapping; renderer.setRenderTarget(sum); renderer.setClearColor(0, 1); renderer.clear();
  for (let i = 0; i < samples; i++) {
    const a = i * 2.39996, r = Math.sqrt((i + .5) / samples), dx = Math.cos(a) * r, dy = Math.sin(a) * r;
    cam.position.copy(E).addScaledVector(right, dx * lens).addScaledVector(up, dy * lens); cam.up.copy(up); cam.lookAt(F); cam.setViewOffset(SIZE.w, SIZE.h, rnd() - .5, rnd() - .5, SIZE.w, SIZE.h);
    s.traverse(o => { if (o.isSpotLight) { const q = o.userData; o.position.copy(q.pos).add(new THREE.Vector3(rnd() - .5, rnd() - .5, rnd() - .5).multiplyScalar(2 * q.size)); } if (o.userData.wobble !== undefined) { o.rotation.set((rnd() - .5) * .03, 0, (rnd() - .5) * .012); } });
    renderer.autoClear = true; renderer.setRenderTarget(one); renderer.render(s, cam); renderer.autoClear = false; renderer.setRenderTarget(sum); renderer.render(add.s, flat);
  }
  // glow around bright parts
  const bw = SIZE.w / 4, bh = SIZE.h / 4, b1 = target(THREE.HalfFloatType, bw, bh), b2 = target(THREE.HalfFloatType, bw, bh), pick = quad('uniform sampler2D t;uniform float n;varying vec2 u;void main(){vec3 c=texture2D(t,u).rgb/n;gl_FragColor=vec4(max(c-vec3(.95),0.),1.);}', { t: { value: sum.texture }, n: { value: samples } }), blur = quad('uniform sampler2D t;uniform vec2 d;varying vec2 u;void main(){vec3 c=vec3(0.);float w=0.;for(int i=-24;i<=24;i++){float f=float(i),k=exp(-f*f/160.)+.25*exp(-f*f/18.);c+=texture2D(t,u+d*f).rgb*k;w+=k;}gl_FragColor=vec4(c/w,1.);}', { t: { value: null }, d: { value: new THREE.Vector2() } });
  renderer.autoClear = true; renderer.setRenderTarget(b1); renderer.render(pick.s, flat); blur.m.uniforms.t.value = b1.texture; blur.m.uniforms.d.value.set(1 / bw, 0); renderer.setRenderTarget(b2); renderer.render(blur.s, flat); blur.m.uniforms.t.value = b2.texture; blur.m.uniforms.d.value.set(0, 1 / bh); renderer.setRenderTarget(b1); renderer.render(blur.s, flat);
  const out = quad(`uniform sampler2D t,b;uniform float n;varying vec2 u;vec3 aces(vec3 x){return clamp((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14),0.,1.);}
    void main(){vec3 c=texture2D(t,u).rgb/n+${bloom.toFixed(2)}*texture2D(b,u).rgb;vec2 q=u-.5;c*=1.-.45*dot(q,q)*1.6;c=aces(c*.92);c=mix(12.92*c,1.055*pow(max(c,vec3(1e-5)),vec3(1./2.4))-.055,step(.0031308,c));float g=fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453);gl_FragColor=vec4(c+(g-.5)/110.,1.);}`, { t: { value: sum.texture }, b: { value: b1.texture }, n: { value: samples } });
  renderer.setRenderTarget(null); renderer.render(out.s, flat);
  const small = document.createElement('canvas'); small.width = 960; small.height = 600; const c = small.getContext('2d'); c.imageSmoothingQuality = 'high'; c.drawImage(renderer.domElement, 0, 0, 960, 600); return small.toDataURL('image/webp', .82);
};

/* ---------- the car alone in every paint, on a clear background (race setup and results) ---------- */
const FINISHES = { steel: '#868d93', crimson: '#d51f35', cobalt: '#2a66d8', solar: '#f1b01e', verdant: '#2f9468', ultraviolet: '#8f5ddc', pearl: '#e6e6de', obsidian: '#1d2227', copper: '#a9643a', titanium: '#b3a487' };
function shootCar(paint) {
  const r = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true }), scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(8.4, 2, .1, 100), W = 2880, H = 1440; r.setSize(W, H, false); r.toneMapping = THREE.ACESFilmicToneMapping; r.toneMappingExposure = 1.12;
  scene.environment = new THREE.PMREMGenerator(r).fromScene(new RoomEnvironment(), .03).texture; scene.environmentIntensity = .85; const sun = new THREE.DirectionalLight('#ffe7c8', 2.6); sun.position.set(3, 6, 7); scene.add(sun, new THREE.AmbientLight('#cfe0f2', .5)); scene.add(car(FINISHES[paint]));
  const shade = new THREE.Mesh(new THREE.PlaneGeometry(5.7, 3.0), new THREE.MeshBasicMaterial({ transparent: true, depthWrite: false, map: canvas(512, 512, c => { const g = c.createRadialGradient(256, 256, 60, 256, 256, 250); g.addColorStop(0, 'rgba(0,0,0,.85)'); g.addColorStop(.55, 'rgba(0,0,0,.5)'); g.addColorStop(1, 'rgba(0,0,0,0)'); c.fillStyle = g; c.fillRect(0, 0, 512, 512); }) })); shade.rotation.x = -Math.PI / 2; shade.position.y = .01; shade.renderOrder = -1; scene.add(shade);
  cam.position.set(12, 3.7, 9.4); cam.lookAt(0, .60, 0); r.render(scene, cam); const small = document.createElement('canvas'); small.width = 720; small.height = 360; const c = small.getContext('2d'); c.imageSmoothingQuality = 'high'; c.drawImage(r.domElement, 0, 0, 720, 360); r.dispose(); return small.toDataURL('image/webp', .86);
}
// The car alone for the app icon, on a clear background, 1536 px square.
const ICONS = {
  front: { eye: [6.3, 1.15, 2.7], at: [.55, .50, .22], fov: 37, sun: [5, 6, 7], shadow: true },
};
function shootIcon(name, paint = '#c4071c') {
  const v = ICONS[name], W = 3072, r = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true }), scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(v.fov, 1, .1, 100); r.setSize(W, W, false); r.toneMapping = THREE.ACESFilmicToneMapping; r.toneMappingExposure = 1.05;
  scene.environment = new THREE.PMREMGenerator(r).fromScene(new RoomEnvironment(), .02).texture; scene.environmentIntensity = paint === '#8f98a1' ? .8 : .5; const sun = new THREE.DirectionalLight('#ffe6c8', 2.8); sun.position.set(...v.sun); scene.add(sun);
  const c = car(paint, undefined, 6); c.rotation.set((v.roll || 0) * D, 0, (v.pitch || 0) * D); scene.add(c);
  if (v.shadow) { const m = new THREE.Mesh(new THREE.PlaneGeometry(6.4, 3.4), new THREE.MeshBasicMaterial({ transparent: true, depthWrite: false, map: canvas(512, 512, c => { const g = c.createRadialGradient(256, 256, 60, 256, 256, 250); g.addColorStop(0, 'rgba(0,0,0,.9)'); g.addColorStop(.6, 'rgba(0,0,0,.6)'); g.addColorStop(1, 'rgba(0,0,0,0)'); c.fillStyle = g; c.fillRect(0, 0, 512, 512); }) })); m.rotation.x = -Math.PI / 2; m.position.y = .01; m.renderOrder = -1; scene.add(m); }
  cam.up.set(...(v.up || [0, 1, 0])); cam.position.set(...v.eye); cam.lookAt(...v.at); r.render(scene, cam); const small = document.createElement('canvas'); small.width = small.height = 1024; const x = small.getContext('2d'); x.imageSmoothingQuality = 'high'; x.drawImage(r.domElement, 0, 0, 1024, 1024); r.dispose(); return small.toDataURL('image/webp', .92);
}
const shootMode = window.shoot; window.shoot = (name, samples) => name.startsWith('car-') ? shootCar(name.slice(4)) : name.startsWith('icon-') ? shootIcon(name.slice(5).replace('-steel', ''), name.endsWith('-steel') ? '#8f98a1' : undefined) : shootMode(name, samples);
window.names = [...Object.keys(SCENES), ...Object.keys(FINISHES).map(p => 'car-' + p), 'icon-front-steel']; window.ready = true;
