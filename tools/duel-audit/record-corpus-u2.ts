import { sharedMath } from '../determinism/shared-math.ts';
import { corpusScenarios, recordRace } from './net-corpus.ts';

export default function recordSingleCarCorpus() {
  for (const [name, twin] of Object.entries(sharedMath)) {
    if (Reflect.get(Math, name) !== twin) throw new Error(`The worker did not install Math.${name}`);
  }
  const math = { set: 'Q146', version: 1, functions: Object.keys(sharedMath).sort() };
  const recordings = corpusScenarios().filter(scenario => scenario.seats === 1).map(scenario => {
    const started = performance.now();
    const race = recordRace(scenario);
    return { race, elapsed: performance.now() - started };
  });
  return { math, recordings };
}
