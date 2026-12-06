import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { LocalRace } from '../../src/core/local-race';
import { createContactLog, stepRacers } from '../../src/core/stepping';
import { CONTACT_RULES } from '../../src/core/vehicle-contact';

/** Contact rules v2 (owner decision 2026-12-06, B33.4 P2): pairs overlapping when the ghost start ends stay ghosted until clear. */
describe('ghost until clear', () => {
  it('records the overlapping pairs once, never resolves them while they overlap, and forgets a pair once apart', () => {
    expect(CONTACT_RULES.version).toBe(2);
    const track = findCircuit('canyon-south-rim').track;
    const route = compileRoute(createPracticeSamples(track, 7), track);
    if (!route.ok) throw new Error('route');
    const race = new LocalRace(Array.from({ length: 6 }, () => route.route), track, 1, 0);
    const log = (race as unknown as { contacts: ReturnType<typeof createContactLog> }).contacts;
    while (race.tick < 299) race.step();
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
