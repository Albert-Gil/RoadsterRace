// B33.4 contact-start trace (Codex review 2026-12-06 finding 1). Times each simulation step around the end of the
// starting ghost period (CONTACT_RULES), with the replay's Hop/Thrust schedule (or none), on warm code. Run it inside the replay's
// cgroup to compare capped and uncapped wall time per step:
//   node --experimental-transform-types tools/duel-audit/trace-contact-start.mjs --seats 6 --races 20 [--no-press] [--warm 0 --races 1 --boot-warmup]
import "./register-source.mjs";
const arg = (name, fallback) => { const i = process.argv.indexOf("--" + name); return i > 0 ? process.argv[i + 1] : fallback; };
const seats = Number(arg("seats", 6)), races = Number(arg("races", 20)), warm = Number(arg("warm", 3)), press = !process.argv.includes("--no-press");
const { CONTACT_RULES } = await import("../../src/core/vehicle-contact.ts");
const ghostEnd = Math.round(CONTACT_RULES.ghostStartSeconds * 60);
const from = Number(arg("from", ghostEnd - 10)), to = Number(arg("to", ghostEnd + 12)), circuit = arg("circuit", "canyon-south-rim");
const { findCircuit } = await import("../../src/content/circuits.ts");
const { createPracticeSamples, compileRoute } = await import("../../src/core/route.ts");
const { LocalRace } = await import("../../src/core/local-race.ts");
const track = findCircuit(circuit).track;
// --boot-warmup runs the server's boot warm-up first (server/contact-warmup.ts), as a fresh room server does.
if (process.argv.includes("--boot-warmup")) { const { warmContactCode } = await import("../../server/contact-warmup.ts"); warmContactCode(); }
// The same strokes and press schedule as profile-duel-rooms.mjs (first Hop at 120 + 9·seat, alternating every 210 ticks).
const routes = Array.from({ length: seats }, (_, s) => compileRoute(createPracticeSamples(track, 7 + s * 0.15), track).route);
const times = new Map(), contacts = new Map();
for (let run = 0; run < warm + races; run++) {
  const race = new LocalRace(routes, track, 3, 0);
  while (race.tick < to) {
    if (press) for (let s = 0; s < seats; s++) { const due = 120 + s * 9; if (race.tick >= due && (race.tick - due) % 210 === 0) ((race.tick - due) / 210) % 2 ? race.pressThrust(s) : race.pressHop(s); }
    const before = race.contactCount, began = performance.now();
    race.step();
    const ms = performance.now() - began; race.drainEvents();
    if (run >= warm && race.tick >= from) { (times.get(race.tick) ?? times.set(race.tick, []).get(race.tick)).push(ms); contacts.set(race.tick, race.contactCount - before); }
  }
}
const q = (v, p) => { const s = [...v].sort((a, b) => a - b); return s[Math.min(s.length - 1, Math.floor(s.length * p))]; };
const rows = [...times].map(([tick, v]) => ({ tick, contacts: contacts.get(tick), medianMs: +q(v, 0.5).toFixed(3), p90Ms: +q(v, 0.9).toFixed(3), maxMs: +Math.max(...v).toFixed(3) }));
console.log(JSON.stringify({ circuit, seats, races, warm, press, bootWarmup: process.argv.includes("--boot-warmup"), rows }));
