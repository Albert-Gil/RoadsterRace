import "./register-source.mjs";
import { pathToFileURL } from "node:url";
import { resolve } from "node:path";
const dir = process.argv[2];
if (!dir) throw Error("Pass the baseline checkout as the first argument");
const old = await import(pathToFileURL(resolve(dir, "src/core/route.ts")));
const current = await import("../../src/core/route.ts");
const { findCircuit } = await import("../../src/content/circuits.ts");
import assert from "node:assert/strict";
for (const venue of [
  "coastal-launch",
  "golden-gate",
  "santa-monica"
]) {
  const track = findCircuit(venue).track, lines = Array.from({ length: 4 }, (_, i) => old.createPracticeSamples(track, 7 + i * .15));
  const ms = [[], []];
  for (let run = -2; run < 25; run++) {
    const out = [];
    for (const ix of run % 2 ? [0, 1] : [1, 0]) {
      const c = [old, current][ix], t = performance.now();
      out[ix] = lines.map((line) => c.compileRoute(line, track));
      const elapsed = performance.now() - t;
      if (run >= 0) ms[ix].push(elapsed);
    }
    if (run === 0) assert.deepEqual(out[0], out[1]);
  }
  console.log(JSON.stringify({
    venue,
    before: ms[0],
    after: ms[1]
  }));
}
