// Use the repository's Vite development server on loopback. Only the live
// comparison camera changes. The shipped web fit and fixtures stay untouched.
import { chromium } from '@playwright/test';
import { createServer } from 'vite';
import { browserOptions } from '../../tools/browser-options.mjs';
import { mkdir } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';

const output = fileURLToPath(new URL('../Evidence/u1-5/', import.meta.url));
await mkdir(output, { recursive: true });
const browser = await chromium.launch(browserOptions());
const server = await createServer({ server: { host: '127.0.0.1', port: 5193, strictPort: true, watch: null } });
try {
  await server.listen();
  const page = await browser.newPage({ viewport: { width: 428, height: 926 },
    isMobile: true, hasTouch: true, deviceScaleFactor: 3, reducedMotion: 'reduce' });
  page.setDefaultTimeout(90000);
  for (const [id, name, eye, fov] of [
    ['coastal-launch', 'newport', [219.2054, 430.4533, 0.307569], .5],
    ['snowy-tahoe', 'tahoe', [586.4001, 1202.286, 10.94698], .3],
  ]) {
    await page.goto(`http://127.0.0.1:5193/?circuit=${id}&graphics=medium`, { waitUntil: 'domcontentloaded' });
    await page.getByRole('button', { name: 'Time Trial', exact: true }).click();
    await page.getByRole('button', { name: 'Draw racing line', exact: true }).click();
    await page.waitForFunction(() => window.__roadster.getGraphics().renderReady);
    await page.addStyleTag({ content: '#panel,.topbar,.race-hud,.pause-button,#race-controls,.race-notice,.race-progress{visibility:hidden!important}' });
    await page.evaluate(({ eye, fov }) => {
      const world = window.__roadster.getWorld();
      world.holdDrawingView();
      world.showStart(false);
      const camera = world.camera;
      camera.position.set(...eye);
      camera.fov = fov;
      const distance = eye[1] / .906308;
      camera.minZ = Math.max(1, distance / 100);
      camera.maxZ = Math.max(1000, distance + 600);
      const target = camera.position.clone();
      target.x -= 422.618;
      target.y -= 906.308;
      target.z += .00001; // Babylon nudges the eye if target.z equals position.z exactly.
      camera.setTarget(target);
    }, { eye, fov });
    await page.waitForTimeout(1000);
    const pose = await page.evaluate(() => {
      const { camera } = window.__roadster.getWorld();
      return [...camera.position.asArray(), camera.fov, ...camera.getForwardRay().direction.asArray()];
    });
    const expected = [...eye, fov, -.422618, -.906308, 0];
    if (!expected.every((v, i) => Math.abs(v - pose[i]) < .0001)) throw Error(`Camera moved: ${pose}`);
    console.log(id, pose);
    await page.locator('#race-canvas').screenshot({ path: output + name + '-web.png', scale: 'css' });
  }
} finally {
  await browser.close();
  await server.close();
}
