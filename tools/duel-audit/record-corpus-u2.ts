import { sharedMath } from '../determinism/shared-math.ts';
import { corpusScenarios, recordRace } from './net-corpus.ts';

/** U2.R.4 recorded the ten single-car races; NET-02.2b.4 adds the 36 multi-car races at contact v3 (Q173 A). */
export default function recordCorpus2() {
  for (const [name, twin] of Object.entries(sharedMath)) {
    if (Reflect.get(Math, name) !== twin) throw new Error(`The worker did not install Math.${name}`);
  }
  const math = { set: 'Q146', version: 1, functions: Object.keys(sharedMath).sort() };
  const recordings = corpusScenarios().map(scenario => {
    const started = performance.now();
    const race = recordRace(scenario);
    return { race, elapsed: performance.now() - started };
  });
  return { math, recordings };
}
