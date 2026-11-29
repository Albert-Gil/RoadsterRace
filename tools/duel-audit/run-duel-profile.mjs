import { fork } from "node:child_process";
import { once } from "node:events";
import { setTimeout as sleep } from "node:timers/promises";
const port = process.env.DUEL_AUDIT_PORT || "2694";
const env = {
  // The harness's own server must not refuse rooms for capacity (production limits are server/capacity.ts).
  DUEL_MAX_ROOMS: "8",
  DUEL_CAPACITY: "100",
  DUEL_EXTRA_VENUES: "san-diego-fleet,orbital-launchyard,canyon-south-rim,la-nights,snowy-tahoe,capitan-yosemite,lax",
  ...process.env,
  PORT: port,
  DUEL_AUDIT_PORT: port
};
const server = fork(new URL("./profile-room-server.mjs", import.meta.url), [], {
  env,
  execArgv: ["--experimental-transform-types"]
});
try {
  const start = Date.now();
  for (;;) {
    try {
      if ((await fetch("http://127.0.0.1:" + port + "/health")).ok) break;
    } catch {}
    if (Date.now() - start > 2e4) throw Error("local service unreachable");
    await sleep(200);
  }
  const workload = fork(new URL("./profile-duel-rooms.mjs", import.meta.url), [], {
    env,
    execArgv: ["--experimental-transform-types"]
  });
  const [code] = await once(workload, "exit");
  if (code !== 0) throw Error("client failed: " + code);
} finally {
  server.kill();
}
