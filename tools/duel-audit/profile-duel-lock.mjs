import "./register-source.mjs";
const { compileRoute, createPracticeSamples } = await import("../../src/core/route.ts");
const { findCircuit } = await import("../../src/content/circuits.ts");
for (let i = 0; i < 24; i++) for (const id of [
  "coastal-launch",
  "golden-gate",
  "santa-monica"
]) {
  const track = findCircuit(id).track;
  for (let seat = 0; seat < 4; seat++) {
    const r = compileRoute(createPracticeSamples(track, 7 + seat * .15), track);
    if (!r.ok) throw Error(r.message);
  }
}
