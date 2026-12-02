import { expect, test } from '@playwright/test';
import { pickLaps, pickPaint } from './pick';

// B18a (plan §7.1): Home reclaims an Away seat in one tap; a seat freed by the host opens the entry screen.
test('B18a: Away after closing the app, then one-tap Rejoin restores the same seat', async ({ browser }) => {
  test.setTimeout(240_000);
  const [hostContext, guestContext] = await Promise.all([browser.newContext(), browser.newContext()]);
  const host = await hostContext.newPage(), errors: string[] = []; host.on('pageerror', e => errors.push(e.message));
  try {
    await host.goto('/');
    await expect(host.getByRole('button', { name: 'Multiplayer' })).toBeVisible();
    await expect(host.getByRole('button', { name: 'Rejoin your race' })).toHaveCount(0);
    await host.getByRole('button', { name: 'Multiplayer' }).click(); await host.getByRole('button', { name: 'Private Race' }).click();
    await host.getByLabel('Driver name', { exact: true }).fill('Host'); await pickPaint(host, 'glacier'); await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room' }).click();
    const dialog = host.getByRole('dialog'); await expect(dialog.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 });
    const first = await guestContext.newPage(); await first.goto(host.url(), { waitUntil: 'domcontentloaded' });
    await first.getByLabel('Driver name', { exact: true }).fill('Guest'); await pickPaint(first, 'crimson');
    await first.getByRole('button', { name: 'Join room', exact: true }).click();
    await expect(dialog).toContainText('2 of', { timeout: 60000 });
    await first.close(); // the app is closed: no explicit leave
    await expect(dialog.locator('.seat-card[data-status="away"]')).toHaveCount(1, { timeout: 60000 });
    await expect(dialog.getByRole('button', { name: 'Remove driver', exact: true })).toBeVisible();
    await expect(dialog.getByRole('button', { name: 'Start drawing' })).toBeDisabled();
    const again = await guestContext.newPage(); again.on('pageerror', e => errors.push(e.message));
    await again.goto('/');
    await again.getByRole('navigation', { name: 'Game modes' }).getByRole('button', { name: 'Rejoin your race' }).click();
    await expect(again.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 });
    await expect(dialog.locator('.seat-card[data-status="away"]')).toHaveCount(0, { timeout: 15000 });
    await expect(again.getByRole('dialog').locator('.seat-you .seat-name')).toHaveText('Guest');
    await expect(dialog.getByRole('button', { name: 'Start drawing' })).toBeEnabled();

    await again.close();
    await expect(dialog.locator('.seat-card[data-status="away"]')).toHaveCount(1, { timeout: 60000 });
    await dialog.getByRole('button', { name: 'Remove driver', exact: true }).click();
    await dialog.getByRole('button', { name: 'Remove Guest, driver 2' }).click();
    await dialog.getByRole('button', { name: 'Yes, remove' }).click();
    await expect(dialog.locator('.seat-card[data-status="away"]')).toHaveCount(0);
    const freed = await guestContext.newPage(); freed.on('pageerror', e => errors.push(e.message));
    await freed.goto('/');
    await freed.getByRole('navigation', { name: 'Game modes' }).getByRole('button', { name: 'Rejoin your race' }).click();
    const entry = freed.getByRole('dialog');
    await expect(entry.getByText(/the room closed or the host freed it/)).toBeVisible({ timeout: 45000 });
    await expect(entry.getByRole('button', { name: 'Create room' })).toBeEnabled();
    await expect(entry.getByRole('button', { name: 'Join room', exact: true })).toBeEnabled();
    await entry.getByRole('button', { name: 'Home', exact: true }).click();
    await expect(freed.getByRole('button', { name: 'Multiplayer' })).toBeVisible();
    await expect(freed.getByRole('button', { name: 'Rejoin your race' })).toHaveCount(0);
    expect(errors).toEqual([]);
  } finally { await Promise.all([hostContext, guestContext].map(c => c.close())); }
});

test('a saved race can be retried during a network failure and is removed once the server confirms it ended', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'Multiplayer' }).click();
  await page.getByRole('button', { name: 'Private Race' }).click();
  await page.getByRole('button', { name: 'Create room' }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45_000 });

  // Keep this room's credentials as if they had been saved by a tab before the room closed.
  const stale = await page.evaluate(() => ({
    token: localStorage.getItem('roadster-duel-seat-v1'),
    held: localStorage.getItem('roadster-duel-held-v1'),
  }));
  expect(Boolean(stale.token && stale.held)).toBe(true);
  await dialog.getByRole('button', { name: 'Home', exact: true }).click();
  await page.evaluate(({ token, held }) => {
    localStorage.setItem('roadster-duel-seat-v1', token!);
    localStorage.setItem('roadster-duel-held-v1', held!);
  }, stale);
  await page.reload();

  const reconnect = '**/matchmake/reconnect/*';
  await page.route(reconnect, route => route.abort());
  await page.getByRole('navigation', { name: 'Game modes' }).getByRole('button', { name: 'Rejoin your race' }).click();
  await expect(dialog.getByText(/race server is unreachable/)).toBeVisible({ timeout: 30_000 });
  await expect(dialog.getByRole('button', { name: /Rejoin your race/ })).toBeVisible();
  await page.unroute(reconnect);

  const ended = page.waitForResponse(reply => reply.url().includes('/matchmake/reconnect/'));
  await dialog.getByRole('button', { name: 'Try again', exact: true }).click();
  expect((await ended).status()).toBe(404);
  await expect(dialog.getByText(/that private race is no longer available/i)).toBeVisible();
  await expect(dialog.getByRole('button', { name: /Rejoin|Try again/ })).toHaveCount(0);
  await expect(dialog.getByRole('button', { name: 'Create room' })).toBeEnabled();
  await expect(dialog.getByRole('button', { name: 'Join room', exact: true })).toBeEnabled();
  await dialog.getByRole('button', { name: 'Home', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Rejoin your race' })).toHaveCount(0);
});


test('the host confirms removal and the guest goes straight to a Home-only notice', async ({ browser }) => {
  const hostContext = await browser.newContext({ viewport: { width: 430, height: 760 } });
  const guestContext = await browser.newContext({ viewport: { width: 430, height: 760 } });
  const [host, guest] = await Promise.all([hostContext.newPage(), guestContext.newPage()]);
  try {
    await host.goto('/');
    await host.getByRole('button', { name: 'Multiplayer' }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    await host.getByRole('button', { name: 'Create room' }).click();
    const room = host.getByRole('dialog');
    await expect(room.getByRole('heading', { name: 'Private room' })).toBeVisible({ timeout: 45000 });
    await guest.goto(host.url());
    await guest.getByLabel('Driver name', { exact: true }).fill('Guest');
    await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    const guestRoom = guest.getByRole('dialog');
    await expect(guestRoom.getByRole('heading', { name: 'Private room' })).toBeVisible({ timeout: 45000 });
    const mode = room.getByRole('button', { name: 'Remove driver', exact: true });
    await expect(guestRoom.getByRole('button', { name: 'Remove driver', exact: true })).toHaveCount(0);
    await mode.click();
    const card = room.getByRole('button', { name: 'Remove Guest, driver 2' });
    await card.click();
    await expect(room.getByText('Remove Guest from the room?')).toBeVisible();
    await room.getByRole('button', { name: 'No, keep driver' }).click();
    await expect(mode).toHaveAttribute('aria-pressed', 'true');
    await expect(guestRoom.getByRole('heading', { name: 'Private room' })).toBeVisible();

    const reconnecting = await guest.evaluateHandle(() => {
      const saw = { value: false };
      new MutationObserver(records => {
        if (records.some(record => record.oldValue === 'reconnecting') ||
          document.querySelector('dialog[data-screen="reconnecting"]')) saw.value = true;
      }).observe(document.querySelector('dialog.paddock')!, { attributes: true, attributeOldValue: true, attributeFilter: ['data-screen'] });
      return saw;
    });
    await card.click();
    await room.getByRole('button', { name: 'Yes, remove' }).click();
    await expect(guestRoom.getByRole('heading', { name: 'Removed from room' })).toBeVisible({ timeout: 5000 });
    await expect(guestRoom.getByText('The host removed you from this private race.')).toBeVisible();
    await expect(guestRoom.getByRole('button')).toHaveText(['Home']);
    await expect(room).toContainText('1 of 4 drivers');
    expect(await reconnecting.evaluate(state => state.value)).toBe(false);
    expect(await guest.evaluate(() => [
      localStorage.getItem('roadster-duel-seat-v1'),
      new URL(location.href).searchParams.get('duel'),
    ])).toEqual([null, null]);
    await guestRoom.getByRole('button', { name: 'Home', exact: true }).click();
    await expect(guest.getByRole('button', { name: 'Multiplayer' })).toBeVisible();
    await expect(guest.getByRole('button', { name: 'Rejoin your race' })).toHaveCount(0);
  } finally { await Promise.all([hostContext, guestContext].map(c => c.close())); }
});
