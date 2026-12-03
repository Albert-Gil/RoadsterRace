import { expect, test, type Page } from '@playwright/test';
import { PREFERENCES_KEY } from '../../src/presentation/race-settings';
import { waitForPhase } from '../browser/ui';
import { draw } from './draw';
import { leaveDuel, pickLaps, setDriver } from './pick';

// B19 4.2–4.4: track intro (skippable), waiting screen with time left, podium, the shared transition, and leaving
// during the intro. Phone portrait (host) and landscape (guest) shots go to B19_SHOTS for review.
const shots = process.env.B19_SHOTS ?? (process.env.CI ? undefined : 'test-results/b19');
const capture = async (page: Page, file: string) => {
  if (shots) await page.screenshot({ path: `${shots}/${file}`, animations: 'disabled', timeout: 15_000 });
};
const slow = (page: Page) => page.addInitScript(() => {
  const timer = window.setInterval(() => { const engine = (window as any).__roadster?.getWorld()?.engine; if (engine) { engine.maxFPS = 10; window.clearInterval(timer); } }, 100);
});
async function expectLobby(page: Page) {
  await expect(page.getByRole('dialog').getByRole('heading', { name: 'Private room', exact: true }))
    .toBeVisible({ timeout: 30_000 }).catch(async error => {
      const notices = await page.locator('.paddock-status, .duel-updating').allTextContents().catch(() => []);
      throw new Error(`The private lobby did not open. ${notices.join(' ').trim()}`, { cause: error });
    });
}

async function closeRoom(pages: Page[]) {
  await Promise.allSettled(pages.map(async page => {
    try { await leaveDuel(page); }
    finally { await page.context().close(); }
  }));
}

async function room(browser: import('@playwright/test').Browser, { holdGuest = false, guestSectors = false } = {}) {
  const contexts = await Promise.all([{ width: 390, height: 844 }, { width: 844, height: 390 }].map(viewport => browser.newContext({ viewport, deviceScaleFactor: process.env.CI ? 1 : 2, hasTouch: true })));
  await Promise.all(contexts.map(slow));
  const [host, guest] = await Promise.all(contexts.map(c => c.newPage())), errors: string[] = [];
  [host, guest].forEach(p => p.on('pageerror', e => errors.push(e.message)));
  try {
    await host.goto('/'); await host.getByRole('button', { name: 'Multiplayer' }).click(); await host.getByRole('button', { name: 'Private Race' }).click();
    await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room' }).click();
    await expectLobby(host);
    await setDriver(host, 'Host', 'glacier');
    if (guestSectors) await guest.addInitScript(key => {
      localStorage.setItem(key, JSON.stringify({ version: 1, drawingMode: 'sectors' }));
    }, PREFERENCES_KEY);
    await guest.goto(host.url(), { waitUntil: 'domcontentloaded' }); await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    await expectLobby(guest);
    await setDriver(guest, 'Guest', 'crimson');
    await expect(host.getByRole('dialog')).toContainText('2 of', { timeout: 60000 });
    if (holdGuest) await guest.evaluate(() => {
      const duel = (window as any).__roadsterDuel;
      const sceneReady = duel.hooks.sceneReady;
      duel.hooks.sceneReady = () => duel.view.phase !== 'preparing' && sceneReady();
    });
    await host.getByRole('button', { name: 'Start drawing' }).click();
    return { host, guest, errors };
  } catch (error) {
    await closeRoom([host, guest]);
    throw error;
  }
}

test('B19: intro, waiting with time left, podium; transitions honour reduced motion', async ({ browser }) => {
  test.setTimeout(600_000);
  const { host, guest, errors } = await room(browser, { guestSectors: true });
  try {
    await Promise.all([host, guest].map(async p => {
      const d = p.getByRole('dialog');
      await expect(d.getByRole('heading', { name: 'Newport Island' })).toBeVisible({ timeout: 15000 });
      await expect(d.getByRole('button', { name: 'Skip' })).toBeVisible(); await expect(d.locator('.paddock-time')).toHaveText(/^\d+ s left$/);
      await expect(p.locator('.duel-deadline')).toBeHidden();
    }));
    await Promise.all([capture(host, 'intro-portrait.png'), capture(guest, 'intro-landscape.png')]);
    await host.getByRole('button', { name: 'Skip' }).click();
    await Promise.all([host, guest].map(async (page, seat) => {
      const guide = page.locator('.private-planning-guide');
      const timer = guide.getByRole('timer', { name: 'Drawing time left' });
      const hint = guide.locator('.planning-note');
      await expect(timer.locator('strong')).toHaveText(/^\d+ s$/);
      await expect(timer).toHaveAttribute('aria-live', 'off');
      await expect(hint).toContainText(seat === 0 ? 'Draw a lap from the start line.' : 'Circuit overview');
      const [clock, note] = await Promise.all([timer.boundingBox(), hint.boundingBox()]);
      expect(clock!.x + clock!.width).toBeLessThanOrEqual(note!.x);
      expect(note!.x + note!.width).toBeLessThanOrEqual(page.viewportSize()!.width);
    }));
    await guest.getByRole('button', { name: 'Draw whole circuit' }).click();
    await expect(guest.getByRole('timer', { name: 'Drawing time left' }).locator('strong')).toHaveText(/^\d+ s$/);
    await draw(host, true);
    const wait = host.getByRole('dialog');
    await expect(wait.getByRole('heading', { name: 'Waiting for lines' })).toBeVisible({ timeout: 20000 });
    await expect(wait.locator('.paddock-time')).toHaveText(/^\d+ s left$/);
    await capture(host, 'waiting-portrait.png');
    await draw(guest, true); // the guest's intro ends by itself after 2 s
    await Promise.all([host, guest].map(p => waitForPhase(p, 'racing', 60000)));
    for (const p of [host, guest]) await expect(p.getByRole('dialog').getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 240000 });
    await expect(host.locator('.podium .podium-step')).toHaveCount(2);
    await Promise.all([capture(host, 'podium-portrait.png'), capture(guest, 'podium-landscape.png')]);
    // 4.4: the panel animates on a screen change; with reduced motion it never does.
    await guest.emulateMedia({ reducedMotion: 'reduce' });
    await guest.getByRole('button', { name: 'Restart' }).click();
    await host.getByRole('button', { name: 'Back to lobby' }).click();
    await expect(guest.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 20000 });
    expect(await guest.locator('.screen-enter').count()).toBe(0);
    expect(errors).toEqual([]);
  } finally { await closeRoom([host, guest]); }
});

test('B34.2 fewer than two ready drivers return to the lobby when preparation expires', async ({ browser }) => {
  const { host, guest, errors } = await room(browser, { holdGuest: true });
  try {
    await expect(guest.getByRole('dialog').getByRole('heading', { name: 'Loading circuit' })).toBeVisible();
    for (const page of [host, guest]) {
      await expectLobby(page);
      await expect(page.getByRole('dialog')).toContainText('At least two drivers must be ready.');
      await expect(page.locator('.duel-deadline')).toHaveCount(0);
    }
    expect(errors).toEqual([]);
  } finally { await closeRoom([host, guest]); }
});

test('B19: a guest who leaves during the intro returns home; the host is back in the room', async ({ browser }) => {
  test.setTimeout(300_000);
  const { host, guest, errors } = await room(browser);
  try {
    await expect(guest.getByRole('dialog').getByRole('button', { name: 'Skip' })).toBeVisible({ timeout: 15000 });
    await guest.getByRole('dialog').getByRole('button', { name: 'Home' }).click();
    await expect(guest.getByRole('dialog')).toHaveCount(0, { timeout: 15000 });
    await expect(guest.locator('.duel-deadline')).toHaveCount(0); // no room timer on the home screen
    await expect(host.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 30000 });
    expect(errors).toEqual([]);
  } finally { await closeRoom([host, guest]); }
});

test('B19 review 1: a server update during the intro keeps its notice; no intro, counter or upload acts afterwards', async ({ browser }) => {
  test.setTimeout(300_000);
  const { host, guest, errors } = await room(browser);
  try {
    await expect(host.getByRole('dialog').getByRole('button', { name: 'Skip' })).toBeVisible({ timeout: 15000 });
    await host.evaluate(() => (window as any).__roadsterDuel.room.send('test-update-close'));
    for (const p of [host, guest]) await expect(p.getByRole('dialog')).toContainText('restarting for an update', { timeout: 15000 });
    await host.waitForTimeout(2500); // past the intro's 2 s timer
    for (const p of [host, guest]) {
      await expect(p.getByRole('dialog')).toContainText('restarting for an update');
      await expect(p.locator('.duel-deadline')).toHaveCount(0);
    }
    expect(errors).toEqual([]);
  } finally { await closeRoom([host, guest]); }
});
