import { expect, test, type Page } from '@playwright/test';
import { REAL_SPEED, waitForPhase } from './ui';
import { formatTime } from '../../src/ui/format';

const state = (page: Page) => page.evaluate(() => (window as any).__roadster.getState());
async function ready(page: Page, query = '') {
  await page.goto(`/${query}`);
  await page.waitForFunction(() => Boolean((window as any).__roadster));
  await page.waitForFunction(() => (window as any).__roadster.getGraphics().renderReady);
  await expect(page.getByRole('button', { name: "Time Trial" })).toBeVisible();
}
async function drawLap(page: Page, touch = false) {
  await page.getByRole('button', { name: "Time Trial" }).click(); await page.getByRole('button', { name: 'Draw racing line' }).click();
  // Projection and picking agree immediately, before a render loop refreshes the camera.
  expect(await page.evaluate(() => (window as any).__roadster.getProjectionError())).toBeLessThan(0.01);
  await expect(page.getByRole('button', { name: 'Start again', exact: true })).toBeVisible();
  await page.waitForTimeout(100);
  const points = await page.evaluate(() => {
    const game = (window as any).__roadster, track = game.getTrack();
    const selected = track.centerline.filter((_: unknown, i: number) => i % 2 === 0);
    selected.push(track.centerline[track.centerline.length - 1]);
    return selected.map((p: unknown) => game.project(p)) as { x: number; y: number }[];
  });
  // The instruction panel must never block a section needed to draw a full lap.
  const blocked = await page.evaluate(points => points.filter(p => document.elementFromPoint(p.x, p.y)?.id !== 'race-canvas'), points);
  expect(blocked).toEqual([]);
  if (touch) {
    const cdp = await page.context().newCDPSession(page);
    await cdp.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ ...points[0], id: 1 }] });
    for (const p of points.slice(1)) await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ ...p, id: 1 }] });
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    await cdp.detach();
  } else {
    await page.mouse.move(points[0].x, points[0].y); await page.mouse.down();
    for (const p of points.slice(1)) await page.mouse.move(p.x, p.y);
    await page.mouse.up();
  }
  await expect(page.getByRole('button', { name: 'Race this line' })).toBeVisible();
}

test('mouse drawing reaches a valid preview; theme, redraw and optional artwork fallback work', async ({ page }) => {
  const errors: string[] = []; page.on('pageerror', e => errors.push(e.message));
  await ready(page);
  expect(await page.evaluate(() => (window as any).__roadster.getProjectionError())).toBeLessThan(0.01);
  await drawLap(page);
  const previous = (await state(page)).route;
  await page.keyboard.press('KeyT');
  expect((await state(page)).theme).toBe('graphite'); expect((await state(page)).route).toEqual(previous);
  await page.getByRole('button', { name: 'Redraw', exact: true }).click();
  expect((await state(page)).route).toBeNull();
  await expect(page.getByRole('button', { name: 'Start again', exact: true })).toBeVisible();
  await page.getByRole('button', { name: 'Race setup', exact: true }).click();
  await page.evaluate(() => { document.querySelector<HTMLImageElement>('.brand-mark')!.src = '/missing-optional-logo.svg'; });
  await expect(page.locator('.brand-mark')).toBeHidden(); await expect(page.locator('.brand-name')).toBeVisible();
  expect(errors).toEqual([]);
});

test('early lift is rejected with useful recovery', async ({ page }) => {
  await ready(page); await page.getByRole('button', { name: "Time Trial" }).click(); await page.getByRole('button', { name: 'Draw racing line' }).click(); await page.waitForTimeout(100);
  const p = await page.evaluate(() => (window as any).__roadster.project((window as any).__roadster.getTrack().start));
  await page.mouse.move(p.x, p.y); await page.mouse.down(); await page.mouse.move(p.x + 20, p.y); await page.mouse.up();
  await expect(page.locator('.instruction')).toContainText(/one.*lap/);
  expect((await state(page)).phase).toBe('drawing');
});

test('two-lap race, held thrust, pause/resume, results and retry', async ({ page }) => {
  await ready(page, REAL_SPEED); await page.getByRole('button', { name: "Time Trial" }).click(); await page.getByRole('button', { name: 'Draw racing line' }).click();
  await page.evaluate(() => (window as any).__roadster.usePracticeLine());
  await page.getByRole('button', { name: 'Race this line' }).click();
  await waitForPhase(page, 'racing');
  await page.keyboard.down('Space');
  await page.waitForFunction(() => { const s = (window as any).__roadster.getState().race; return s.thrustCount > 0 && s.time > s.thrustReadyAt + 0.1; });
  expect((await state(page)).race.thrustCount).toBe(1);
  // The race's rendering sample (B28b) survives Pause and Resume.
  await page.evaluate(() => { (window as any).__sample = (window as any).__roadster.getWorld().raceSample; });
  await page.keyboard.up('Space'); await page.keyboard.press('Escape');
  const paused = (await state(page)).race.time; await page.waitForTimeout(300);
  expect((await state(page)).race.time).toBe(paused);
  await page.getByRole('button', { name: 'Resume' }).click();
  await waitForPhase(page, 'racing');
  expect(await page.evaluate(() => (window as any).__roadster.getWorld().raceSample === (window as any).__sample)).toBe(true);
  await page.keyboard.press('Space');
  await page.waitForFunction(() => (window as any).__roadster.getState().race.thrustCount === 2);
  await waitForPhase(page, 'results', 120000);
  const result = await state(page); expect(result.race.lapTimes).toHaveLength(2); expect(result.best).toBe(result.race.finishTime);
  // Time Trial shows the fastest lap as the headline result and both splits.
  await expect(page.locator('.finish-time')).toHaveText(formatTime(Math.min(...result.race.lapTimes)));
  await expect(page.locator('.result-detail span')).toHaveText(result.race.lapTimes.map((lap: number, i: number) => `Lap ${i + 1} ${formatTime(lap)}`));
  await page.screenshot({ path: 'artifacts/race-results.png' });
  // The race's rendering snapshot for Settings (plan B28b) covers the whole race, across the pause. Every foreground
  // racing frame counts, including the slow software-WebGL frames here.
  const local = result.raceGraphics.local;
  expect(local).toMatchObject({ online: false, circuitName: 'Newport Island', cars: 1, lateStart: false, truncated: false });
  expect(local.frames).toBeGreaterThan(10); expect(local.frameP95Ms).toBeGreaterThanOrEqual(local.frameP50Ms);
  expect(local.renderWidth).toBeGreaterThan(0); expect(result.raceGraphics.online).toBeUndefined();
  await page.getByRole('button', { name: 'Restart' }).click();
  const retry = await state(page); expect(retry.phase).toBe('countdown'); expect(retry.race.time).toBe(0); expect(retry.race.thrustCount).toBe(0); expect(retry.route).toEqual(result.route);
});

test('Restart from Pause starts a fresh rendering sample', async ({ page }) => {
  await ready(page); await page.getByRole('button', { name: "Time Trial" }).click(); await page.getByRole('button', { name: 'Draw racing line' }).click();
  await page.evaluate(() => (window as any).__roadster.usePracticeLine());
  await page.getByRole('button', { name: 'Race this line' }).click();
  await waitForPhase(page, 'racing');
  const racingFrames = () => page.evaluate(() => ((window as any).__roadster.getWorld().raceSample?.racing?.length ?? -1) as number);
  await expect.poll(racingFrames, { timeout: 60000 }).toBeGreaterThan(8);
  const first = await racingFrames();
  await page.evaluate(() => { (window as any).__sample = (window as any).__roadster.getWorld().raceSample; });
  await page.keyboard.press('Escape');
  await page.getByRole('button', { name: 'Restart race' }).click();
  // The restarted attempt has its own sample, which holds none of the abandoned attempt's frames.
  expect(await page.evaluate(() => (window as any).__roadster.getWorld().raceSample !== (window as any).__sample)).toBe(true);
  expect(await racingFrames()).toBeLessThan(first);
  expect(await page.evaluate(() => (window as any).__roadster.getWorld().raceSample.counts.other)).toBe(0);
});

test('a foreground stall that makes the race pause itself still counts as a slow racing frame', async ({ page }) => {
  await ready(page); await page.getByRole('button', { name: "Time Trial" }).click(); await page.getByRole('button', { name: 'Draw racing line' }).click();
  await page.evaluate(() => (window as any).__roadster.usePracticeLine());
  await page.getByRole('button', { name: 'Race this line' }).click();
  await waitForPhase(page, 'racing');
  const sample = () => page.evaluate(() => { const s = (window as any).__roadster.getWorld().raceSample; return { total: s.total as number, slow: s.slow as number, max: Math.max(0, ...s.racing) as number }; });
  await expect.poll(async () => (await sample()).total, { timeout: 60000 }).toBeGreaterThan(3);
  // Block the page for 1.2 s: the next frame is late, the game pauses itself (render-delay), and that interval
  // belongs to the racing frame that began it.
  await page.evaluate(() => { const until = performance.now() + 1200; while (performance.now() < until) { /* stall */ } });
  await expect.poll(async () => (await state(page)).pauseReason, { timeout: 20000 }).toBe('render-delay');
  expect((await state(page)).phase).toBe('paused');
  const after = await sample();
  expect(after.max).toBeGreaterThanOrEqual(1100); expect(after.slow).toBeGreaterThanOrEqual(1);
});

test('frames that begin while scene data is loading are counted as loading, not race frames', async ({ page }) => {
  await ready(page); await page.getByRole('button', { name: "Time Trial" }).click(); await page.getByRole('button', { name: 'Draw racing line' }).click();
  await page.evaluate(() => (window as any).__roadster.usePracticeLine());
  await page.getByRole('button', { name: 'Race this line' }).click();
  await waitForPhase(page, 'racing');
  const counts = () => page.evaluate(() => { const s = (window as any).__roadster.getWorld().raceSample; return { loading: s.counts.loading as number, total: s.total as number }; });
  await expect.poll(async () => (await counts()).total, { timeout: 60000 }).toBeGreaterThan(3);
  const before = await counts();
  // Babylon's own pending-data hook, as an asset load would use it, held for a few frames.
  await page.evaluate(() => { const w = window as any; w.__pending = {}; w.__roadster.getWorld().scene.addPendingData(w.__pending); });
  await expect.poll(async () => (await counts()).loading, { timeout: 20000 }).toBeGreaterThan(before.loading);
  await page.evaluate(() => { const w = window as any; w.__roadster.getWorld().scene.removePendingData(w.__pending); });
  const during = await counts();
  await expect.poll(async () => (await counts()).total, { timeout: 20000 }).toBeGreaterThan(during.total);
});

test('saved race readings reload with their capture time; an incomplete one is skipped without breaking the game', async ({ page }) => {
  await ready(page);
  const valid = { online: true, frames: 2400, totalFrames: 2400, truncated: false, frameP50Ms: 17, frameP95Ms: 30, slowFrames: 0, countdownFrames: 180, otherFrames: 0, hiddenIntervals: 0,
    loadingIntervals: 0, coveredFrames: 0, coveredMs: 0, lateStart: false, lateVisible: false, resized: false, sessionStartLevel: 'medium', levelAtStart: 'medium', level: 'medium',
    changesBefore: [], changesDuring: [], stepDownPending: false, scale: 1.5, renderWidth: 1266, renderHeight: 585, cssWidth: 844, cssHeight: 390, devicePixelRatio: 3,
    circuitName: 'Newport Island', cars: 2, choice: 'auto', renderer: 'webgl2', at: '2026-11-29T14:05:00.000Z' };
  // The local slot passes a shallow check (arrays and a tier) but lacks the rest.
  await page.evaluate(v => localStorage.setItem('roadster-race-graphics-v3', JSON.stringify({ online: v, local: { online: false, changesBefore: [], changesDuring: [], level: 'low' } })), valid);
  await ready(page);
  expect((await state(page)).phase).toBe('welcome');
  await page.getByRole('button', { name: 'Settings', exact: true }).click();
  await expect(page.locator('#settings .race-graphics[data-race="online"]')).toContainText(/Last online race \(recorded \d{1,2} \w{3} \d{2}:\d{2}\) · Newport Island, 2 cars/);
  await expect(page.locator('#settings .race-graphics[data-race="local"]')).toHaveCount(0);
  // Unreadable storage is ignored too.
  await page.evaluate(() => localStorage.setItem('roadster-race-graphics-v3', '{not json'));
  await ready(page);
  expect((await state(page)).phase).toBe('welcome');
});

test('landscape touch drawing works at a phone viewport and high pixel density', async ({ browser }) => {
  const context = await browser.newContext({ viewport: { width: 844, height: 390 }, deviceScaleFactor: 3, isMobile: true, hasTouch: true });
  const page = await context.newPage(); await ready(page);
  expect(await page.evaluate(() => (window as any).__roadster.getProjectionError())).toBeLessThan(0.01);
  await drawLap(page, true);
  await page.screenshot({ path: 'artifacts/phone-preview.png' });
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
  expect(await page.evaluate(() => document.documentElement.scrollHeight <= innerHeight + 1)).toBe(true);
  await context.close();
});

test('four real browser touch pointers survive 50 overlapping cycles and cancellation', async ({ page }) => {
  await ready(page); await page.getByRole('button', { name: 'Settings', exact: true }).click(); await page.getByRole('button', { name: 'Touch test' }).click();
  const points = await page.locator('.diagnostic-pad').evaluateAll(pads => pads.map((pad, i) => { const r = pad.getBoundingClientRect(); return { x: r.x + r.width / 2, y: r.y + r.height / 2, id: i + 1 }; }));
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 10 });
  for (let cycle = 0; cycle < 50; cycle++) {
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: points });
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: points.map((p, i) => cycle === 25 ? { ...points[3 - i], id: p.id } : { ...p, x: p.x + 4 }) });
    await cdp.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
  }
  let inputs = (await state(page)).inputs;
  expect(inputs.activations).toEqual([50, 50, 50, 50]); expect(inputs.active).toEqual([0, 0, 0, 0]);
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: points });
  await cdp.send('Input.dispatchTouchEvent', { type: 'touchCancel', touchPoints: [] });
  inputs = (await state(page)).inputs; expect(inputs.active).toEqual([0, 0, 0, 0]); expect(inputs.cancellations).toEqual([1, 1, 1, 1]);
  await page.screenshot({ path: 'artifacts/touch-diagnostics.png' }); await cdp.detach();
});

test('both presentation presets load, change type and assets, and preserve geometry', async ({ page }) => {
  await ready(page); const initial = await page.evaluate(() => ({ title: document.title, logo: document.querySelector<HTMLImageElement>('.brand-mark')!.src, font: getComputedStyle(document.querySelector('h1')!).fontFamily, track: (window as any).__roadster.getTrack() }));
  await page.screenshot({ path: 'artifacts/coastal-day.png' });
  await ready(page, '?theme=graphite');
  const alternate = await page.evaluate(() => ({ title: document.title, logo: document.querySelector<HTMLImageElement>('.brand-mark')!.src, font: getComputedStyle(document.querySelector('h1')!).fontFamily, track: (window as any).__roadster.getTrack() }));
  expect(alternate.logo).not.toBe(initial.logo); expect(alternate.font).not.toBe(initial.font); expect(alternate.title).not.toBe(initial.title); expect(alternate.track).toEqual(initial.track);
  await page.screenshot({ path: 'artifacts/graphite.png' });
});
