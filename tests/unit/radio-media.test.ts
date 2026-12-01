import { EventEmitter } from 'node:events';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { createRadioMedia } from '../../src/duels/radio-media';

const sdk = vi.hoisted(() => ({ createTrack: vi.fn(), room: undefined as unknown }));
vi.mock('livekit-client', () => ({
  createLocalAudioTrack: sdk.createTrack,
  Room: class extends EventEmitter {
    localParticipant = { permissions: { canPublish: false }, publishTrack: vi.fn(async () => {}), unpublishTrack: vi.fn(async () => {}) };
    disconnect = vi.fn(async () => {});
    remoteParticipants = new Map();
    constructor() { super(); sdk.room = this; }
  },
  RoomEvent: new Proxy({}, { get: (_, event) => event }), TrackEvent: { Ended: 'Ended' },
  Track: { Kind: { Audio: 'audio' }, Source: { Microphone: 'microphone' } },
}));

function setup() {
  const media = createRadioMedia({ peers: vi.fn(), speakers: vi.fn(), playback: vi.fn(), reconnecting: vi.fn(), disconnected: vi.fn(), micEnded: vi.fn() });
  const room = sdk.room as EventEmitter & { localParticipant: { permissions: { canPublish: boolean }; publishTrack: ReturnType<typeof vi.fn> }; disconnect: ReturnType<typeof vi.fn> };
  const mic = { stop: vi.fn(), on: vi.fn() };
  return { media, room, mic };
}
afterEach(() => vi.unstubAllGlobals());

describe('Roadster Radio media adapter', () => {
  it('stops a late microphone capture, and cancels publication waiting on provider permission', async () => {
    const { media, room, mic } = setup();
    let captured!: (track: typeof mic) => void;
    sdk.createTrack.mockReturnValueOnce(new Promise(resolve => { captured = resolve; }));
    const first = media.captureMic(); media.stopMic(); captured(mic);
    expect(await first).toBe(false);
    expect(mic.stop).toHaveBeenCalledTimes(1);
    sdk.createTrack.mockResolvedValueOnce(mic);
    await media.captureMic();
    const publishing = media.publishMic();
    media.close();
    expect(mic.stop).toHaveBeenCalledTimes(2);
    expect(await publishing).toBe(false);
    expect(room.localParticipant.publishTrack).not.toHaveBeenCalled();
  });

  it('detaches playback synchronously on closure and ignores late provider tracks', () => {
    const { media, room } = setup();
    const append = vi.fn(), element = { pause: vi.fn(), remove: vi.fn() };
    const track = { kind: 'audio', attach: vi.fn(() => element), detach: vi.fn(), setVolume: vi.fn() };
    vi.stubGlobal('document', { body: { append } });
    const subscribed = () => room.emit('TrackSubscribed', track, { source: 'microphone' }, { metadata: 'guest' });
    media.volume('guest', .5);
    subscribed();
    expect(append).toHaveBeenCalledWith(element);
    expect(track.setVolume).toHaveBeenLastCalledWith(.5);
    media.deafen(true);
    expect(track.setVolume).toHaveBeenLastCalledWith(0);
    media.close();
    expect(element.pause).toHaveBeenCalled();
    expect(track.detach).toHaveBeenCalledWith(element);
    expect(element.remove).toHaveBeenCalled();
    expect(room.disconnect).toHaveBeenCalled();
    subscribed();
    expect(track.attach).toHaveBeenCalledTimes(1);
  });
});
