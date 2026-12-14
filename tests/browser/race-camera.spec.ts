import { expect, test, type Page } from '@playwright/test';

// CAM-05.2: the dynamic race camera (docs/plans/pending/race-camera-zoom.md). Automated browsers default to the whole
// course, so each test stores its choice first.
const choose = (page: Page, camera: 'follow' | 'course') => page.addInitScript(c => localStorage.setItem('roadster.raceCamera', c), camera);
const state = (page: Page) => page.evaluate(() => (window as any).__roadster.getState());
const active = (page: Page) => page.evaluate(() => (window as any).__roadster.getWorld().raceCameraActive as boolean);
async function inView(page: Page, count: number) {
  return page.evaluate(n => {
    const api = (window as any).__roadster, rect = document.querySelector('#race-canvas')!.getBoundingClientRect();
    return api.getState().renderedPlayers.slice(0, n).every((p: { x: number; y: number; z: number }) => {
      const s = api.project(p); return s.x >= rect.left && s.x <= rect.right && s.y >= rect.top && s.y <= rect.bottom;
    });
  }, count);
}
async function timeTrial(page: Page) {
  await page.goto('/'); await page.getByRole('button', { name: 'Time Trial', exact: true }).click();
  await page.getByRole('button', { name: '1 lap', exact: true }).click(); await page.getByRole('button', { name: 'Draw racing line', exact: true }).click();
  await page.evaluate(() => (window as any).__roadster.usePracticeLine()); await page.getByRole('button', { name: 'Race this line', exact: true }).click();
  await page.waitForFunction(() => (window as any).__roadster.getState().phase === 'racing', null, { timeout: 30000 });
}

test('Follow: one player is followed with the car in view; + and − zoom and are remembered', async ({ page }) => {
  await choose(page, 'follow'); await timeTrial(page);
  await page.waitForFunction(() => (window as any).__roadster.getState().race.time > 3);
  expect(await active(page)).toBe(true);
  for (let i = 0; i < 5; i++) { expect(await inView(page, 1)).toBe(true); await page.waitForTimeout(400); }
  const before = Number(await page.evaluate(() => localStorage.getItem('roadster.raceZoomFactor') ?? '1'));
  await page.keyboard.press('Equal');
  const after = Number(await page.evaluate(() => localStorage.getItem('roadster.raceZoomFactor')));
  expect(after).toBeLessThan(before);
  await page.keyboard.press('Minus'); await page.keyboard.press('Minus');
  expect(Number(await page.evaluate(() => localStorage.getItem('roadster.raceZoomFactor')))).toBeGreaterThan(after);
});

test('Shared device: every racing car stays in view', async ({ page }) => {
  await choose(page, 'follow');
  await page.goto('/'); await page.getByRole('button', { name: 'Multiplayer', exact: true }).click();
  await page.getByRole('button', { name: '2 players', exact: true }).click(); await page.getByRole('button', { name: '1 lap', exact: true }).click();
  await page.getByRole('button', { name: 'Plan your lines', exact: true }).click();
  for (let i = 0; i < 2; i++) {
    if (i) await page.getByRole('button', { name: `I'm Player ${i + 1}`, exact: true }).click();
    await page.evaluate(() => (window as any).__roadster.usePracticeLine()); await page.getByRole('button', { name: 'Lock in my line', exact: true }).click();
  }
  for (const key of ['KeyA', 'KeyL']) await page.keyboard.press(key);
  await page.waitForFunction(() => (window as any).__roadster.getState().phase === 'racing', null, { timeout: 30000 });
  await page.waitForFunction(() => (window as any).__roadster.getState().race.time > 3);
  expect(await active(page)).toBe(true);
  for (let i = 0; i < 5; i++) { expect(await inView(page, 2)).toBe(true); await page.waitForTimeout(400); }
});

test('Whole course keeps the fixed camera while racing', async ({ page }) => {
  await choose(page, 'course'); await timeTrial(page);
  await page.waitForFunction(() => (window as any).__roadster.getState().race.time > 2);
  expect(await active(page)).toBe(false);
  expect((await state(page)).phase).toBe('racing');
});
