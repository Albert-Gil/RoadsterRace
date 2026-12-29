// U3.1.4.1. Repeatable web and Unity pictures of the same circuit, camera, size and tier, joined side by side.
// Views: unity/Tools/visual-compare/views.json. Pictures go to the ignored folder artifacts/visual-compare/<set>/.
//
//   node unity/Tools/visual-compare.mjs --set after [--only newport-course,newport-start]
//   node unity/Tools/visual-compare.mjs --set after --source web|unity|join
//   node unity/Tools/visual-compare.mjs --set after --against before    adds the earlier Unity picture
//
// It compares nothing by pixel and accepts nothing (Q202 A): the owner looks at the pictures. It does fail when a
// picture is missing, blank or frozen, when the two sides differ in circuit, camera, size, tier or phase, or when baked
// scenery does not have the same parts and triangle counts as the running web game.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';
import { chromium } from '@playwright/test';
import { browserOptions } from '../../tools/browser-options.mjs';
import { exclusions, gameServer } from './venue-bake.mjs';
import { checkPair, checkPicture, readViews } from './visual-compare/checks.mjs';
import { flat, stage } from './visual-compare/stage.mjs';

const root = fileURLToPath(new URL('../../', import.meta.url));
const { values: options } = parseArgs({ options: {
  set: { type: 'string' }, only: { type: 'string' }, source: { type: 'string', default: 'all' }, against: { type: 'string' },
  // Seconds, for more Unity pictures of what moves in the scenery: --moments 2,4,6
  moments: { type: 'string', default: '' },
} });
if (!/^[a-z0-9-]+$/.test(options.set ?? '')) throw Error('Name the set: --set before');
const moments = options.moments.split(',').filter(Boolean).map(Number);
if (moments.some(m => !(m > 0))) throw Error('--moments is a list of seconds above zero');
if (!['all', 'web', 'unity', 'join'].includes(options.source)) throw Error('--source is web, unity, join or all');
const manifest = readViews(readFileSync(new URL('./visual-compare/views.json', import.meta.url), 'utf8'));
const wanted = options.only?.split(',');
const views = manifest.views.filter(v => !wanted || wanted.includes(v.name));
for (const name of wanted ?? []) if (!views.some(v => v.name === name)) throw Error(`No view is called ${name}`);
const folder = set => resolve(root, 'artifacts/visual-compare', set);
const file = (view, kind, set = options.set) => resolve(folder(set), `${view.name}-${kind}`);
mkdirSync(folder(options.set), { recursive: true });
// The four paints of the recorded race, as Unity reads them.
const { paints } = JSON.parse(readFileSync(resolve(root, 'unity/Assets/RoadsterRace/Art/Resources/Newport/Course.bytes'), 'utf8'));
const git = (...args) => spawnSync('git', args, { cwd: root, encoding: 'utf8' }).stdout.trim();
const commit = git('rev-parse', '--short=7', 'HEAD') + (git('status', '--porcelain') ? ' + changes' : '');

function save(view, source, picture, seen) {
  const problems = checkPicture(view, seen);
  if (problems.length) throw Error(`${view.name} (${source}): ${problems.join('; ')}`);
  if (picture) writeFileSync(file(view, source) + '.png', picture);
  writeFileSync(file(view, source) + '.json', JSON.stringify({ view: view.name, source, commit, phase: view.phase, ...seen }, null, 2) + '\n');
  console.log(source.padEnd(6), view.name);
}

async function captureWeb() {
  const browser = await chromium.launch(browserOptions());
  const server = await gameServer(5194);
  try {
    await server.listen();
    for (const view of views) {
      // A phone at three device pixels per point. Medium then draws 1.5 pixels per point, as Unity does at half scale.
      const page = await browser.newPage({ viewport: { width: view.width / 3, height: view.height / 3 },
        isMobile: true, hasTouch: true, deviceScaleFactor: 3, reducedMotion: 'reduce' });
      page.setDefaultTimeout(180000);
      await page.goto(`http://127.0.0.1:5194/?circuit=${view.circuit}&graphics=${view.tier.toLowerCase()}`, { waitUntil: 'domcontentloaded' });
      await page.getByRole('button', { name: 'Time Trial', exact: true }).click();
      await page.getByRole('button', { name: 'Draw racing line', exact: true }).click();
      await page.waitForFunction(() => window.__roadster.getGraphics().renderReady);
      await page.waitForFunction(() => window.__roadster.getWorld().scene.getWaitingItemsCount() === 0);
      await page.addStyleTag({ content: 'body *:not(:has(#race-canvas)):not(#race-canvas){visibility:hidden!important}#race-canvas{visibility:visible!important}' });
      await page.evaluate(({ eye, target, fov }) => {
        const world = window.__roadster.getWorld(), camera = world.camera;
        world.holdDrawingView();
        world.showStart(false);
        for (const vehicle of world.vehicles) vehicle.setEnabled(false);
        camera.position.set(...eye);
        camera.fov = fov;
        const reach = Math.hypot(...eye.map((v, i) => v - target[i]));
        camera.minZ = Math.max(1, reach / 100);
        camera.maxZ = Math.max(1000, reach + 600);
        const to = camera.position.clone().set(...target);
        to.z += 1e-5; // Babylon moves the eye when the target has exactly the same z.
        camera.setTarget(to);
        camera.computeWorldMatrix(true);
      }, view);
      const moment = await stage(view);
      if (moment) await page.evaluate(({ cars, ghost, stroke, route, start, paints }) => {
        const world = window.__roadster.getWorld();
        world.setPlayers(Math.max(1, cars.length));
        world.setDriverPaints(paints);
        world.showVehicles(null, cars.length);
        if (ghost) world.setGhost({ t: 0, thrust: false, ...ghost });
        if (stroke.length) world.drawLine(stroke);
        if (route.length) world.drawRaceLines([{ points: route.map(p => ({ x: p.x, z: p.z, desiredSpeed: p.speed, ...(p.y === undefined ? {} : { y: p.y }) })) }]);
        cars.forEach((car, i) => {
          const vehicle = world.vehicles[i];
          // The page asks for less motion so that the scenery holds still. The cars' effects are what these views show.
          vehicle.reducedMotion = { matches: false };
          vehicle.clearEffects();
          car.x.forEach((x, k) => vehicle.update({ x, y: car.y[k], z: car.z[k], heading: car.heading[k], airborne: !!car.airborne[k], shadowY: car.ground[k], supportY: car.ground[k], pitch: car.pitch[k],
            hopAge: car.hopAge[k] === 0 ? undefined : car.hopAge[k] }, car.speed[k], !!car.thrust[k], start + k / 60, car.sand[k], !!car.drift[k], car.steering[k], car.acceleration[k]));
        });
      }, { ...moment, paints });
      if (moment) await page.waitForFunction(() => window.__roadster.getGraphics().renderReady);
      await page.waitForTimeout(1500);
      const seen = await page.evaluate(patterns => {
        const outside = patterns.map(p => new RegExp(p));
        const world = window.__roadster.getWorld(), { camera, scene } = world, canvas = world.canvas;
        return { circuit: world.track.id, tier: world.graphicsLevel, eye: camera.position.asArray(), forward: camera.getForwardRay().direction.asArray(),
          fov: camera.fov, renderWidth: canvas.width, renderHeight: canvas.height, frame: scene.getFrameId(),
          cars: world.vehicles.filter(v => v.root.isEnabled()).length, line: world.visibleRouteCount > 0, ghost: !!scene.getMeshByName('best-lap-body')?.isEnabled(),
          still: matchMedia('(prefers-reduced-motion: reduce)').matches,
          scenery: scene.meshes.filter(m => m.isEnabled() && m.isVisible && m.getTotalVertices() && !outside.some(p => p.test(m.name))).map(m => `${m.name} / ${m.material.name}: ${m.getTotalIndices() / 3}`),
          meshes: scene.meshes.filter(m => m.isEnabled() && m.isVisible && m.getTotalVertices()).length };
      }, [...exclusions.map(([p]) => p.source), '^pace-route']);
      const picture = await page.locator('#race-canvas').screenshot({ scale: 'device' });
      const after = await page.evaluate(() => window.__roadster.getWorld().scene.getFrameId());
      const size = { width: picture.readUInt32BE(16), height: picture.readUInt32BE(20) };
      save(view, 'web', picture, { ...seen, tier: seen.tier[0].toUpperCase() + seen.tier.slice(1), ...size, advanced: after > seen.frame });
      await page.close();
    }
  } finally {
    await browser.close();
    await server.close();
  }
}

/** One Unity CLI call. The Editor's reply is JSON; the command's own value is in `result`. */
function unity(args, { timeout = 180000, allow = false } = {}) {
  // Everything after `--` belongs to the Editor's command, so the CLI's own flags go before it.
  const fence = args.includes('--') ? args.indexOf('--') : args.length;
  const run = spawnSync('unity', [...args.slice(0, fence), '--project-path', 'unity', '--format', 'json', '--non-interactive', ...args.slice(fence)], { cwd: root, encoding: 'utf8', timeout, maxBuffer: 1 << 26 });
  let reply = null;
  try { reply = JSON.parse(run.stdout); } catch { /* Reported below. */ }
  // Some commands answer with nothing when they succeed.
  if (!allow && run.status !== 0) throw Error(`unity ${args.slice(0, 4).join(' ')} failed (${run.status}): ${(run.stdout + run.stderr).slice(0, 1500)}`);
  return reply;
}
const find = (value, key) => {
  if (!value || typeof value !== 'object') return undefined;
  if (key in value) return value[key];
  for (const child of Object.values(value)) { const hit = find(child, key); if (hit !== undefined) return hit; }
};
const script = (entry, ...args) => {
  const reply = unity(['command', 'script', 'run', '--file', 'Tools/visual-compare/UnityCapture.cs', '--entry', `UnityCapture.${entry}`,
    ...(args.length ? ['--args', JSON.stringify(args)] : [])]);
  return JSON.parse(find(reply, 'result'));
};

async function captureUnity() {
  const running = find(unity(['status'], { allow: true }), 'instances') ?? [];
  const opened = !running.length;
  if (opened) {
    console.log('Opening the Unity Editor');
    const open = spawnSync('unity', ['open', 'unity', '--build-target', 'iOS', '--until-ready', '--non-interactive'], { cwd: root, encoding: 'utf8', timeout: 900000 });
    if (open.status !== 0) throw Error('The Editor did not open: ' + open.stdout + open.stderr);
  }
  let playing = false;
  try {
    const mode = find(unity(['command', 'editor', 'status']), 'playMode');
    if (mode !== 'stopped') throw Error(`The Editor is ${mode}. Leave Play Mode first: that session is not this tool's`);
    // An Editor that was open already does not load files changed on disk by itself: the pictures would show the old ones.
    unity(['command', 'asset', 'refresh']);
    for (const end = Date.now() + 300000; ;) {
      const code = unity(['command', 'script', 'recompile_status'], { allow: true });   // no answer while the code reloads
      if (find(code, 'compilationFailed') === true || find(code, 'failed') === true) throw Error('The Unity code does not compile: ' + JSON.stringify(find(code, 'errors')));
      if (['idle', 'completed', 'up_to_date'].includes(find(code, 'status'))) break;
      if (Date.now() > end) throw Error('Unity did not finish loading the changed files');
      await new Promise(done => setTimeout(done, 1000));
    }
    script('Open');
    playing = true;
    unity(['command', 'editor.playmode', 'start']);
    spawnSync('unity', ['status', '--until-ready', '--project-path', 'unity', '--non-interactive'], { cwd: root, timeout: 300000 });
    // An Editor in the background can hold one frame and still return a normal picture.
    const advance = () => {
      const wait = unity(['command', 'job', 'wait', '--', '--condition', '{"member":"UnityEngine.Time.frameCount","op":"changed"}', '--timeout', '20']);
      if (find(wait, 'met') !== true) throw Error('Unity is frozen: no frame was drawn in 20 s');
    };
    advance();
    for (const view of views) {
      const request = resolve(folder(options.set), `${view.name}-request.json`), picture = file(view, 'unity') + '.png';
      writeFileSync(request, JSON.stringify({ circuit: view.circuit, tier: view.tier, width: view.width, height: view.height, fov: view.fov, eye: view.eye, target: view.target, phase: view.phase, tick: view.tick ?? 0, ...flat(await stage(view)) }));
      const posed = script('Pose', request);
      advance();
      const drawn = script('Shoot', picture, view.width, view.height, 0), seen = script('Read');
      for (const m of moments) script('Shoot', `${file(view, 'unity')}-${m}s.png`, view.width, view.height, m);
      const png = readFileSync(picture);
      save(view, 'unity', null, { ...seen, drawn, width: png.readUInt32BE(16), height: png.readUInt32BE(20), advanced: seen.frame > posed.frame });
    }
  } finally {
    if (playing) unity(['command', 'editor.playmode', 'stop'], { allow: true });
    if (opened) spawnSync('unity', ['close', 'unity', '--non-interactive'], { cwd: root, timeout: 120000 });
  }
}

async function join() {
  const browser = await chromium.launch(browserOptions());
  try {
    const page = await browser.newPage({ viewport: { width: 1600, height: 1000 } });
    const load = (view, kind, set) => {
      const path = file(view, kind, set);
      for (const end of ['.png', '.json']) if (!existsSync(path + end)) throw Error(`Missing picture: ${path + end}`);
      return { data: JSON.parse(readFileSync(path + '.json', 'utf8')), url: 'data:image/png;base64,' + readFileSync(path + '.png').toString('base64') };
    };
    for (const view of views) {
      const web = load(view, 'web'), now = load(view, 'unity');
      const parts = [['Web', web], ...(options.against ? [[`Unity, ${options.against}`, load(view, 'unity', options.against)]] : []), [options.against ? `Unity, ${options.set}` : 'Unity', now]];
      for (const [label, part] of parts.slice(1)) {
        // An earlier Unity picture only has to show the same view: its scenery may be what changed.
        const problems = part === now ? checkPair(view, web.data, part.data) : checkPicture(view, part.data);
        if (problems.length) throw Error(`${view.name}, ${label}: ${problems.join('; ')}`);
      }
      const tall = view.height > view.width, width = tall ? 520 : 1400;
      await page.setContent(`<style>body{margin:0;background:#16191d;color:#fff;font:600 22px sans-serif}main{display:${tall ? 'flex' : 'block'};width:max-content;gap:12px;padding:12px}
        figure{margin:0 0 12px}figcaption{padding:4px 0 8px}img{display:block;width:${width}px}</style><main>${parts.map(([label, part]) =>
        `<figure><figcaption>${label} · ${part.data.commit}</figcaption><img src="${part.url}"></figure>`).join('')}</main>`);
      // A flat picture means that nothing was drawn.
      const flat = await page.evaluate(async () => {
        const result = [];
        for (const image of document.images) {
          await image.decode();
          const c = Object.assign(document.createElement('canvas'), { width: 64, height: 64 }), g = c.getContext('2d');
          g.drawImage(image, 0, 0, 64, 64);
          const d = g.getImageData(0, 0, 64, 64).data, seen = new Set();
          for (let i = 0; i < d.length; i += 4) seen.add((d[i] >> 3) << 10 | (d[i + 1] >> 3) << 5 | d[i + 2] >> 3);
          result.push(seen.size);
        }
        return result;
      });
      flat.forEach((colours, i) => { if (colours < 24) throw Error(`${view.name}, ${parts[i][0]}: the picture is blank (${colours} colours)`); });
      const output = file(view, options.against ? `against-${options.against}` : 'pair') + '.png';
      await page.locator('main').screenshot({ path: output });
      console.log('joined', output);
    }
  } finally { await browser.close(); }
}

if (['all', 'web'].includes(options.source)) await captureWeb();
if (['all', 'unity'].includes(options.source)) await captureUnity();
if (['all', 'join'].includes(options.source)) await join();
