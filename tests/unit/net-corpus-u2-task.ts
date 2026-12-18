import type { DeterministicContext } from '../../tools/determinism/harness';
import { replayRace, type CorpusRace } from '../../tools/duel-audit/net-corpus';

export default function verifyCorpus(_context: DeterministicContext, races: CorpusRace[]) {
  return races.flatMap(race => {
    const divergence = replayRace(race);
    return divergence ? [{ id: race.id, ...divergence }] : [];
  });
}
