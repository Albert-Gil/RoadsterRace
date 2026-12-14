import { readFileSync } from "node:fs";

/**
 * Summarizes a real-server run (tools/duel-audit/run-duel-profile.mjs) per room size: simulation step, broadcast
 * fan-out per frame and per recipient, receive gaps at the clients, command round trips and event-loop lag.
 *
 *   node tools/duel-audit/summarize-room-profile.mjs duel-server.jsonl duel-clients.jsonl
 */
const [serverLog = "duel-server.jsonl", clientLog = "duel-clients.jsonl"] = process.argv.slice(2);
const lines = (file) => readFileSync(file, "utf8").split("\n").filter(Boolean).map((l) => JSON.parse(l));
const q = (values, p) => { const s = [...values].sort((a, b) => a - b); return s.length ? +s[Math.min(s.length - 1, Math.floor(s.length * p))].toFixed(3) : null; };
const groups = new Map();
const group = (key) => { if (!groups.has(key)) groups.set(key, { steps: [], sends: [], perRecipient: [], gaps: [], rtts: [], lagP99: [], lagMax: [] }); return groups.get(key); };
const circuitOf = new Map(lines(clientLog).map((c) => [c.room, c]));
for (const r of lines(serverLog)) {
  const client = circuitOf.get(r.room); if (!client) continue;
  const g = group(`${client.circuit}/${r.seats ?? client.n}`);
  g.steps.push(...r.steps.map(([, ms]) => ms));
  for (const [, , ms, buffers] of r.sends) { g.sends.push(ms); g.perRecipient.push(ms / Math.max(1, buffers.length)); }
  if (r.eventLoopP99Ms != null) g.lagP99.push(r.eventLoopP99Ms); g.lagMax.push(r.eventLoopMaxMs);
}
for (const c of lines(clientLog)) {
  const g = group(`${c.circuit}/${c.n}`);
  for (const t of c.traces) {
    for (let i = 1; i < t.frames.length; i++) g.gaps.push(t.frames[i][1] - t.frames[i - 1][1]);
    for (const cmd of t.commands) if (cmd.rtt != null) g.rtts.push(cmd.rtt);
  }
}
for (const [key, g] of [...groups].sort()) {
  const [circuit, seats] = key.split("/");
  console.log(JSON.stringify({ circuit, seats: Number(seats),
    stepMs: { p50: q(g.steps, .5), p95: q(g.steps, .95), p99: q(g.steps, .99) },
    broadcastMs: { p50: q(g.sends, .5), p95: q(g.sends, .95) },
    perRecipientMs: { p50: q(g.perRecipient, .5), p95: q(g.perRecipient, .95) },
    receiveGapMs: { p50: q(g.gaps, .5), p99: q(g.gaps, .99), max: q(g.gaps, 1) },
    commandRttMs: { p50: q(g.rtts, .5), p95: q(g.rtts, .95) },
    eventLoopMs: { p99: q(g.lagP99, .5), max: q(g.lagMax, 1) } }));
}
