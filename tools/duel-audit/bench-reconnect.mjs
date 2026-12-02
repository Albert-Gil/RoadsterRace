// B26: reconnect to real local rooms through the normal SDK transport and seat-key paths.
// Optional DUEL_RECONNECT_RTT_MS / DUEL_RECONNECT_JITTER_MS route clients through tests/duels/latency-proxy.ts.
import { Client } from '@colyseus/sdk';
import { appendFileSync, mkdirSync } from 'node:fs';
import { dirname } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import './register-source.mjs';

const { findCircuit } = await import('../../src/content/circuits.ts');
const { COMPILER_VERSION, createPracticeSamples } = await import('../../src/core/route.ts');
const { RULES } = await import('../../src/core/simulation.ts');
const { DUEL_PROTOCOL, unpackFrame } = await import('../../src/duels/protocol.ts');
const { latencyProxy } = await import('../../tests/duels/latency-proxy.ts');
const phases = ['lobby', 'drawing', 'racing', 'results'];
const track = findCircuit('coastal-launch').track;
const defaults = { circuit: track.id, name: 'Reconnect', paint: 'glacier', laps: 1, capacity: 2,
  protocol: DUEL_PROTOCOL, physics: RULES.version, compiler: COMPILER_VERSION, versions: { [track.id]: track.version } };

function count(name, fallback, max) {
  const value = Number(process.env[name] ?? fallback);
  if (!Number.isSafeInteger(value) || value < 1 || value > max) throw new Error(`${name} must be in 1..${max}`);
  return value;
}
function nonNeg(name, fallback) {
  const value = Number(process.env[name] ?? fallback);
  if (!Number.isFinite(value) || value < 0 || value > 5_000) throw new Error(`${name} must be in 0..5000`);
  return value;
}
const port = count('DUEL_AUDIT_PORT', 2693, 65_535);
const rttMs = nonNeg('DUEL_RECONNECT_RTT_MS', 0);
const jitterMs = nonNeg('DUEL_RECONNECT_JITTER_MS', 0);
const selected = new Set((process.env.DUEL_RECONNECT_PHASES ?? phases.join(','))
  .split(',').map(s => s.trim()).filter(Boolean));
for (const phase of selected) {
  if (!phases.includes(phase)) throw new Error(`Unknown DUEL_RECONNECT_PHASES entry: ${phase}`);
}
const measuredPhases = phases.filter(phase => selected.has(phase));
if (!measuredPhases.length) throw new Error('DUEL_RECONNECT_PHASES must keep at least one phase');
const away = process.argv[2] === '--away';
if (process.argv.length > (away ? 3 : 2)) throw new Error('Usage: node --experimental-transform-types tools/duel-audit/bench-reconnect.mjs [--away]');
const awayHoldMs = Number(process.env.DUEL_RECONNECT_AWAY_HOLD_MS ?? 300_000);
if (away && (!Number.isFinite(awayHoldMs) || awayHoldMs < 0 || awayHoldMs > 300_000)) {
  throw new Error('DUEL_RECONNECT_AWAY_HOLD_MS must be in 0..300000');
}
const awayTrials = away ? count('DUEL_RECONNECT_AWAY_TRIALS', 1, 50) : 0;
const awayPhases = process.env.DUEL_RECONNECT_PHASES ? measuredPhases : ['lobby'];
// Transport waits scale with RTT so delayed sockets can finish; the ≥98% pass floor is unchanged.
const waitBudget = (base) => base + Math.ceil(rttMs * 8 + jitterMs * 4);
const originServer = `http://127.0.0.1:${port}`;
const cohorts = count('DUEL_RECONNECT_ROOMS', 5, 50);
const trials = count('DUEL_RECONNECT_TRIALS_PER_ROOM', 10, 50);
const log = process.env.DUEL_RECONNECT_LOG;
if (log) mkdirSync(dirname(log), { recursive: true });
function emit(record) {
  const data = JSON.stringify(record) + '\n';
  if (log) appendFileSync(log, data);
  if (record.kind !== 'trial') process.stdout.write(data);
}

async function waitFor(predicate, label, limit = waitBudget(5_000)) {
  const deadline = performance.now() + limit;
  do {
    const result = predicate();
    if (result) return result;
    await sleep(5);
  } while (performance.now() < deadline);
  throw new Error(`Timed out waiting for ${label}`);
}

function driver(room) {
  const peer = { room };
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
const seatOf = (driver, id) => driver.view?.drivers.find(seat => seat.id === id);
const rounded = value => Math.round(value * 100) / 100;

async function reattach(pair, phase, path) {
  const { host, guest, client } = pair;
  const { id, key } = guest.seat;
  const round = guest.view.round, tick = guest.frame?.tick;
  const token = guest.room.reconnectionToken;
  const began = performance.now();
  guest.room.reconnection.enabled = false;
  guest.room.connection.close(4001);
  await waitFor(() => seatOf(host, id)?.connected === false, 'host to observe the drop');
  const dropObservedMs = rounded(performance.now() - began);
  if (path === 'away') {
    await waitFor(() => seatOf(host, id)?.away, 'the 30 s reservation to become Away', waitBudget(40_000));
    await sleep(Math.max(0, Math.ceil(awayHoldMs - (performance.now() - began))));
  }
  const resume = performance.now();
  const restored = pair.guest = driver(path === 'token' ? await client.reconnect(token)
    : await client.joinById(host.room.roomId, { ...defaults, seatId: id, seatKey: key }));
  await waitFor(() => restored.seat && seatOf(restored, id)?.connected && seatOf(host, id)?.connected,
    'both clients to see the original occupied seat');
  if (restored.seat.id !== id || restored.room.roomId !== host.room.roomId || restored.view.drivers.length !== 2) {
    throw new Error('Resume changed the seat, room or driver count');
  }
  const resumePhase = restored.view.phase;
  if (path === 'away') {
    if (restored.seat.key === key) throw new Error('Away rejoin did not rotate the seat key');
    if (seatOf(restored, id)?.away || seatOf(host, id)?.away) throw new Error('Away flag still set after rejoin');
    if ((phase === 'lobby' || phase === 'results') && (resumePhase !== phase || restored.view.round !== round)) {
      throw new Error('Phase or round changed during resume');
    }
  } else if (resumePhase !== phase || restored.view.round !== round) throw new Error('Phase or round changed during resume');
  if (resumePhase !== 'lobby' && (path !== 'away' || guest.ownLine)) {
    await waitFor(() => restored.ownLine, 'private line sync');
    if (JSON.stringify(restored.ownLine.samples) !== JSON.stringify(guest.ownLine.samples)) throw new Error('Private line changed');
  }
  if (path === 'away' && phase === 'results') {
    await waitFor(() => restored.frame?.round === round, 'results frame');
    if (JSON.stringify(restored.frame.order) !== JSON.stringify(guest.frame.order)) throw new Error('Results changed');
  }
  if (path !== 'away' && (phase === 'racing' || phase === 'results')) {
    await waitFor(() => restored.frame?.round === round && restored.cooldowns?.round === round, 'race frame and ability state');
    if (restored.frame.tick < tick) throw new Error('Race tick moved backwards');
    if (restored.cooldowns.thrustReadyAt <= 0) throw new Error('Guest lost its applied thrust cooldown');
    if (phase === 'results' && (JSON.stringify(restored.frame.order) !== JSON.stringify(guest.frame.order)
      || restored.cooldowns.thrustReadyAt !== guest.cooldowns.thrustReadyAt)) throw new Error('Results or cooldown changed');
  }
  return { dropObservedMs, disconnectedMs: rounded(resume - began), resumeMs: rounded(performance.now() - resume), resumePhase };
}

async function collect(pair, cohort, phase, path, n) {
  if (!selected.has(phase)) return;
  for (let trial = 1; trial <= n; trial++) {
    const row = { kind: 'trial', cohort, phase, path, trial, rttMs, jitterMs };
    try {
      Object.assign(row, await reattach(pair, phase, path), { ok: true });
    } catch (error) {
      Object.assign(row, { ok: false, error: error.message });
    }
    results.push(row);
    emit(row);
    if (!row.ok) throw new Error(`${path} ${phase} trial ${trial}: ${row.error}`);
  }
}

const line = pace => createPracticeSamples(track, pace).map(p => [p.x, p.z, p.time]);
const samples = [line(8), line(8.15)];
const results = [];
async function runRoom(cohort, origin) {
  const client = new Client(origin), pair = { client };
  try {
    pair.host = driver(await client.create('private_duel', { ...defaults, name: 'Host' }));
    const host = pair.host;
    pair.guest = driver(await client.joinById(host.room.roomId, { ...defaults, name: 'Guest' }));
    await waitFor(() => pair.guest.seat && pair.guest.view?.drivers.length === 2, 'two-seat lobby');
    await collect(pair, cohort, 'lobby', 'token', trials);
    if (!measuredPhases.some(phase => phase !== 'lobby')) return;
    host.room.send('start');
    await waitFor(() => pair.guest.view?.phase === 'drawing', 'drawing');
    const round = pair.guest.view.round;
    pair.guest.room.send('line', { round, samples: samples[1] });
    await waitFor(() => seatOf(pair.guest, pair.guest.seat.id)?.ready, 'guest line accepted');
    pair.guest.room.send('sync');
    await waitFor(() => pair.guest.ownLine, 'guest line baseline');
    await collect(pair, cohort, 'drawing', 'token', trials);
    if (!measuredPhases.some(phase => phase === 'racing' || phase === 'results')) return;
    host.room.send('line', { round, samples: samples[0] });
    await waitFor(() => pair.guest.view?.phase === 'staging' && host.view?.phase === 'staging', 'staging');
    for (const d of [host, pair.guest]) d.room.send('loaded', { round });
    await waitFor(() => pair.guest.view?.phase === 'racing' && pair.guest.frame?.tick > 0, 'live race');
    pair.guest.room.send('ability', { round, sequence: 1, tick: pair.guest.frame.tick, ability: 'thrust' });
    await waitFor(() => pair.guest.cooldowns?.thrustReadyAt > 0, 'the guest thrust to be applied');
    await collect(pair, cohort, 'racing', 'token', trials);
    if (!selected.has('results')) return;
    await waitFor(() => pair.guest.view?.phase === 'results' && pair.guest.frame?.order.every(place => place.finished),
      'results', waitBudget(90_000));
    await collect(pair, cohort, 'results', 'token', trials);
  } finally {
    await Promise.allSettled([pair.guest, pair.host].filter(d => d?.room.connection.isOpen).map(d => d.room.leave()));
  }
}

async function runAwayRoom(cohort, phase, trial, origin) {
  const client = new Client(origin), pair = { client };
  try {
    pair.host = driver(await client.create('private_duel', { ...defaults, name: 'Host' }));
    const host = pair.host;
    pair.guest = driver(await client.joinById(host.room.roomId, { ...defaults, name: 'Guest' }));
    await waitFor(() => pair.guest.seat && pair.guest.view?.drivers.length === 2, 'two-seat lobby');
    if (phase !== 'lobby') {
      host.room.send('start');
      await waitFor(() => pair.guest.view?.phase === 'drawing', 'drawing');
      const round = pair.guest.view.round;
      pair.guest.room.send('line', { round, samples: samples[1] });
      await waitFor(() => seatOf(pair.guest, pair.guest.seat.id)?.ready, 'guest line accepted');
      pair.guest.room.send('sync');
      await waitFor(() => pair.guest.ownLine, 'guest line baseline');
      if (phase !== 'drawing') {
        host.room.send('line', { round, samples: samples[0] });
        await waitFor(() => pair.guest.view?.phase === 'staging' && host.view?.phase === 'staging', 'staging');
        for (const d of [host, pair.guest]) d.room.send('loaded', { round });
        await waitFor(() => pair.guest.view?.phase === 'racing' && pair.guest.frame?.tick > 0, 'live race');
        if (phase === 'results') {
          await waitFor(() => pair.guest.view?.phase === 'results' && pair.guest.frame?.order.every(place => place.finished),
            'results', waitBudget(90_000));
        }
      }
    }
    const row = { kind: 'trial', cohort, phase, path: 'away', trial, rttMs, jitterMs, holdMs: awayHoldMs };
    try { Object.assign(row, await reattach(pair, phase, 'away'), { ok: true }); }
    catch (error) { Object.assign(row, { ok: false, error: error.message }); }
    results.push(row);
    emit(row);
  } finally {
    await Promise.allSettled([pair.guest, pair.host].filter(d => d?.room.connection.isOpen).map(d => d.room.leave()));
  }
}

const response = await fetch(`${originServer}/health`, { signal: AbortSignal.timeout(5_000) });
if (!response.ok) throw new Error(`Local /health returned ${response.status}`);
const health = await response.json();
if (health.protocol !== defaults.protocol || health.physics !== defaults.physics || health.compiler !== defaults.compiler || health.tracks?.[track.id] !== track.version) {
  throw new Error('Local room service and benchmark source versions do not match');
}
if (health.voice !== 'off') throw new Error('Use a local server with Radio off');

const proxy = (rttMs > 0 || jitterMs > 0) ? await latencyProxy(port, rttMs, jitterMs) : null;
const origin = proxy ? `http://127.0.0.1:${proxy.port}` : originServer;
try {
  emit({ kind: 'run', at: new Date().toISOString(), path: away ? 'away' : 'token', revision: health.revision, contract: health.contract,
    node: process.version, platform: process.platform, protocol: health.protocol, circuit: track.id,
    cohorts: away ? awayTrials : cohorts, trials: away ? awayTrials : trials, holdMs: away ? awayHoldMs : undefined,
    rttMs, jitterMs, phases: away ? awayPhases : measuredPhases,
    proxy: Boolean(proxy), waitBudgetBaseMs: waitBudget(5_000) });
  let errors = 0;
  if (away) {
    let cohort = 0;
    for (const phase of awayPhases) for (let trial = 1; trial <= awayTrials; trial++) {
      cohort++;
      try { await runAwayRoom(cohort, phase, trial, origin); }
      catch (error) { errors++; emit({ kind: 'cohort-error', cohort, phase, error: error.message, rttMs, jitterMs }); }
      await sleep(100);
    }
  } else for (let cohort = 1; cohort <= cohorts; cohort++) {
    try { await runRoom(cohort, origin); }
    catch (error) { errors++; emit({ kind: 'cohort-error', cohort, error: error.message, rttMs, jitterMs }); }
    await sleep(100);
  }
  for (const phase of away ? awayPhases : measuredPhases) {
    const group = results.filter(r => r.phase === phase), times = group.filter(r => r.ok).map(r => r.resumeMs).sort((a, b) => a - b);
    const planned = away ? awayTrials : cohorts * trials, q = p => times[Math.ceil(p * times.length) - 1] ?? null;
    emit({ kind: 'summary', phase, planned, attempted: group.length, passed: times.length, p50Ms: q(.5), p95Ms: q(.95), p99Ms: q(.99), maxMs: q(1), rttMs, jitterMs });
    if (group.length !== planned || times.length / planned < .98) process.exitCode = 1;
  }
  if (errors) process.exitCode = 1;
} finally {
  if (proxy) await proxy.close();
}
