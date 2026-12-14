// Cold first validation of one practice line by a fresh built line worker (B33.4, Codex review finding 4).
// The parent imports the circuit first (outside the timing), then starts the worker and times its first reply.
//   node --experimental-transform-types tools/duel-audit/cold-line-worker.mjs <circuit> <path/to/line-compiler-worker.js>
// Run it inside the replay cgroup (cpu.cfs_quota_us 15000 / 100000) for the capped figure.
import { Worker } from "node:worker_threads";
import { pathToFileURL } from "node:url";
import { resolve } from "node:path";
import "./register-source.mjs";
const { findCircuit } = await import("../../src/content/circuits.ts");
const { createPracticeSamples } = await import("../../src/core/route.ts");
const circuit = process.argv[2] || "canyon-south-rim", workerFile = resolve(process.argv[3] || "dist-server/line-compiler-worker.js");
const samples = createPracticeSamples(findCircuit(circuit).track, 7);
const began = performance.now(), worker = new Worker(pathToFileURL(workerFile));
worker.on("message", ({ result }) => { console.log(JSON.stringify({ circuit, points: samples.length, ok: result.ok, coldMs: Math.round(performance.now() - began), worker: process.argv[3] })); process.exit(0); });
worker.postMessage({ id: 1, circuit, samples });
