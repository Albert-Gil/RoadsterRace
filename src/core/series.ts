import { RULES } from './simulation';
import { CONTACT_RULES } from './vehicle-contact';
import { validateLapCount } from './race-options';
import { COMPILER_VERSION } from './route';
import { LOCAL_TOURNAMENT_POINTS, ONLINE_GP_POINTS, pointsFor } from './points';
import type { TournamentRound, TournamentState } from './tournament';

/**
 * Tournament core v2 (plan §13 item 5.2, backlog B21): a series keyed by seat ids, 2–8 seats, with DNF/withdrawn/sat-out
 * finishes, for the online Grand Prix (B22) and, later, local tournaments. Local v1 saves migrate losslessly
 * (`fromTournamentV1`). Pure: no rooms, no storage.
 */
export type PointsTable = 'local' | 'online';
export interface SeriesFinish { seat: string; rank: number | null; finishTime: number | null }
export interface SeriesRound { round: number; finishes: SeriesFinish[]; points: Record<string, number> }
export interface SeriesState {
  version: 2; rulesVersion: number; compilerVersion: number; /** Contact rules version. Saves from before v2 have none and continue under the current rules (owner choice, 2026-12-06: keep progress). */ contactRules?: number; seats: string[]; laps: number; table: PointsTable;
  rounds: TournamentRound[]; results: SeriesRound[];
  /** Carried through migration unchanged (e.g. a challenge or cup id the caller ties to the series). */
  identity?: string;
}
const tableOf = (t: PointsTable) => t === 'local' ? LOCAL_TOURNAMENT_POINTS : ONLINE_GP_POINTS;

export function createSeries(rounds: TournamentRound[], seats: string[], laps: number, table: PointsTable, identity?: string): SeriesState {
  if (new Set(seats).size !== seats.length || seats.length < 2 || seats.length > 8) throw new Error('A series needs two to eight distinct seats.');
  if (rounds.length < 1 || rounds.length > 12) throw new Error('Choose one to twelve races.');
  validateLapCount(laps);
  return { version: 2, rulesVersion: RULES.version, compilerVersion: COMPILER_VERSION, contactRules: CONTACT_RULES.version, seats: [...seats], laps, table, rounds: rounds.map(r => ({ ...r })), results: [], ...(identity ? { identity } : {}) };
}

/** Commits round `round` once, in order: every seat exactly once; ranks follow finish times at displayed hundredths. */
export function finalizeSeriesRound(state: SeriesState, round: number, circuit: TournamentRound, finishes: SeriesFinish[]): SeriesState {
  const expected = state.rounds[round];
  if (round !== state.results.length || !expected || expected.circuitId !== circuit.circuitId || expected.trackVersion !== circuit.trackVersion) throw new Error('This round cannot be scored.');
  if (finishes.length !== state.seats.length || new Set(finishes.map(f => f.seat)).size !== finishes.length || finishes.some(f => !state.seats.includes(f.seat))) throw new Error('Every seat needs one result.');
  if (finishes.some(f => f.rank !== null && !(Number.isFinite(f.finishTime) && f.finishTime! > 0))) throw new Error('Invalid finish time.');
  const finished = finishes.filter(f => f.rank !== null).sort((a, b) => Math.round(a.finishTime! * 100) - Math.round(b.finishTime! * 100));
  let rank = 1;
  finished.forEach((f, i) => { if (i && Math.round(f.finishTime! * 100) !== Math.round(finished[i - 1].finishTime! * 100)) rank = i + 1; if (f.rank !== rank || !Number.isFinite(f.finishTime)) throw new Error('Invalid finish order.'); });
  const points = Object.fromEntries(finishes.map(f => [f.seat, pointsFor(tableOf(state.table), f.rank)]));
  return { ...state, results: [...state.results, { round, finishes: finishes.map(f => ({ ...f, finishTime: f.rank === null ? null : f.finishTime })), points }] };
}

/** Standings. Local: points only, equal points share a rank (as v1 `championshipStandings`). Online: points, then rounds
 *  finished, then total time over finished rounds; equal on all three share a rank. */
export function seriesStandings(state: SeriesState) {
  const rows = state.seats.map((seat, order) => {
    const mine = state.results.map(r => r.finishes.find(f => f.seat === seat)!).filter(f => f.rank !== null);
    return { seat, order, points: state.results.reduce((n, r) => n + (r.points[seat] ?? 0), 0), finished: mine.length, time: Math.round(mine.reduce((t, f) => t + f.finishTime!, 0) * 100), rank: 0 };
  });
  const local = state.table === 'local';
  const key = (r: typeof rows[number]) => local ? [-r.points, 0, 0] : [-r.points, -r.finished, r.time];
  rows.sort((a, b) => { const x = key(a), y = key(b); return x[0] - y[0] || x[1] - y[1] || x[2] - y[2] || a.order - b.order; });
  rows.forEach((r, i) => { const p = rows[i - 1]; r.rank = p && p.points === r.points && (local || (p.finished === r.finished && p.time === r.time)) ? p.rank : i + 1; });
  return rows.map(({ seat, points, finished, rank }) => ({ seat, points, finished, rank }));
}

/** Migrates a local v1 tournament: players become seats `p0`…, local points, results and ties unchanged. */
export function fromTournamentV1(v1: TournamentState, identity?: string): SeriesState {
  const seats = Array.from({ length: v1.playerCount }, (_, i) => 'p' + i);
  return { version: 2, rulesVersion: v1.rulesVersion, compilerVersion: v1.compilerVersion, contactRules: CONTACT_RULES.version, seats, laps: v1.laps, table: 'local', rounds: v1.rounds.map(r => ({ ...r })),
    results: v1.results.map(r => ({ round: r.round, finishes: r.finishes.map(f => ({ seat: 'p' + f.player, rank: f.rank, finishTime: f.finishTime })), points: Object.fromEntries(r.points.map((p, i) => ['p' + i, p])) })),
    ...(identity ? { identity } : {}) };
}

/** A series can continue only under the same rules and compiler, with every scheduled circuit at its saved version. */
export function seriesCompatible(state: SeriesState, trackVersion: (circuitId: string) => number | undefined) {
  return state.rulesVersion === RULES.version && state.compilerVersion === COMPILER_VERSION && (state.contactRules ?? CONTACT_RULES.version) === CONTACT_RULES.version && state.rounds.every(r => trackVersion(r.circuitId) === r.trackVersion);
}
