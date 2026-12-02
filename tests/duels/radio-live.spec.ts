import { expect, test, type Page } from '@playwright/test';
import { draw } from './draw';
import { pickLaps } from './pick';

const staging = process.env.ROADSTER_LIVE_VOICE_STAGING === '1';
test.skip(!staging && process.env.ROADSTER_LIVE_VOICE_TEST !== '1', 'Opt in and configure the LiveKit Cloud test project');

async function observeMic(page: Page) {
  await page.addInitScript(() => {
    const devices = navigator.mediaDevices;
    const capture = devices.getUserMedia.bind(devices);
    const tracks: MediaStreamTrack[] = [];
    Reflect.set(window, 'radioTestMicTracks', tracks);
    devices.getUserMedia = async constraints => {
      const stream = await capture(constraints);
      tracks.push(...stream.getAudioTracks());
      return stream;
    };
  });
}

const micTracks = (page: Page) => page.evaluate(() => {
  const tracks: MediaStreamTrack[] = Reflect.get(window, 'radioTestMicTracks');
  return tracks.map(track => track.readyState);
});
const receiving = (page: Page) => page.locator('audio').evaluateAll(elements => elements.some(element => {
  const stream = (element as HTMLAudioElement).srcObject;
  return stream instanceof MediaStream && stream.getAudioTracks().some(track => track.readyState === 'live');
}));

async function joinedMuted(page: Page) {
  await expect(page.getByRole('button', { name: 'Unmute mic', exact: true })).toBeEnabled({ timeout: 30_000 });
  await expect(page.getByText('Your mic is muted', { exact: true })).toBeVisible();
  expect(await micTracks(page)).not.toContain('live');
  const enableSound = page.getByRole('button', { name: 'Enable sound', exact: true });
  if (await enableSound.isVisible()) await enableSound.click();
}

async function talk(speaker: Page, listener: Page) {
  await speaker.getByRole('button', { name: 'Unmute mic', exact: true }).click();
  await expect.poll(() => receiving(listener), { timeout: 15_000 }).toBe(true);
  expect(await micTracks(speaker)).toContain('live');
}

async function muted(speaker: Page, listener: Page) {
  await expect(speaker.getByRole('button', { name: 'Unmute mic', exact: true })).toBeEnabled();
  expect(await micTracks(speaker)).not.toContain('live');
  await expect.poll(() => receiving(listener), { timeout: 15_000 }).toBe(false);
}

// The live staging server enforces the real drawing deadline. Submit a valid line through the
// isolated client's normal lock path so software rendering cannot eat the deadline.
async function lockReferenceLine(page: Page) {
  await page.waitForFunction(() => Reflect.get(window, '__roadsterDuel')?.view?.phase === 'drawing');
  await page.evaluate(() => {
    const track = Reflect.get(window, '__roadster').getTrack() as {
      centerline: { x: number; z: number }[]; distances: number[]; length: number;
    };
    const step = Math.max(1, Math.floor(track.centerline.length / 54));
    const samples = track.centerline.flatMap((point, i) =>
      i % step === 0 || i === track.centerline.length - 1 ? [{ ...point, time: track.distances[i] / track.length * 6 }] : []);
    Reflect.get(window, '__roadsterDuel').lock(samples);
  });
}

async function micRestored(speaker: Page, listener: Page) {
  await expect(speaker.getByText('Your mic is on', { exact: true })).toBeVisible({ timeout: 30_000 });
  await expect.poll(() => receiving(listener), { timeout: 15_000 }).toBe(true);
  expect(await micTracks(speaker)).toContain('live');
}

test('Radio restores mic choices after returning to the tab, Results and the lobby', async ({ page: host, browser, request, browserName }) => {
  test.skip(browserName !== 'chromium', 'Uses the Chromium synthetic microphone');
  const rooms = staging ? 'https://roadster-race-radio-test.onrender.com' : `http://127.0.0.1:${process.env.DUEL_ROOM_PORT || '2661'}`;
  await expect.poll(async () => {
    const reply = await request.get(rooms + '/health', { timeout: 30_000 });
    return reply.ok() ? (await reply.json().catch(() => null))?.voice : undefined;
  }, { timeout: staging ? 90_000 : 5_000, message: 'The test room server should report LiveKit enabled' }).toBe('livekit');
  const guestContext = await browser.newContext({ permissions: ['microphone'], viewport: { width: 960, height: 640 } });
  try {
    const guest = await guestContext.newPage();
    await Promise.all([observeMic(host), observeMic(guest)]);
    await host.goto('/');
    await host.getByRole('button', { name: 'Multiplayer', exact: true }).click();
    // The inline help marker contributes '?' to the accessible name.
    await host.getByRole('button', { name: 'Private Race' }).click({ timeout: 30_000 });
    await host.getByLabel('Driver name', { exact: true }).fill('Radio Host');
    await pickLaps(host, 1);
    await host.getByRole('button', { name: 'Create room', exact: true }).click();
    await expect(host.getByRole('heading', { name: 'Roadster Radio' })).toBeVisible({ timeout: 60_000 });
    await guest.goto(host.url());
    await guest.getByLabel('Driver name', { exact: true }).fill('Radio Guest');
    await guest.getByRole('button', { name: 'Join room', exact: true }).click();
    await Promise.all([joinedMuted(host), joinedMuted(guest)]);
    expect(await micTracks(host)).toEqual([]);
    expect(await micTracks(guest)).toEqual([]);

    await talk(guest, host);
    const guestMic = host.locator('.seat-card', { hasText: 'Radio Guest' }).locator('.seat-radio');
    await expect(guestMic).toHaveText('Mic on');
    await host.getByRole('button', { name: 'Mute Radio Guest', exact: true }).click();
    await muted(guest, host);
    await expect(guestMic).toHaveText('Muted');
    await talk(guest, host);
    await talk(host, guest);
    await host.getByRole('button', { name: 'Mute all', exact: true }).click();
    await Promise.all([muted(guest, host), muted(host, guest)]);

    await talk(guest, host);
    await guest.evaluate(() => window.dispatchEvent(new PageTransitionEvent('pagehide', { persisted: true })));
    await expect(guest.getByRole('heading', { name: 'Roadster Radio' })).toHaveCount(0);
    expect(await micTracks(guest)).not.toContain('live');
    await expect.poll(() => receiving(host), { timeout: 15_000 }).toBe(false);
    await guest.evaluate(() => window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true })));
    await micRestored(guest, host);

    await host.getByRole('button', { name: 'Start drawing', exact: true }).click();
    await Promise.all([host, guest].map(async page => {
      await expect(page.getByRole('heading', { name: 'Roadster Radio' })).toHaveCount(0);
      expect(await micTracks(page)).not.toContain('live');
      expect(await receiving(page)).toBe(false);
    }));
    if (staging) await Promise.all([host, guest].map(lockReferenceLine));
    else await Promise.all([draw(host, false), draw(guest, true)]);
    await Promise.all([host, guest].map(page =>
      expect(page.getByRole('heading', { name: 'Race results' })).toBeVisible({ timeout: 90_000 })));
    await joinedMuted(host);
    await micRestored(guest, host);
    await host.getByRole('button', { name: 'Back to lobby', exact: true }).click();
    await Promise.all([host, guest].map(page =>
      expect(page.getByRole('heading', { name: 'Private room' })).toBeVisible()));
    await joinedMuted(host);
    await micRestored(guest, host);
  } finally {
    // Leave through the client so a failed smoke does not hold an Away room on staging.
    await Promise.allSettled([host, ...guestContext.pages()].map(page =>
      page.evaluate(() => { Reflect.get(window, '__roadsterDuel')?.leave(); })));
    await guestContext.close();
  }
});
