import { describe, expect, it } from 'vitest';
import { ARCH_MAX_SEATS, LOCAL_MAX_SEATS, MIN_SEATS, ONLINE_MAX_SEATS, gridRow, serverMaxSeats } from '../../src/core/seat-limits';
import { LocalRace } from '../../src/core/local-race';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { findCircuit } from '../../src/content/circuits';
import { themes } from '../../src/presentation/themes';
import { MAX_SEATS } from '../../src/duels/screen';
import { offeredMaxSeats } from '../../src/duels/protocol';

/** B06 (plan §13 item 1.2): one place for seat limits; the simulation and palettes reach eight cars, offers stay at four. */
describe('seat limits (B06)', () => {
  it('limits are ordered and the online screen uses the offered limit', () => {
    expect([MIN_SEATS, LOCAL_MAX_SEATS, ONLINE_MAX_SEATS, ARCH_MAX_SEATS]).toEqual([2, 4, 4, 8]);
    expect(MAX_SEATS).toBe(ONLINE_MAX_SEATS);
    expect([undefined, '', 'x', '3', '5', '6', '8', '5.5'].map(f => serverMaxSeats(f, false))).toEqual([4, 4, 4, 4, 5, 6, 6, 4]); // DUEL_MAX_SEATS
    expect(serverMaxSeats('8', true)).toBe(8); // DUEL_ALLOW_EIGHT_SEATS=1 (harness only)
    expect(offeredMaxSeats({ maxSeats: 6, maxSeatsByCircuit: { 'coastal-launch': 6, lax: 4, bad: 9, worse: '6' } })).toEqual({ 'coastal-launch': 6, lax: 4 }); // /health (B11/B12)
    expect([offeredMaxSeats(null), offeredMaxSeats({ maxSeats: 6 })]).toEqual([{}, {}]);
  });
  it('every theme has eight distinct player colours', () => {
    for (const theme of Object.values(themes)) {
      expect(theme.players).toHaveLength(ARCH_MAX_SEATS);
      expect(new Set(theme.players.map(c => c.toLowerCase())).size).toBe(ARCH_MAX_SEATS);
      // New identities stay clear of the pace line's colours (review 2026-11-30 B06, finding 3).
      const rgb = (hex: string) => [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16));
      for (const colour of theme.players.slice(4)) for (const pace of [theme.pace.slow, theme.pace.medium, theme.pace.fast])
        expect(Math.hypot(...rgb(colour).map((v, i) => v - rgb(pace)[i])), `${theme.id} ${colour} vs ${pace}`).toBeGreaterThan(60);
    }
  });
  it(`LocalRace takes 1 to ${ARCH_MAX_SEATS} cars and refuses more`, () => {
    const track = findCircuit('coastal-launch').track, compiled = compileRoute(createPracticeSamples(track), track);
    if (!compiled.ok) throw Error(compiled.message);
    const routes = (n: number) => Array.from({ length: n }, () => compiled.route);
    expect(new LocalRace(routes(ARCH_MAX_SEATS), track, 1).racers).toHaveLength(ARCH_MAX_SEATS);
    expect(() => new LocalRace(routes(ARCH_MAX_SEATS + 1), track, 1)).toThrow(`one to ${ARCH_MAX_SEATS} players`);
  });
  it('gridRow: one row up to four; five to eight split 4 + rest, the back row rotating each round', () => {
    expect([0, 1, 2, 3].map(p => gridRow(p, 4, 3))).toEqual([1, 1, 1, 1]);
    expect([0, 1, 2, 3, 4].map(p => gridRow(p, 5, 0))).toEqual([1, 1, 1, 1, 2]);
    expect([0, 1, 2, 3, 4, 5, 6, 7].map(p => gridRow(p, 8, 2))).toEqual([1, 1, 2, 2, 2, 2, 1, 1]);
  });
});
