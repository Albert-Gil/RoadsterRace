import { describe, expect, it, vi } from 'vitest';
import { RoadsterRadio, type RadioMedia, type RadioMediaEvents } from '../../src/duels/radio';

function rig() {
  const send = vi.fn();
  let events: RadioMediaEvents;
  const media = {
    connect: vi.fn(async () => {}), captureMic: vi.fn(async () => true), publishMic: vi.fn(async () => true),
    stopMic: vi.fn(), deafen: vi.fn(), volume: vi.fn(), unlockAudio: vi.fn(async () => {}), close: vi.fn(),
  } satisfies RadioMedia;
  const load = vi.fn(async () => ({ createRadioMedia: (callbacks: RadioMediaEvents) => { events = callbacks; return media; } }));
  const radio = new RoadsterRadio(send, vi.fn(), load);
  const grant = (request: number, generation = 'lobby') => radio.grant({ request, generation, url: 'wss://voice.test', token: 'test', identity: 'voice' });
  const connect = async () => { radio.join(); await grant(1); };
  radio.offer('lobby');
  return { radio, grant, connect, send, media, load, events: () => events };
}

describe('Roadster Radio lobby lifecycle', () => {
  it('requires opt-in, ignores stale grants after cancellation and starts listen-only', async () => {
    const { radio, send, grant, media, load } = rig();
    expect(load).not.toHaveBeenCalled();
    radio.join(); radio.leave(); radio.join();
    expect(send.mock.calls).toEqual([
      ['voice-join', { generation: 'lobby', request: 1 }], ['voice-leave', { generation: 'lobby' }],
      ['voice-join', { generation: 'lobby', request: 2 }],
    ]);
    await grant(1); await grant(2, 'previous');
    radio.state({ kind: 'unavailable', generation: 'lobby', request: 1 });
    expect(load).not.toHaveBeenCalled();
    await grant(2);
    expect(radio.status).toMatchObject({ state: 'joined', mic: 'off' });
    expect(media.captureMic).not.toHaveBeenCalled();
    radio.leave();
  });

  it('publishes only after local capture and the current permission ack, then stops on host mute', async () => {
    const { radio, send, connect, media } = rig();
    await connect();
    radio.toggleMic();
    await Promise.resolve();
    const attempt = send.mock.lastCall?.[1].attempt;
    expect(send).toHaveBeenLastCalledWith('voice-mic', { generation: 'lobby', enabled: true, attempt });
    radio.state({ generation: 'lobby', kind: 'mic', enabled: true, attempt: attempt - 1 });
    expect(media.publishMic).not.toHaveBeenCalled();
    radio.state({ generation: 'lobby', kind: 'mic', enabled: true, attempt });
    await Promise.resolve();
    expect(radio.status?.mic).toBe('on');
    radio.state({ generation: 'lobby', kind: 'mic', enabled: false });
    expect(radio.status?.mic).toBe('off');
    expect(media.stopMic).toHaveBeenCalledTimes(1);
    radio.hostMute('all');
    radio.hostMute('guest');
    expect(send.mock.calls.slice(-2)).toEqual([
      ['voice-mute', { generation: 'lobby', target: 'all' }], ['voice-mute', { generation: 'lobby', target: 'guest' }],
    ]);
    radio.leave();
  });

  it('closes media immediately and discards late capture and callbacks on a lobby boundary', async () => {
    const { radio, send, connect, media, events } = rig();
    let finishCapture!: (captured: boolean) => void;
    media.captureMic.mockReturnValueOnce(new Promise(resolve => { finishCapture = resolve; }));
    await connect();
    radio.toggleMic();
    radio.offer();
    expect(media.close).toHaveBeenCalledTimes(1);
    finishCapture(true);
    events().reconnecting(false);
    await Promise.resolve();
    expect(send.mock.calls.map(([type]) => type)).toEqual(['voice-join']);
    expect(radio.status).toBeUndefined();
    radio.offer('next');
    expect(radio.status).toMatchObject({ state: 'idle', mic: 'off' });
  });

  it('restores playback explicitly and never resumes the mic after provider reconnection', async () => {
    const { radio, connect, media, events } = rig();
    await connect();
    events().peers(['guest']); events().speakers(['guest']); events().playback(true);
    expect(radio.status).toMatchObject({ peers: ['guest'], speakers: ['guest'], audioBlocked: true });
    radio.toggleDeafen(); radio.changeVolume('guest', .4); radio.unmutePlayback();
    expect(media.deafen).toHaveBeenCalledWith(true);
    expect(media.volume).toHaveBeenCalledWith('guest', .4);
    expect(media.unlockAudio).toHaveBeenCalled();
    radio.toggleMic();
    await Promise.resolve();
    events().reconnecting(true);
    expect(radio.status).toMatchObject({ state: 'reconnecting', mic: 'off', speakers: [] });
    events().reconnecting(false);
    expect(radio.status).toMatchObject({ state: 'joined', mic: 'off' });
    expect(media.publishMic).not.toHaveBeenCalled();
    events().disconnected();
    expect(radio.status).toMatchObject({ state: 'idle', mic: 'off' });
  });
});
