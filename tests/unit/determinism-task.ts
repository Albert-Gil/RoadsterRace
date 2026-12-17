import { findCircuit } from '../../src/content/circuits';
import { computerRoute, stepComputers } from '../../src/core/computer';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { createRace, stateHash } from '../../tools/duel-audit/net-corpus';
import type { DeterministicContext } from '../../tools/determinism/harness';
import { sharedMath } from '../../tools/determinism/shared-math';

export default function verifyInjection({ circuits }: DeterministicContext, drift: boolean) {
  for (const [name, twin] of Object.entries(sharedMath)) {
    if (Reflect.get(Math, name) !== twin) throw new Error(`The worker did not install Math.${name}`);
  }
  const hashes: Record<string, string> = {};
  for (const id of ['snowy-tahoe', 'capitan-yosemite']) {
    const track = circuits.find(circuit => circuit.id === id)!.track;
    if (track !== findCircuit(id).track || !track.terrain?.heights.length) {
      throw new Error(`The task did not receive the realized registry track for ${id}`);
    }
    if (drift) {
      track.terrain.heights[0] += 1;
      return;
    }
    const human = compileRoute(createPracticeSamples(track), track);
    if (!human.ok) throw new Error(human.message);
    const cpu = computerRoute(track, 'normal', 0, 7);
    const race = createRace(id, 1, 0, [human.route, cpu]);
    if (race.track !== track) throw new Error(`The race did not reuse the prepared track for ${id}`);
    for (let tick = 0; tick < 60; tick++) {
      stepComputers(race, 'normal');
      race.step();
    }
    hashes[id] = stateHash(race);
  }
  return hashes;
}
