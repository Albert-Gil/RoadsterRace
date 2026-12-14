import { compileRoute } from '../core/route';
import { completeWithReference } from '../core/partial-line';
import type { DrawSample, TrackDefinition } from '../core/types';

/**
 * What a Speed Cup drawing becomes when its clock reaches zero (CUP-02).
 * A usable partial keeps the player's path and fills the rest with the circuit's reference line, then has to compile.
 * Anything shorter or unusable is kept as a draft and does not become a counted run.
 */
export type CupDrawingExpiry = { kind: 'race'; samples: DrawSample[] } | { kind: 'keep' };

export function cupDrawingAtExpiry(samples: readonly DrawSample[], track: TrackDefinition): CupDrawingExpiry {
  const completed = completeWithReference(samples, track);
  if (!completed) return { kind: 'keep' };
  const compiled = compileRoute(completed, track);
  return compiled.ok ? { kind: 'race', samples: completed } : { kind: 'keep' };
}
