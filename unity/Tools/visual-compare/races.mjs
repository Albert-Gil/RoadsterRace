// The recorded CPU race of a circuit, with the place of every car. Import it after a TypeScript loader is registered.
import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';

export const read = path => JSON.parse(gunzipSync(readFileSync(new URL('../../../fixtures/reference/' + path, import.meta.url))));

/**
 * Only some recordings hold positions. The others hold the lines, the presses and a fingerprint of every tick: the race
 * is run again from its own inputs, and it must be the same race to the last tick.
 */
export async function tracedRace(circuit) {
  const recorded = read(`races/solo-normal-${circuit}-1l.json.gz`);
  if (recorded.positions) return recorded;
  const { compareReference, runReference, scenarioFromRace } = await import('../../../tools/reference-races.ts');
  const { positions, ...again } = runReference({ ...scenarioFromRace(recorded), positions: true });
  const difference = compareReference(recorded, again);
  if (difference) throw Error(`${circuit}: the race does not repeat: ${difference}`);
  return { ...recorded, positions };
}

/** Height of the road or deck below a car, or of the water where there is none. Null on circuits without raised roads. */
export async function groundBelow(circuit) {
  const { findCircuit } = await import('../../../src/content/circuits.ts'), { track } = findCircuit(circuit);
  if (!track.decks && !track.sections) return null;
  const { supportBelow } = await import('../../../src/core/elevation.ts');
  return (x, z, elevation) => supportBelow({ x, z }, elevation, track) ?? (track.decks ? -1.6 : 0);
}
