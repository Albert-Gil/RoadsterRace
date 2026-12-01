/**
 * Points tables in one place (plan §5 module table, backlog B20; owner decision Q2).
 * - Local tournaments (2–4 drivers): 10/6/4/0.
 * - Weekend Cup and online Grand Prix (any room size): 10/6/4/3/2/1, then 0.
 */
export const LOCAL_TOURNAMENT_POINTS = [10, 6, 4, 0] as const;
export const POSITION_POINTS = [10, 6, 4, 3, 2, 1] as const;
export const ONLINE_GP_POINTS = POSITION_POINTS;
export const CUP_POINTS = POSITION_POINTS;
/** Points for a 1-based rank; no rank (DNF, withdrawn, sat out) or a rank past the table scores 0. */
export function pointsFor(table: readonly number[], rank: number | null | undefined) {
  return rank && Number.isInteger(rank) && rank >= 1 ? table[rank - 1] ?? 0 : 0;
}
