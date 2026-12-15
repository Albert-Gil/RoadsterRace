import { coastalTrack } from '../src/core/track';
import { compileRoute, createPracticeSamples } from '../src/core/route';
import { LocalRace } from '../src/core/local-race';

/**
 * B33.4 (2026-12-06 contact trace): the first race in a fresh process ran the car-contact code cold at the end of the
 * starting ghost period (then five seconds, now three: tick 180). Ticks 300–304 cost 2–9 ms each instead of about 0.5 ms, and under the 0.15-CPU quota tick 301
 * took 91–97 ms of wall time. One throwaway race at boot, six cars on one line so they overlap when contacts begin,
 * runs that code before any room exists. It touches no room state and no simulation rule.
 */
export function warmContactCode(seats = 6, ticks = 360) {
  const began = performance.now();
  const route = compileRoute(createPracticeSamples(coastalTrack, 7), coastalTrack);
  if (!route.ok) return { ms: 0, contacts: 0 };
  const race = new LocalRace(Array.from({ length: seats }, () => route.route), coastalTrack, 1, 0);
  // Contact rules v2 would ghost cars that overlap when the ghost start ends; this throwaway race must resolve them.
  (race as unknown as { contacts: { ghostPairs?: Set<string> } }).contacts.ghostPairs = new Set();
  while (race.tick < ticks && !race.finished) { race.step(); race.drainEvents(); }
  return { ms: Math.round(performance.now() - began), contacts: race.contactCount };
}
