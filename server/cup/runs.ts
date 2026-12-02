import { compileRoute } from '../../src/core/route';
import { LocalRace } from '../../src/core/local-race';
import type { CompiledRoute, DrawSample, TrackDefinition } from '../../src/core/types';
import { CUP_MAX_PRESSES, type CupPress } from '../../src/cup/protocol';

/**
 * Authoritative checking of a counted run (plan step 6.2). The server compiles the locked line itself and
 * re-simulates it with the Hop/Thrust ticks it received; the time it computes is the run's time (a time a
 * client claims is ignored). The simulation is deterministic, so an honest run gets exactly the time its
 * player saw. Work is split into small slices so live duel rooms keep their 60 Hz steps on a 0.1-CPU host.
 */
/** Race-clock limit for a counted run (as for duel rooms): beyond it the run did not finish. */
export const RUN_TIME_LIMIT_SECONDS = 15 * 60;
const SLICE_TICKS = 120;

export function readLine(input: unknown, track: TrackDefinition): { ok: true; samples: DrawSample[]; route: CompiledRoute } | { ok: false } {
  if (!Array.isArray(input) || input.length < 4 || input.length > 16384) return { ok: false };
  const samples: DrawSample[] = [];
  for (const point of input) {
    if (!Array.isArray(point) || point.length !== 3 || !point.every(n => typeof n === 'number' && Number.isFinite(n))) return { ok: false };
    const [x, z, time] = point as number[];
    if (Math.abs(x) > 5000 || Math.abs(z) > 5000 || time < 0 || time > 3_600_000) return { ok: false };
    samples.push({ x, z, time });
  }
  const result = compileRoute(samples, track);
  return result.ok ? { ok: true, samples, route: result.route } : { ok: false };
}

/**
 * A recoverable drawing (CUP-01). It does not have to compile: the player may still be mid-lap.
 * The same bounds as a locked line, with a shorter minimum so a short stroke can be resumed.
 */
export function readDraft(input: unknown): DrawSample[] | undefined {
  if (!Array.isArray(input) || input.length < 2 || input.length > 16384) return undefined;
  const samples: DrawSample[] = [];
  for (const point of input) {
    if (!Array.isArray(point) || point.length !== 3 || !point.every(n => typeof n === 'number' && Number.isFinite(n))) return undefined;
    const [x, z, time] = point as number[];
    if (Math.abs(x) > 5000 || Math.abs(z) > 5000 || time < 0 || time > 3_600_000) return undefined;
    samples.push({ x, z, time });
  }
  return samples;
}

export function readPresses(input: unknown): CupPress[] | undefined {
  if (!Array.isArray(input) || input.length > CUP_MAX_PRESSES) return undefined;
  const presses: CupPress[] = [];
  for (const p of input) {
    const press = p as Partial<CupPress> | null;
    if (!press || !Number.isInteger(press.tick) || press.tick! < 0 || press.tick! > RUN_TIME_LIMIT_SECONDS * 60 || (press.ability !== 'hop' && press.ability !== 'thrust')) return undefined;
    // Ticks never go back; Hop and Thrust may share a tick, the same ability twice in one tick may not.
    const last = presses.at(-1);
    if (last && (press.tick! < last.tick || press.tick === last.tick && presses.some(q => q.tick === press.tick && q.ability === press.ability))) return undefined;
    presses.push({ tick: press.tick!, ability: press.ability });
  }
  return presses;
}

/** The race a counted run is: one car on its own line, presses applied at their ticks before that step. */
export function runRace(route: CompiledRoute, track: TrackDefinition, laps: number) { return new LocalRace([route], track, laps); }

/** Re-simulates a counted run; yields between slices. Resolves with the finish time in seconds, or null. */
export async function simulateRun(route: CompiledRoute, track: TrackDefinition, laps: number, presses: readonly CupPress[], yieldNow: () => Promise<void> = () => new Promise(r => setImmediate(r))) {
  const race = runRace(route, track, laps);
  let next = 0;
  while (!race.finished && race.time <= RUN_TIME_LIMIT_SECONDS) {
    for (let i = 0; i < SLICE_TICKS && !race.finished; i++) {
      while (next < presses.length && presses[next].tick === race.tick) {
        if (presses[next].ability === 'hop') race.pressHop(0); else race.pressThrust(0);
        next++;
      }
      race.step(); race.drainEvents();
    }
    await yieldNow();
  }
  return race.finished ? race.racers[0].state.finishTime : null;
}

/** How long the server waits for a run's presses before racing the locked line with what it has (ms). */
export function runDeadlineMs(track: TrackDefinition, laps: number) {
  // A slow line at 8 m/s, plus the countdown and two minutes of grace.
  return Math.round((track.length * laps / 8 + 3 + 120) * 1000);
}
