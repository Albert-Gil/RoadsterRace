import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { LocalRace } from '../../src/core/local-race';
import { createContactLog, stepRacers } from '../../src/core/stepping';
import { CONTACT_RULES } from '../../src/core/vehicle-contact';

/** Contact rules v2 (owner decision 2026-12-06, B33.4 P2): pairs overlapping when the ghost start ends stay ghosted until clear.
 *  Contact rules v3 (owner decision 2026-12-14, GAME-06): the ghost start lasts 3 s, 180 ticks at 60 Hz. */
const GHOST_TICKS = 180;
const raceOf = (cars: number) => {
  const track = findCircuit('canyon-south-rim').track, route = compileRoute(createPracticeSamples(track, 7), track);
  if (!route.ok) throw new Error('route');
  const race = new LocalRace(Array.from({ length: cars }, () => route.route), track, 1, 0);
  return { race, log: (race as unknown as { contacts: ReturnType<typeof createContactLog> }).contacts };
};
describe('ghost start duration', () => {
  it('is three seconds, 180 fixed ticks, under contact rules v3', () => {
    expect(CONTACT_RULES.version).toBe(3);
    expect(CONTACT_RULES.ghostStartSeconds).toBe(3);
    expect(Math.round(CONTACT_RULES.ghostStartSeconds * 60)).toBe(GHOST_TICKS);
  });
  it('counts down on the simulation clock, reaches zero at tick 180, is frozen while no step runs (pause) and restarts with a new race', () => {
    const { race } = raceOf(4);
    expect(race.ghostStartRemaining).toBe(3);
    while (race.tick < 90) race.step();
    const half = race.ghostStartRemaining;
    expect(half).toBeCloseTo(1.5, 9);
    // Pause stops stepping; wall-clock time never enters the window.
    expect(race.ghostStartRemaining).toBe(half);
    while (race.tick < GHOST_TICKS - 1) race.step();
    expect(race.ghostStartRemaining).toBeGreaterThan(0);
    race.step();
    expect(race.tick).toBe(GHOST_TICKS);
    expect(race.ghostStartRemaining).toBe(0);
    expect(raceOf(4).race.ghostStartRemaining).toBe(3);
  });
  it('one car has no starting ghost period', () => {
    const { race, log } = raceOf(1);
    expect(race.ghostStartRemaining).toBe(0);
    for (let t = 0; t < 240; t++) race.step();
    expect(log.ghostPairs).toBeUndefined();
  });
  it('seeds the ghost list only once contacts apply, in the step after tick 180', () => {
    const { race, log } = raceOf(6);
    while (race.tick < GHOST_TICKS) race.step();
    expect(log.ghostPairs).toBeUndefined();
    race.step();
    expect(log.ghostPairs).toBeDefined();
  });
});
describe('ghost until clear', () => {
  it('records the overlapping pairs once, never resolves them while they overlap, and forgets a pair once apart', () => {
    const track = findCircuit('canyon-south-rim').track;
    const route = compileRoute(createPracticeSamples(track, 7), track);
    if (!route.ok) throw new Error('route');
    const race = new LocalRace(Array.from({ length: 6 }, () => route.route), track, 1, 0);
    const log = (race as unknown as { contacts: ReturnType<typeof createContactLog> }).contacts;
    while (race.tick < GHOST_TICKS - 1) race.step();
    expect(log.ghostPairs).toBeUndefined();
    race.step(); race.step();
    const first = new Set(log.ghostPairs); expect(first.size).toBeGreaterThan(0);
    let previous = first.size;
    for (let t = 0; t < 300; t++) { race.step(); expect(log.ghostPairs!.size).toBeLessThanOrEqual(previous); previous = log.ghostPairs!.size; for (const p of log.ghostPairs!) expect(first.has(p)).toBe(true); }
  });
  it('a solo car never builds a ghost list', () => {
    const track = findCircuit('coastal-launch').track, route = compileRoute(createPracticeSamples(track, 7), track);
    if (!route.ok) throw new Error('route');
    const race = new LocalRace([route.route], track, 1, 0), log = createContactLog();
    for (let t = 0; t < 400; t++) stepRacers(race.racers, track, t / 60, log);
    expect(log.ghostPairs).toBeUndefined();
  });
});
