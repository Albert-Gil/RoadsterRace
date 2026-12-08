// Drive real local Colyseus rooms from a second process. Point DUEL_AUDIT_PORT at a local room service.
import { Client } from "@colyseus/sdk";
import "./register-source.mjs";
import { appendFileSync } from "node:fs";
import { parseRoomMatrix, runLabel } from "./room-matrix.mjs";
import { setTimeout as sleep } from "node:timers/promises";
const { findCircuit } = await import("../../src/content/circuits.ts");
const { createPracticeSamples } = await import("../../src/core/route.ts");
// DUEL_AUDIT_ORIGIN points the workload at a deployed service (B14 runbook); otherwise a local room service.
const origin = process.env.DUEL_AUDIT_ORIGIN || "http://127.0.0.1:" + (process.env.DUEL_AUDIT_PORT || 2693);
const health = await (await fetch(origin + "/health")).json();
// DUEL_AUDIT_MATRIX overrides the workload (see room-matrix.mjs): comma-separated runs, "+" joins rooms that race
// together, and each room keeps its own circuit, e.g. "coastal-launch:4,golden-gate:6+coastal-launch:4" (circuit:seats).
const matrix = parseRoomMatrix(process.env.DUEL_AUDIT_MATRIX ||
  "coastal-launch:2,coastal-launch:3,coastal-launch:4,golden-gate:4,santa-monica:4,coastal-launch:2+coastal-launch:2,coastal-launch:4+coastal-launch:4");
const ticks = Number(process.env.DUEL_AUDIT_TICKS || 720);
const log = process.env.DUEL_CLIENT_LOG || "duel-clients.jsonl";
// B02b: one compact summary line per room (DUEL_SUMMARY_LOG), tagged by topology (solo | concurrent) and latency
// profile (DUEL_AUDIT_LATENCY, a label for the network path used, default "local"), with wire bytes including
// WebSocket framing (server-to-client frames: 2-byte header, +2 for >= 126 bytes, +8 for >= 65536; unmasked).
const summaryLog = process.env.DUEL_SUMMARY_LOG || "duel-summary.jsonl", latency = process.env.DUEL_AUDIT_LATENCY || "local";
const framed = bytes => bytes + 2 + (bytes >= 65536 ? 8 : bytes >= 126 ? 2 : 0);
const q = (values, p) => { const s = [...values].sort((a, b) => a - b); return s.length ? +s[Math.min(s.length - 1, Math.floor(s.length * p))].toFixed(2) : null; };
// B33.4 (2026-12-06): DUEL_AUDIT_LINES picks the strokes. same (default): one practice line at 7 + 0.15·seat s, so
// the pack shares a path; spread: 7 + 0.75·seat s (bench-seats' spread); lateral: the 0.15 s speeds plus a sideways
// offset of up to ±2.5 m per seat, kept only if it still compiles (otherwise that seat falls back to the same line).
const lines = process.env.DUEL_AUDIT_LINES || "same";
const { compileRoute } = await import("../../src/core/route.ts");
function strokeFor(track, seat, n) {
  const base = createPracticeSamples(track, 7 + seat * (lines === "spread" ? 0.75 : 0.15));
  if (lines !== "lateral") return base;
  const offset = n > 1 ? (seat / (n - 1) - 0.5) * 5 : 0;
  const shifted = base.map((p, i) => {
    const a = base[Math.max(0, i - 1)], b = base[Math.min(base.length - 1, i + 1)], dx = b.x - a.x, dz = b.z - a.z, l = Math.hypot(dx, dz) || 1;
    return { ...p, x: p.x - dz / l * offset, z: p.z + dx / l * offset };
  });
  return compileRoute(shifted, track).ok ? shifted : base;
}
async function prepare(circuit, n, topology) {
  const options = {
    protocol: health.protocol,
    physics: health.physics,
    compiler: health.compiler,
    circuit,
    versions: health.tracks,
    laps: 3,
    capacity: n,
    // SYNC-04.4: clients opt in to owner checkpoints as the game does by default (DUEL_AUDIT_OWN_CHECKPOINT=0 to compare without).
    ...(process.env.DUEL_AUDIT_OWN_CHECKPOINT === "0" ? {} : { ownCheckpoint: 1 })
  };
  const clients = [], traces = [], deadline = Date.now() + 12e4; let mark;
  for (let seat = 0; seat < n; seat++) {
    const client = new Client(origin);
    const room = seat === 0 ? await client.create("private_duel", options) : await client.joinById(clients[0].roomId, options);
    clients.push(room);
    const trace = {
      seat,
      frames: [],
      commands: [],
      events: [],
      wire: { messages: 0, payload: 0, framed: 0, since: performance.now(), race: null }
    };
    traces.push(trace);
    room.connection.transport.ws.addEventListener("message", (e) => { const b = e.data.byteLength ?? e.data.length ?? 0; trace.wire.messages++; trace.wire.payload += b; trace.wire.framed += framed(b); });
    const samples = strokeFor(findCircuit(circuit).track, seat, n).map((p) => [
      p.x,
      p.z,
      p.time
    ]);
    let phase, sequence = 0, nextPress = 120 + seat * 9;
    room.onMessage("room", (view) => {
      if (view.phase === "drawing" && phase !== "drawing") room.send("line", {
        round: view.round,
        samples
      });
      if (view.phase === "staging" && phase !== "staging") room.send("loaded", { round: view.round }); // protocol 7 (B16)
      // B33.4 review finding 3: how many seats actually race (not sitting out) once staging begins.
      if (view.phase === "staging" || view.phase === "countdown" || view.phase === "racing") trace.racers = view.drivers.filter((d) => !d.sittingOut && !d.withdrawn).length;
      phase = view.phase;
    });
    room.onMessage("frame", (f) => {
      if (f.countdown || !f.tick) return;
      if (!trace.wire.race) trace.wire.race = { framed: trace.wire.framed, at: performance.now() }; // racing window starts at the first race frame
      trace.frames.push([f.tick, performance.now()]);
      if (f.events.length) trace.events.push([f.tick, f.events.map((e) => e.type)]);
      if (f.tick >= nextPress) {
        const ability = sequence % 2 ? "thrust" : "hop";
        nextPress += 210;
        trace.commands.push({
          sequence: ++sequence,
          ability,
          tick: f.tick,
          at: performance.now()
        });
        room.send("ability", {
          round: f.round,
          sequence,
          tick: f.tick,
          ability
        });
      }
    });
    room.onMessage("ability-result", (a) => {
      const p = trace.commands.find((p) => p.sequence === a.sequence);
      if (p) Object.assign(p, {
        applied: a.tick,
        outcome: a.outcome,
        rtt: performance.now() - p.at
      });
    });
    room.onMessage("cooldowns", () => {});
    room.onMessage("own", () => {});
    room.onMessage("error", console.error);
  }
  return {
    start: () => clients[0].send("start"),
    mark: (m) => { mark = m; },
    async finish() {
      try {
        while (traces.some((t) => (t.frames.at(-1)?.[0] || 0) < ticks)) {
          if (Date.now() > deadline) throw Error("Race timed out");
          await sleep(50);
        }
        const stats = await (await fetch(origin + "/stats")).json(), seconds = traces.map(t => (performance.now() - t.wire.since) / 1000);
        const gaps = traces.flatMap(t => t.frames.slice(1).map((f, i) => f[1] - t.frames[i][1]));
        appendFileSync(summaryLog, JSON.stringify({ circuit, seats: n, topology, latency, ticks,
          receiveGapMs: { p50: q(gaps, 0.5), p99: q(gaps, 0.99), max: q(gaps, 1) },
          // Estimated downstream WebSocket bytes (payload + frame header; no TCP/IP, compression or fragmentation), racing window only.
          raceKbpsEstimate: +(traces.reduce((sum, t) => sum + (t.wire.framed - t.wire.race.framed) * 8 / (performance.now() - t.wire.race.at), 0) / traces.length).toFixed(1),
          framingShare: +(traces.reduce((s, t) => s + t.wire.framed - t.wire.payload, 0) / Math.max(1, traces.reduce((s, t) => s + t.wire.framed, 0)) * 100).toFixed(1),
          abilityRttMs: { p50: q(traces.flatMap(t => t.commands.map(c => c.rtt).filter(Number.isFinite)), 0.5), p95: q(traces.flatMap(t => t.commands.map(c => c.rtt).filter(Number.isFinite)), 0.95) },
          // Means scoped to this run from cumulative /stats totals (concurrent rooms on one circuit share them).
          runMeansMs: mark ? Object.fromEntries(['steps', 'frames', 'enqueue'].map(k => { const a = stats.totals?.[circuit + ':' + k], b = mark.totals?.[circuit + ':' + k] ?? { n: 0, sumMs: 0 }; return [k, a && a.n > b.n ? +((a.sumMs - b.sumMs) / (a.n - b.n)).toFixed(3) : null]; })) : null,
          serverCpuMsPerSecond: mark ? +((stats.process.cpuTotalMs - mark.process.cpuTotalMs) / ((stats.process.monotonicMs - mark.process.monotonicMs) / 1000)).toFixed(1) : null,
          server: { steps: stats.stepsLastMinute?.[circuit], frames: stats.framesLastMinute?.[circuit], enqueue: stats.enqueueLastMinute?.[circuit], process: stats.process, roomSeats: stats.roomSeats } }) + "\n");
        appendFileSync(log, JSON.stringify({
          room: clients[0].roomId,
          circuit,
          n,
          traces,
          stats
        }) + "\n");
      } finally {
        await Promise.all(clients.map((c) => c.leave()));
      }
    }
  };
}
for (let run = 0; run < Number(process.env.DUEL_AUDIT_REPS || 1); run++) {
  for (const planned of matrix.slice(run % matrix.length).concat(matrix.slice(0, run % matrix.length))) {
    const rooms = [];
    for (const { circuit, seats } of planned) rooms.push(await prepare(circuit, seats, planned.length > 1 ? "concurrent" : "solo"));
    const mark = await (await fetch(origin + "/stats")).json(); rooms.forEach((r) => { r.mark(mark); r.start(); });
    await Promise.all(rooms.map((r) => r.finish()));
    await sleep(150);
    console.log(run + 1, runLabel(planned), ticks);
  }
}
