// Local instrumentation for profile-duel-rooms.mjs. No production imports reference this module.
import "./register-source.mjs";
import { monitorEventLoopDelay } from "node:perf_hooks";
import { appendFileSync } from "node:fs";
const source = process.env.DUEL_AUDIT_SOURCE ? (await import("node:url")).pathToFileURL(process.env.DUEL_AUDIT_SOURCE + "/") : new URL("../../", import.meta.url);
const { DuelRoom } = await import(new URL("server/duel-room.ts", source));
const { LocalRace } = await import(new URL("src/core/local-race.ts", source));
const lag = monitorEventLoopDelay({ resolution: 5 });
lag.enable();
const rooms = new WeakMap();
const now = () => performance.now();
function timed(target, name, call) {
  const original = target[name];
  target[name] = function(...args) {
    return call(this, () => original.apply(this, args), args);
  };
}
let active;
timed(DuelRoom.prototype, "advance", (room, run, [dt]) => {
  const r = rooms.get(room);
  if (!r || room.view.phase !== "racing") return run();
  const tick = room.race.tick;
  active = r;
  try {
    return run();
  } finally {
    active = undefined;
    r.callbacks.push([
      tick,
      dt,
      room.race.tick - tick,
      room.accumulator
    ]);
  }
});
timed(LocalRace.prototype, "step", (race, run) => {
  if (!active) return run();
  const t = now(), gap = active.lastStep ? t - active.lastStep : null;
  active.lastStep = t;
  const result = run();
  active.steps.push([
    race.tick,
    now() - t,
    gap
  ]);
  return result;
});
timed(DuelRoom.prototype, "lockLine", (room, run) => {
  if (!rooms.has(room)) rooms.set(room, {
    room: room.roomId,
    locks: [],
    steps: [],
    callbacks: [],
    frames: [],
    sends: []
  });
  const t = now(), result = run();
  rooms.get(room).locks.push(now() - t);
  rooms.get(room).seats = room.clients.length;
  return result;
});
timed(DuelRoom.prototype, "frame", (room, run) => {
  const t = now(), frame = run();
  if (active) active.frames.push([frame.tick, now() - t]);
  return frame;
});
timed(DuelRoom.prototype, "broadcast", (room, run, [type, frame]) => {
  if (!active || type !== "frame") return run();
  const t = now(), result = run();
  active.sends.push([
    frame.tick,
    t,
    now() - t,
    room.clients.map((c) => c.ref?.bufferedAmount ?? null)
  ]);
  return result;
});
timed(DuelRoom.prototype, "onDispose", (room, run) => {
  const r = rooms.get(room);
  if (r) {
    r.eventLoopMaxMs = lag.max / 1e6;
    r.eventLoopP99Ms = lag.percentile(99) / 1e6;
    appendFileSync(process.env.DUEL_AUDIT_LOG || "duel-server.jsonl", JSON.stringify(r) + "\n");
  }
  return run();
});
await import(new URL("server/index.ts", source));
