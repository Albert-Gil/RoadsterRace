import type { DrawSample, TrackDefinition } from './types';
import { distance } from './geometry';
import { drawnProgress } from './drawing-sectors';

/** A partial drawing must cover at least this share of the lap to be completed (B15; plan §13 item 3.1). */
export const MIN_PARTIAL_SHARE = 0.1;
/** Reference pace when the drawn part cannot give one (the practice line's seven-second lap). */
const REFERENCE_MS_PER_METRE = (track: TrackDefinition) => 7000 / track.length;

/**
 * Completes a drawing cut off by the deadline: the player's path is kept as drawn and only the undrawn remainder follows
 * the circuit's standard reference line (its centreline, as the practice line), at the player's own average drawing pace.
 * Returns undefined when the drawing is not usable (too short); the caller still validates and compiles the result.
 */
export function completeWithReference(partial: readonly DrawSample[], track: TrackDefinition): DrawSample[] | undefined {
  if (partial.length < 2) return;
  const covered = drawnProgress(partial, track);
  if (!(covered >= track.length * MIN_PARTIAL_SHARE)) return;
  if (covered >= track.length) return [...partial];
  const first = partial[0], last = partial.at(-1)!, drawnMs = last.time - first.time;
  const pace = drawnMs > 0 ? drawnMs / Math.max(1, covered) : REFERENCE_MS_PER_METRE(track);
  const out = [...partial];
  let previous: { x: number; z: number } = last, time = last.time;
  track.centerline.forEach((point, i) => {
    if (track.distances[i] <= covered + 2) return;
    time += distance(previous, point) * pace; out.push({ x: point.x, z: point.z, time }); previous = point;
  });
  return out;
}
