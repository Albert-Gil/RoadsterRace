import type { Page } from '@playwright/test';

export async function observeMic(page: Page) {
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

export const micTracks = (page: Page) => page.evaluate(() => {
  const tracks: MediaStreamTrack[] = Reflect.get(window, 'radioTestMicTracks');
  return tracks.map(track => track.readyState);
});
// Submit a valid line through the isolated client's lock path for tests that exercise Radio rather than drawing.
export async function lockReferenceLine(page: Page) {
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
