import { sharedMath } from '../determinism/shared-math.ts';
import { raceVectors, seriesVectors, standingsCases } from './net-rules.ts';

/** NET-02.2c: builds the Rules vectors under the Q146 twin from the stored U2 races. */
export default function recordRulesU2() {
  for (const [name, twin] of Object.entries(sharedMath)) {
    if (Reflect.get(Math, name) !== twin) throw new Error(`The worker did not install Math.${name}`);
  }
  const races = raceVectors();
  return { standings: { races, cases: standingsCases() }, series: seriesVectors(races) };
}
