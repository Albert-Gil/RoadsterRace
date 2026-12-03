import { expect, test, type Page } from '@playwright/test';
import { checkRoomCode } from '../../src/duels/codes';
import { REAL_SPEED, waitForPhase } from '../browser/ui';
import { draw } from './draw';
import { circuitCard } from './pick';

// Weekend Cup (plan step 6.3) against the test room server's in-memory cup storage (CUP_MEMORY=1): create and
// share, a counted run whose time the server computes, joining from the link, watching only after your own run,
// and standings for both drivers.
const softwareGraphics = process.env.WEBGL_BACKEND !== 'd3d11';
async function player(browser: import('@playwright/test').Browser) {
  const context = await browser.newContext({ viewport: softwareGraphics ? { width: 640, height: 440 } : { width: 800, height: 600 }, deviceScaleFactor: softwareGraphics ? 0.5 : 1 });
  if (softwareGraphics) await context.addInitScript(() => {
    const timer = window.setInterval(() => { const engine = (window as any).__roadster?.getWorld()?.engine; if (engine) { engine.maxFPS = 10; window.clearInterval(timer); } }, 100);
  });
  return context.newPage();
}
async function countedRun(page: Page, circuitName: string, failFirstLock = false) {
  if (failFirstLock) {
    let rejected = false;
    await page.route('**/cup/*/start', async request => {
      if (rejected || request.request().method() !== 'POST') return request.fallback();
      rejected = true;
      // Hold the request across a timer tick, then fail before the drawing deadline.
      await new Promise(resolve => setTimeout(resolve, 500));
      await request.abort();
    });
  }
  const dialog = page.getByRole('dialog');
  await dialog.getByRole('button', { name: `Race ${circuitName} (counts)` }).click();
  await expect(dialog.getByRole('heading', { name: `${circuitName}: counted run` })).toBeVisible();
  await dialog.getByRole('button', { name: 'Draw my line' }).click();
  await draw(page, false, undefined, { allowCupTimedStart: !failFirstLock });
  if (failFirstLock) {
    await expect(page.locator('#panel')).toContainText('The cup server could not be reached.');
    await expect(page.locator('.cup-draw-timer')).toBeVisible();
    await page.locator('[data-action=confirm]').click({ timeout: 10000 });
  }
  await waitForPhase(page, 'racing', 30000);
  // A locked counted run cannot restart.
  await page.keyboard.press('Escape');
  await waitForPhase(page, 'paused', 5000);
  await expect(page.locator('[data-action=retry]')).toHaveCount(0);
  await expect(page.locator('[data-action=redraw-all]')).toHaveCount(0);
  await page.locator('[data-action=resume]').click();
  await expect(page.getByRole('dialog').getByRole('status')).toContainText(`Counted time on ${circuitName}:`, { timeout: 200000 });
}

test('a Weekend Cup: create, counted runs timed by the server, join from the link, watch after your own run', async ({ browser }) => {
  test.setTimeout(480_000);
  const host = await player(browser), guest = await player(browser);
  try {
    // Keep the real fixed-step timing while a stalled software frame catches up.
    await host.goto('/' + REAL_SPEED); await host.getByRole('button', { name: 'Multiplayer' }).click();
    await host.getByRole('button', { name: 'Speed Cup' }).click();
    const dialog = host.getByRole('dialog');
    await dialog.getByLabel('Driver name', { exact: true }).fill('Harbor Racer');
    await dialog.getByLabel('Cup name').fill('Test Cup');
    // Three cards in race order: Newport Island and Launchsite are picked by default; swap Launchsite for Santa Monica.
    await expect(dialog.getByRole('group', { name: 'Laps', exact: true }).getByRole('button', { name: '2 laps' })).toHaveAttribute('aria-pressed', 'true');
    await dialog.getByRole('group', { name: 'Laps', exact: true }).getByRole('button', { name: '1 lap', exact: true }).click();
    await circuitCard(host, 'orbital-launchyard', 'Cup circuits').click();
    await expect(circuitCard(host, 'orbital-launchyard', 'Cup circuits')).toHaveAttribute('aria-pressed', 'false');
    await circuitCard(host, 'santa-monica', 'Cup circuits').click();
    await expect(dialog.locator('.setup-footer .setup-summary')).toContainText('3 of 3 circuits · 1 lap');
    // Leave time for real pointer input and the intercepted lock on software-rendered CI.
    await dialog.getByRole('group', { name: 'Drawing time', exact: true }).getByRole('button', { name: '60 s' }).click();
    await dialog.getByRole('button', { name: 'Create cup' }).click();
    await expect(dialog.getByRole('heading', { name: 'Test Cup' })).toBeVisible({ timeout: 30000 });
    const link = host.url();
    expect(checkRoomCode(new URL(link).searchParams.get('cup') ?? '').ok).toBe(true);
    await countedRun(host, 'Newport Island', true);
    await expect(dialog.locator('[data-circuit="coastal-launch"] .cup-circuit-status')).toContainText('Your counted time:');
    await expect(dialog.getByRole('button', { name: 'Race Newport Island (counts)' })).toHaveCount(0);
    const hostTime = Number((await dialog.locator('[data-circuit="coastal-launch"] .cup-circuit-status').textContent())!.match(/([\d.]+) s/)![1]);
    expect(hostTime).toBeGreaterThan(5);

    // Retain the same clock for the guest's counted run and replay.
    expect(new URL(link).searchParams.get('simRate')).toBe('1');
    await guest.goto(link);
    const guestDialog = guest.getByRole('dialog');
    await expect(guestDialog.getByRole('heading', { name: 'Test Cup' })).toBeVisible({ timeout: 60000 });
    await guestDialog.getByLabel('Driver name', { exact: true }).fill('Guest 1');
    await guestDialog.getByRole('button', { name: 'Join cup' }).click();
    // No watching before your own counted run on that circuit.
    await expect(guestDialog.getByRole('button', { name: 'Watch Harbor Racer' })).toHaveCount(0);
    await countedRun(guest, 'Newport Island');
    const table = guestDialog.getByRole('table', { name: 'Standings' });
    await expect(table.locator('tbody tr')).toHaveCount(2);
    await expect(table).toContainText('Harbor Racer');
    await expect(table).toContainText('Guest 1');
    await guestDialog.getByRole('button', { name: 'Watch Harbor Racer' }).click();
    await waitForPhase(guest, 'racing', 30000);
    await waitForPhase(guest, 'results', 200000);
    // The replay finishes in the time the cup recorded for that run.
    await expect(guest.locator('#panel')).toContainText(`${hostTime.toFixed(2)} s`);
    await guest.locator('[data-action=cup-back]').click();
    await expect(guestDialog.getByRole('heading', { name: 'Test Cup' })).toBeVisible({ timeout: 30000 });
  } finally {
    await Promise.allSettled([host.context().close(), guest.context().close()]);
  }
});
