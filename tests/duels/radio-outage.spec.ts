import { expect, test } from '@playwright/test';
import { readFile, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pickLaps } from './pick';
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
    await host.getByLabel('Driver name', { exact: true }).fill('Outage Host');
    await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room', exact: true }).click();
    await expect(host.getByRole('heading', { name: 'Roadster Radio' })).toBeVisible({ timeout: 60_000 });
    await guest.goto(host.url());
    await guest.getByLabel('Driver name', { exact: true }).fill('Outage Guest');
    await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    for (const page of [host, guest]) {
      await expect(page.getByRole('button', { name: 'Unmute mic', exact: true })).toBeEnabled({ timeout: 30_000 });
    }
    await host.getByRole('button', { name: 'Unmute mic', exact: true }).click();
    await expect(host.getByText('Your mic is on', { exact: true })).toBeVisible();
    expect(await micTracks(host)).toContain('live');

    await writeFile(control, 'offline');
    await host.getByRole('button', { name: 'Start drawing', exact: true }).click();
    await expect(host.getByRole('heading', { name: 'Roadster Radio' })).toHaveCount(0);
    expect(await micTracks(host)).toEqual(['ended']);
    await Promise.all([host, guest].map(lockReferenceLine));
    await Promise.all([host, guest].map(page =>
      expect(page.getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 90_000 })));
    const attempted = (await readFile(failures, 'utf8')).split('\n');
    expect(attempted).toEqual(expect.arrayContaining(['DeleteRoom', 'RemoveParticipant']));
    for (const page of [host, guest]) {
      await expect(page.getByRole('heading', { name: 'Roadster Radio' })).toHaveCount(0);
    }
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
