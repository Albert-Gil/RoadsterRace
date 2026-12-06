import { createHmac } from 'node:crypto';
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';
import { Server } from '@colyseus/core';
import { Client, type Room } from '@colyseus/sdk';
import { WebSocketTransport } from '@colyseus/ws-transport';
import { describe, expect, it, vi } from 'vitest';
import { DuelRoom } from '../../server/duel-room';
import { liveKitVoice, RoomVoice, type VoiceProvider } from '../../server/voice';
import { findCircuit } from '../../src/content/circuits';
import { COMPILER_VERSION } from '../../src/core/route';
import { RULES } from '../../src/core/simulation';
import { DUEL_PROTOCOL, type RadioGrant, type RoomView } from '../../src/duels/protocol';

const env = { VOICE_PROVIDER: 'livekit', LIVEKIT_URL: 'wss://fixture.livekit.cloud', LIVEKIT_API_KEY: 'fixture-key', LIVEKIT_API_SECRET: 'fixture-secret' };
const claims = (token: string) => JSON.parse(Buffer.from(token.split('.')[1], 'base64url').toString());

function fixture(wait?: (ms: number) => Promise<void>) {
  const provider = {
    grant: vi.fn<VoiceProvider['grant']>(() => ({ url: env.LIVEKIT_URL, token: 'fixture-grant' })),
    mic: vi.fn<VoiceProvider['mic']>(async () => true),
    clear: vi.fn<VoiceProvider['clear']>(async () => {}),
    remove: vi.fn<VoiceProvider['remove']>(async () => {}),
  };
  const send = vi.fn(), changed = vi.fn(), voice = new RoomVoice('GAME2', provider, send, changed, wait);
  voice.phase('lobby');
  return { voice, provider, send, changed, generation: voice.offer!.generation };
}

describe('Radio cleanup after the room closes', () => {
  it('stops retrying a failing provider once the room is gone and every grant has expired (review 2026-12-06 finding 4)', async () => {
    let clock = 0;
    const provider = { grant: vi.fn(() => ({ url: env.LIVEKIT_URL, token: 'g' })), mic: vi.fn(async () => true),
      clear: vi.fn(async () => { throw new Error('down'); }), remove: vi.fn(async () => { throw new Error('down'); }) };
    const wait = vi.fn(async (ms: number) => { clock += ms; });
    const voice = new RoomVoice('GAME3', provider, vi.fn(), vi.fn(), wait, () => clock);
    voice.phase('lobby'); voice.join('s1', voice.offer!.generation);
    voice.phase('closed');
    await vi.waitFor(() => expect(wait.mock.calls.length).toBeGreaterThan(0));
    const settle = async () => { for (let i = 0; i < 50; i++) await Promise.resolve(); };
    await settle(); const calls = provider.remove.mock.calls.length; await settle();
    expect(provider.remove.mock.calls.length).toBe(calls); // the loop ended
    expect(clock).toBeGreaterThanOrEqual(30_000); expect(clock).toBeLessThan(90_000);
  });
});

describe('LiveKit voice adapter', () => {
  it('requires an explicit flag and a wire-safe project URL', () => {
    expect(liveKitVoice({ ...env, VOICE_PROVIDER: 'off' })).toBeUndefined();
    expect(liveKitVoice({ ...env, LIVEKIT_API_SECRET: '' })).toBeUndefined();
    expect(liveKitVoice({ ...env, LIVEKIT_URL: 'wss://fixture.livekit.cloud.example.org' })).toBeUndefined();
    expect(liveKitVoice({ ...env, LIVEKIT_URL: 'https://fixture.livekit.cloud/a-path' })).toBeUndefined();
    expect(liveKitVoice(env)).toBeDefined();
  });

  it('signs a short-lived listen-only grant and scopes provider admin requests', async () => {
    const http = vi.fn<typeof fetch>(async () => new Response('{}'));
    const provider = liveKitVoice(env, http, () => 42_000)!;
    const grant = provider.grant('radio-room', 'voice-id', 'game-seat');
    const [header, body, signature] = grant.token.split('.');
    expect(signature).toBe(createHmac('sha256', env.LIVEKIT_API_SECRET).update(`${header}.${body}`).digest('base64url'));
    expect(claims(grant.token)).toEqual({ iss: env.LIVEKIT_API_KEY, sub: 'voice-id', metadata: 'game-seat', nbf: 42, exp: 72,
      video: { room: 'radio-room', roomJoin: true, canPublish: false, canSubscribe: true, canPublishData: false, canUpdateOwnMetadata: false } });
    await provider.mic('radio-room', 'voice-id', true);
    await provider.clear('radio-room');
    await provider.remove('radio-room', 'voice-id');
    const [update, clear, revoke] = http.mock.calls;
    expect(update[0]).toBe('https://fixture.livekit.cloud/twirp/livekit.RoomService/UpdateParticipant');
    expect(JSON.parse(String(update[1]?.body))).toEqual({ room: 'radio-room', identity: 'voice-id', permission: {
      canPublish: true, canSubscribe: true, canPublishData: false, canPublishSources: ['MICROPHONE'], canUpdateMetadata: false,
    } });
    expect(claims(new Headers(update[1]?.headers).get('Authorization')!.split(' ')[1]).video).toEqual({ room: 'radio-room', roomAdmin: true });
    expect(clear[0]).toBe('https://fixture.livekit.cloud/twirp/livekit.RoomService/DeleteRoom');
    expect(JSON.parse(String(clear[1]?.body))).toEqual({ room: 'radio-room' });
    expect(claims(new Headers(clear[1]?.headers).get('Authorization')!.split(' ')[1]).video).toEqual({ roomCreate: true });
    expect(revoke[0]).toBe('https://fixture.livekit.cloud/twirp/livekit.RoomService/RemoveParticipant');
    expect(JSON.parse(String(revoke[1]?.body))).toEqual({ room: 'radio-room', identity: 'voice-id', revoke_token_ts: 44 });
  });

  it('treats missing rooms and unused identities as successful provider cleanup', async () => {
    const http = vi.fn<typeof fetch>(async () => new Response('missing', { status: 404 }));
    const provider = liveKitVoice(env, http, () => 42_000)!;
    await expect(provider.clear('radio-room')).resolves.toBeUndefined();
    await expect(provider.remove('radio-room', 'never-joined')).resolves.toBeUndefined();
    expect(http).toHaveBeenCalledTimes(2);
  });
});

it('routes voice grants to authenticated seats and ignores guest moderation and post-lobby requests', async () => {
  const http = createServer();
  const server = new Server({ transport: new WebSocketTransport({ server: http }), greet: false, gracefullyShutdown: false });
  const requests: { method: string; identity: string; permission?: { canPublish: boolean } }[] = [];
  const fetchHttp = fetch;
  for (const [name, value] of Object.entries(env)) vi.stubEnv(name, value);
  vi.stubGlobal('fetch', (input: RequestInfo | URL, params?: RequestInit) => {
    const url = new URL(input instanceof Request ? input.url : input);
    if (url.hostname !== 'fixture.livekit.cloud') return fetchHttp(input, params);
    requests.push({ method: url.pathname.split('/').at(-1)!, ...JSON.parse(String(params?.body)) });
    return Promise.resolve(new Response('{}'));
  });
  const sockets: Room[] = [];
  try {
    server.define('private_duel', DuelRoom);
    await server.listen(0, '127.0.0.1');
    const client = new Client(`http://127.0.0.1:${(http.address() as AddressInfo).port}`);
    const track = findCircuit('coastal-launch').track;
    const options = { circuit: track.id, laps: 1, protocol: DUEL_PROTOCOL, physics: RULES.version, compiler: COMPILER_VERSION, versions: { [track.id]: track.version }, name: 'Driver' };
    const attach = (room: Room) => {
      sockets.push(room);
      const driver = { view: undefined as RoomView | undefined, grants: [] as RadioGrant[], updates: 0 };
      room.onMessage('room', view => { driver.view = view; driver.updates++; });
      room.onMessage('voice-grant', grant => driver.grants.push(grant));
      room.onMessage('seat', () => {});
      room.onMessage('voice-state', () => {});
      room.send('sync');
      return driver;
    };
    const host = await client.create('private_duel', options), h = attach(host);
    const guest = await client.joinById(host.roomId, options), g = attach(guest);
    await vi.waitFor(() => expect(g.view?.radio?.generation).toBeDefined());
    const generation = g.view!.radio!.generation;
      guest.send('voice-join', { generation, seat: host.sessionId, request: 7 });
    await vi.waitFor(() => expect(g.grants).toHaveLength(1));
    expect(h.grants).toHaveLength(0);
    expect(claims(g.grants[0].token).metadata).toBe(guest.sessionId);
      expect(g.grants[0].request).toBe(7);
    guest.send('voice-mic', { generation, enabled: true });
    await vi.waitFor(() => expect(requests).toHaveLength(1));
    const lobbyUpdates = g.updates;
    guest.send('voice-mute', { generation, target: 'all' });
    guest.send('sync');
    await vi.waitFor(() => expect(g.updates).toBeGreaterThan(lobbyUpdates));
    expect(requests).toHaveLength(1);
    host.send('voice-mute', { generation, target: guest.sessionId });
    await vi.waitFor(() => expect(requests.some(r => r.permission?.canPublish === false)).toBe(true));
    expect(requests.map(r => r.permission?.canPublish)).toEqual([true, false]);
    host.send('start');
    await vi.waitFor(() => expect(g.view?.phase).toBe('drawing'));
    expect(g.view?.radio).toBeUndefined();
    const drawingUpdates = g.updates;
    guest.send('voice-join', { generation });
    guest.send('voice-mic', { generation, enabled: true });
    guest.send('sync');
    await vi.waitFor(() => expect(g.updates).toBeGreaterThan(drawingUpdates));
    await vi.waitFor(() => expect(requests.some(r => r.method === 'DeleteRoom')).toBe(true));
    await vi.waitFor(() => expect(requests.filter(r => r.method === 'RemoveParticipant')).toHaveLength(1));
    expect(g.grants).toHaveLength(1);
    expect(requests.map(r => r.method)).toEqual([
      'UpdateParticipant', 'UpdateParticipant', 'DeleteRoom', 'RemoveParticipant',
    ]);
  } finally {
    await Promise.allSettled(sockets.map(socket => socket.leave()));
    await server.gracefullyShutdown(false);
    vi.unstubAllGlobals();
    vi.unstubAllEnvs();
  }
}, 15000);

describe('room voice lifetime', () => {
  it('opens a new listen-only window at results and resets it on returning to the lobby', async () => {
    const { voice, provider, generation } = fixture();
    const lobby = voice.join('host', generation)!;
    for (const phase of ['drawing', 'staging', 'countdown', 'racing'] as const) {
      voice.phase(phase);
      expect(voice.offer).toBeUndefined();
    }
    voice.phase('results');
    await vi.waitFor(() => expect(voice.offer).toBeDefined());
    const results = voice.offer!.generation;
    expect(results).not.toBe(generation);
    expect(voice.join('host', generation)).toBeUndefined();
    const postRace = voice.join('host', results)!;
    expect(postRace.identity).not.toBe(lobby.identity);
    expect(provider.mic).not.toHaveBeenCalled();
    voice.phase('lobby');
    expect(voice.offer).toBeUndefined();
    await vi.waitFor(() => expect(voice.offer).toBeDefined());
    expect(voice.offer!.generation).not.toBe(results);
    expect(voice.join('host', results)).toBeUndefined();
    expect(provider.remove.mock.calls.map(([, identity]) => identity)).toEqual([lobby.identity, postRace.identity]);
  });

  it('starts each lobby muted and discards stale grants and mic updates on the boundary', async () => {
    const { voice, provider, send, generation } = fixture();
    const host = voice.join('host', generation)!;
    const neverConnected = voice.join('guest', generation)!;
    expect(voice.join('host', generation)).toBe(host);
    expect(provider.mic).not.toHaveBeenCalled();
    let finish!: (answer: boolean) => void;
    provider.mic.mockReturnValueOnce(new Promise(resolve => { finish = resolve; }));
    voice.mic('host', generation, true);
    voice.phase('drawing');
    expect(voice.offer).toBeUndefined();
    expect(voice.join('guest', generation)).toBeUndefined();
    await vi.waitFor(() => expect(provider.clear).toHaveBeenCalledWith(expect.stringContaining('rr-GAME2-')));
    expect(provider.remove.mock.calls.map(([, id]) => id)).toEqual([host.identity, neverConnected.identity]);
    finish(true);
    voice.phase('lobby');
    await vi.waitFor(() => expect(voice.offer).toBeDefined());
    expect(voice.offer!.generation).not.toBe(generation);
    expect(voice.join('host', generation)).toBeUndefined();
    expect(voice.join('host', voice.offer!.generation)?.identity).not.toBe(host.identity);
    expect(send.mock.calls.filter(([, state]) => state.kind === 'mic' && state.enabled)).toEqual([]);
  });

  it('clears the provider room once, then still revokes unused and departed identities', async () => {
    const { voice, provider, generation } = fixture();
    const connected = voice.join('host', generation)!;
    const unused = voice.join('idle', generation)!;
    const departed = voice.join('guest', generation)!;
    voice.leave('guest', generation);
    await vi.waitFor(() => expect(voice.join('guest', generation)?.identity).not.toBe(departed.identity));
    provider.remove.mockClear();
    provider.clear.mockClear();
    voice.phase('drawing');
    await vi.waitFor(() => expect(provider.clear).toHaveBeenCalledOnce());
    await vi.waitFor(() => expect(provider.remove).toHaveBeenCalledTimes(2));
    expect(provider.remove.mock.calls.map(([, id]) => id).sort()).toEqual([connected.identity, unused.identity].sort());
    expect(provider.remove.mock.calls.map(([, id]) => id)).not.toContain(departed.identity);
  });

  it('keeps later lobbies unavailable until failed cleanup is confirmed', async () => {
    let retry!: () => void;
    const wait = vi.fn(() => new Promise<void>(resolve => { retry = resolve; }));
    const { voice, provider, generation, changed } = fixture(wait);
    voice.join('host', generation);
    voice.join('guest', generation);
    provider.clear.mockRejectedValueOnce(new Error('offline'));
    provider.remove.mockRejectedValueOnce(new Error('offline'));
    voice.phase('racing');
    voice.phase('lobby');
    await vi.waitFor(() => expect(wait).toHaveBeenCalledWith(500));
    expect(voice.offer).toBeUndefined();
    expect(changed).not.toHaveBeenCalled();
    retry();
    await vi.waitFor(() => expect(changed).toHaveBeenCalledOnce());
    // First wave: clear fails, one remove fails and one succeeds; retry clears once then finishes removes.
    expect(provider.clear.mock.calls.length).toBeGreaterThanOrEqual(1);
    expect(provider.remove.mock.calls.length).toBeGreaterThanOrEqual(3);
    expect(voice.offer?.generation).not.toBe(generation);
    voice.phase('closed');
    voice.phase('lobby');
    expect(voice.offer).toBeUndefined();
  });

  it('mutes a target or everyone and suppresses a slow enable reply superseded by a mute', async () => {
    const { voice, provider, send, generation } = fixture();
    const host = voice.join('host', generation)!, guest = voice.join('guest', generation)!;
    let finish!: (answer: boolean) => void;
    provider.mic.mockReturnValueOnce(new Promise(resolve => { finish = resolve; }));
    voice.mic('guest', generation, true);
    voice.mute(generation, 'guest');
    expect(send.mock.calls).toEqual([['guest', { generation, kind: 'mic', enabled: false }]]);
    finish(true);
    await vi.waitFor(() => expect(provider.mic).toHaveBeenCalledTimes(2));
    expect(provider.mic.mock.calls.map(([, id, value]) => [id, value])).toEqual([[guest.identity, true], [guest.identity, false]]);
    voice.mic('host', generation, true);
    await vi.waitFor(() => expect(send).toHaveBeenCalledWith('host', { generation, kind: 'mic', enabled: true }));
    voice.mute(generation, 'all');
    await vi.waitFor(() => expect(provider.mic.mock.calls.at(-1)?.slice(1)).toEqual([host.identity, false]));
    expect(send).toHaveBeenCalledWith('guest', { generation, kind: 'mic', enabled: false });
    expect(send.mock.calls.some(([seat, state]) => seat === 'guest' && state.enabled)).toBe(false);
  });

  it('revokes a departed seat immediately and gives its next opt-in a new identity', async () => {
    const { voice, provider, generation } = fixture();
    const first = voice.join('guest', generation)!;
    let finish!: () => void;
    provider.remove.mockReturnValueOnce(new Promise(resolve => { finish = resolve; }));
    voice.leave('guest', generation);
    expect(voice.join('guest', generation)).toBeUndefined();
    expect(provider.remove.mock.calls[0]?.[1]).toBe(first.identity);
    finish();
    await vi.waitFor(() => expect(voice.join('guest', generation)?.identity).toBeDefined());
    expect(voice.join('guest', generation)?.identity).not.toBe(first.identity);
  });
});
