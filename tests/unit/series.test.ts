import { describe, expect, it } from 'vitest';
import { createSeries, finalizeSeriesRound, fromTournamentV1, seriesCompatible, seriesStandings } from '../../src/core/series';
import { championshipStandings, createTournament, finalizeRound } from '../../src/core/tournament';
import { RULES } from '../../src/core/simulation';
import { COMPILER_VERSION } from '../../src/core/route';

/** B21 (plan 5.2): seat-keyed series core with v1 migration fixtures, ties, DNF and invalidation. */
const rounds = [{ circuitId: 'coastal-launch', trackVersion: 8 }, { circuitId: 'golden-gate', trackVersion: 8 }];
describe('series core v2 (B21)', () => {
  it('a v1 local save migrates with identical points and standings, and keeps its identity', () => {
    let v1 = createTournament(rounds, 3, 2);
    v1 = finalizeRound(v1, 0, rounds[0], [{ player: 0, rank: 2, finishTime: 41.2 }, { player: 1, rank: 1, finishTime: 40.1 }, { player: 2, rank: 3, finishTime: 44 }]);
    v1 = finalizeRound(v1, 1, rounds[1], [{ player: 0, rank: 1, finishTime: 50 }, { player: 1, rank: 1, finishTime: 50.004 }, { player: 2, rank: 3, finishTime: 52 }]); // a tie at hundredths
    const v2 = fromTournamentV1(JSON.parse(JSON.stringify(v1)), 'frontier-champion');
    expect(v2).toMatchObject({ version: 2, seats: ['p0', 'p1', 'p2'], table: 'local', identity: 'frontier-champion' });
    expect(v2.results[1].points).toEqual({ p0: 10, p1: 10, p2: 4 });
    expect(seriesStandings(v2).map(r => [r.seat, r.points, r.rank])).toEqual(championshipStandings(v1).map(r => ['p' + r.player, r.points, r.rank]));
  });
  it('online table for eight seats, DNF scores 0 and counts against rounds finished; full ties share a rank', () => {
    const seats = ['a', 'b', 'c', 'd', 'e', 'f', 'g', 'h'];
    let s = createSeries([rounds[0]], seats, 1, 'online');
    s = finalizeSeriesRound(s, 0, rounds[0], seats.map((seat, i) => i < 7 ? { seat, rank: i + 1, finishTime: 40 + i } : { seat, rank: null, finishTime: null }));
    expect(Object.values(s.results[0].points)).toEqual([10, 6, 4, 3, 2, 1, 0, 0]);
    expect(seriesStandings(s).slice(-2).map(r => [r.seat, r.finished, r.rank])).toEqual([['g', 1, 7], ['h', 0, 8]]);
    let tie = createSeries([rounds[0]], ['x', 'y'], 1, 'online');
    tie = finalizeSeriesRound(tie, 0, rounds[0], [{ seat: 'x', rank: 1, finishTime: 40.001 }, { seat: 'y', rank: 1, finishTime: 40.004 }]);
    expect(seriesStandings(tie).map(r => r.rank)).toEqual([1, 1]);
  });
  it('local standings rank by points only: drivers trading wins share the title despite different total times', () => {
    let s = createSeries(rounds, ['p0', 'p1'], 1, 'local');
    s = finalizeSeriesRound(s, 0, rounds[0], [{ seat: 'p0', rank: 1, finishTime: 50 }, { seat: 'p1', rank: 2, finishTime: 51 }]);
    s = finalizeSeriesRound(s, 1, rounds[1], [{ seat: 'p0', rank: 2, finishTime: 50 }, { seat: 'p1', rank: 1, finishTime: 41 }]);
    expect(seriesStandings(s).map(r => [r.seat, r.points, r.rank])).toEqual([['p0', 16, 1], ['p1', 16, 1]]);
  });
  it('validates laps and finish times, and stores unranked results with no time', () => {
    expect(() => createSeries(rounds, ['a', 'b'], 0, 'online')).toThrow('laps');
    expect(() => createSeries(rounds, ['a', 'b'], 1.5, 'online')).toThrow('laps');
    const s = createSeries(rounds, ['a', 'b'], 1, 'online');
    for (const bad of [0, -1, NaN, Infinity, null]) expect(() => finalizeSeriesRound(s, 0, rounds[0], [{ seat: 'a', rank: 1, finishTime: bad }, { seat: 'b', rank: null, finishTime: null }])).toThrow('Invalid finish time');
    const done = finalizeSeriesRound(s, 0, rounds[0], [{ seat: 'a', rank: 1, finishTime: 40 }, { seat: 'b', rank: null, finishTime: 12.3 }]);
    expect(done.results[0].finishes[1]).toEqual({ seat: 'b', rank: null, finishTime: null });
  });
  it('rejects bad rounds and finish orders', () => {
    const s = createSeries(rounds, ['a', 'b'], 1, 'online');
    expect(() => finalizeSeriesRound(s, 1, rounds[1], [{ seat: 'a', rank: 1, finishTime: 1 }, { seat: 'b', rank: 2, finishTime: 2 }])).toThrow('cannot be scored');
    expect(() => finalizeSeriesRound(s, 0, rounds[0], [{ seat: 'a', rank: 2, finishTime: 1 }, { seat: 'b', rank: 1, finishTime: 2 }])).toThrow('Invalid finish order');
    expect(() => finalizeSeriesRound(s, 0, rounds[0], [{ seat: 'a', rank: 1, finishTime: 1 }])).toThrow('Every seat');
    expect(() => createSeries(rounds, ['a', 'a'], 1, 'online')).toThrow();
  });
  it('invalidates on rules, compiler or circuit version changes', () => {
    const s = createSeries(rounds, ['a', 'b'], 1, 'online'), versions = (id: string) => rounds.find(r => r.circuitId === id)?.trackVersion;
    expect(seriesCompatible(s, versions)).toBe(true);
    expect(seriesCompatible({ ...s, rulesVersion: RULES.version - 1 }, versions)).toBe(false);
    expect(seriesCompatible({ ...s, compilerVersion: COMPILER_VERSION - 1 }, versions)).toBe(false);
    expect(seriesCompatible(s, id => (versions(id) ?? 0) + 1)).toBe(false);
  });
});
