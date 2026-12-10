import './register-source.mjs';
import { appendFileSync } from 'node:fs';
import { Client } from '@colyseus/sdk';
const { findCircuit } = await import('../../src/content/circuits.ts');
const { compileRoute, createPracticeSamples } = await import('../../src/core/route.ts');
const { unpackFrame } = await import('../../src/duels/protocol.ts');
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
const origin = 'https://roadster-race-duels.onrender.com';
const revision = 'd871689fef650d82ca7d75f815b848f84f30d175';
const circuit = 'canyon-south-rim';
const seatCount = 4;
const sampleStride = 1;
const log = process.env.B33_TRACE ?? 'b33-canyon-render.jsonl';
let preflightAt;
const record = value => {
  const row = { at: new Date().toISOString(), ...value };
  appendFileSync(log, JSON.stringify(row) + '\n');
  if (row.type !== 'trace') console.log('EVIDENCE ' + JSON.stringify(row));
};
const round = value => +value.toFixed(2);

async function get(path) {
  const response = await fetch(origin + path, { signal: AbortSignal.timeout(7000) });
  if (!response.ok) throw Error(path + ' returned HTTP ' + response.status);
  return response.json();
}

let health;

async function run(circuit) {
  const clients = [], traces = [], observations = [];
  const options = { protocol: health.protocol, physics: health.physics, compiler: health.compiler, circuit, versions: health.tracks, laps: 1, capacity: seatCount, ownCheckpoint: 1 };
  const prior = await get('/stats');
  if (Object.values(prior.rooms).some(count => count > 0)) throw Error('Live room present. Ended validation before admission.');
  preflightAt = Date.now();
  record({ type: 'initial', circuit, rooms: prior.rooms, quotaGroups: prior.stallDiagnostics?.quotaGroups ?? [] });
  let issue, startAt, endAt, lastStatsAt = 0, finishOrder, lastOrder, summary, sawFourActive = false, lastReady = -1, activeSeatIds, startFrame, finishFrame;
  const moved = new Set();
  const sample = async () => {
    const stats = await get('/stats');
    lastStatsAt = Date.now();
    const count = Object.values(stats.rooms).reduce((total, count) => total + count, 0);
    const steps = stats.stepsLastMinute?.[circuit];
    if (count !== 1 || stats.rooms[circuit] !== 1) issue = 'Room topology changed during validation.';
    const row = {
      utc: new Date().toISOString(), rooms: stats.rooms, roomSeats: stats.roomSeats, steps, hourBehindMs: stats.stepsLastHour?.[circuit]?.behindMs ?? 0,
      cpuTotalMs: stats.process.cpuTotalMs, monotonicMs: stats.process.monotonicMs,
      lagP99Ms: stats.process.lagP99MsNow, lagExcessP99Ms: stats.process.lagExcessP99MsNow, lagSamples: stats.process.lagSamples,
      totals: stats.totals?.[circuit + ':steps'],
    };
    observations.push(row);
    record({ type: 'stats', circuit, ...row });
    if (rowsBehind(row) >= 1000) issue ??= 'Server discarded at least one second of clock time. Stopped workload.';
    return row;
  };
  const baselineBehind = (prior.stepsLastMinute?.[circuit]?.behindMs ?? 0) + (prior.stepsLastHour?.[circuit]?.behindMs ?? 0);
  const rowsBehind = stats => Math.max(0, (stats.steps?.behindMs ?? 0) + (stats.hourBehindMs ?? 0) - baselineBehind);
  try {
    const track = findCircuit(circuit).track;
    const strokes = Array.from({ length: seatCount }, (_, seat) => {
      const samples = createPracticeSamples(track, 7 + seat * .15);
      const compiled = compileRoute(samples, track);
      if (!compiled.ok) throw Error('Practice stroke failed local validation');
      return samples.map(p => [p.x, p.z, p.time]);
    });
    record({ type: 'workload', laps: 1, seats: seatCount, strokeSamples: strokes.map(stroke => stroke.length), stride: sampleStride, trackVersion: track.version });
    if (track.version !== health.tracks[circuit]) throw Error('Local and deployed Grand Canyon differ');
    for (let seat = 0; seat < seatCount; seat++) {
      const client = new Client(origin);
      const room = seat === 0 ? await client.create('private_duel', options) : await client.joinById(clients[0].roomId, options);
      clients.push(room);
      const trace = { seat, frames: [], commands: [] };
      traces.push(trace);
      const samples = strokes[seat];
      let sequence = 0, nextPress = 120 + 9 * seat, priorPhase;
      room.onMessage('room', view => {
        if (view.phase === 'drawing' && priorPhase !== 'drawing') {
          trace.lineSentAt = new Date().toISOString();
          room.send('line', { round: view.round, samples });
        }
        if (view.phase === 'staging' && priorPhase !== 'staging') room.send('loaded', { round: view.round });
        if (view.phase === 'results' && trace.frames.length) trace.results = true;
        if (seat === 0 && priorPhase !== view.phase) {
          const drivers = view.drivers.map(driver => ({ id: driver.id, ready: driver.ready, sittingOut: Boolean(driver.sittingOut), withdrawn: Boolean(driver.withdrawn), connected: driver.connected }));
          record({ type: 'phase', circuit, phase: view.phase, drivers });
          if (view.phase === 'racing') {
            sawFourActive = drivers.length === seatCount && drivers.every(driver => driver.connected && !driver.sittingOut && !driver.withdrawn);
            activeSeatIds = drivers.filter(driver => driver.connected && !driver.sittingOut && !driver.withdrawn).map(driver => driver.id);
            if (!sawFourActive) issue = 'Fewer active racers than planned.';
          }
        }
        const ready = view.drivers.filter(driver => driver.ready).length;
        if (seat === 0 && view.phase === 'drawing' && ready !== lastReady) {
          lastReady = ready;
          record({ type: 'drawing', circuit, ready, finalWindow: Boolean(view.finalDrawing), remainingMs: view.deadline?.remainingMs, sampleStride });
        }
        priorPhase = view.phase;
      });
      room.onMessage('frame', wire => {
        if (wire.countdown || !wire.tick) return;
        const at = performance.now();
        if (seat === 0) {
          startAt ??= new Date().toISOString();
          const frame = unpackFrame(wire);
          startFrame ??= { tick: frame.tick, carIds: frame.order.map(driver => driver.player), cars: frame.cars.map(car => car.position) };
          finishFrame = { tick: frame.tick, cars: frame.cars.map(car => car.position) };
          if (frame.cars.length !== seatCount || frame.order.length !== seatCount) issue ??= 'Authoritative frame did not contain four cars.';
          frame.cars.forEach(({ position }, i) => {
            const start = startFrame.cars[i];
            if (start && Math.hypot(position.x - start.x, position.z - start.z) >= 5) moved.add(i);
          });
          lastOrder = frame.order.map(driver => [driver.player, driver.rank, driver.finished, driver.finishTime]);
          if (frame.order.length === seatCount && frame.order.every(driver => driver.finished && Number.isFinite(driver.finishTime))) {
            finishOrder = frame.order.map(driver => [driver.player, driver.finishTime]);
            endAt ??= new Date().toISOString();
          }
        }
        if (wire.tick <= (trace.frames.at(-1)?.tick ?? 0)) return;
        trace.frames.push({ tick: wire.tick, at });
        if (wire.tick >= nextPress && priorPhase !== 'results') {
          const ability = sequence % 2 ? 'thrust' : 'hop';
          nextPress += 210;
          trace.commands.push({ sequence: ++sequence, at });
          room.send('ability', { round: wire.round, tick: wire.tick, sequence, ability });
        }
      });
      room.onMessage('ability-result', result => {
        const command = trace.commands.find(command => command.sequence === result.sequence);
        if (command) Object.assign(command, { outcome: result.outcome, rttMs: round(performance.now() - command.at) });
      });
      room.onMessage('seat', () => {});
      room.onMessage('own', () => {});
      room.onMessage('cooldowns', () => {});
      room.onMessage('error', () => { issue ??= 'Game server rejected a test action.'; });
      room.onLeave(() => { issue ??= 'Seat left before race completion.'; });
    }
    const before = await sample();
    if (issue) throw Error(issue);
    if (before.roomSeats[circuit]?.length !== 1 || before.roomSeats[circuit][0] !== seatCount) throw Error('Expected one room with the planned seats');
    clients[0].send('start');
    const deadline = Date.now() + 105000;
    while (!issue && !traces.every(trace => trace.results) && Date.now() < deadline) {
      if (Date.now() - lastStatsAt >= 3500) await sample();
      await sleep(100);
    }
    await sleep(300);
    if (issue || !sawFourActive || !traces.every(trace => trace.results) || !finishOrder) throw Error(issue ?? 'The race did not finish with the expected classification');
    if (new Set(startFrame?.carIds).size !== seatCount || moved.size !== seatCount) throw Error('Expected four distinct moving vehicles');
    const after = await sample();
    if (issue) throw Error(issue);
    const seatGaps = traces.map(trace => {
      const gaps = trace.frames.slice(1).map((frame, i) => frame.at - trace.frames[i].at).sort((a, b) => a - b);
      const q = percentile => round(gaps[Math.min(gaps.length - 1, Math.floor(gaps.length * percentile))]);
      const first = trace.frames[0], last = trace.frames.at(-1);
      return { seat: trace.seat, frames: trace.frames.length, tickRateHz: round(1000 * (last.tick - first.tick) / (last.at - first.at)), p50Ms: q(.5), p99Ms: q(.99), maxMs: q(1) };
    });
    const n = (after.totals?.n ?? 0) - (before.totals?.n ?? 0);
    const stepMs = (after.totals?.sumMs ?? 0) - (before.totals?.sumMs ?? 0);
    summary = {
      type: 'result', circuit, seats: seatCount, laps: 1, startAt, endAt, finishOrder, stepCount: n,
      meanStepMs: n > 0 ? +(stepMs / n).toFixed(3) : null,
      maxSampledStepP95Ms: Math.max(0, ...observations.map(o => o.steps?.p95Ms ?? 0)),
      maxSampledDiscardedMs: Math.max(0, ...observations.map(rowsBehind)),
      raceWallSeconds: round((traces[0].frames.at(-1).at - traces[0].frames[0].at) / 1000),
      processCpuMsPerWallSecond: round(1000 * (after.cpuTotalMs - before.cpuTotalMs) / (after.monotonicMs - before.monotonicMs)),
      seatGaps, activeSeatIds, startFrame, finishFrame,
      maxSampledLagExcessP99Ms: Math.max(...observations.map(o => o.lagExcessP99Ms ?? 0)),
      sharedGaps: sharedGaps(traces),
    };
    record(summary);

  } catch (error) {
    record({ type: 'abort', circuit, message: error.message, lastOrder, frames: traces.map(t => t.frames.length), observations: observations.length });
    throw error;
  } finally {
    await Promise.allSettled(clients.map(client => client.leave()));
    record({ type: 'trace', circuit, traces });
  }
  return summary;
}


function sharedGaps(traces) {
  const byTicks = new Map();
  for (const { seat, frames } of traces) {
    for (let i = 1; i < frames.length; i++) {
      const from = frames[i - 1], to = frames[i];
      const key = from.tick + ':' + to.tick;
      const hit = byTicks.get(key) ?? { from: from.tick, to: to.tick, seats: [] };
      hit.seats.push({ seat, gapMs: round(to.at - from.at) });
      byTicks.set(key, hit);
    }
  }
  return [...byTicks.values()].filter(hit => hit.seats.length >= 3).map(hit => ({
    ...hit, minMs: Math.min(...hit.seats.map(seat => seat.gapMs)), maxMs: Math.max(...hit.seats.map(seat => seat.gapMs)),
  })).sort((a,b) => b.maxMs - a.maxMs).slice(0,5);
}

async function qualify() {
  try {
    // A free instance may be asleep. Wait once on the read-only readiness check.
    try {
      health = await get('/health');
    } catch {
      const response = await fetch(origin + '/health', { signal: AbortSignal.timeout(50000) });
      if (!response.ok) throw Error('/health returned HTTP ' + response.status);
      health = await response.json();
    }
    record({ type: 'health', revision: health.revision, contract: health.contract, protocol: health.protocol, maxSeats: health.maxSeatsByCircuit?.[circuit] });
    if (health.revision !== revision || !health.contract || health.protocol !== 12 || health.maxSeatsByCircuit?.[circuit] !== seatCount) throw Error('Unexpected live deployment');
    try {
      const result = await run(circuit);
      const sharedGap = result.sharedGaps[0]?.maxMs;
      const pass = result.maxSampledDiscardedMs <= 100 && sharedGap !== undefined && sharedGap <= 150;
      record({ type: 'qualification', discardedLimitMs: 100, sharedGapLimitMs: 150, sharedGap, pass });
    } finally {
      for (let i = 0; i < 5; i++) {
        await sleep(1500);
        const final = await get('/stats');
        if (i !== 4 && Object.values(final.rooms).some(count => count > 0)) continue;
        record({ type: 'final', rooms: final.rooms, quotaGroups: final.stallDiagnostics?.quotaGroups ?? [],
          stalls: final.stallDiagnostics?.recent?.filter(event => event.at >= preflightAt && event.circuit === circuit) ?? [] });
        break;
      }
    }
  } catch (error) {
    record({ type: 'error', message: error.message });
    process.exitCode = 1;
  }
}
await qualify();
