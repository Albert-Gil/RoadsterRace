import { Worker } from 'node:worker_threads';
import type { CompiledRoute, DrawSample } from '../src/core/types';
import type { CompiledLine } from '../src/online/room-machine';

export interface LineJob { id: number; circuit: string; samples: DrawSample[] }
export type LineWorkerResult = { ok: true; route: CompiledRoute } | Extract<CompiledLine, { ok: false }>;
export interface LineReply { id: number; result: LineWorkerResult }

const answerTimeoutMs = 20_000;
const unavailable: CompiledLine = { ok: false, reason: 'line-unreadable', detail: 'Could not validate the line. Try again.' };
let worker: Worker | undefined;
let nextId = 0;
const pending = new Map<number, { complete(result: LineWorkerResult): void; timer: ReturnType<typeof setTimeout> }>();

function failWorker(active: Worker) {
  if (worker !== active) return;
  worker = undefined;
  for (const { timer, complete } of pending.values()) {
    clearTimeout(timer);
    complete(unavailable);
  }
  pending.clear();
}

function compilerWorker() {
  if (worker) return worker;
  const source = import.meta.url.endsWith('.ts');
  // The source audit runners use Node's extensionless TypeScript resolver.
  const active = new Worker(new URL(source ? './line-compiler-worker.ts' : './line-compiler-worker.js', import.meta.url), source
    ? { execArgv: [...process.execArgv, '--experimental-transform-types', '--import', new URL('../tools/duel-audit/register-source.mjs', import.meta.url).href] }
    : {});
  worker = active;
  active.on('message', ({ id, result }: LineReply) => {
    if (worker !== active) return;
    const job = pending.get(id);
    if (!job) return;
    pending.delete(id);
    clearTimeout(job.timer);
    job.complete(result);
  });
  active.once('error', () => failWorker(active));
  active.once('exit', () => failWorker(active));
  active.unref();
  return active;
}

export async function validateLine(circuit: string, samples: DrawSample[]): Promise<CompiledLine> {
  try {
    const active = compilerWorker(), id = ++nextId;
    return await new Promise(resolve => {
      const timer = setTimeout(() => {
        failWorker(active);
        void active.terminate();
      }, answerTimeoutMs);
      pending.set(id, { timer, complete: result => resolve(result.ok ? { ...result, samples } : result) });
      try {
        active.postMessage({ id, circuit, samples } satisfies LineJob);
      } catch {
        clearTimeout(timer);
        pending.delete(id);
        resolve(unavailable);
      }
    });
  } catch {
    return unavailable;
  }
}
