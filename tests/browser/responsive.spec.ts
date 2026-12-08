import { expect, test } from '@playwright/test';
// @ts-expect-error -- plain ESM audit modules shared with tools/ui-audit/responsive-audit.mjs
import { inspectLayout } from '../../tools/ui-audit/inspect.mjs';
// @ts-expect-error -- plain ESM audit modules shared with tools/ui-audit/responsive-audit.mjs
import { SCREENS, SIZES } from '../../tools/ui-audit/screens.mjs';

// RESP-10 (docs/plans/pending/responsive-ui.md): menus and the drawing screen on the small (iPhone SE) and standard
// (iPhone 13) classes, both orientations: no word split mid-word, no short label on two lines, no clipped or
// off-screen control, no touch target under 44 px, no sideways page scroll. The full matrix, the race HUD and the
// online screens run with tools/ui-audit/responsive-audit.mjs and tests/duels/responsive.spec.ts.
const screens = (SCREENS as { name: string; server?: boolean; open: (page: unknown) => Promise<void> }[]).filter(s => !s.server && s.name !== 'race-hud');
for (const size of (SIZES as { name: string; width: number; height: number }[]).filter(s => s.name === 'small-se' || s.name === 'standard-13'))
  for (const landscape of [false, true]) test(`layout fits at ${size.name} ${landscape ? 'landscape' : 'portrait'}`, async ({ browser }) => {
    test.setTimeout(240_000);
    const viewport = landscape ? { width: size.height, height: size.width } : { width: size.width, height: size.height };
    const problems: Record<string, unknown[]> = {};
    for (const screen of screens) {
      const context = await browser.newContext({ viewport, deviceScaleFactor: 2, isMobile: true, hasTouch: true });
      const page = await context.newPage();
      await page.goto('/'); await page.waitForSelector('.mode-menu');
      await screen.open(page);
      const found = await page.evaluate(inspectLayout) as unknown[];
      if (found.length) problems[screen.name] = found;
      await context.close();
    }
    expect(problems).toEqual({});
  });
