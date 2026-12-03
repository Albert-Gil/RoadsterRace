import { expect, test } from '@playwright/test';
import { waitForPhase } from '../browser/ui';
import { draw } from './draw';
import { pickLaps, setDriver } from './pick';

// B13 (plan §13 item 2.4): with DUEL_MAX_SEATS=6 (playwright.duels.config.ts) the host sets a six-seat room in the
// paddock (B12), six devices join, draw, race on the two-row grid (B07) and all reach the same Results.
test('Newport with six devices in a six-seat room', async ({ browser }) => {
  const soft = process.env.WEBGL_BACKEND !== 'd3d11';
  test.setTimeout(soft ? 600_000 : 300_000);
  const contexts = await Promise.all(Array.from({ length: 6 }, () => browser.newContext({ viewport: soft ? { width: 640, height: 440 } : { width: 800, height: 600 }, deviceScaleFactor: soft ? 0.5 : 1 })));
  // Give the measured host more render time on the shared software GPU.
  if (soft) await Promise.all(contexts.map((c, i) => c.addInitScript(maxFPS => {
    const timer = window.setInterval(() => { const engine = (window as any).__roadster?.getWorld()?.engine; if (engine) { engine.maxFPS = maxFPS; window.clearInterval(timer); } }, 100);
  }, i === 0 ? 10 : 5)));
  const pages = await Promise.all(contexts.map(c => c.newPage())), [host, ...guests] = pages, errors: string[] = [];
  pages.forEach(p => p.on('pageerror', e => errors.push(e.message)));
  try {
    // B03b: the host renders at SIX_SEAT_TIER (default medium; run once with low) and is measured while racing.
    const tier = process.env.SIX_SEAT_TIER || 'medium';
    await host.goto('/?graphics=' + tier); await host.getByRole('button', { name: 'Multiplayer' }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room' }).click();
    await setDriver(host, 'Host', 'glacier');
    const room = host.getByRole('dialog');
    await expect(room.getByText('Private room', { exact: true })).toBeVisible({ timeout: 45000 });
    await room.getByRole('group', { name: 'Room size' }).getByRole('button', { name: '6 seats' }).click();
    await expect(room).toContainText('of 6 drivers', { timeout: 15000 });
    const invite = host.url();
    for (const [i, guest] of guests.entries()) {
      const url = new URL(invite);
      if (soft) url.searchParams.set('graphics', 'low');
      await guest.goto(url.href, { waitUntil: 'domcontentloaded' });

      await guest.getByRole('button', { name: 'Join room', exact: true }).click();
      await setDriver(guest, 'Guest ' + (i + 1), ['crimson', 'cobalt', 'solar', 'verdant', 'ultraviolet'][i]);
      await expect(guest.getByRole('dialog').getByText('Private room', { exact: true })).toBeVisible({ timeout: 60000 });
    }
    await expect(room).toContainText('6 of 6 drivers', { timeout: 30000 });
    const baseSize = host.viewportSize()!;
    for (const [width, height] of [[375, 667], [667, 375]]) {
      await host.setViewportSize({ width, height });
      const cards = room.locator('.seat-card:not(.seat-open)');
      await expect(cards.locator('.seat-car')).toHaveCount(6);
      for (const [i, paint] of ['glacier', 'crimson', 'cobalt', 'solar', 'verdant', 'ultraviolet'].entries()) {
        await expect(cards.nth(i).locator('.seat-car')).toHaveAttribute('data-paint', paint);
        await expect.poll(async () => (await cards.nth(i).locator('.seat-car').boundingBox())?.width ?? 0).toBeGreaterThan(95);
      }
    }
    await host.setViewportSize(baseSize);
    const remove = room.getByRole('button', { name: 'Remove driver', exact: true });
    await expect(remove).toHaveCount(1);
    await remove.click();
    await expect(room.getByRole('button', { name: /^Remove Guest [1-5], driver [2-6]$/ })).toHaveCount(5);
    await room.getByRole('button', { name: 'Remove Guest 5, driver 6' }).click();
    await room.getByRole('button', { name: 'No, keep driver' }).click();
    await expect(remove).toHaveAttribute('aria-pressed', 'true');
    await remove.click();
    await expect(room).toContainText('6 of 6 drivers');
    await host.getByRole('button', { name: 'Start drawing' }).click();
    // B15: the room's drawing deadline counts down on every drawing screen.
    await expect(host.getByRole('timer', { name: 'Drawing time left' }).locator('strong')).toHaveText(/^\d+ s$/, { timeout: 15000 });
    await Promise.all(pages.map(p => draw(p)));
    await Promise.all(pages.map(p => waitForPhase(p, 'racing', 60000)));
    // B03b (plan §12 gate A): six cars racing through the normal entry, with distinct paints, effects and shadows,
    // stay within the 150-call racing budget at Low and Medium. Frames must actually render during the sample.
    {
      const probe = await host.evaluate(async () => {
        // Keep unique rendered frames. Software WebGL can render fewer than six in the initial sampling interval.
        const g = (window as any).__roadster, w = g.getWorld(), kept: number[] = [];
        let lastFrame = w.engine.frameId, frames = 0;
        const started = performance.now();
        while (performance.now() - started < 18000) {
          await new Promise(requestAnimationFrame);
          if (document.querySelector<HTMLElement>('.playground')?.dataset.phase !== 'racing') break;
          const frame = w.engine.frameId;
          if (frame === lastFrame) continue;
          lastFrame = frame; frames++;
          const visible = w.vehicles.filter((v: any) => v.root.isEnabled()).length;
          const shadows = w.scene.lights.some((l: any) => (l.getShadowGenerator?.()?.getShadowMap?.()?.renderList?.length ?? 0) > 0);
          if (visible === 6 && shadows) kept.push(w.drawCalls);
          if (performance.now() - started >= 4800 && frames >= 6 && kept.length >= 3) break;
        }
        return { frames, kept: kept.length, most: Math.max(0, ...kept),
          paints: new Set(w.vehicles.slice(0, 6).map((v: any) => v.paint.albedoColor.toHexString())).size };
      });
      console.log('B03b', tier, JSON.stringify(probe));
      expect(probe.frames).toBeGreaterThan(5); expect(probe.kept).toBeGreaterThanOrEqual(3); expect(probe.paints).toBe(6); expect(probe.most).toBeLessThanOrEqual(150);
    }
    const results = await Promise.all(pages.map(async p => {
      const d = p.getByRole('dialog'); await expect(d.getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 240000 });
      return d.locator('.seat-result').allTextContents();
    }));
    // Exactly six rows, the same six drivers everywhere (review 2026-11-30 B11–B13, finding 3).
    const names = ['Host', 'Guest 1', 'Guest 2', 'Guest 3', 'Guest 4', 'Guest 5'];
    for (const r of results) { expect(r).toHaveLength(6); expect(r).toEqual(results[0]); expect(names.every(n => r.some(row => row.includes(n)))).toBe(true); }
    expect(errors).toEqual([]);
  } finally { await Promise.all(contexts.map(c => c.close())); }
});
