import "./register-source.mjs";
import { getMessageBytes, Protocol } from "@colyseus/core";
import { pathToFileURL } from "node:url";
import { resolve } from "node:path";
async function runtime(root) {
  const get = (p) => import(pathToFileURL(resolve(root, p)));
  return {
    ...await get("src/content/circuits.ts"),
    ...await get("src/core/route.ts"),
    ...await get("src/core/local-race.ts")
  };
}
const builds = { after: await runtime(".") };
if (process.argv[2]) builds.before = await runtime(process.argv[2]);
const { packFrame } = await import("../../src/duels/protocol.ts");
const { CONTACT_RULES } = await import("../../src/core/vehicle-contact.ts");
const ghostTicks = Math.round(CONTACT_RULES.ghostStartSeconds * 60);
const matrix = [
  [
    "coastal-launch",
    2,
    1
  ],
  [
    "coastal-launch",
    3,
    1
  ],
  [
    "coastal-launch",
    4,
    1
  ],
  [
    "golden-gate",
    4,
    1
  ],
  [
    "santa-monica",
    4,
    1
  ],
  [
    "coastal-launch",
    2,
    2
  ],
  [
    "coastal-launch",
    4,
    2
  ]
];
const now = () => performance.now();
function quantiles(v) {
  v.sort((a, b) => a - b);
  return [v.length, ...[
    .5,
    .95,
    .99,
    1
  ].map((q) => +v[Math.ceil(q * v.length) - 1].toFixed(4))];
}
for (let run = -1; run < 5; run++) {
  for (let i = 0; i < matrix.length; i++) {
    const [id, seats, rooms] = matrix[(i + run + matrix.length) % matrix.length];
    const order = Object.keys(builds);
    if ((run + i) % 2) order.reverse();
    for (const stage of order) {
      const { findCircuit, compileRoute, createPracticeSamples, LocalRace } = builds[stage], track = findCircuit(id).track;
      const compilation = [], steps = [], ghost = [], afterGhost = [], bytes = [], pack = [], events = {};
      const races = Array.from({ length: rooms }, () => new LocalRace(Array.from({ length: seats }, (_, seat) => {
        const samples = createPracticeSamples(track, 7 + seat * .15);
        const t = now(), r = compileRoute(samples, track);
        compilation.push(now() - t);
        if (!r.ok) throw Error(r.message);
        return r.route;
      }), track, 3));
      let worst = {
        tick: 0,
        ms: 0
      };
      for (let tick = 1; !races.every((r) => r.finished); tick++) {
        if (tick > 54e3) throw Error("did not finish");
        let elapsed = 0;
        for (const r of races) {
          for (let s = 0; s < seats; s++) {
            const k = tick - 121 - 9 * s;
            if (k >= 0 && k % 210 === 0) {
              if (k % 420 === 0) r.pressHop(s);
              else r.pressThrust(s);
            }
          }
          const t = now();
          r.step();
          elapsed += now() - t;
          const ev = r.drainEvents();
          for (const e of ev) events[e.type] = (events[e.type] || 0) + 1;
          if (tick % 3 === 0) {
            const start = now(), wire = packFrame({
              round: 1,
              tick: r.tick,
              countdown: 0,
              cars: r.racers.map((x) => x.state),
              order: r.standings(),
              events: ev
            });
            bytes.push(getMessageBytes.raw(Protocol.ROOM_DATA, "frame", wire).byteLength);
            pack.push(now() - start);
          }
        }
        steps.push(elapsed);
        (tick <= ghostTicks ? ghost : afterGhost).push(elapsed);
        if (elapsed > worst.ms) worst = {
          tick,
          ms: elapsed
        };
      }
      if (run >= 0) console.log(JSON.stringify({
        stage,
        run,
        id,
        seats,
        rooms,
        steps: quantiles(steps),
        ghost: quantiles(ghost),
        afterGhost: quantiles(afterGhost),
        pack: quantiles(pack),
        bytes: quantiles(bytes),
        compilation,
        worst,
        events
      }));
    }
  }
}
