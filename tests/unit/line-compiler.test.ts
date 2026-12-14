import { EventEmitter } from 'node:events';
import { describe, expect, it } from 'vitest';
import { lineCompiler, type LineJob, type LineWorker } from '../../server/line-compiler';

/** Review 2026-12-06 finding 1: queue wait never counts against a job's timeout, and a stuck job fails alone. */
function fakeWorkers(delays: Record<string, number | 'hang'>) {
  const spawned: string[] = [];
  const spawn = (): LineWorker => {
    const events = new EventEmitter(); let alive = true; spawned.push('w' + spawned.length);
    return {
      postMessage(job: LineJob) {
        const delay = delays[job.circuit]; if (delay === 'hang') return;
        setTimeout(() => { if (alive) events.emit('message', { id: job.id, result: { ok: true, route: { circuit: job.circuit } } }); }, delay ?? 0);
      },
      on: (e, l) => events.on(e, l), once: (e, l) => events.once(e, l), terminate() { alive = false; events.emit('exit'); },
    } as LineWorker;
  };
  return { spawn, spawned };
}

describe('line compiler queue', () => {
  it('runs queued jobs one at a time; a long queue does not time anyone out', async () => {
    const { spawn, spawned } = fakeWorkers({ a: 60, b: 60, c: 60, d: 60 });
    const compiler = lineCompiler(spawn, 100); // total work 240 ms > timeout 100 ms; each job 60 ms < 100 ms
    const results = await Promise.all(['a', 'b', 'c', 'd'].map(c => compiler.validate(c, [])));
    expect(results.map(r => r.ok)).toEqual([true, true, true, true]);
    expect(spawned).toHaveLength(1);
  });
  it('a stuck job fails alone; the jobs behind it finish on a fresh worker', async () => {
    const { spawn, spawned } = fakeWorkers({ ok1: 10, stuck: 'hang', ok2: 10, ok3: 10 });
    const compiler = lineCompiler(spawn, 80);
    const results = await Promise.all(['ok1', 'stuck', 'ok2', 'ok3'].map(c => compiler.validate(c, [{ x: 1, z: 2, time: 3 }])));
    expect(results.map(r => r.ok)).toEqual([true, false, true, true]);
    expect(results[1]).toMatchObject({ reason: 'line-unreadable' });
    expect(results[2]).toMatchObject({ ok: true, samples: [{ x: 1, z: 2, time: 3 }] });
    expect(spawned).toHaveLength(2); expect(compiler.pending).toBe(0);
  });
});
