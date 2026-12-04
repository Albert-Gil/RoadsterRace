import { parentPort } from 'node:worker_threads';
import { findCircuit } from '../src/content/circuits';
import { compileRoute } from '../src/core/route';
import type { LineJob, LineReply } from './line-compiler';

const port = parentPort;
if (!port) throw new Error('The line compiler requires a worker thread');

port.on('message', ({ id, circuit, samples }: LineJob) => {
  const venue = findCircuit(circuit);
  const compiled = venue && compileRoute(samples, venue.track);
  const result = !compiled ? { ok: false, reason: 'line-unreadable' } as const
    : compiled.ok ? { ok: true, route: compiled.route } as const
      : { ok: false, reason: 'line-invalid', detail: compiled.message } as const;
  port.postMessage({ id, result } satisfies LineReply);
});
