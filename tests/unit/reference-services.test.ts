import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import type { AddressInfo } from 'node:net';
import { afterEach, describe, expect, test, vi } from 'vitest';
import { cupHandler, CupRateLimiter } from '../../server/cup/http';
import { CupService } from '../../server/cup/service';
import { MemoryCupStore } from '../../server/cup/store';
import { liveKitVoice, RoomVoice, type VoiceProvider } from '../../server/voice';
import { ServerStats } from '../../server/stats';
import { duelTracks } from '../../server/duel-room';
import { capacitySettings, maxSeatsFor } from '../../server/capacity';
import { serverMaxSeats } from '../../src/core/seat-limits';
import { findCircuit } from '../../src/content/circuits';
import { COMPILER_VERSION, createPracticeSamples } from '../../src/core/route';
import { RULES } from '../../src/core/simulation';
import { CUP_PROTOCOL } from '../../src/cup/protocol';
import { checkRoomCode } from '../../src/duels/codes';
import { judgeHealth } from '../../src/duels/compatibility';
import { DUEL_PROTOCOL, duelVenues } from '../../src/duels/protocol';

// U0.9: the room server's reused service contracts (docs/unity/SERVICE_CONTRACTS.md). Every fixture in
// fixtures/reference/services/ is replayed against the current handlers: the Speed Cup HTTP API on a localhost
// socket with an in-memory store and a fixed clock, the LiveKit token and admin calls with fake credentials and a
// stubbed fetch, Radio room messages through RoomVoice with a fake provider, /stats from a fresh ServerStats, and
// /health from the same inputs server/index.ts uses (its builder runs at import and cannot be loaded; its source is
// pinned below instead). No network beyond 127.0.0.1, no database, no LiveKit project, no secret.
// RECORD_SERVICE_FIXTURES=1 rewrites the recorded responses (never the authored requests).
const RECORD = process.env.RECORD_SERVICE_FIXTURES === '1';
const root = new URL('../../fixtures/reference/services/', import.meta.url);
const read = <T>(file: string) => JSON.parse(readFileSync(new URL(file, root), 'utf8')) as T;
const write = (file: string, value: unknown) => writeFileSync(new URL(file, root), JSON.stringify(value, null, 2) + '\n');
const source = (file: string) => readFileSync(new URL(`../../${file}`, import.meta.url), 'utf8').replace(/\r\n/g, '\n');
type Json = null | boolean | number | string | Json[] | { [key: string]: Json };

afterEach(() => { vi.unstubAllEnvs(); vi.unstubAllGlobals(); });

// ---------------------------------------------------------------------------------------------- Speed Cup HTTP API
interface CupRequest { method: 'GET' | 'POST' | 'OPTIONS'; path: string; query?: Record<string, string>; body?: Json; raw?: string; rawBytes?: number }
interface CupStep { name: string; at?: number; repeat?: number; service?: 'next-physics'; capture?: Record<string, string>; request: CupRequest; response?: { status: number; headers?: Record<string, string>; body?: Json } }
interface CupScenario { name: string; storage?: 'off'; steps: CupStep[] }
interface CupFixture { note: string; protocol: number; start: number; formats: Record<string, string>; headers?: Record<string, string>; preflight?: Record<string, string>; scenarios: CupScenario[] }
interface Lines { circuit: string; source: string; locked: [number, number, number][]; draft: [number, number, number][] }

const JSON_HEADERS = ['content-type', 'cache-control', 'access-control-allow-origin'];
const PREFLIGHT_HEADERS = ['access-control-allow-origin', 'access-control-allow-methods', 'access-control-allow-headers', 'access-control-max-age'];

function lines(): Lines {
  if (RECORD && !existsSync(new URL('cup/lines.json', root))) {
    const track = findCircuit('coastal-launch').track, locked = createPracticeSamples(track, 8).map(p => [p.x, p.z, p.time] as [number, number, number]);
    write('cup/lines.json', { circuit: 'coastal-launch', source: 'createPracticeSamples(coastal-launch track, 8) as [x, z, timeMs]; draft = its first 40 samples', locked, draft: locked.slice(0, 40) });
  }
  return read<Lines>('cup/lines.json');
}

/** Replaces `${name}` placeholders: a whole-string `${line:…}` becomes that line; others become captured values. */
function fill(value: Json | undefined, vars: Map<string, string>, line: Lines): Json | undefined {
  if (typeof value === 'string') {
    const whole = /^\$\{line:(locked|draft)\}$/.exec(value);
    if (whole) return line[whole[1] as 'locked' | 'draft'];
    return value.replace(/\$\{([^}]+)\}/g, (_, name: string) => { const v = vars.get(name); if (v === undefined) throw new Error(`unbound ${name}`); return v; });
  }
  if (Array.isArray(value)) return value.map(v => fill(v, vars, line)!);
  if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([k, v]) => [k, fill(v, vars, line)!]));
  return value;
}
/** The inverse for responses: generated ids and tokens become their placeholder names. */
function normalize(value: Json, vars: Map<string, string>): Json {
  if (typeof value === 'string') { for (const [name, v] of vars) if (value === v) return '${' + name + '}'; return value; }
  if (Array.isArray(value)) return value.map(v => normalize(v, vars));
  if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([k, v]) => [k, normalize(v, vars)]));
  return value;
}
const at = (value: Json, path: string) => path.split('.').reduce<Json>((v, key) => (v as Record<string, Json>)[key], value);

async function serveCup(fixture: CupFixture, scenario: CupScenario) {
  const clock = { t: fixture.start }, store = new MemoryCupStore();
  const services = {
    current: new CupService(store, { now: () => clock.t }),
    'next-physics': new CupService(store, { now: () => clock.t, versions: { physics: RULES.version + 1, compiler: COMPILER_VERSION } }),
  };
  let active: keyof typeof services = 'current';
  const limiter = new CupRateLimiter(), handlers = Object.fromEntries(Object.entries(services).map(([k, s]) => [k, cupHandler(scenario.storage === 'off' ? undefined : s, limiter)]));
  const http = createServer((req, res) => { void handlers[active](req, res).then(done => { if (!done) { res.writeHead(404); res.end(); } }); });
  await new Promise<void>(r => http.listen(0, '127.0.0.1', r));
  const base = `http://127.0.0.1:${(http.address() as AddressInfo).port}`;
  return {
    clock, base, use(service: keyof typeof services) { active = service; },
    close: () => new Promise(r => { http.closeAllConnections(); http.close(r); }),
  };
}

async function send(base: string, request: CupRequest, vars: Map<string, string>, line: Lines) {
  const url = new URL(fill(request.path, vars, line) as string, base);
  for (const [k, v] of Object.entries(fill(request.query as Json, vars, line) as Record<string, string> ?? {})) url.searchParams.set(k, v);
  const body = request.rawBytes ? 'x'.repeat(request.rawBytes) : request.raw ?? (request.body === undefined ? undefined : JSON.stringify(fill(request.body, vars, line)));
  const reply = await fetch(url, { method: request.method, body, headers: body === undefined ? undefined : { 'Content-Type': 'application/json' } });
  const text = await reply.text();
  return { status: reply.status, headers: reply.headers, body: (text ? JSON.parse(text) : null) as Json };
}

describe('U0.9 Speed Cup HTTP API (cup protocol 1)', () => {
  const fixture = read<CupFixture>('cup/scenarios.json');
  const recorded: CupFixture = structuredClone(fixture);

  test('fixtures name the current cup protocol', () => { expect(fixture.protocol).toBe(CUP_PROTOCOL); });

  for (const [s, scenario] of fixture.scenarios.entries()) {
    test(`scenario ${scenario.name}`, async () => {
      const line = lines(), vars = new Map<string, string>(), server = await serveCup(fixture, scenario);
      try {
        for (const [i, step] of scenario.steps.entries()) {
          server.clock.t = fixture.start + (step.at ?? (server.clock.t - fixture.start));
          server.use(step.service ?? 'current');
          const replies = [];
          for (let n = 0; n < (step.repeat ?? 1); n++) replies.push(await send(server.base, step.request, vars, line));
          const last = replies.at(-1)!;
          for (const [name, path] of Object.entries(step.capture ?? {})) vars.set(name, String(at(last.body, path)));
          const preflight = step.request.method === 'OPTIONS';
          const headers = Object.fromEntries((preflight ? PREFLIGHT_HEADERS : JSON_HEADERS).map(h => [h, last.headers.get(h) ?? '']));
          const bodies = replies.map(r => JSON.stringify(normalize(r.body, vars)));
          const same = bodies.every(b => b === bodies[0]);
          const observed = { status: last.status, ...(same && !preflight ? { body: normalize(last.body, vars) } : {}) };
          if (replies.some(r => r.status !== last.status)) throw new Error(`${step.name}: repeated requests answered differently`);
          if (RECORD) {
            recorded.scenarios[s].steps[i].response = observed;
            if (preflight) recorded.preflight = headers; else recorded.headers ??= headers;
            continue;
          }
          expect(step.response, `${scenario.name}/${step.name} has a recorded response`).toBeDefined();
          expect({ step: step.name, ...observed }).toEqual({ step: step.name, ...step.response });
          expect(headers, `${scenario.name}/${step.name} headers`).toEqual(preflight ? fixture.preflight : fixture.headers);
        }
        // Generated values keep the documented formats.
        for (const [name, value] of vars) {
          if (name === 'cup') expect(checkRoomCode(value).ok, `cup id ${value}`).toBe(true);
          else expect(value).toMatch(new RegExp(fixture.formats[name.split(':')[0]]));
        }
      } finally { await server.close(); }
      if (RECORD) write('cup/scenarios.json', recorded);
    }, 60_000);
  }

  test('every cup-id route answers cup-not-found for an unknown cup (U0.11b finding 1)', () => {
    // The cup lookup runs before the token and run checks (server/cup/service.ts), so each route needs its own step.
    const routes = ['GET /cup/:id', 'POST /cup/:id/join', 'POST /cup/:id/draft', 'POST /cup/:id/draft/clear', 'GET /cup/:id/draft',
      'POST /cup/:id/start', 'POST /cup/:id/finish', 'GET /cup/:id/watch'];
    const covered = new Set<string>();
    for (const step of fixture.scenarios.flatMap(s => s.steps)) {
      const unknown = /^\/cup\/NOPE7(\/.*)?$/.exec(step.request.path);
      const error = (step.response?.body as { error?: string } | null | undefined)?.error;
      if (unknown && step.response?.status === 404 && error === 'cup-not-found') covered.add(`${step.request.method} /cup/:id${unknown[1] ?? ''}`);
    }
    expect(routes.filter(r => !covered.has(r))).toEqual([]);
  });

  test('every error reason the server can send appears in a fixture', () => {
    const sent = new Set(fixture.scenarios.flatMap(s => s.steps.map(step => (step.response?.body as { error?: string } | undefined)?.error)).filter(Boolean));
    const reasons = [...source('server/cup/service.ts').matchAll(/new CupError\('([a-z-]+)'/g), ...source('server/cup/http.ts').matchAll(/(?:new CupError\(|error: )'([a-z-]+)'/g)].map(m => m[1]);
    expect([...new Set(reasons)].filter(r => !sent.has(r))).toEqual([]);
    // Declared in src/cup/protocol.ts but never sent by the server today (documented in SERVICE_CONTRACTS.md).
    expect(reasons).not.toContain('run-not-yours');
  });
});

// ---------------------------------------------------------------------------------------------------- Radio
interface LiveKitFixture {
  env: Record<string, string>; nowMs: number;
  grant: { room: string; identity: string; seat: string; expected?: { url: string; token: string; header: Json; claims: Json } };
  admin: { name: string; call: 'mic' | 'clear' | 'remove'; args: Json[]; providerStatus: number; expected?: { url: string; method: string; contentType: string; authClaims: Json; body: Json; outcome: Json } }[];
  refusedEnv: { name: string; env: Record<string, string>; expected?: Json }[];
}

describe('U0.9 LiveKit Radio grants (server/voice.ts)', () => {
  const fixture = read<LiveKitFixture>('radio/livekit.json'), recorded = structuredClone(fixture);
  const decode = (part: string) => JSON.parse(Buffer.from(part, 'base64url').toString()) as Json;

  test('grant token, provider admin calls and refused configurations', async () => {
    const provider = liveKitVoice(fixture.env, fetch, () => fixture.nowMs)!;
    const grant = provider.grant(fixture.grant.room, fixture.grant.identity, fixture.grant.seat);
    const [header, claims] = grant.token.split('.');
    const observedGrant = { url: grant.url, token: grant.token, header: decode(header), claims: decode(claims) };
    if (RECORD) recorded.grant.expected = observedGrant; else expect(observedGrant).toEqual(fixture.grant.expected);

    for (const [i, call] of fixture.admin.entries()) {
      const http = vi.fn<typeof fetch>(async () => new Response('{}', { status: call.providerStatus }));
      const voice = liveKitVoice(fixture.env, http, () => fixture.nowMs)!;
      const run = (voice[call.call] as (...a: Json[]) => Promise<unknown>)(...call.args);
      const outcome = await run.then(v => ({ resolved: v === undefined ? null : v as Json }), (e: Error) => ({ rejected: e.message }));
      const [url, init] = http.mock.calls[0];
      const observed = { url: String(url), method: String(init?.method), contentType: new Headers(init?.headers).get('Content-Type')!,
        authClaims: decode(new Headers(init?.headers).get('Authorization')!.split(' ')[1].split('.')[1]), body: JSON.parse(String(init?.body)) as Json, outcome };
      if (RECORD) recorded.admin[i].expected = observed; else expect({ name: call.name, ...observed }).toEqual({ name: call.name, ...call.expected });
    }
    for (const [i, refused] of fixture.refusedEnv.entries()) {
      const observed = liveKitVoice({ ...fixture.env, ...refused.env }) ? 'enabled' : 'off';
      if (RECORD) recorded.refusedEnv[i].expected = observed; else expect({ name: refused.name, observed }).toEqual({ name: refused.name, observed: refused.expected });
    }
    if (RECORD) write('radio/livekit.json', recorded);
  });
});

interface RoomVoiceFixture {
  room: string; grant: { url: string; token: string };
  steps: { name: string; do: 'phase' | 'join' | 'mic' | 'mute' | 'leave'; args: Json[]; expected?: { returned: Json; sent: Json[] } }[];
  messages: { file: string; pinned: string[] };
}

describe('U0.9 Radio room messages (RoomVoice, duel protocol 12)', () => {
  const fixture = read<RoomVoiceFixture>('radio/room-messages.json'), recorded = structuredClone(fixture);

  test('generation, grant and state messages', async () => {
    const sent: Json[] = [];
    const provider: VoiceProvider = { grant: () => ({ ...fixture.grant }), mic: async () => true, clear: async () => {}, remove: async () => {} };
    const voice = new RoomVoice(fixture.room, provider, (seat, state) => { sent.push({ to: seat, 'voice-state': state as unknown as Json }); }, () => {}, async () => {}, () => 0);
    const vars = new Map<string, string>();
    for (const [i, step] of fixture.steps.entries()) {
      sent.length = 0;
      const args = step.args.map(a => typeof a === 'string' && a === '${generation}' ? voice.offer?.generation ?? null : a) as never[];
      const returned = (voice[step.do] as (...a: never[]) => unknown)(...args) ?? null;
      for (let n = 0; n < 20; n++) await Promise.resolve();
      if (voice.offer) vars.set('generation', voice.offer.generation);
      if (returned && typeof returned === 'object' && 'identity' in returned) vars.set('identity', String(returned.identity));
      const observed = { returned: normalize(returned as Json, vars), sent: normalize([...sent], vars) as Json[] };
      if (RECORD) recorded.steps[i].expected = observed; else expect({ step: step.name, ...observed }).toEqual({ step: step.name, ...step.expected });
    }
    expect(vars.get('generation')).toMatch(/^[0-9a-f]{24}$/);
    expect(vars.get('identity')).toMatch(/^[0-9a-f]{24}$/);
    if (RECORD) write('radio/room-messages.json', recorded);
  });

  test('message names and fields are pinned to server/duel-room.ts', () => {
    const text = source(fixture.messages.file).replace(/\s+/g, '');
    for (const pinned of fixture.messages.pinned) expect(text, pinned).toContain(pinned.replace(/\s+/g, ''));
  });
});

// -------------------------------------------------------------------------------------------- /health and /stats
interface HealthFixture { examples: { name: string; env: Record<string, string>; expected?: { body: Json; judgeHealth: Json; cupAvailable: boolean } }[]; pinned: { file: string; keys: string[]; expressions: string[] } }

/** The /health body as server/index.ts builds it, from the same imports (revision and contract come from the release). */
function healthBody(env: Record<string, string>, cupAvailable: boolean) {
  const enabled = duelTracks(), venues = Object.keys(duelVenues).filter(id => enabled.has(id));
  return {
    ok: true, revision: env.RENDER_GIT_COMMIT ?? null, contract: env.CONTRACT ?? null,
    protocol: DUEL_PROTOCOL, physics: RULES.version, compiler: COMPILER_VERSION,
    tracks: Object.fromEntries([...enabled.values()].map(track => [track.id, track.version])),
    venues,
    maxSeats: serverMaxSeats(env.DUEL_MAX_SEATS),
    maxSeatsByCircuit: Object.fromEntries(venues.map(id => [id, maxSeatsFor(id, capacitySettings(env), serverMaxSeats(env.DUEL_MAX_SEATS))])),
    cup: cupAvailable ? CUP_PROTOCOL : null,
    voice: liveKitVoice(env) ? 'livekit' : 'off',
  };
}

describe('U0.9 /health and /stats', () => {
  const health = read<HealthFixture>('health.json'), recordedHealth = structuredClone(health);

  test('/health examples and how the current clients read them', () => {
    for (const [i, example] of health.examples.entries()) {
      for (const name of ['DUEL_EXTRA_VENUES', 'DUEL_MAX_SEATS', 'DUEL_ALLOW_EIGHT_SEATS']) vi.stubEnv(name, example.env[name] ?? '');
      const cupAvailable = example.env.DATABASE_URL !== undefined || example.env.CUP_MEMORY === '1';
      const body = healthBody(example.env, cupAvailable);
      const local = { protocol: DUEL_PROTOCOL, physics: RULES.version, compiler: COMPILER_VERSION, tracks: Object.fromEntries([...duelTracks().values()].map(t => [t.id, t.version])) };
      const observed = { body: body as Json, judgeHealth: judgeHealth({ kind: 'http', status: 200, body }, local) as unknown as Json, cupAvailable: body.cup === CUP_PROTOCOL };
      if (RECORD) recordedHealth.examples[i].expected = observed; else expect({ name: example.name, ...observed }).toEqual({ name: example.name, ...example.expected });
    }
    if (RECORD) write('health.json', recordedHealth);
  });

  test('/health builder in server/index.ts is pinned', () => {
    const text = source(health.pinned.file);
    const block = /const health = JSON\.stringify\(\{([\s\S]*?)\n\}\);/.exec(text)?.[1] ?? '';
    const keys = [...block.replace(/\/\/.*$/gm, '').matchAll(/(?:^|,)\s*([a-zA-Z]+)\s*(?=[:,]|$)/gm)].map(m => m[1]);
    expect(keys).toEqual(health.pinned.keys);
    expect(Object.keys(healthBody({}, false))).toEqual(health.pinned.keys);
    for (const expression of health.pinned.expressions) expect(block.replace(/\s+/g, ''), expression).toContain(expression.replace(/\s+/g, ''));
  });

  test('/stats snapshot shape', () => {
    const fixture = read<{ startedAt: number; now: number; feed: Json; expected?: Json }>('stats.json');
    const stats = new ServerStats(fixture.startedAt, () => {});
    stats.roomOpened('coastal-launch', 4); stats.roomOpened('golden-gate', 2);
    for (const ms of [0.8, 1.1, 0.9, 1.4]) stats.recordStep('coastal-launch', ms);
    stats.recordBehind('coastal-launch', 12.4);
    stats.recordFrame('coastal-launch', 0.2); stats.recordEnqueue('coastal-launch', 0.05);
    stats.rollMinute(fixture.now - 30_000);
    for (const ms of [1.0, 1.2]) stats.recordStep('coastal-launch', ms);
    stats.recordStep('golden-gate', 2.5);
    stats.readyMs = 4321;
    const snapshot = stats.snapshot(fixture.now) as unknown as Record<string, Json>;
    // Process CPU, wall clock and event-loop lag are machine readings: the fixture keeps their types only.
    const process = Object.fromEntries(Object.entries(snapshot.process as Record<string, Json>).map(([k, v]) =>
      [k, ['lagResolutionMs', 'minutes'].includes(k) ? v : v === null ? 'null' : typeof v]));
    const observed = { ...snapshot, process } as Json;
    if (RECORD) write('stats.json', { ...fixture, expected: observed });
    else expect(observed).toEqual(fixture.expected);
  });
});
