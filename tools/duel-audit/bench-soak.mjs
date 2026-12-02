// B26 B-soak: repeated Newport races + room create/destroy while sampling RSS, FDs and timerfds.
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { appendFileSync, mkdirSync, readdirSync, readFileSync, readlinkSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';
import { Client } from '@colyseus/sdk';
import './register-source.mjs';

const { findCircuit } = await import('../../src/content/circuits.ts');
const { COMPILER_VERSION, createPracticeSamples } = await import('../../src/core/route.ts');
const { RULES } = await import('../../src/core/simulation.ts');
const { DUEL_PROTOCOL, unpackFrame } = await import('../../src/duels/protocol.ts');

const root = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const port = Number(process.env.DUEL_AUDIT_PORT ?? 2703);
if (!Number.isSafeInteger(port) || port < 1 || port > 65_535) throw new Error('DUEL_AUDIT_PORT must be in 1..65535');
const origin = `http://127.0.0.1:${port}`;
const durationMs = Number(process.env.DUEL_SOAK_MS ?? 4 * 60 * 60_000);
if (!Number.isFinite(durationMs) || durationMs < 60_000) throw new Error('DUEL_SOAK_MS must be >= 60000');
const sampleMs = Number(process.env.DUEL_SOAK_SAMPLE_MS ?? 60_000);
if (!Number.isFinite(sampleMs) || sampleMs < 5_000) throw new Error('DUEL_SOAK_SAMPLE_MS must be >= 5000');
const seats = Number(process.env.DUEL_SOAK_SEATS ?? 2);
if (![2, 3, 4].includes(seats)) throw new Error('DUEL_SOAK_SEATS must be 2, 3 or 4');
const log = process.env.DUEL_SOAK_LOG;
if (log) mkdirSync(dirname(log), { recursive: true });

const track = findCircuit('coastal-launch').track;
const defaults = {
  circuit: track.id, paint: 'glacier', laps: 1, capacity: seats,
  protocol: DUEL_PROTOCOL, physics: RULES.version, compiler: COMPILER_VERSION, versions: { [track.id]: track.version },
};

function emit(record) {
  const data = JSON.stringify(record) + '\n';
  if (log) appendFileSync(log, data);
  if (record.kind !== 'sample' && record.kind !== 'race') process.stdout.write(data);
  else if (record.kind === 'sample') process.stdout.write(data);
}

async function waitFor(predicate, label, limit = 90_000) {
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

function sampleProc(pid) {
  const status = readFileSync(`/proc/${pid}/status`, 'utf8');
  const rssKb = Number(/VmRSS:\s+(\d+)/.exec(status)?.[1] ?? NaN);
  const fds = readdirSync(`/proc/${pid}/fd`);
  let timerFds = 0, socketFds = 0;
  for (const fd of fds) {
    try {
      const target = readlinkSync(`/proc/${pid}/fd/${fd}`);
      if (target.includes('timerfd')) timerFds++;
      if (target.startsWith('socket:')) socketFds++;
    } catch {}
  }
  return {
    rssMb: Number.isFinite(rssKb) ? Math.round(rssKb / 102.4) / 10 : null,
    fdCount: fds.length,
    timerFdCount: timerFds,
    socketFdCount: socketFds,
  };
}

function slopeMbPerHour(samples) {
  if (samples.length < 2) return null;
  const t0 = samples[0].elapsedMs;
  const xs = samples.map(s => (s.elapsedMs - t0) / 3_600_000);
  const ys = samples.map(s => s.rssMb);
  const n = xs.length;
  const meanX = xs.reduce((a, b) => a + b, 0) / n;
  const meanY = ys.reduce((a, b) => a + b, 0) / n;
  let num = 0, den = 0;
  for (let i = 0; i < n; i++) {
    num += (xs[i] - meanX) * (ys[i] - meanY);
    den += (xs[i] - meanX) ** 2;
  }
  if (den === 0) return 0;
  return Math.round((num / den) * 1000) / 1000;
}

function trend(values) {
  if (values.length < 2) return { first: values[0] ?? null, last: values.at(-1) ?? null, delta: null, rising: false };
  const first = values[0], last = values.at(-1);
  return { first, last, delta: last - first, rising: last > first };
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

const line = pace => createPracticeSamples(track, pace).map(p => [p.x, p.z, p.time]);
const paceLines = [8, 8.1, 8.2, 8.3].map(line);

const bundlePath = resolve(root, 'dist-server/index.js');
const bundleSha256 = createHash('sha256').update(readFileSync(bundlePath)).digest('hex');
const child = spawn(process.execPath, [bundlePath], {
  cwd: root,
  env: { ...process.env, PORT: String(port), CUP_MEMORY: '1', VOICE_PROVIDER: 'off' },
  stdio: ['ignore', 'pipe', 'pipe'],
});
let childExit = null;
child.on('exit', (code, signal) => { childExit = { code, signal, at: new Date().toISOString() }; });
const childLog = [];
for (const stream of [child.stdout, child.stderr]) {
  stream.setEncoding('utf8');
  stream.on('data', chunk => {
    childLog.push(chunk);
    if (childLog.join('').length > 64_000) childLog.splice(0, Math.floor(childLog.length / 2));
  });
}

const samples = [];
let races = 0, raceErrors = 0, failed = false;
const started = performance.now();

try {
  const health = await waitHealth();
  if (health.voice !== 'off') throw new Error('Use a local server with Radio off');
  if (health.maxSeats !== 4) throw new Error(`Expected maxSeats=4, got ${health.maxSeats}`);
  if (health.protocol !== defaults.protocol || health.physics !== defaults.physics || health.compiler !== defaults.compiler) {
    throw new Error('Built server versions do not match benchmark source');
  }
  emit({
    kind: 'run', at: new Date().toISOString(), path: 'soak',
    node: process.version, platform: process.platform, pid: child.pid,
    revision: health.revision, contract: health.contract, protocol: health.protocol,
    physics: health.physics, compiler: health.compiler, maxSeats: health.maxSeats, voice: health.voice,
    circuit: track.id, seats, durationMs, sampleMs, bundleSha256, ...sampleProc(child.pid),
  });

  const client = new Client(origin);
  let nextSampleAt = 0;

  while (performance.now() - started < durationMs) {
    const elapsedMs = Math.round(performance.now() - started);
    if (elapsedMs >= nextSampleAt) {
      let stats = null;
      try { stats = await (await fetch(`${origin}/stats`, { signal: AbortSignal.timeout(2_000) })).json(); }
      catch (error) { stats = { error: error.message }; }
      const proc = sampleProc(child.pid);
      const behindMs = stats?.stepsLastMinute
        ? Object.values(stats.stepsLastMinute).reduce((n, row) => n + (row.behindMs ?? 0), 0)
        : null;
      const row = {
        kind: 'sample', at: new Date().toISOString(), elapsedMs, races, raceErrors,
        ...proc,
        openRooms: stats?.rooms ? Object.values(stats.rooms).reduce((n, v) => n + v, 0) : null,
        behindMs,
        lagP99MsNow: stats?.process?.lagP99MsNow ?? null,
        cpuMsPerSecondNow: stats?.process?.cpuMsPerSecondNow ?? null,
      };
      samples.push(row);
      emit(row);
      nextSampleAt = elapsedMs + sampleMs;
    }

    const drivers = [];
    const raceStarted = performance.now();
    try {
      const host = driver(await client.create('private_duel', { ...defaults, name: 'Host' }));
      drivers.push(host);
      for (let i = 1; i < seats; i++) {
        drivers.push(driver(await client.joinById(host.room.roomId, { ...defaults, name: `P${i + 1}` })));
      }
      await waitFor(() => host.view?.drivers?.length === seats, `${seats}-seat lobby`);
      host.room.send('start');
      await waitFor(() => host.view?.phase === 'drawing', 'drawing');
      const round = host.view.round;
      for (let i = 0; i < drivers.length; i++) {
        drivers[i].room.send('line', { round, samples: paceLines[i % paceLines.length] });
      }
      await waitFor(() => host.view?.phase === 'staging', 'staging');
      for (const peer of drivers) peer.room.send('loaded', { round });
      await waitFor(() => host.view?.phase === 'racing' && host.frame?.tick > 0, 'live race');
      await waitFor(
        () => host.view?.phase === 'results' && host.frame?.order?.every(place => place.finished),
        'results',
        120_000,
      );
      races++;
      emit({
        kind: 'race', ok: true, race: races, seats,
        durationMs: Math.round(performance.now() - raceStarted),
        tick: host.frame?.tick ?? null,
      });
    } catch (error) {
      raceErrors++;
      emit({ kind: 'race', ok: false, race: races + 1, error: error.message });
      // Keep soaking unless the server died.
      if (childExit) throw error;
    } finally {
      await Promise.allSettled(drivers.filter(d => d?.room?.connection?.isOpen).map(d => d.room.leave()));
    }
    await sleep(50);
  }

  // Final sample at the planned duration.
  const finalStats = await (await fetch(`${origin}/stats`, { signal: AbortSignal.timeout(2_000) })).json();
  const finalProc = sampleProc(child.pid);
  const finalBehind = Object.values(finalStats.stepsLastMinute ?? {}).reduce((n, row) => n + (row.behindMs ?? 0), 0);
  const final = {
    kind: 'sample', at: new Date().toISOString(), elapsedMs: Math.round(performance.now() - started),
    races, raceErrors, ...finalProc,
    openRooms: Object.values(finalStats.rooms ?? {}).reduce((n, v) => n + v, 0),
    behindMs: finalBehind,
    lagP99MsNow: finalStats.process?.lagP99MsNow ?? null,
    cpuMsPerSecondNow: finalStats.process?.cpuMsPerSecondNow ?? null,
  };
  samples.push(final);
  emit(final);

  const rssSlope = slopeMbPerHour(samples.filter(s => s.rssMb != null));
  const fdTrend = trend(samples.map(s => s.fdCount));
  const timerTrend = trend(samples.map(s => s.timerFdCount));
  const hours = (performance.now() - started) / 3_600_000;
  const rssOk = rssSlope != null && rssSlope < 5;
  // Allow small noise: growth only fails when last exceeds first by more than 2 after ≥ 1 h.
  const handlesOk = !fdTrend.rising || fdTrend.delta <= 2 || hours < 1;
  const timersOk = !timerTrend.rising || timerTrend.delta <= 0 || hours < 1;
  const plannedHours = durationMs / 3_600_000;
  const durationOk = hours >= plannedHours * 0.98;
  const ok = raceErrors === 0 && rssOk && handlesOk && timersOk && durationOk;
  emit({
    kind: 'summary', ok, hours: Math.round(hours * 1000) / 1000, plannedHours,
    races, raceErrors, samples: samples.length, rssSlopeMbPerHour: rssSlope, rssGateMbPerHour: 5,
    fd: fdTrend, timerFd: timerTrend, rssOk, handlesOk, timersOk, durationOk,
  });
  if (!ok) process.exitCode = 1;
} catch (error) {
  failed = true;
  emit({ kind: 'error', ok: false, error: error.message, childExit, tail: childLog.join('').slice(-2_000) });
  process.exitCode = 1;
} finally {
  if (!childExit) {
    child.kill('SIGTERM');
    const deadline = Date.now() + 10_000;
    while (!childExit && Date.now() < deadline) await sleep(50);
    if (!childExit) child.kill('SIGKILL');
  }
}
if (failed) process.exitCode = 1;
