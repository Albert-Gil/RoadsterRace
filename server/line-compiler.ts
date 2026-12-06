import { Worker } from 'node:worker_threads';
import type { CompiledRoute, DrawSample } from '../src/core/types';
import type { CompiledLine } from '../src/online/room-machine';

export interface LineJob { id: number; circuit: string; samples: DrawSample[] }
export type LineWorkerResult = { ok: true; route: CompiledRoute } | Extract<CompiledLine, { ok: false }>;
export interface LineReply { id: number; result: LineWorkerResult }

/** The part of a worker thread the queue uses (a fake in tests). */
export interface LineWorker {
  postMessage(job: LineJob): void;
  on(event: 'message', listener: (reply: LineReply) => void): unknown;
  once(event: 'error' | 'exit', listener: () => void): unknown;
  terminate(): unknown;
  unref?(): void;
}

const unavailable: CompiledLine = { ok: false, reason: 'line-unreadable', detail: 'Could not validate the line. Try again.' };

/**
 * One validation worker per process, fed one job at a time (review 2026-12-06 finding 1). A job's timeout runs only
 * while the worker holds it, never while it waits in the queue. A timed-out or crashed worker fails only the job it
 * was running; the queue carries on with a fresh worker.
 */
export function lineCompiler(spawn: () => LineWorker, answerTimeoutMs = 20_000) {
  type Job = { job: LineJob; resolve(result: CompiledLine): void };
  const queue: Job[] = [];
  let worker: LineWorker | undefined, running: (Job & { timer: ReturnType<typeof setTimeout> }) | undefined, nextId = 0;

  function finish(result: LineWorkerResult | CompiledLine) {
    const job = running; if (!job) return;
    running = undefined; clearTimeout(job.timer);
    job.resolve(result.ok ? { ...result, samples: job.job.samples } : result);
    pump();
  }
  function retire(active: LineWorker, terminate: boolean) {
    if (worker !== active) return;
    worker = undefined;
    if (terminate) void active.terminate();
    finish(unavailable);
  }
  function start() {
    if (worker) return worker;
    const active = spawn();
    worker = active;
    active.on('message', reply => { if (worker === active && running?.job.id === reply.id) finish(reply.result); });
    active.once('error', () => retire(active, false));
    active.once('exit', () => retire(active, false));
    active.unref?.();
    return active;
  }
  function pump() {
    if (running) return;
    const next = queue.shift(); if (!next) return;
    let active: LineWorker;
    try { active = start(); } catch { next.resolve(unavailable); pump(); return; }
    running = { ...next, timer: setTimeout(() => retire(active, true), answerTimeoutMs) };
    try { active.postMessage(next.job); } catch { retire(active, true); }
  }
  return {
    validate(circuit: string, samples: DrawSample[]): Promise<CompiledLine> {
      return new Promise(resolve => { queue.push({ job: { id: ++nextId, circuit, samples }, resolve }); pump(); });
    },
    /** Starts the worker before the first line arrives, so its module load is not paid inside a drawing deadline. */
    warm() { try { start(); } catch { /* the first validation retries */ } },
    get pending() { return queue.length + (running ? 1 : 0); },
  };
}

function spawnWorker(): LineWorker {
  const source = import.meta.url.endsWith('.ts');
  // The source audit runners use Node's extensionless TypeScript resolver.
  return new Worker(new URL(source ? './line-compiler-worker.ts' : './line-compiler-worker.js', import.meta.url), source
    ? { execArgv: [...process.execArgv, '--experimental-transform-types', '--import', new URL('../tools/duel-audit/register-source.mjs', import.meta.url).href] }
    : {});
}

const shared = lineCompiler(spawnWorker);
export const validateLine = (circuit: string, samples: DrawSample[]) => shared.validate(circuit, samples);
export const warmLineCompiler = () => shared.warm();
