// Pictures for the redesign, taken from the running web game: node capture.mjs <folder> <shots.json> [names]
// A shot: { name, circuit, w, h, dpr?, tier?, eye: {back, side, up}, look: {ahead, side, up}, at?, fov?, line?, cars?, hide? }; metres from the start line (or from a share "at" of the lap), along the road.
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs'; import { createRequire } from 'node:module'; import { pathToFileURL, fileURLToPath } from 'node:url'; import { tmpdir } from 'node:os';
const root = fileURLToPath(new URL('../../../../../', import.meta.url)), require = createRequire(root + 'package.json'), { chromium } = require('@playwright/test');
const { createServer } = await import(pathToFileURL(root + 'node_modules/vite/dist/node/index.js').href);
const [, , out, list, ...only] = process.argv; mkdirSync(out, { recursive: true });
const shots = JSON.parse(readFileSync(list, 'utf8')).filter(s => !only.length || only.includes(s.name));
const server = await createServer({ root, logLevel: 'error', cacheDir: tmpdir() + '/roadster-ux14-vite', server: { port: 4198, strictPort: true, host: '127.0.0.1', watch: null, hmr: false } }); await server.listen();
const browser = await chromium.launch({ channel: 'chrome', args: ['--use-angle=d3d11', '--ignore-gpu-blocklist'] });
try {
  const groups = Object.groupBy(shots, s => [s.circuit, s.w, s.h, s.tier ?? 'ultra', s.dpr ?? 2, s.gantry].join());
  for (const group of Object.values(groups)) {
    const { circuit, w, h, tier = 'ultra', dpr = 2 } = group[0];
    const page = await browser.newPage({ viewport: { width: w, height: h }, isMobile: true, hasTouch: true, deviceScaleFactor: dpr, reducedMotion: 'reduce' }); page.setDefaultTimeout(180000);
    // Newport's start gantry would cross the whole menu view, so these pictures leave it out.
    if (group[0].gantry === false) await page.route(/circuit-details\.ts/, async r => { const a = await r.fetch(), text = (await a.text()).replace(/(box|label)\((['"])(start-gantry|gantry-column|start-gantry-sign|start-light)\2[^;]*;/g, ';'); await r.fulfill({ response: a, body: text }); });
    page.on('pageerror', e => console.log('ERROR', e.message));
    await page.goto(`http://127.0.0.1:4198/?circuit=${circuit}&graphics=${tier}`, { waitUntil: 'domcontentloaded' });
    await page.getByRole('button', { name: 'Time Trial', exact: true }).click(); await page.getByRole('button', { name: 'Draw racing line', exact: true }).click();
    await page.waitForFunction(() => window.__roadster.getGraphics().renderReady); await page.waitForTimeout(500);
    await page.evaluate(() => window.__roadster.usePracticeLine()); await page.waitForTimeout(800);
    await page.addStyleTag({ content: 'body *:not(:has(#race-canvas)):not(#race-canvas){visibility:hidden!important}#race-canvas{visibility:visible!important}' });
    await page.evaluate(() => { const c = window.__roadster.getWorld().camera, t = c.getTarget(); window.fitted = { eye: c.position.asArray(), to: t.asArray(), fov: c.fov }; });
    for (const shot of group) {
      const seen = await page.evaluate(shot => {
        const g = window.__roadster, world = g.getWorld(), camera = world.camera, track = g.getTrack(), route = g.getRoute(), c = track.centerline, n = c.length - 1;
        const total = route.points.length, k0 = Math.round((shot.at ?? 0) * (total - 1)), way = i => { const a = route.points[(i + total - 1) % (total - 1)], b = route.points[(i + 2 + total - 1) % (total - 1)]; return Math.atan2(b.x - a.x, b.z - a.z); }, per = (total - 1) / route.length;
        const turn = i => { let s = 0; for (let m = -20; m < 6; m += 2) { const d = way(Math.round(i + (m + 2) * per)) - way(Math.round(i + m * per)); s += Math.abs(Math.atan2(Math.sin(d), Math.cos(d))); } return s; }; // straight: the straightest spot within 45 m
        let k = k0; if (shot.straight) for (let d = 0; d <= 45; d += 3) for (const s of [-1, 1]) { const i = (Math.round(k0 + s * d * per) + total - 1) % (total - 1); if (turn(i) < turn(k) - .05) k = i; }
        const p = route.points[k], q = route.points[(k + 3) % (total - 1)];
        const len = Math.hypot(q.x - p.x, q.z - p.z) || 1, f = { x: (q.x - p.x) / len, z: (q.z - p.z) / len }, r = { x: f.z, z: -f.x }, base = p.y ?? 0;
        const put = (along, side, up) => [p.x + f.x * along + r.x * side, base + up, p.z + f.z * along + r.z * side];
        world.holdDrawingView?.(); world.showStart(false);
        const cars = shot.cars ?? [[0, 0]]; world.setPlayers(Math.max(1, cars.length)); if (shot.paints) world.setDriverPaints(shot.paints); world.showVehicles(null, cars.length);
        // The practice line has one even pace. A finger slows down for corners, so this one does too.
        const near = (i, d) => route.points[(i + d + total - 1) % (total - 1)], bend = i => { const a = near(i, -4), b = near(i, 0), c = near(i, 4); return Math.abs(Math.atan2((b.x - a.x) * (c.z - b.z) - (b.z - a.z) * (c.x - b.x), (b.x - a.x) * (c.x - b.x) + (b.z - a.z) * (c.z - b.z))); };
        const speed = route.points.map((_, i) => { let s = 0; for (let d = -14; d <= 14; d++) s += bend((i + d + total - 1) % (total - 1)); return 34 - Math.min(1, s / 29 * 3.4) * 23; });
        const paced = { ...route, points: route.points.map((a, i) => ({ ...a, desiredSpeed: speed[i] })) }; // Each line starts under its own car and joins the racing line after 45 m.
        const across = (d) => ({ ...paced, points: paced.points.map((a, i) => { const m = Math.min(i, total - 1 - i) * total_m / (total - 1), s = d * Math.max(shot.apart ?? 0, 1 - m / 45) ** 1.6, b = paced.points[(i + 1) % (total - 1)], l = Math.hypot(b.x - a.x, b.z - a.z) || 1; return { ...a, x: a.x + (b.z - a.z) / l * s, z: a.z - (b.x - a.x) / l * s }; }) }), total_m = route.length;
        world.drawRaceLines(shot.line === false ? [] : (shot.offsets ?? [0]).map(across));
        if (shot.sky) { const c = world.scene.clearColor, v = parseInt(shot.sky.slice(1), 16); c.r = (v >> 16) / 255; c.g = (v >> 8 & 255) / 255; c.b = (v & 255) / 255; }
        if (shot.hide) for (const m of world.scene.meshes) if (new RegExp(shot.hide).test(m.name)) m.isVisible = false;
        cars.forEach(([along, side, speed = 0], i) => { const v = world.vehicles[i]; let [x, y, z] = put(along, side, 0), heading = Math.atan2(f.x, f.z); v.clearEffects?.();
          if (shot.follow) { const j = Math.round(k + along * (total - 1) / route.length + total - 1) % (total - 1), a = route.points[j], b = route.points[(j + 2) % (total - 1)], l = Math.hypot(b.x - a.x, b.z - a.z) || 1; heading = Math.atan2(b.x - a.x, b.z - a.z); x = a.x + (b.z - a.z) / l * side; z = a.z - (b.x - a.x) / l * side; y = a.y ?? 0; } // along the bend, not beside it
          (window.spots ??= [])[i] = { x, y: y + 2, z }; window.spots.length = cars.length;
          for (const m of v.root.getChildMeshes()) m.visibility = shot.ghost === i ? .32 : 1;
          v.update({ x, y, z, heading, airborne: false, shadowY: y, supportY: y }, speed, false, 1, 0, false, 0, 0); });
        const fit = window.fitted, eye = shot.fixed ? fit.eye : shot.free ? shot.free.eye : put(-shot.eye.back, shot.eye.side, shot.eye.up), look = shot.fixed ? fit.to : shot.free ? shot.free.look : put(shot.look.ahead, shot.look.side ?? 0, shot.look.up ?? 0);
        const pose = () => { camera.position.set(...eye); camera.fov = shot.fixed ? fit.fov : shot.fov ?? .8; const reach = Math.hypot(...eye.map((v, i) => v - look[i])); camera.minZ = Math.max(.4, reach / 100); camera.maxZ = Math.max(1600, reach + 900);
        const to = camera.position.clone().set(...look); to.z += 1e-5; camera.setTarget(to); camera.computeWorldMatrix(true); };
        // The app fits its own camera again after some changes, so the pose is set before every frame.
        if (window.pinned) world.scene.onBeforeRenderObservable.remove(window.pinned); window.pinned = world.scene.onBeforeRenderObservable.add(pose); pose();
        const on = a => { const s = world.project(a); return [+s.x.toFixed(1), +s.y.toFixed(1)]; };
        return { names: shot.names ? [...new Set(world.scene.meshes.map(m => m.name))].filter(a => new RegExp(shot.names).test(a)) : undefined, route: shot.points ? paced.points.filter((_, i) => i % 3 === 0).map(a => [...on(a), +a.desiredSpeed.toFixed(1)]) : undefined, start: p, forward: f, keys: Object.keys(route), length: track.length, bounds: [Math.min(...c.map(a => a.x)), Math.max(...c.map(a => a.x)), Math.min(...c.map(a => a.z)), Math.max(...c.map(a => a.z))].map(Math.round) };
      }, shot);
      if (shot.fly) { // From this shot's camera to the app's own drawing camera, one picture per step.
        for (let i = 0; i <= shot.fly; i++) {
          await page.evaluate(({ i, n, shot }) => { const world = window.__roadster.getWorld(), camera = world.camera; world.scene.onBeforeRenderObservable.remove(window.pinned);
            const from = window.flight ??= { eye: camera.position.clone(), to: camera.getTarget().clone(), fov: camera.fov }, end = window.fitted, x = i / n, s = x * x * (3 - 2 * x), mix = (a, b) => a + (b - a) * s;
            window.pinned = world.scene.onBeforeRenderObservable.add(() => { camera.position.set(mix(from.eye.x, end.eye[0]), mix(from.eye.y, end.eye[1]), mix(from.eye.z, end.eye[2])); camera.fov = mix(from.fov, end.fov); camera.maxZ = 2000; camera.setTarget(from.to.clone().set(mix(from.to.x, end.to[0]), mix(from.to.y, end.to[1]), mix(from.to.z, end.to[2]) + 1e-5)); }); }, { i, n: shot.fly, shot });
          await page.waitForTimeout(350); writeFileSync(`${out}/${shot.name}-${String(i).padStart(2, '0')}.png`, await page.locator('#race-canvas').screenshot({ scale: 'device' }));
        }
        await page.evaluate(() => { delete window.flight; }); console.log(shot.name, 'flight'); continue;
      }
      await page.waitForTimeout(shot.wait ?? 1400);
      writeFileSync(`${out}/${shot.name}.png`, await page.locator('#race-canvas').screenshot({ scale: 'device' })); if (shot.tags) writeFileSync(`${out}/${shot.name}.tags.json`, JSON.stringify(await page.evaluate(() => window.spots.map(a => { const s = window.__roadster.getWorld().project(a); return [Math.round(s.x), Math.round(s.y)]; })))); if (shot.points) writeFileSync(`${out}/${shot.name}.json`, JSON.stringify(seen.route)); console.log(shot.name, JSON.stringify(seen.names ?? seen.bounds));
    }
    await page.close();
  }
} finally { await browser.close(); await server.close(); }
process.exit(0);
