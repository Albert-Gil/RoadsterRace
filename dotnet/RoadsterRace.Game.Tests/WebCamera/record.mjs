// Records web-camera.json: the camera that the running web game chooses for every circuit on five touch screens, the course
// points under some touches, and the view after "Draw by sector". CourseFitTests.cs compares the Unity port with it (U3.2.2).
//
// From the repository root (nothing is written into it but the JSON file):
//   $env:NODE_ENV='development'; node node_modules/vite/bin/vite.js build --mode development --outDir <temp> --emptyOutDir
//   node node_modules/vite/bin/vite.js preview --host 127.0.0.1 --port 5199 --strictPort --outDir <temp>
//   node dotnet/RoadsterRace.Game.Tests/WebCamera/record.mjs
import { createRequire } from 'node:module';
import { writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
const { chromium } = createRequire(new URL('../../../package.json', import.meta.url))('playwright');

const circuits = ['coastal-launch', 'orbital-launchyard', 'golden-gate', 'santa-monica', 'la-nights', 'snowy-tahoe', 'capitan-yosemite', 'canyon-south-rim', 'san-diego-fleet', 'lax'];
// Width, height and safe insets (left, right, top, bottom) in CSS pixels.
const screens = [[956, 440, 62, 62, 0, 21], [440, 956, 0, 0, 62, 34], [667, 375, 0, 0, 0, 0], [375, 667, 0, 0, 0, 0], [1366, 1024, 0, 0, 24, 20]];
const TOUCHES = 12;

const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe', args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
const views = [];
for (const [width, height, left, right, top, bottom] of screens) for (const circuit of circuits) {
  const context = await browser.newContext({ viewport: { width, height }, hasTouch: true, isMobile: true, deviceScaleFactor: 1, reducedMotion: 'reduce' });
  const page = await context.newPage(), cdp = await context.newCDPSession(page);
  await cdp.send('Emulation.setSafeAreaInsetsOverride', { insets: { left, right, top, bottom } });
  await page.goto(`http://127.0.0.1:5199/?circuit=${circuit}&sectors=on`, { waitUntil: 'commit' });
  await page.waitForFunction(() => window.__roadster?.getState().phase === 'welcome', null, { timeout: 60000 });
  await page.getByRole('button', { name: 'Time Trial', exact: true }).click();
  await page.getByRole('button', { name: 'Draw racing line', exact: true }).click();
  await page.waitForFunction(() => window.__roadster.getState().phase === 'drawing', null, { timeout: 60000 });
  await page.waitForTimeout(300);
  const row = await page.evaluate(touches => {
    const api = window.__roadster, world = api.getWorld(), track = api.getTrack(), f = world.cameraFrame, v = p => [p.x, p.y, p.z];
    const rect = document.querySelector('#race-canvas').getBoundingClientRect(), space = document.querySelector('#course-space').getBoundingClientRect();
    const hits = []; let previous;
    for (let i = 0; i < track.centerline.length; i += Math.ceil(track.centerline.length / touches)) {
      const c = track.centerline[i], at = api.project({ x: c.x, z: c.z, y: c.y }), x = Math.round(at.x), y = Math.round(at.y), hit = world.groundPoint(x, y, previous);
      hits.push([x, y, ...hit ? [hit.x, hit.z, hit.y ?? null, hit.courseProgress ?? null, hit.sectionId ?? null] : []]);
      if (hit?.courseProgress !== undefined) previous = hit;
    }
    return { space: [space.left - rect.left, rect.right - space.right, space.top - rect.top, rect.bottom - space.bottom],
      away: v(f.away), center: v(f.center), distance: f.distance, position: v(world.camera.position), hits };
  }, TOUCHES);
  const start = page.locator('[data-action="start-sector"]');
  if (await start.count()) {
    await start.click(); await page.waitForTimeout(500);
    row.sector = await page.evaluate(() => { const p = window.__roadster.getWorld().camera.position; return [p.x, p.y, p.z]; });
  }
  views.push({ circuit, screen: [width, height, left, right, top, bottom], ...row });
  console.log(circuit, width, height, row.distance.toFixed(2), row.sector ? 'sector' : '');
  await context.close();
}
await browser.close();
const short = (_, value) => typeof value === 'number' ? Math.round(value * 1e6) / 1e6 : value;
writeFileSync(fileURLToPath(new URL('web-camera.json', import.meta.url)), `[\n${views.map(v => JSON.stringify(v, short)).join(',\n')}\n]\n`);
