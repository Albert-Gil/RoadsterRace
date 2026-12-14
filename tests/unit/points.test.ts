import { describe, expect, it } from 'vitest';
import { CUP_POINTS, LOCAL_TOURNAMENT_POINTS, ONLINE_GP_POINTS, pointsFor } from '../../src/core/points';
import { CHAMPIONSHIP_POINTS } from '../../src/core/tournament';
import { CUP_POINTS as CUP_PROTOCOL_POINTS } from '../../src/cup/protocol';

/** B20 (owner decision Q2): one points module for local tournaments, the Weekend Cup and the online Grand Prix. */
describe('points tables (B20)', () => {
  it('tables and their users', () => {
    expect([...LOCAL_TOURNAMENT_POINTS]).toEqual([10, 6, 4, 0]);
    expect([...ONLINE_GP_POINTS]).toEqual([10, 6, 4, 3, 2, 1]);
    expect(CUP_POINTS).toBe(ONLINE_GP_POINTS);
    expect(CHAMPIONSHIP_POINTS).toBe(LOCAL_TOURNAMENT_POINTS);
    expect(CUP_PROTOCOL_POINTS).toBe(CUP_POINTS);
  });
  it('ranks past the table, DNF and invalid ranks score 0; eight seats get 10/6/4/3/2/1/0/0', () => {
    expect([1, 2, 3, 4, 5, 6, 7, 8].map(r => pointsFor(ONLINE_GP_POINTS, r))).toEqual([10, 6, 4, 3, 2, 1, 0, 0]);
    expect([null, undefined, 0, -1, 1.5].map(r => pointsFor(ONLINE_GP_POINTS, r))).toEqual([0, 0, 0, 0, 0]);
    expect(pointsFor(LOCAL_TOURNAMENT_POINTS, 4)).toBe(0);
  });
});
