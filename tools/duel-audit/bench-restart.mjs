// B26 B-restart: real process SIGTERM against a built duel:serve, with lobby + racing rooms.
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { appendFileSync, mkdirSync, readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';
import { Client } from '@colyseus/sdk';
import './register-source.mjs';

const { findCircuit } = await import('../../src/content/circuits.ts');
const { COMPILER_VERSION, createPracticeSamples } = await import('../../src/core/route.ts');
const { RULES } = await import('../../src/core/simulation.ts');
const { DUEL_PROTOCOL, unpackFrame } = await import('../../src/duels/protocol.ts');
/** Must match `DRAIN_RACE_MS` in server/duel-room.ts (Render shutdown budget). */
const DRAIN_RACE_MS = 25_000;

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const port = Number(process.env.DUEL_AUDIT_PORT ?? 2702);
if (!Number.isSafeInteger(port) || port < 1 || port > 65_535) throw new Error('DUEL_AUDIT_PORT must be in 1..65535');
const origin = `http://127.0.0.1:${port}`;
const log = process.env.DUEL_RESTART_LOG;
if (log) mkdirSync(dirname(log), { recursive: true });
const track = findCircuit('coastal-launch').track;
const defaults = {
  circuit: track.id, name: 'Restart', paint: 'glacier', laps: 1, capacity: 2,
  protocol: DUEL_PROTOCOL, physics: RULES.version, compiler: COMPILER_VERSION, versions: { [track.id]: track.version },
};

function emit(record) {
  const data = JSON.stringify(record) + '\n';
  if (log) appendFileSync(log, data);
  process.stdout.write(data);
}

async function waitFor(predicate, label, limit = 15_000) {
  const deadline = performance.now() + limit;
  do {
    const result = predicate();
    if (result) return result;
    await sleep(5);
  } while (performance.now() < deadline);
  throw new Error(`Timed out waiting for ${label}`);
}

function driver(room) {
  const peer = { room, leaveCode: 0 };
  room.onLeave(code => { peer.leaveCode = code; });
  for (const name of ['room', 'seat', 'frame', 'ownLine', 'cooldowns', 'error']) {
    room.onMessage(name, value => {
      if (name === 'room') peer.view = value;
      else if (name === 'frame') peer.frame = unpackFrame(value);
      else peer[name] = value;
    });
  }
  room.send('sync');
  return peer;
}

async function waitHealth(timeout = 20_000) {
  const deadline = Date.now() + timeout;
  for (;;) {
    try {
      const response = await fetch(`${origin}/health`, { signal: AbortSignal.timeout(1_000) });
      if (response.ok) return response.json();
    } catch {}
    if (Date.now() > deadline) throw new Error('Local duel:serve did not become healthy');
    await sleep(100);
  }
}

function sampleProc(pid) {
  try {
    const status = readFileSync(`/proc/${pid}/status`, 'utf8');
    const rssKb = Number(/VmRSS:\s+(\d+)/.exec(status)?.[1] ?? NaN);
    return { rssMb: Number.isFinite(rssKb) ? Math.round(rssKb / 102.4) / 10 : null };
  } catch {
    return { rssMb: null };
  }
}

const bundlePath = resolve(root, 'dist-server/index.js');
const bundle = readFileSync(bundlePath);
const bundleSha256 = createHash('sha256').update(bundle).digest('hex');
const child = spawn(process.execPath, [bundlePath], {
  cwd: root,
  env: {
    ...process.env,
    PORT: String(port),
    CUP_MEMORY: '1',
    VOICE_PROVIDER: 'off',
    // Keep production seat ceiling; do not enable six-seat production for B26.
  },
  stdio: ['ignore', 'pipe', 'pipe'],
});
let childExit = null;
child.on('exit', (code, signal) => { childExit = { code, signal, at: new Date().toISOString() }; });
const childLog = [];
for (const stream of [child.stdout, child.stderr]) {
  stream.setEncoding('utf8');
  stream.on('data', chunk => {
    childLog.push(chunk);
    if (childLog.join('').length > 64_000) childLog.splice(0, childLog.length - 8);
  });
}

const line = pace => createPracticeSamples(track, pace).map(p => [p.x, p.z, p.time]);
const samples = [line(8), line(8.15)];
const clients = [];
let failed = false;

try {
  const health = await waitHealth();
  if (health.voice !== 'off') throw new Error('Use a local server with Radio off');
  if (health.maxSeats !== 4) throw new Error(`Expected maxSeats=4, got ${health.maxSeats}`);
  if (health.protocol !== defaults.protocol || health.physics !== defaults.physics || health.compiler !== defaults.compiler) {
    throw new Error('Built server versions do not match benchmark source');
  }
  emit({
    kind: 'run', at: new Date().toISOString(), path: 'sigterm',
    node: process.version, platform: process.platform, pid: child.pid,
    revision: health.revision, contract: health.contract, protocol: health.protocol,
    physics: health.physics, compiler: health.compiler, maxSeats: health.maxSeats, voice: health.voice,
    circuit: track.id, drainRaceMs: DRAIN_RACE_MS, bundleSha256, ...sampleProc(child.pid),
  });

  const client = new Client(origin);
  const lobbyHost = driver(await client.create('private_duel', { ...defaults, name: 'LobbyHost' }));
  const lobbyGuest = driver(await client.joinById(lobbyHost.room.roomId, { ...defaults, name: 'LobbyGuest' }));
  clients.push(lobbyHost, lobbyGuest);
  await waitFor(() => lobbyGuest.view?.drivers?.length === 2 && lobbyHost.view?.phase === 'lobby', 'lobby with two seats');

  const raceHost = driver(await client.create('private_duel', { ...defaults, name: 'RaceHost' }));
  const raceGuest = driver(await client.joinById(raceHost.room.roomId, { ...defaults, name: 'RaceGuest' }));
  clients.push(raceHost, raceGuest);
  await waitFor(() => raceGuest.view?.drivers?.length === 2, 'racing room lobby');
  raceHost.room.send('start');
  await waitFor(() => raceGuest.view?.phase === 'drawing', 'drawing');
  const round = raceGuest.view.round;
  raceGuest.room.send('line', { round, samples: samples[1] });
  raceHost.room.send('line', { round, samples: samples[0] });
  await waitFor(() => raceGuest.view?.phase === 'staging' && raceHost.view?.phase === 'staging', 'staging');
  for (const peer of [raceHost, raceGuest]) peer.room.send('loaded', { round });
  await waitFor(() => raceGuest.view?.phase === 'racing' && raceGuest.frame?.tick > 0, 'live race');
  const racePhaseAtSignal = raceGuest.view.phase;
  const raceTickAtSignal = raceGuest.frame.tick;

  const signaledAt = performance.now();
  const killed = child.kill('SIGTERM');
  if (!killed) throw new Error('SIGTERM could not be delivered');
  emit({ kind: 'signal', at: new Date().toISOString(), signal: 'SIGTERM', racePhaseAtSignal, raceTickAtSignal });

  await waitFor(() => lobbyHost.leaveCode === 4003 && lobbyGuest.leaveCode === 4003, 'lobby close 4003', 10_000);
  if (lobbyHost.error?.reason !== 'server-updating' && lobbyGuest.error?.reason !== 'server-updating') {
    throw new Error('Lobby did not receive server-updating');
  }
  emit({
    kind: 'lobby', ok: true,
    leaveCodes: [lobbyHost.leaveCode, lobbyGuest.leaveCode],
    reasons: [lobbyHost.error?.reason ?? null, lobbyGuest.error?.reason ?? null],
    closeMs: Math.round((performance.now() - signaledAt) * 100) / 100,
  });

  let refuseOk = false, refuseError = null;
  try {
    await client.create('private_duel', { ...defaults, name: 'Refused' });
  } catch (error) {
    refuseError = error.message;
    // After real SIGTERM Colyseus locks matchmaking ("server is shutting down") before onCreate;
    // our drain path also refuses with server-updating when onCreate still runs.
    refuseOk = /server-updating|shutting down/i.test(error.message);
  }
  emit({ kind: 'create-refused', ok: refuseOk, error: refuseError });
  if (!refuseOk) throw new Error(`Expected create to refuse during drain, got ${refuseError}`);

  const raceDeadline = signaledAt + DRAIN_RACE_MS + 5_000;
  await waitFor(
    () => (raceHost.leaveCode === 4003 && raceGuest.leaveCode === 4003) || performance.now() > raceDeadline,
    'racing room drain close',
    DRAIN_RACE_MS + 8_000,
  );
  if (raceHost.leaveCode !== 4003 || raceGuest.leaveCode !== 4003) {
    throw new Error(`Racing room did not close with 4003 (codes ${raceHost.leaveCode}/${raceGuest.leaveCode})`);
  }
  const finishedBeforeClose = raceHost.view?.phase === 'results' || raceGuest.view?.phase === 'results';
  const raceCloseMs = Math.round((performance.now() - signaledAt) * 100) / 100;
  if (!finishedBeforeClose && raceCloseMs > DRAIN_RACE_MS + 1_500) {
    throw new Error(`Racing drain exceeded DRAIN_RACE_MS (${raceCloseMs} ms)`);
  }
  emit({
    kind: 'racing', ok: true, finishedBeforeClose,
    phase: raceHost.view?.phase ?? raceGuest.view?.phase ?? null,
    leaveCodes: [raceHost.leaveCode, raceGuest.leaveCode],
    reasons: [raceHost.error?.reason ?? null, raceGuest.error?.reason ?? null],
    closeMs: raceCloseMs, drainRaceMs: DRAIN_RACE_MS,
  });

  const exitDeadline = Date.now() + 15_000;
  while (!childExit && Date.now() < exitDeadline) await sleep(50);
  if (!childExit) {
    child.kill('SIGKILL');
    throw new Error('Server did not exit after SIGTERM');
  }
  // Clean drain exits 0. A leftover SIGTERM delivery with null code is also accepted once rooms closed.
  if (childExit.code !== 0 && childExit.code !== null) {
    throw new Error(`Server exited with code ${childExit.code}`);
  }
  emit({ kind: 'exit', ok: true, ...childExit, wallMs: Math.round(performance.now() - signaledAt) });
  emit({
    kind: 'summary', ok: true,
    lobbyClosed4003: true, createRefused: true, racingClosed4003: true,
    finishedBeforeClose, raceCloseMs, drainRaceMs: DRAIN_RACE_MS,
  });
} catch (error) {
  failed = true;
  emit({ kind: 'error', ok: false, error: error.message, childExit, tail: childLog.join('').slice(-2_000) });
  process.exitCode = 1;
} finally {
  await Promise.allSettled(clients.filter(d => d?.room?.connection?.isOpen).map(d => d.room.leave()));
  if (!childExit) {
    child.kill('SIGTERM');
    const deadline = Date.now() + 5_000;
    while (!childExit && Date.now() < deadline) await sleep(50);
    if (!childExit) child.kill('SIGKILL');
  }
}
if (failed) process.exitCode = 1;
