import { expect, type Page } from '@playwright/test';

/** The entry form's or the host's circuit card (Race Setup cards, src/presentation/setup-parts.ts). */
export const circuitCard = (page: Page, id: string, group = 'Circuit') =>
  page.getByRole('dialog').getByRole('group', { name: group, exact: true }).locator(`[data-pick="${id}"]`);

/** Waits for the server's circuits to arrive, then picks one. */
export async function pickCircuit(page: Page, id: string, group = 'Circuit') {
  const card = circuitCard(page, id, group);
  await expect(card).toHaveCount(1, { timeout: 30000 });
  await card.click();
  await expect(card).toHaveAttribute('aria-pressed', 'true');
}

/** Taps a paint swatch on the driver card. */
export async function pickPaint(page: Page, paint: string) {
  const swatch = page.getByRole('dialog').getByRole('group', { name: 'Car color', exact: true }).locator(`[data-paint="${paint}"]`);
  await swatch.click();
  await expect(swatch).toHaveAttribute('aria-pressed', 'true');
}

/**
 * Picks the race distance on the entry form. New rooms default to 2 laps; the specs race 1 lap to stay short
 * (the default itself is checked in paddock.spec.ts).
 */
export async function pickLaps(page: Page, laps: number) {
  const b = page.getByRole('dialog').getByRole('group', { name: 'Race distance', exact: true }).getByRole('button', { name: `${laps} lap${laps === 1 ? '' : 's'}`, exact: true });
  await b.click();
  await expect(b).toHaveAttribute('aria-pressed', 'true');
}

export async function setDriver(page: Page, name: string, paint?: string) {
  const room = page.getByRole('dialog');
  await room.getByLabel('Driver name', { exact: true }).fill(name);
  if (paint) await pickPaint(page, paint);
  await expect(room.locator('.seat-you .seat-name')).toHaveText(name);
  if (paint) await expect(room.locator('.seat-you .seat-car')).toHaveAttribute('data-paint', paint);
}

/** Send a consented leave before closing the page so unrelated tests cannot fill the shared room server. */
export async function leaveDuel(page: Page) {
  await page.evaluate(async () => {
    const room = (window as any).__roadsterDuel?.room;
    if (room?.connection?.isOpen) await room.leave();
  }).catch(() => {});
}
