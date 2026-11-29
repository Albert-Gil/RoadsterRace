import { performance } from 'node:perf_hooks';
import { getMessageBytes, Protocol } from '@colyseus/core';
import { findCircuit } from '../../../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../../../src/core/route';
import { RaceSimulation } from '../../../../src/core/simulation';
import { stepRacers, createContactLog } from '../../../../src/core/stepping';
import { gridPose } from '../../../../src/core/local-race';
import { packFrame } from '../../../../src/duels/protocol';
const circuitIds = (process.argv[2] ?? 'coastal-launch,golden-gate,snowy-tahoe,lax').split(',');
const TICKS = Number(process.argv[3] ?? 1800);
for (const id of circuitIds) {
  const track = findCircuit(id).track;
  const r = compileRoute(createPracticeSamples(track), track); if (!r.ok) throw Error(r.message);
  const rows: string[] = [];
  for (const n of [1, 2, 3, 4, 5, 6, 7, 8]) {
    const racers = Array.from({ length: n }, () => new RaceSimulation(r.route, track, 2));
    // Two-row grid, four abreast (what 5-8 players would need on a 16 m gate).
    racers.forEach((racer, i) => { if (n === 1) return; const row = Math.floor(i / 4), col = i % 4, across = (col - 1.5) * 3.36; const p = gridPose(track, 0, across, row); racer.state.position = { x: p.x, z: p.z }; racer.state.heading = p.heading; racer.gridPending = true; });
    const log = createContactLog(); const times: number[] = []; let bytes = 0, frames = 0, packMs = 0;
    for (let tick = 0; tick < TICKS; tick++) {
      if (racers.every(x => x.state.finished)) break;
      const t0 = performance.now(); stepRacers(racers, track, tick / 60, log); const t1 = performance.now();
      if (tick >= 60) times.push(t1 - t0);
      if (tick % 3 === 0) {
        const p0 = performance.now();
        const wire = packFrame({ round: 1, tick, countdown: 0, cars: racers.map(x => x.state), order: racers.map((x, i) => ({ player: i, rank: i + 1, progress: x.state.distance, finished: x.state.finished, finishTime: x.state.finishTime })), events: log.events.splice(0) });
        const payload = getMessageBytes.raw(Protocol.ROOM_DATA, 'frame', wire); packMs += performance.now() - p0;
        bytes += payload.byteLength; frames++;
      }
    }
    times.sort((a, b) => a - b);
    const q = (p: number) => times[Math.min(times.length - 1, Math.floor(times.length * p))];
    const mean = times.reduce((s, v) => s + v, 0) / times.length;
    rows.push(JSON.stringify({ circuit: id, cars: n, ticks: times.length, meanMs: +mean.toFixed(3), p50: +q(.5).toFixed(3), p95: +q(.95).toFixed(3), p99: +q(.99).toFixed(3), contacts: log.count, bytesPerFrame: Math.round(bytes / frames), kBperClientMin: +(bytes / frames * 20 * 60 / 1024).toFixed(1), packUsPerFrame: +(packMs / frames * 1000).toFixed(1) }));
  }
  console.log(rows.join('\n'));
}
