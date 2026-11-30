import { test, expect } from '@playwright/test';

/** B06 (plan §13 item 1.2; docs/OPEN_ISSUES.md OI-1): the renderer, palettes and labels support eight cars. */
test('eight cars render with distinct identity colours, labels and CSS identity slots', async ({ page }) => {
  const errors: string[] = []; page.on('pageerror', e => errors.push(e.message));
  await page.goto('/?circuit=coastal-launch&graphics=low');
  await page.waitForFunction(() => (window as any).__roadster?.getGraphics().renderReady, undefined, { timeout: 120_000 });
  const result = await page.evaluate(() => {
    const world = (window as any).__roadster.getWorld();
    world.setPlayers(8); world.showVehicles(null, 8); // no driver paints: identity colours only (OI-1 crashed here)
    world.setDriverPaints(['#c0c4c8', '#c0c4c8', '#c0c4c8', '#c0c4c8']); // four local paints for eight seats (live path)
    world.setPlayers(5); world.setPlayers(8); // seat count falls, then rises again
    world.setPlanningPlayer(7); world.setDriverPaints(['#c0c4c8', '#c0c4c8']); // stale active index past a shortened paint list
    const colours = world.vehicles.slice(0, 8).map((v: any) => v.paint.albedoColor.toHexString());
    const probe = document.createElement('span'); probe.dataset.car = '7'; document.body.append(probe);
    const identity = getComputedStyle(probe).getPropertyValue('--identity').trim(); probe.remove();
    return { colours, enabled: world.vehicles.filter((v: any) => v.root.isEnabled()).length, labels: document.querySelectorAll('#vehicle-labels .vehicle-label').length, identity,
      player8: getComputedStyle(document.documentElement).getPropertyValue('--player-8').trim() };
  });
  expect(errors).toEqual([]);
  expect(result.enabled).toBe(8);
  expect(new Set(result.colours.slice(4)).size).toBe(4); // unpainted seats keep distinct identity colours
  expect(result.labels).toBe(8);
  expect(result.player8).not.toBe('');
  expect(result.identity).not.toBe('');
});

test('B09: each added car costs at most nine draw calls in the drawing view', async ({ page }) => {
  await page.goto('/?circuit=coastal-launch&graphics=low');
  await page.waitForFunction(() => (window as any).__roadster?.getGraphics().renderReady, undefined, { timeout: 120_000 });
  await page.getByRole('button', { name: 'Time Trial', exact: true }).click();
  await page.getByRole('button', { name: 'Draw racing line' }).click();
  const calls = await page.evaluate(async () => {
    const w = (window as any).__roadster.getWorld(), out: number[] = [];
    for (const n of [1, 8]) { w.setPlayers(n); w.setDriverPaints(Array(8).fill('#c0c4c8')); w.showVehicles(null, n); await new Promise(r => setTimeout(r, 2500)); out.push(w.drawCalls); }
    return out;
  });
  expect((calls[1] - calls[0]) / 7).toBeLessThanOrEqual(9);
});
