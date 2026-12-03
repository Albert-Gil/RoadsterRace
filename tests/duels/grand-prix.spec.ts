import { expect, test } from '@playwright/test';
import { waitForPhase } from '../browser/ui';
import { draw } from './draw';
import { pickLaps, setDriver } from './pick';

test('B23: two devices race a custom Grand Prix, see the intermission and final table, and return to the lobby', async ({ browser }, testInfo) => {
  test.setTimeout(420_000);
  const softwareGraphics = process.env.WEBGL_BACKEND !== 'd3d11';
  // Two software renderers share the CI host during the real 10-second readiness window.
  const contexts = await Promise.all([0, 1].map(() => browser.newContext({ deviceScaleFactor: softwareGraphics ? 0.5 : 1 })));
  const [host, guest] = await Promise.all(contexts.map(c => c.newPage())), errors: string[] = [];
  [host, guest].forEach(p => p.on('pageerror', e => errors.push(e.message)));
  try {
    await host.goto(softwareGraphics ? '/?graphics=low' : '/'); await host.getByRole('button', { name: 'Multiplayer' }).click(); await host.getByRole('button', { name: 'Private Race' }).click();
    await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room' }).click();
    await setDriver(host, 'Host', 'glacier');
    const room = host.getByRole('dialog'); await expect(room.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 });
    await guest.goto(host.url(), { waitUntil: 'domcontentloaded' }); await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    await setDriver(guest, 'Guest', 'crimson');
    await expect(room).toContainText('2 of', { timeout: 60000 });
    const baseSize = host.viewportSize()!;
    await host.setViewportSize({ width: 390, height: 844 });
    await room.getByRole('button', { name: 'Grand Prix', exact: true }).click();
    await expect(room.getByRole('button', { name: /^(Pacific|Frontier|Fleet) Cup$/ })).toHaveCount(0);
    await expect(room.locator('.gp-rounds select')).toHaveCount(2);
    const add = room.getByRole('button', { name: 'Add race', exact: true });
    const remove = room.getByRole('button', { name: 'Remove last race', exact: true });
    for (let count = 2; count < 6; count++) await add.click();
    await expect(add).toBeDisabled();
    for (let count = 6; count > 3; count--) await remove.click();
    await host.screenshot({ path: testInfo.outputPath('schedule-portrait.png'), animations: 'disabled' });
    await host.setViewportSize({ width: 844, height: 390 });
    await host.screenshot({ path: testInfo.outputPath('schedule-landscape.png'), animations: 'disabled' });
    await room.getByRole('button', { name: 'Remove last race', exact: true }).click();
    await expect(room.getByRole('button', { name: 'Remove last race', exact: true })).toBeDisabled();
    await room.getByRole('combobox', { name: 'Race 2', exact: true }).selectOption('golden-gate');
    await expect(room.getByRole('button', { name: 'Start drawing' })).toBeDisabled();
    await room.getByRole('button', { name: 'Save schedule' }).click();
    await host.setViewportSize(baseSize);
    await expect(guest.getByRole('dialog')).toContainText('Grand Prix:', { timeout: 15000 });
    await expect(guest.getByRole('dialog').locator('.gp-schedule')).toHaveText('Grand Prix: Newport Island → Golden Gate');
    await expect(guest.getByRole('button', { name: 'Grand Prix', exact: true })).toHaveCount(0);
    await room.getByRole('button', { name: 'Start drawing' }).click();
    await draw(host, false); await draw(guest, false);
    for (const p of [host, guest]) {
      await expect(p.getByRole('dialog').getByRole('heading', { name: 'Race 1 of 2' })).toBeVisible({ timeout: 240000 });
      await expect(p.locator('.gp-next')).toHaveText(/Next circuit.*Golden Gate/);
      await expect(p.getByRole('dialog').getByRole('timer')).toHaveText(/^Next race in \d+ s$/);
    }
    await expect(guest.getByRole('button', { name: 'Next race', exact: true })).toHaveCount(0);
    await expect(host.locator('.gp-standings li')).toHaveCount(2);
    await expect(host.locator('.gp-standings')).toContainText('pts');
    await host.getByRole('button', { name: 'Next race' }).click();
    await Promise.all([host, guest].map(p => waitForPhase(p, 'drawing', 60000)));
    expect(await guest.evaluate(() => (window as any).__roadster.getTrack().id)).toBe('golden-gate');
    await draw(host, false); await draw(guest, false);
    for (const p of [host, guest]) await expect(p.getByRole('dialog').getByRole('heading', { name: 'Grand Prix results' })).toBeVisible({ timeout: 240000 });
    await expect(room.getByRole('button', { name: 'Restart', exact: true })).toHaveCount(0);
    await expect(room.locator('.seat-card[data-status="deciding"]')).toHaveCount(0);
    await expect(host.getByRole('dialog').getByRole('timer')).toBeHidden();
    await expect(host.getByRole('button', { name: 'Next race', exact: true })).toHaveCount(0);
    await host.setViewportSize({ width: 390, height: 844 });
    await host.screenshot({ path: testInfo.outputPath('standings-portrait.png'), animations: 'disabled' });
    await host.setViewportSize({ width: 844, height: 390 });
    await host.screenshot({ path: testInfo.outputPath('standings-landscape.png'), animations: 'disabled' });
    await host.getByRole('button', { name: 'Back to lobby' }).click();
    await expect(guest.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 20000 });
    expect(errors).toEqual([]);
  } finally { await Promise.all(contexts.map(c => c.close())); }
});
