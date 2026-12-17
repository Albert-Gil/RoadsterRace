import { Worker } from 'node:worker_threads';
import type { CircuitDefinition } from '../../src/content/circuits';

export interface DeterministicContext {
  /** The native-realized registry objects also used by findCircuit and the corpus helpers. */
  readonly circuits: readonly Readonly<CircuitDefinition>[];
  readonly trackChecksums: Readonly<Record<string, string>>;
}

/**
 * Runs a module's default export as (context, input) in a fresh Node worker. Both the
 * input and result use structured clone. Await all task work before returning.
 */
export function runDeterministicTask<Result>(module: URL, input?: unknown): Promise<{
  result: Result;
  trackChecksums: DeterministicContext['trackChecksums'];
}> {
  return new Promise((resolve, reject) => {
    const sourceLoader = new URL('../duel-audit/register-source.mjs', import.meta.url);
    const worker = new Worker(new URL('./worker.ts', import.meta.url), {
      execArgv: ['--experimental-transform-types', '--import', sourceLoader.href],
      workerData: { module: module.href, input },
    });
    worker.once('message', value => {
      resolve(value);
      void worker.terminate();
    });
    worker.once('error', reject);
    worker.once('exit', code => reject(new Error(`Determinism worker exited without a result (code ${code})`)));
  });
}
