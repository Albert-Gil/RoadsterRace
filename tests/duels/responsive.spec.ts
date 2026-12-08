import { expect, test } from '@playwright/test';
// @ts-expect-error -- plain ESM audit modules shared with tools/ui-audit/responsive-audit.mjs
import { inspectLayout } from '../../tools/ui-audit/inspect.mjs';
// @ts-expect-error -- plain ESM audit modules shared with tools/ui-audit/responsive-audit.mjs
import { SCREENS } from '../../tools/ui-audit/screens.mjs';

// RESP-10: Private Race and Speed Cup screens on the smallest class (iPhone SE), both orientations.
const screens = (SCREENS as { name: string; server?: boolean; open: (page: unknown) => Promise<void> }[]).filter(s => s.server);
test('online screens fit on a small phone in portrait and landscape', async ({ browser }) => {
  test.setTimeout(300_000);
  const problems: Record<string, unknown[]> = {};
  for (const screen of screens) {
    // One room or cup per screen (they are rate-limited per address): open in portrait, then turn the phone.
    const context = await browser.newContext({ viewport: { width: 375, height: 667 }, deviceScaleFactor: 2, isMobile: true, hasTouch: true });
    const page = await context.newPage();
    try {
      await page.goto('/'); await page.waitForSelector('.mode-menu');
      await screen.open(page);
      for (const landscape of [false, true]) {
        if (landscape) { await page.setViewportSize({ width: 667, height: 375 }); await page.waitForTimeout(700); }
        const found = await page.evaluate(inspectLayout) as unknown[];
        if (found.length) problems[`${screen.name} ${landscape ? 'landscape' : 'portrait'}`] = found;
      }
      // Leave a room cleanly so the shared test server keeps capacity for other specs.
      await page.evaluate(() => (window as any).__roadsterDuel?.room?.leave?.(true)).catch(() => {});
    } finally { await context.close(); }
  }
  expect(problems).toEqual({});
});
