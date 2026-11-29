// Drive real local Colyseus rooms from a second process. Point DUEL_AUDIT_PORT at a local room service.
import { Client } from "@colyseus/sdk";
import "./register-source.mjs";
import { appendFileSync } from "node:fs";
import { setTimeout as sleep } from "node:timers/promises";
const { findCircuit } = await import("../../src/content/circuits.ts");
const { createPracticeSamples } = await import("../../src/core/route.ts");
const origin = "http://127.0.0.1:" + (process.env.DUEL_AUDIT_PORT || 2693);
const health = await (await fetch(origin + "/health")).json();
const matrix = [
  ["coastal-launch", [2]],
  ["coastal-launch", [3]],
  ["coastal-launch", [4]],
  ["golden-gate", [4]],
  ["santa-monica", [4]],
  ["coastal-launch", [2, 2]],
  ["coastal-launch", [4, 4]]
];
// DUEL_AUDIT_MATRIX overrides the workload: comma-separated rooms per run, "+" joins rooms that race together,
// e.g. "coastal-launch:2,coastal-launch:4,golden-gate:4,coastal-launch:4+coastal-launch:4" (circuit:seats).
if (process.env.DUEL_AUDIT_MATRIX) matrix.splice(0, matrix.length, ...process.env.DUEL_AUDIT_MATRIX.split(",").map((run) => {
  const rooms = run.split("+").map((room) => room.split(":"));
  return [rooms[0][0], rooms.map(([, n]) => Number(n))];
}));
const ticks = Number(process.env.DUEL_AUDIT_TICKS || 720);
const log = process.env.DUEL_CLIENT_LOG || "duel-clients.jsonl";
async function prepare(circuit, n) {
  const options = {
    protocol: health.protocol,
    physics: health.physics,
    compiler: health.compiler,
    circuit,
    versions: health.tracks,
    laps: 3
  };
  const clients = [], traces = [], deadline = Date.now() + 12e4;
  for (let seat = 0; seat < n; seat++) {
    const client = new Client(origin);
    const room = seat === 0 ? await client.create("private_duel", options) : await client.joinById(clients[0].roomId, options);
    clients.push(room);
    const trace = {
      seat,
      frames: [],
      commands: [],
      events: []
    };
    traces.push(trace);
    const samples = createPracticeSamples(findCircuit(circuit).track, 7 + seat * .15).map((p) => [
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
      phase = view.phase;
    });
    room.onMessage("frame", (f) => {
      if (f.countdown || !f.tick) return;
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
    room.onMessage("error", console.error);
  }
  return {
    start: () => clients[0].send("start"),
    async finish() {
      try {
        while (traces.some((t) => (t.frames.at(-1)?.[0] || 0) < ticks)) {
          if (Date.now() > deadline) throw Error("Race timed out");
          await sleep(50);
        }
        appendFileSync(log, JSON.stringify({
          room: clients[0].roomId,
          circuit,
          n,
          traces,
          stats: await (await fetch(origin + "/stats")).json()
        }) + "\n");
      } finally {
        await Promise.all(clients.map((c) => c.leave()));
      }
    }
  };
}
for (let run = 0; run < Number(process.env.DUEL_AUDIT_REPS || 1); run++) {
  for (const [circuit, counts] of matrix.slice(run % matrix.length).concat(matrix.slice(0, run % matrix.length))) {
    const rooms = [];
    for (const n of counts) rooms.push(await prepare(circuit, n));
    rooms.forEach((r) => r.start());
    await Promise.all(rooms.map((r) => r.finish()));
    await sleep(150);
    console.log(run + 1, circuit, counts.join("+"), ticks);
  }
}
