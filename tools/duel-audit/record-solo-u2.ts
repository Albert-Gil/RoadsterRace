import { sharedMath } from '../determinism/shared-math.ts';
import { recordSolo, soloScenarios } from './net-solo.ts';

/** NET-02.5.3: records the Solo Race corpus (one human, three CPU drivers) under the Q146 twin at contact v3 (Q173 A). */
export default function recordSoloU2() {
  for (const [name, twin] of Object.entries(sharedMath)) {
    if (Reflect.get(Math, name) !== twin) throw new Error(`The worker did not install Math.${name}`);
  }
  const math = { set: 'Q146', version: 1, functions: Object.keys(sharedMath).sort() };
  const recordings = soloScenarios().map(scenario => {
    const started = performance.now();
    const race = recordSolo(scenario);
    return { race, elapsed: performance.now() - started };
  });
  return { math, recordings };
}
