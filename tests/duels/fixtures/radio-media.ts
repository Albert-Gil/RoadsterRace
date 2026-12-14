import type { RadioMedia } from '../../../src/duels/radio';

/** B-voice outage fixture. Use a real Chromium capture track with an in-process media transport. */
export function createRadioMedia(): RadioMedia {
  let track: MediaStreamTrack | undefined;
  let closed = false;
  const stopMic = () => { track?.stop(); track = undefined; };
  return {
    async connect() {},
    async captureMic() {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      const mic = stream.getAudioTracks()[0];
      if (closed) { mic?.stop(); return false; }
      track = mic;
      return track !== undefined;
    },
    async publishMic() { return track?.readyState === 'live'; },
    stopMic,
    deafen() {},
    volume() {},
    async unlockAudio() {},
    close() { closed = true; stopMic(); },
  };
}
