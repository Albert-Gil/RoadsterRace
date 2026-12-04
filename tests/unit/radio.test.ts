import { afterEach, describe, expect, it, vi } from 'vitest';
import { RoadsterRadio, type RadioMedia, type RadioMediaEvents } from '../../src/duels/radio';

afterEach(() => vi.unstubAllGlobals());

function rig(state: PermissionState = 'granted') {
  const permission = vi.fn<() => Promise<{ state: PermissionState }>>(async () => ({ state }));
  vi.stubGlobal('navigator', { permissions: { query: permission } });
  const send = vi.fn(), preference = vi.fn();
  let events: RadioMediaEvents;
  const media = {
    connect: vi.fn(async () => {}), captureMic: vi.fn(async () => true), publishMic: vi.fn(async () => true),
    stopMic: vi.fn(), deafen: vi.fn(), volume: vi.fn(), unlockAudio: vi.fn(async () => {}), close: vi.fn(),
  } satisfies RadioMedia;
  const load = vi.fn(async () => ({ createRadioMedia: (callbacks: RadioMediaEvents) => { events = callbacks; return media; } }));
  const radio = new RoadsterRadio(send, vi.fn(), load, preference);
  const grant = (request: number, generation = 'lobby') => radio.grant({ request, generation, url: 'wss://voice.test', token: 'test', identity: 'voice' });
  const connect = async () => { await grant(1); };
  radio.offer('lobby');
  return { radio, grant, connect, send, media, load, preference, permission, events: () => events };
}

async function acknowledgeMic({ radio, send }: ReturnType<typeof rig>, generation: string) {
  await vi.waitFor(() => expect(send).toHaveBeenLastCalledWith('voice-mic', { generation, enabled: true, attempt: expect.any(Number) }), { interval: 1, timeout: 100 });
  const attempt: number = send.mock.lastCall?.[1].attempt;
  radio.state({ kind: 'mic', generation, enabled: true, attempt });
  await Promise.resolve();
  expect(radio.status?.mic).toBe('on');
  return attempt;
}

describe('Roadster Radio phase lifecycle', () => {
  it('starts loading and joins only once per offer, ignores stale grants and starts listen-only', async () => {
    const { radio, send, grant, media, load } = rig();
    expect(load).toHaveBeenCalledOnce();
    radio.offer('lobby'); radio.leave(); radio.join();
    expect(send.mock.calls).toEqual([
      ['voice-join', { generation: 'lobby', request: 1 }], ['voice-leave', { generation: 'lobby' }],
      ['voice-join', { generation: 'lobby', request: 2 }],
    ]);
    await grant(1); await grant(2, 'previous');
    radio.state({ kind: 'unavailable', generation: 'lobby', request: 1 });
    expect(media.connect).not.toHaveBeenCalled();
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

  it('keeps the seat playable and muted when microphone permission is denied', async () => {
    const { radio, connect, media, send } = rig();
    media.captureMic.mockRejectedValueOnce(new Error('Permission denied'));
    await connect();
    radio.toggleMic();
    await Promise.resolve();
    expect(radio.status).toMatchObject({ state: 'joined', mic: 'off', notice: 'Microphone unavailable. Check your permissions.' });
    expect(media.publishMic).not.toHaveBeenCalled();
    expect(send.mock.calls.map(([type]) => type)).toEqual(['voice-join']);
    radio.leave();
  });

  it('retries a temporarily refused auto-join and cancels that retry when the window closes', async () => {
    vi.useFakeTimers();
    try {
      const { radio, send } = rig();
      const unavailable = { kind: 'unavailable', generation: 'lobby', request: 1 } as const;
      radio.state(unavailable);
      await vi.advanceTimersByTimeAsync(750);
      expect(send).toHaveBeenCalledTimes(2);
      radio.state(unavailable);
      radio.offer();
      await vi.advanceTimersByTimeAsync(1_000);
      expect(send).toHaveBeenCalledTimes(2);
      expect(radio.status).toBeUndefined();
    } finally { vi.useRealTimers(); }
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
    expect(radio.status).toMatchObject({ state: 'joining', mic: 'off' });
    radio.leave();
  });

  it('restores a live mic after the race and after returning to the same generation', async () => {
    const r = rig();
    const { radio, send, media, preference } = r;
    await r.connect();
    radio.toggleMic();
    const lobbyAttempt = await acknowledgeMic(r, 'lobby');
    expect(preference).toHaveBeenLastCalledWith(true);

    radio.offer();
    expect(media.close).toHaveBeenCalledTimes(1);
    expect(radio.status).toBeUndefined();
    radio.offer('results');
    await r.grant(2, 'results');
    const resultsAttempt = await acknowledgeMic(r, 'results');
    expect(resultsAttempt).toBeGreaterThan(lobbyAttempt);

    radio.leave(); radio.offer();
    expect(media.close).toHaveBeenCalledTimes(2);
    radio.offer('results');
    await r.grant(3, 'results');
    radio.state({ kind: 'mic', generation: 'results', enabled: true, attempt: resultsAttempt });
    expect(media.publishMic).toHaveBeenCalledTimes(2);
    await acknowledgeMic(r, 'results');
    expect(media.publishMic).toHaveBeenCalledTimes(3);

    radio.toggleMic();
    expect(preference).toHaveBeenLastCalledWith(false);
    expect(send).toHaveBeenLastCalledWith('voice-mic', { generation: 'results', enabled: false });
    radio.offer('return-lobby');
    await r.grant(4, 'return-lobby');
    expect(radio.status?.mic).toBe('off');
    expect(media.captureMic).toHaveBeenCalledTimes(3);
    radio.leave();
  });

  it('restores a saved seat choice after media reconnect, and remembers host mute', async () => {
    const r = rig();
    const { radio, events, preference, media } = r;
    radio.restoreMicPreference(true);
    await r.connect();
    await acknowledgeMic(r, 'lobby');
    events().reconnecting(true);
    expect(radio.status).toMatchObject({ state: 'reconnecting', mic: 'off' });
    events().reconnecting(false);
    await acknowledgeMic(r, 'lobby');
    radio.state({ kind: 'mic', generation: 'lobby', enabled: false });
    expect(preference).toHaveBeenLastCalledWith(false);
    radio.offer('results');
    await r.grant(2, 'results');
    expect(radio.status?.mic).toBe('off');
    expect(media.captureMic).toHaveBeenCalledTimes(2);
    radio.leave();
  });

  it.each(['prompt', 'denied', 'unsupported'] as const)('waits for a Mic tap when permission is %s', async (state) => {
    const r = rig(state === 'unsupported' ? 'prompt' : state);
    if (state === 'unsupported') r.permission.mockRejectedValue(new TypeError('Unsupported permission'));
    const { radio, media, preference } = r;
    radio.restoreMicPreference(true);
    await r.connect();
    expect(r.permission).toHaveBeenCalledWith({ name: 'microphone' });
    expect(media.captureMic).not.toHaveBeenCalled();
    expect(preference).not.toHaveBeenCalled();
    expect(radio.status).toMatchObject({ state: 'joined', mic: 'off' });

    radio.toggleMic();
    await acknowledgeMic(r, 'lobby');
    expect(media.captureMic).toHaveBeenCalledOnce();
    radio.leave();
  });

  it('ignores a granted query that resolves after the radio window closes', async () => {
    const r = rig();
    let resolvePermission!: (permission: { state: PermissionState }) => void;
    r.permission.mockReturnValueOnce(new Promise(resolve => { resolvePermission = resolve; }));
    r.radio.restoreMicPreference(true);
    await r.connect();
    r.radio.offer();
    resolvePermission({ state: 'granted' });
    await Promise.resolve();
    expect(r.media.captureMic).not.toHaveBeenCalled();
    expect(r.radio.status).toBeUndefined();
  });

  it('clears an automatic restore preference if the device refuses capture', async () => {
    const { radio, connect, media, grant, preference } = rig();
    radio.restoreMicPreference(true);
    media.captureMic.mockRejectedValueOnce(new Error('Permission denied'));
    await connect();
    expect(radio.status).toMatchObject({ state: 'joined', mic: 'off' });
    expect(preference.mock.calls).toEqual([[false]]);
    radio.offer('results');
    await grant(2, 'results');
    expect(media.captureMic).toHaveBeenCalledOnce();
    radio.leave();
  });

  it('restores playback explicitly and discards a pending unmute on provider reconnection', async () => {
    const { radio, connect, media, events } = rig();
    await connect();
    events().peers(['guest'], ['guest']); events().speakers(['guest']); events().playback(true);
    expect(radio.status).toMatchObject({ peers: ['guest'], unmuted: ['guest'], speakers: ['guest'], audioBlocked: true });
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
