import type { DeterministicContext } from '../determinism/harness.ts';
import { replaySolo, type SoloRace } from './net-solo.ts';

/** NET-02.5.3: replays Solo Race recordings in the Q146 worker; returns the first difference of each race that differs. */
export default function verifySoloU2(_context: DeterministicContext, races: SoloRace[]) {
  return races.flatMap(race => {
    const divergence = replaySolo(race);
    return divergence ? [{ id: race.id, ...divergence }] : [];
  });
}
