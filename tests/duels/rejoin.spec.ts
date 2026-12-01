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
    await expect(dialog.getByRole('button', { name: 'Free Guest’s seat' })).toBeVisible();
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
    await dialog.getByRole('button', { name: 'Free Guest’s seat' }).click();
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
