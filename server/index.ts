import { capacitySettings, maxSeatsFor } from './capacity';
import { serverMaxSeats } from '../src/core/seat-limits';
import { readFileSync } from 'node:fs';
import { matchMaker, Server } from '@colyseus/core';
import { WebSocketTransport } from '@colyseus/ws-transport';
import { DuelRoom, duelTracks } from './duel-room';
import { guardJoins } from './join-limiter';
import { warmLineCompiler } from './line-compiler';
import { warmContactCode } from './contact-warmup';
import { stats } from './stats';
import { CupService } from './cup/service';
import { MemoryCupStore, type CupStore } from './cup/store';
import { PostgresCupStore } from './cup/postgres';
import { cupHandler } from './cup/http';
import { CUP_PROTOCOL } from '../src/cup/protocol';
import { DUEL_PROTOCOL, duelVenues } from '../src/duels/protocol';
import { RULES } from '../src/core/simulation';
import { COMPILER_VERSION } from '../src/core/route';
import { liveKitVoice } from './voice';

/** Written by the build (server/vite.config.ts); absent when the sources run unbundled in tests. */
function releaseContract(): string | null {
  try { return JSON.parse(readFileSync(new URL('./contract.json', import.meta.url), 'utf8')).contract ?? null; } catch { return null; }
}
const contract = releaseContract();
/** Weekend Cup storage: Postgres with DATABASE_URL; in memory with CUP_MEMORY=1 (tests, local play); otherwise off. */
async function cupService(): Promise<CupService | undefined> {
  const store: CupStore | undefined = process.env.DATABASE_URL ? new PostgresCupStore(process.env.DATABASE_URL) : process.env.CUP_MEMORY === '1' ? new MemoryCupStore() : undefined;
  if (!store) return undefined;
  try { await store.init(); return new CupService(store); }
  catch (error) { console.error(JSON.stringify({ type: 'cup-storage-unavailable', message: (error as Error).message })); return undefined; }
}
const cups = await cupService();
const enabled = duelTracks(), venues = Object.keys(duelVenues).filter(id => enabled.has(id));
const health = JSON.stringify({
  ok: true, revision: process.env.RENDER_GIT_COMMIT ?? null, contract,
  protocol: DUEL_PROTOCOL, physics: RULES.version, compiler: COMPILER_VERSION,
  tracks: Object.fromEntries([...enabled.values()].map(track => [track.id, track.version])),
  venues,
  // Per circuit (B11): DUEL_MAX_SEATS capped by the seat budget.
  // B10's scalar (the server ceiling) stays for monitors; the per-circuit map is new (review 2026-11-30 B11–B13, finding 2).
  maxSeats: serverMaxSeats(process.env.DUEL_MAX_SEATS),
  maxSeatsByCircuit: Object.fromEntries(venues.map(id => [id, maxSeatsFor(id, capacitySettings(), serverMaxSeats(process.env.DUEL_MAX_SEATS))])),
  cup: cups ? CUP_PROTOCOL : null,
  voice: liveKitVoice() ? 'livekit' : 'off',
});

// Keep matchmaker errors intact through hosting proxies that reserve HTTP 52x for upstream failures.
matchMaker.controller.standardHttpStatus = true;
const server = new Server({
  transport: new WebSocketTransport({
    maxPayload: 768 * 1024, perMessageDeflate: false,
    // A reclaimed browser can stall during its first WebGL scene upload. Allow
    // that socket to answer a ping when the scene is ready. Explicit socket
    // closes still start the room's 30-second reconnect timer immediately.
    pingInterval: 10_000, pingMaxRetries: 6,
  }),
  greet: false,
  express(app) {
    app.get('/health', (_req: unknown, res: import('node:http').ServerResponse) => {
      res.setHeader('Access-Control-Allow-Origin', '*');
      res.setHeader('Cache-Control', 'no-store');
      res.setHeader('Content-Type', 'application/json');
      res.end(health);
    });
    // Step times, rooms and cold-start time for sizing the room limit; no secrets or player data.
    app.get('/stats', (_req: unknown, res: import('node:http').ServerResponse) => {
      res.setHeader('Access-Control-Allow-Origin', '*');
      res.setHeader('Cache-Control', 'no-store');
      res.setHeader('Content-Type', 'application/json');
      res.end(JSON.stringify(stats.snapshot()));
    });
  },
});
server.define('private_duel',DuelRoom);
// Run the car-contact code once before any room can open (B33.4 contact trace; DUEL_CONTACT_WARMUP=0 turns it off for A/B runs).
if (process.env.DUEL_CONTACT_WARMUP !== '0') console.log(JSON.stringify({ type: 'duel-contact-warmup', ...warmContactCode() }));
await server.listen(Number(process.env.PORT || 2567),'0.0.0.0');
// Load the line validation worker now, not inside the first room's drawing deadline (review 2026-12-06 finding 1).
warmLineCompiler();
stats.readyMs = Date.now() - stats.startedAt;
console.log(JSON.stringify({ type: 'duel-ready', readyMs: stats.readyMs }));
// Repeated failed joins from one address (guessed room codes) are refused for a minute.
const http = (server.transport as unknown as { server?: import('node:http').Server }).server;
if (http) {
  guardJoins(http);
  // Weekend Cup requests are answered here, ahead of Colyseus and Express.
  const handleCup = cupHandler(cups), handlers = http.listeners('request') as ((req: import('node:http').IncomingMessage, res: import('node:http').ServerResponse) => void)[];
  http.removeAllListeners('request');
  http.on('request', (req, res) => {
    if (req.url === '/cup' || req.url?.startsWith('/cup/') || req.url?.startsWith('/cup?')) { void handleCup(req, res); return; }
    for (const handler of handlers) handler.call(http, req, res);
  });
}
if (cups) {
  const sweep = setInterval(() => { void cups.sweep().catch(error => console.error(JSON.stringify({ type: 'cup-sweep', message: (error as Error).message }))); }, 60_000);
  sweep.unref?.();
}
