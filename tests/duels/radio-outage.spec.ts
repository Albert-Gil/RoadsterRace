import { expect, test } from '@playwright/test';
import { readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pickLaps, setDriver } from './pick';
import { lockReferenceLine, micTracks, observeMic } from './radio-fixtures';

const outage = process.env.ROADSTER_RADIO_OUTAGE_TEST === '1';
test.skip(!outage, 'Opt in to the isolated Radio outage fixture');
const control = join(tmpdir(), `roadster-radio-outage-${process.env.DUEL_ROOM_PORT || '2661'}`);
const failures = control + '.failures';

test('Radio provider failure stops capture and lets two players finish a race', async ({ page: host, browser, browserName }) => {
  test.skip(browserName !== 'chromium', 'Uses a Chromium synthetic microphone');
  const guestContext = await browser.newContext({ viewport: { width: 960, height: 640 }, permissions: ['microphone'] });
  try {
    await Promise.all([rm(control, { force: true }), rm(failures, { force: true })]);
    const guest = await guestContext.newPage();
    await observeMic(host);
    await host.goto('/');
    await host.getByRole('button', { name: 'Multiplayer', exact: true }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room', exact: true }).click();
    await setDriver(host, 'Outage Host');
    await expect(host.getByRole('heading', { name: 'Roadster Radio' })).toBeVisible({ timeout: 60_000 });
    await guest.goto(host.url());
    await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    await setDriver(guest, 'Outage Guest');
    for (const page of [host, guest]) {
      await expect(page.getByRole('button', { name: 'Unmute mic', exact: true })).toBeEnabled({ timeout: 30_000 });
    }
    await host.getByRole('button', { name: 'Unmute mic', exact: true }).click();
    await expect(host.getByText('Your mic is on', { exact: true })).toBeVisible();
    expect(await micTracks(host)).toContain('live');

    await writeFile(control, 'offline');
    // Radio stays on through the race (owner 2026-12-09), so the provider failure comes from a failed revocation.
    await guest.getByRole('button', { name: 'Leave Radio', exact: true }).click();
    await expect.poll(() => micTracks(host), { timeout: 15_000 }).toEqual(['ended']);
    await host.getByRole('button', { name: 'Start drawing', exact: true }).click();
    await Promise.all([host, guest].map(lockReferenceLine));
    await Promise.all([host, guest].map(page =>
      expect(page.getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 90_000 })));
    const attempted = (await readFile(failures, 'utf8')).split('\n');
    expect(attempted).toEqual(expect.arrayContaining(['DeleteRoom', 'RemoveParticipant']));
    expect(await micTracks(host)).toEqual(['ended']);

    await rm(control);
    await expect(host.getByText('Your mic is on', { exact: true })).toBeVisible({ timeout: 45_000 });
    await expect(guest.getByRole('button', { name: 'Unmute mic', exact: true })).toBeEnabled();
    expect(await micTracks(host)).toEqual(['ended', 'live']);
  } finally {
    await Promise.allSettled([host, ...guestContext.pages()].map(page =>
      page.evaluate(() => { Reflect.get(window, '__roadsterDuel')?.leave(); })));
    await guestContext.close();
    await Promise.all([rm(control, { force: true }), rm(failures, { force: true })]);
  }
});

test('Radio stays live through drawing and racing, with the mic button in the corner (owner 2026-12-09)', async ({ page: host, browser, browserName }) => {
  test.skip(browserName !== 'chromium', 'Uses a Chromium synthetic microphone');
  const guestContext = await browser.newContext({ viewport: { width: 375, height: 667 }, hasTouch: true, permissions: ['microphone'] });
  try {
    await Promise.all([rm(control, { force: true }), rm(failures, { force: true })]);
    const guest = await guestContext.newPage();
    await observeMic(guest);
    await host.goto('/');
    await host.getByRole('button', { name: 'Multiplayer', exact: true }).click();
    await host.getByRole('button', { name: 'Private Race' }).click();
    await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room', exact: true }).click();
    await setDriver(host, 'Race Host');
    await guest.goto(host.url());
    await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    await setDriver(guest, 'Race Guest');
    for (const page of [host, guest]) {
      await expect(page.getByRole('button', { name: 'Unmute mic', exact: true })).toBeEnabled({ timeout: 30_000 });
    }
    const hud = guest.locator('.radio-hud');
    await expect(hud).toBeHidden();
    await host.getByRole('button', { name: 'Start drawing', exact: true }).click();
    // Drawing: the mic button replaces the paddock's Radio panel; unmuting there publishes at once.
    await expect(guest.getByRole('button', { name: 'Unmute Radio mic', exact: true })).toBeVisible({ timeout: 30_000 });
    await expect(hud).toBeInViewport({ ratio: 1 });
    await guest.getByRole('button', { name: 'Unmute Radio mic', exact: true }).click();
    await expect(guest.getByRole('button', { name: 'Mute Radio mic', exact: true })).toBeVisible({ timeout: 15_000 });
    expect(await micTracks(guest)).toContain('live');
    await Promise.all([host, guest].map(lockReferenceLine));
    await expect.poll(() => guest.evaluate(() => (window as any).__roadster?.getState().phase), { timeout: 60_000 }).toBe('racing');
    // Racing: still connected, still talking, and the button stays in place.
    await expect(guest.getByRole('button', { name: 'Mute Radio mic', exact: true })).toBeVisible();
    await expect(hud).toBeInViewport({ ratio: 1 });
    expect(await micTracks(guest)).toEqual(['live']);
    await Promise.all([host, guest].map(page =>
      expect(page.getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 90_000 })));
    // Results: the paddock panel takes over again with the same live mic; nothing was revoked during the race.
    await expect(hud).toBeHidden();
    await expect(guest.getByText('Your mic is on', { exact: true })).toBeVisible();
    expect(await micTracks(guest)).toEqual(['live']);
  } finally {
    await guestContext.close();
  }
});
