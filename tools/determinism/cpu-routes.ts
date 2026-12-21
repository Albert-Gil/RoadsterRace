import { AI_TUNING, COMPUTER_VERSION, computerRoute } from '../../src/core/computer';
import { COMPILER_VERSION } from '../../src/core/route';
import { CPU_DRIVERS, type Difficulty } from '../../src/core/session';
import { RULES } from '../../src/core/simulation';
import type { DeterministicContext } from './harness';
import { sharedMath } from './shared-math';

const seed = 20261213;
const difficulties: readonly Difficulty[] = ['easy', 'normal', 'hard'];

export default function recordCpuRoutes({ circuits, trackChecksums }: DeterministicContext) {
  for (const [name, twin] of Object.entries(sharedMath)) {
    if (Reflect.get(Math, name) !== twin) throw new Error(`Missing Q146 Math.${name}`);
  }
  if (circuits.length !== 10 || CPU_DRIVERS.length !== 3 || Object.keys(AI_TUNING).length !== difficulties.length) {
    throw new Error('Review the CPU fixture coverage before changing the recorded matrix');
  }

  const tracks = circuits.map(({ id, track }) => {
    const cases = difficulties.flatMap(difficulty => CPU_DRIVERS.map(({ name }, opponent) => {
      const route = computerRoute(track, difficulty, opponent, seed);
      if (route.trackId !== id || route.trackVersion !== track.version || route.version !== COMPILER_VERSION ||
          route.points.length < 2 || route.hazards?.length) {
        throw new Error(`Invalid CPU route for ${id}/${difficulty}/${name}`);
      }
      return { difficulty, opponent, driver: name, seed, route };
    }));
    return { id, trackVersion: track.version, trackChecksum: trackChecksums[id], cases };
  });
  const index = {
    schemaVersion: 1,
    math: { set: 'Q146', version: 1, functions: Object.keys(sharedMath).sort() },
    versions: { computer: COMPUTER_VERSION, compiler: COMPILER_VERSION, rules: RULES.version },
    routes: tracks.reduce((count, track) => count + track.cases.length, 0),
    circuits: tracks.map(({ id, trackVersion, trackChecksum, cases }) => ({
      id, trackVersion, trackChecksum, file: `${id}.json.gz`, routes: cases.length,
    })),
  };
  return { index, tracks };
}
