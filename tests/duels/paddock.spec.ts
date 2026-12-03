import { expect, test, type Browser, type Page } from '@playwright/test';
import { waitForPhase } from '../browser/ui';
import { draw } from './draw';
import { circuitCard, pickCircuit, pickLaps, setDriver } from './pick';

// The Private Races paddock (src/duels/paddock.ts): in-place updates, covered rendering, a device that is
// still loading its circuit, and leaving while a room is being reached.
const softwareGraphics = process.env.WEBGL_BACKEND !== 'd3d11';
async function player(browser: Browser) {
  const context = await browser.newContext({ viewport: softwareGraphics ? { width: 640, height: 440 } : { width: 800, height: 600 }, deviceScaleFactor: softwareGraphics ? 0.5 : 1 });
  if (softwareGraphics) await context.addInitScript(() => {
    const timer = window.setInterval(() => { const engine = (window as any).__roadster?.getWorld()?.engine; if (engine) { engine.maxFPS = 10; window.clearInterval(timer); } }, 100);
  });
  return context.newPage();
}
async function createRoom(host: Page, name = 'Harbor Racer', laps = 1) {
  await host.goto('/'); await host.getByRole('button', { name: 'Multiplayer' }).click();
  await host.getByRole('button', { name: 'Private Race' }).click();
  // New rooms default to 2 laps (as on Race Setup); other specs pick 1 to stay short.
  if (laps === 2) await expect(host.getByRole('dialog').getByRole('group', { name: 'Race distance', exact: true }).getByRole('button', { name: '2 laps' })).toHaveAttribute('aria-pressed', 'true');
  else await pickLaps(host, laps);
  await host.getByRole('button', { name: 'Create room' }).click();
  await setDriver(host, name);
  await expect(host.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 });
}
async function join(guest: Page, invite: string, name = 'Guest 1') {
  await guest.goto(invite, { waitUntil: 'domcontentloaded' });
  await guest.getByRole('button', { name: 'Join room', exact: true }).click();
  await setDriver(guest, name);
  await expect(guest.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 60000 });
}
/** Leaves through Home (releasing the seat at once, so the next test finds room on the server), then closes. */
async function leave(...pages: Page[]) {
  await Promise.allSettled(pages.map(async page => {
    const home = page.getByRole('dialog').getByRole('button', { name: 'Home', exact: true });
    if (await home.isVisible().catch(() => false)) await home.click({ timeout: 3000 }).catch(() => {});
    else await page.evaluate(() => (window as any).__roadsterDuel?.leave()).catch(() => {});
    await page.context().close();
  }));
}
const renderId = (page: Page) => page.evaluate(() => (window as any).__roadster.getWorld().scene.getRenderId() as number);

test('the paddock updates in place: a focused circuit picker and existing cards survive a driver joining', async ({ browser }) => {
  test.setTimeout(240_000);
  const host = await player(browser), guest = await player(browser);
  try {
    await createRoom(host, 'Harbor Racer', 2);
    const dialog = host.getByRole('dialog');
    await expect(dialog.locator('.paddock-line')).toHaveText('Newport Island · 2 laps');
    await expect(dialog.locator('.seat-card:not(.seat-open)')).toHaveCount(1);
    await expect(dialog.locator('.seat-open')).toHaveCount(3);
    await expect(dialog.getByRole('progressbar', { name: '1 of 4 seats filled' })).toBeVisible();
    await circuitCard(host, 'coastal-launch').focus();
    await host.evaluate(() => { (document.querySelector('.seat-card:not(.seat-open)') as any).__kept = true; });
    // The scene is fully covered: it is not drawn while the paddock is open.
    const before = await renderId(host); await host.waitForTimeout(800);
    expect(await renderId(host)).toBe(before);
    await join(guest, host.url());
    await expect(dialog.locator('.seat-card:not(.seat-open)')).toHaveCount(2, { timeout: 30000 });
    await expect(dialog.locator('.seat-open')).toHaveCount(2);
    await expect(dialog.getByRole('progressbar', { name: '2 of 4 seats filled' })).toBeVisible();
    expect(await host.evaluate(() => document.activeElement?.getAttribute('aria-label'))).toBe('Newport Island circuit');
    expect(await host.evaluate(() => (document.querySelector('.seat-card:not(.seat-open)') as any).__kept)).toBe(true);
    await expect(dialog.locator('.seat-card').nth(1)).toContainText('Guest 1');
    await expect(dialog.getByRole('button', { name: 'Start drawing' })).toBeEnabled();
    await expect(guest.getByRole('dialog').getByRole('button', { name: 'Start drawing' })).toHaveCount(0);
    await expect(guest.getByRole('dialog').getByRole('group', { name: 'Circuit', exact: true })).toHaveCount(0);
    // Guests see the host's choice, read-only.
    await expect(guest.getByRole('dialog').getByRole('group', { name: 'Room circuit', exact: true }).getByRole('button')).toBeDisabled();
  } finally { await leave(host, guest); }
});

test('a device still loading its circuit shows Loading circuit, then joins the race where it is and keeps its seat', async ({ browser }) => {
  test.setTimeout(540_000);
  const host = await player(browser), guest = await player(browser);
  try {
    await createRoom(host);
    const invite = new URL(host.url()); invite.searchParams.set('duelSceneDelay', '7000');
    await join(guest, invite.href);
    await guest.emulateMedia({ reducedMotion: 'reduce' });
    const trackReveals = (page: typeof host) => page.evaluate(() => {
      const dialog = document.querySelector<HTMLDialogElement>('.duel-dialog.paddock')!;
      const tint = document.querySelector<HTMLElement>('.paddock-reveal')!;
      const duel = (window as any).__roadsterDuel;
      const events: { phase: string; animation: boolean; pointerEvents: string; covered: boolean }[] = [];
      (window as any).__testReveals = events;
      new MutationObserver(() => {
        if (dialog.open) return;
        events.push({ phase: duel.view.phase, animation: tint.getAnimations().length > 0,
          pointerEvents: getComputedStyle(tint).pointerEvents, covered: duel.covering });
      }).observe(dialog, { attributes: true, attributeFilter: ['open'] });
    });
    await Promise.all([host, guest].map(trackReveals));
    await host.getByRole('button', { name: 'Start drawing' }).click();
    await Promise.all([draw(host, false), draw(guest, true)]);
    const loading = guest.getByRole('dialog').getByRole('heading', { name: 'Loading circuit' });
    await expect(loading).toBeVisible({ timeout: 15000 });
    await expect(guest.getByRole('dialog').locator('.seat-card')).toHaveCount(2);
    // Revealed once ready, straight into the race the room is already running (no replayed start).
    await expect(loading).toBeHidden({ timeout: 20000 });
    await expect(guest.getByRole('dialog')).toHaveCount(0, { timeout: 5000 });
    await waitForPhase(guest, 'racing', 5000);
    await expect(guest.locator('.countdown')).toBeHidden();
    const reveals = (page: typeof host) => page.evaluate(() => (window as any).__testReveals);
    expect(await reveals(host)).toContainEqual({ phase: 'drawing', animation: true, pointerEvents: 'none', covered: false });
    expect(await reveals(guest)).toEqual(expect.arrayContaining([
      { phase: 'drawing', animation: false, pointerEvents: 'none', covered: false },
      { phase: 'racing', animation: false, pointerEvents: 'none', covered: false },
    ]));
    await guest.locator('.pause-button').click();
    const menu = guest.getByRole('dialog', { name: 'Race menu' });
    await expect(menu.getByRole('button', { name: 'Resume' })).toBeFocused();
    await expect(menu.getByRole('button', { name: 'Home', exact: true })).toBeVisible();
    const tick = () => guest.evaluate(() => (window as any).__roadsterDuel.latest.tick as number);
    const openedAt = await tick();
    await expect.poll(tick).toBeGreaterThan(openedAt);
    await guest.keyboard.press('Escape');
    await expect(menu).toBeHidden();
    // The scene draws again once the menu is gone (polled: software WebGL frames can take seconds on CI).
    const racing = await renderId(guest);
    await expect.poll(() => renderId(guest), { timeout: 20000 }).toBeGreaterThan(racing);
    for (const page of [host, guest]) {
      const d = page.getByRole('dialog');
      const score = d.getByRole('heading', { name: 'Race results' });
      await expect(score).toBeVisible({ timeout: 200000 });
      await expect(score).toBeFocused();
      await expect(d.locator('.seat-result')).toHaveCount(2);
    }
    // The guest's first race was hidden behind Loading circuit for its countdown and first seconds: that time is
    // counted as covered, its first visible frame is flagged as after the start, and none of it is a race frame.
    const first = await guest.evaluate(() => (window as any).__roadster.getState().raceGraphics.online);
    expect(first).toMatchObject({ online: true, lateStart: false, lateVisible: true });
    expect(first.coveredFrames).toBeGreaterThan(0); expect(first.coveredMs).toBeGreaterThan(3000);
    if (first.frameP95Ms !== null) expect(first.frameP95Ms).toBeLessThan(3000);
    // Results: the host can return everyone to the lobby. All players can vote to restart.
    const hostActions = host.getByRole('dialog').locator('.paddock-actions');
    await expect(hostActions.getByRole('button', { name: 'Back to lobby' })).toHaveClass(/primary-button/);
    await expect(hostActions.getByRole('button', { name: 'Restart', exact: true })).not.toHaveClass(/primary-button/);
    await expect(guest.getByRole('dialog').getByRole('button', { name: 'Back to lobby' })).toHaveCount(0);
    await expect(guest.getByRole('dialog').getByRole('button', { name: 'Restart', exact: true })).toHaveClass(/primary-button/);
    const before = new URL(host.url());
    await hostActions.getByRole('button', { name: 'Back to lobby' }).click();
    for (const page of [host, guest]) await expect(page.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 20000 });
    await expect(host.getByRole('button', { name: 'Start drawing' })).toBeEnabled();
    await expect(guest.getByRole('dialog')).toContainText('Waiting for the host to start.');
    // Back in the lobby, neither device keeps presenting the finished race under the paddock.
    for (const page of [host, guest]) await expect.poll(() => page.evaluate(() => (window as any).__roadster.getState().duelRace)).toBe(false);
    // The host picks another circuit: the invite's circuit hint follows it; room code and invite stamp stay.
    await pickCircuit(host, 'golden-gate');
    await expect(guest.getByRole('dialog').locator('.paddock-line')).toContainText('Golden Gate', { timeout: 20000 });
    for (const page of [host, guest]) await expect.poll(() => new URL(page.url()).searchParams.get('duelCircuit')).toBe('golden-gate');
    const after = new URL(host.url());
    expect(after.searchParams.get('duel')).toBe(before.searchParams.get('duel'));
    expect(after.searchParams.get('since')).toBe(before.searchParams.get('since'));
    // Copy link hands out the current address, not the one the buttons were first built with.
    await host.context().grantPermissions(['clipboard-read', 'clipboard-write']);
    await host.getByRole('dialog').getByRole('button', { name: 'Copy link' }).click();
    // The copy is asynchronous: poll until the clipboard (or, if it is refused, the status line) holds the new link.
    const copiedLink = () => host.evaluate(async () => { const status = document.querySelector('.paddock-status')?.textContent ?? ''; if (status.startsWith('http')) return status; try { return await navigator.clipboard.readText(); } catch { return ''; } });
    await expect.poll(copiedLink, { timeout: 10000 }).toContain('duelCircuit=golden-gate');
    const copied = await copiedLink();
    expect(new URL(copied).searchParams.get('duelCircuit')).toBe('golden-gate');
    expect(new URL(copied).searchParams.get('duel')).toBe(before.searchParams.get('duel'));
    // A second race on the new circuit completes.
    await host.getByRole('button', { name: 'Start drawing' }).click();
    await Promise.all([draw(host, false), draw(guest, true)]);
    for (const page of [host, guest]) {
      const d = page.getByRole('dialog');
      await expect(d.getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 200000 });
      await expect(d.locator('.paddock-line')).toContainText('Golden Gate');
      expect(await page.evaluate(() => (window as any).__roadster.getState().circuitId)).toBe('golden-gate');
    }
    // Leaving the room reloads the previous circuit, yet Settings still describes the last online race (B28b).
    await host.getByRole('dialog').getByRole('button', { name: 'Home', exact: true }).click();
    await expect(host.locator('.playground')).toHaveAttribute('data-phase', 'welcome', { timeout: 20000 });
    await host.getByRole('button', { name: 'Settings', exact: true }).click();
    const online = host.locator('#settings .race-graphics[data-race="online"]');
    await expect(online).toContainText(/Last online race \(recorded [^)]+\) · Golden Gate, 2 cars/);
    // Either valid sample state: foreground race frames were drawn, or none were (stated plainly).
    await expect(online).toContainText(/Race frames \d+\/\d+ ms \(typical\/slow, every foreground frame\) over \d+|No race frames were drawn in the foreground\./);
    await expect(online).toContainText('Quality:');
  } finally { await leave(host, guest); }
});

test('leaving while a room is being reached closes everything and nothing reopens', async ({ browser }) => {
  const page = await player(browser);
  try {
    let release!: () => void;
    const held = new Promise<void>(resolve => { release = resolve; });
    await page.goto('/'); await page.getByRole('button', { name: 'Multiplayer' }).click();
    await page.getByRole('button', { name: 'Private Race' }).click();
    await page.route('**/health', async route => { await held; await route.continue().catch(() => {}); });
    await page.getByRole('button', { name: 'Create room' }).click();
    await expect(page.getByRole('dialog').getByText(/Connecting/)).toBeVisible();
    await page.getByRole('dialog').getByRole('button', { name: 'Home', exact: true }).click();
    await expect(page.getByRole('dialog')).toHaveCount(0);
    release();
    await page.waitForTimeout(4000);
    await expect(page.getByRole('dialog')).toHaveCount(0);
    await expect(page.locator('.playground')).toHaveAttribute('data-phase', 'welcome');
  } finally { await page.context().close(); }
});

test('first online race: tips appear once per device and Settings shows them again', async ({ browser }) => {
  test.setTimeout(240_000);
  const host = await player(browser);
  try {
    await createRoom(host);
    const dialog = host.getByRole('dialog'), tip = dialog.getByRole('note');
    await expect(tip).toContainText('Invite your friends');
    await tip.getByRole('button', { name: 'Got it' }).click();
    await expect(tip).toContainText('Your line stays private');
    await tip.getByRole('button', { name: 'Got it' }).click();
    await expect(tip).toBeHidden();
    // A new room on this device: no tips.
    await dialog.getByRole('button', { name: 'Home', exact: true }).click();
    await expect(host.getByRole('dialog')).toHaveCount(0);
    await host.getByRole('button', { name: 'Multiplayer' }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    await host.getByRole('button', { name: 'Create room' }).click();
    await expect(host.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 });
    await expect(host.getByRole('dialog').getByRole('note')).toBeHidden();
    await host.getByRole('dialog').getByRole('button', { name: 'Home', exact: true }).click();
    // Settings → Online race tips: the next room shows them again.
    await host.locator('button[data-action="settings"]').first().click();
    await host.locator('button[data-action="duel-tips"]').click();
    await expect(host.locator('#duel-tips-note')).toContainText('next Private Race');
    await host.locator('button[data-action="close-settings"]').click();
    await host.getByRole('button', { name: 'Multiplayer' }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    await host.getByRole('button', { name: 'Create room' }).click();
    await expect(host.getByRole('dialog').getByRole('note')).toContainText('Invite your friends', { timeout: 45000 });
  } finally { await leave(host); }
});


test('phone entry, lobby identity, random circuit and Home work across both orientations', async ({ browser }) => {
  const host = await player(browser), guest = await player(browser);
  try {
    await host.setViewportSize({ width: 375, height: 667 });
    await host.goto('/');
    await expect(host.locator('.home-intro h1')).toBeInViewport({ ratio: 1 });
    await host.setViewportSize({ width: 667, height: 375 });
    await expect(host.locator('.home-intro h1')).toBeInViewport({ ratio: 1 });
    await host.getByRole('button', { name: 'Multiplayer' }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    const entry = host.getByRole('dialog');
    for (const [width, height] of [[667, 375], [375, 667]]) {
      await host.setViewportSize({ width, height });
      await expect(entry.getByLabel('Room code', { exact: true })).toBeInViewport({ ratio: 1 });
      await expect(entry.getByRole('button', { name: 'Join room', exact: true })).toBeInViewport({ ratio: 1 });
      await expect(entry.getByRole('button', { name: 'Home', exact: true })).toBeInViewport({ ratio: 1 });
      await expect(entry.getByLabel('Driver name', { exact: true })).toHaveCount(0);
    }
    await entry.getByRole('button', { name: 'Create room' }).click();
    await setDriver(host, 'Host', 'glacier');
    await guest.setViewportSize({ width: 667, height: 375 });
    await guest.goto(host.url());
    await guest.getByLabel('Room code', { exact: true }).press('Enter');
    await setDriver(guest, 'Guest Paint', 'crimson');
    const guestCard = entry.locator('.seat-card').filter({ hasText: 'Guest Paint' });
    const preview = guestCard.locator('img');
    await expect(preview).toHaveAttribute('data-paint', 'crimson');
    await expect.poll(() => preview.evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
    for (const [width, height] of [[375, 667], [667, 375]]) {
      await host.setViewportSize({ width, height });
      await expect.poll(async () => (await preview.boundingBox())?.width ?? 0).toBeGreaterThan(95);
      await expect(guestCard.locator('.seat-number')).toBeVisible();
    }
    const name = guest.getByRole('dialog').getByLabel('Driver name');
    await name.fill('   ');
    await name.press('Tab');
    await expect(name).toHaveValue('Guest Paint');
    await expect(guestCard).toHaveCount(1);
    await name.fill('G');
    await name.fill('Guest   Final');
    await expect(entry.locator('.seat-card').filter({ hasText: 'Guest Final' })).toHaveCount(1);
    await expect(name).toBeFocused();
    await guest.reload();
    await expect(guest.getByRole('dialog').locator('.seat-you .seat-name')).toHaveText('Guest Final', { timeout: 45000 });
    await expect(guest.getByRole('dialog').locator('.seat-you .seat-car')).toHaveAttribute('data-paint', 'crimson');
    const previous = await entry.locator('.paddock-venues [aria-pressed="true"]').getAttribute('data-pick');
    await entry.locator('.paddock-settings').getByRole('button', { name: 'Random circuit' }).click();
    await expect(entry.locator('.paddock-venues [aria-pressed="true"]')).not.toHaveAttribute('data-pick', previous!);
    await expect(guest.getByRole('button', { name: 'Random circuit' })).toHaveCount(0);
    const home = guest.getByRole('dialog').getByRole('button', { name: 'Home', exact: true });
    await home.focus();
    await home.press('Enter');
    await expect(guest.getByRole('dialog')).toHaveCount(0);
    await expect(entry.locator('.seat-card').filter({ hasText: 'Guest Final' })).toHaveCount(0);
  } finally { await leave(host, guest); }
});
