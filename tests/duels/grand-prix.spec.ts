import { expect, test } from '@playwright/test';
import { waitForPhase } from '../browser/ui';
import { draw } from './draw';
import { pickLaps, pickPaint } from './pick';

// B22: the host sets a Grand Prix in the lobby; race 1 is scored per seat, Results show the standings, Next race moves
// both devices to the next circuit, and End Grand Prix returns the room to the lobby.
test('B22: a two-device Grand Prix scores race 1, moves to race 2 on the next circuit and ends in the lobby', async ({ browser }) => {
  test.setTimeout(420_000);
  const contexts = await Promise.all([0, 1].map(() => browser.newContext()));
  const [host, guest] = await Promise.all(contexts.map(c => c.newPage())), errors: string[] = [];
  [host, guest].forEach(p => p.on('pageerror', e => errors.push(e.message)));
  try {
    await host.goto('/'); await host.getByRole('button', { name: 'Multiplayer' }).click(); await host.getByRole('button', { name: 'Private Race' }).click();
    await host.getByLabel('Driver name', { exact: true }).fill('Host'); await pickPaint(host, 'glacier'); await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room' }).click();
    const room = host.getByRole('dialog'); await expect(room.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 });
    await guest.goto(host.url(), { waitUntil: 'domcontentloaded' }); await guest.getByLabel('Driver name', { exact: true }).fill('Guest');
    await pickPaint(guest, 'crimson'); await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    await expect(room).toContainText('2 of', { timeout: 60000 });
    await room.getByRole('button', { name: /^Grand Prix · \d races$/ }).click();
    await expect(guest.getByRole('dialog')).toContainText('Grand Prix:', { timeout: 15000 });
    await room.getByRole('button', { name: 'Start drawing' }).click();
    await draw(host, false); await draw(guest, false);
    for (const p of [host, guest]) await expect(p.getByRole('dialog').getByRole('heading', { name: /^Race 1 of \d$/ })).toBeVisible({ timeout: 240000 });
    await expect(host.locator('.gp-standings li')).toHaveCount(2);
    await expect(host.locator('.gp-standings')).toContainText('pts');
    const first = await host.evaluate(() => (window as any).__roadster.getTrack().id);
    await host.getByRole('button', { name: 'Next race' }).click();
    await Promise.all([host, guest].map(p => waitForPhase(p, 'drawing', 60000)));
    expect(await guest.evaluate(() => (window as any).__roadster.getTrack().id)).not.toBe(first);
    await draw(host, false); await draw(guest, false);
    for (const p of [host, guest]) await expect(p.getByRole('dialog').getByRole('heading', { name: /^Race 2 of \d$/ })).toBeVisible({ timeout: 240000 });
    await host.getByRole('button', { name: 'End Grand Prix' }).click();
    await expect(guest.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 20000 });
    expect(errors).toEqual([]);
  } finally { await Promise.all(contexts.map(c => c.close())); }
});
