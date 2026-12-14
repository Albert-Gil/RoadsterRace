/**
 * Speed Cup (plan phase 6; player-facing name from CUP-03, previously Weekend Cup): a group races three
 * circuits before a deadline, one counted run per circuit. Shared by the room server's HTTP API
 * (server/cup/*) and the game. Separate from the duel protocol.
 *
 * Scoring: per circuit, places by time (equal times share the place; no counted finish, no place) give
 * 10/6/4/3/2/1 points, then 0. Standings: total points, then fewer circuits without a finish, then the
 * lower total time.
 */
export const CUP_PROTOCOL = 1;
export { CUP_POINTS } from '../core/points';
import { CUP_POINTS, pointsFor } from '../core/points';
export const CUP_CIRCUITS = 3;
export const CUP_DEADLINE_DAYS = [1, 3, 7] as const;
export const CUP_MAX_LAPS = 3;
export const CUP_MAX_PLAYERS = 16;
/** Cups are deleted this long after their deadline. */
export const CUP_RETENTION_MS = 30 * 24 * 3600_000;
/** A counted run's presses: at most this many, ticks in order (Hop and Thrust may share a tick). */
export const CUP_MAX_PRESSES = 400;
/** Seconds of countdown before a counted run's race clock starts (as in local races). */
export const CUP_COUNTDOWN_SECONDS = 3;
/** Drawing time a creator can set for every circuit (CUP-02). The default is 30 seconds. */
export const CUP_DRAW_SECONDS = [15, 30, 60] as const;
export const CUP_DEFAULT_DRAW_SECONDS = 30;

export type CupAbility = 'hop' | 'thrust';
export interface CupPress { tick: number; ability: CupAbility }
export interface CupPlayerView { id: string; name: string; paint: string }
/** One counted run as everyone sees it (never the line). `time` is null for a run that did not finish. */
export interface CupRunView { player: string; circuit: string; status: 'running' | 'done'; time: number | null }
export interface CupStanding { player: string; points: number; finished: number; totalTime: number; perCircuit: Record<string, { place: number | null; points: number; time: number | null }> }
export interface CupView {
  protocol: number;
  id: string;
  name: string;
  circuits: string[];
  laps: number;
  deadline: number;
  created: number;
  /** Versions the cup was created with; runs need the same (a newer game or server version closes it to new runs). */
  versions: { physics: number; compiler: number; tracks: Record<string, number> };
  /** Drawing limit for every circuit, in seconds (CUP-02). Older cups omit it; treat that as the default. */
  drawSeconds?: number;
  /**
   * This device's recoverable drawings (CUP-01). Present only when the view was loaded with that device's
   * token. Circuit ids only: lines stay off the public view and a draft is not a counted run.
   */
  myDrafts?: { circuit: string }[];
  players: CupPlayerView[];
  runs: CupRunView[];
  standings: CupStanding[];
  /** True once the deadline has passed: final results. */
  closed: boolean;
}

export type CupErrorReason = 'cup-not-found' | 'cup-closed' | 'cup-full' | 'cup-version' | 'cup-invalid' | 'run-exists' | 'run-not-found'
  | 'run-not-yours' | 'run-invalid' | 'line-invalid' | 'not-joined' | 'watch-locked' | 'too-many-requests' | 'storage-unavailable';
export const CUP_ERROR_TEXT: Record<CupErrorReason, string> = {
  'cup-not-found': 'This cup does not exist or has expired.',
  'cup-closed': 'This cup has finished. The results are final.',
  'cup-full': 'This cup is full.',
  'cup-version': 'This cup was made with another version of the game, so new runs cannot count. The results stay visible.',
  'cup-invalid': 'Choose a name, three different circuits, 1–3 laps, a deadline and a drawing time.',
  'run-exists': 'You already have a counted run on this circuit.',
  'run-not-found': 'That run was not found.',
  'run-not-yours': 'That run belongs to another driver.',
  'run-invalid': 'This run could not be read.',
  'line-invalid': 'This line cannot be raced. Please redraw.',
  'not-joined': 'Join the cup first.',
  'watch-locked': 'Race your own counted run on this circuit first.',
  'too-many-requests': 'Too many requests. Wait a minute, then try again.',
  'storage-unavailable': 'The cup server is unavailable right now. Try again shortly.',
};

/** Competition places for one circuit: equal times share a place (1, 1, 3); no finish, no place. */
export function circuitPlaces(times: readonly { player: string; time: number | null }[]) {
  const finished = times.filter((t): t is { player: string; time: number } => t.time !== null).sort((a, b) => a.time - b.time);
  const places = new Map<string, { place: number | null; points: number }>();
  finished.forEach((t, i) => {
    const place = i > 0 && sameTime(t.time, finished[i - 1].time) ? places.get(finished[i - 1].player)!.place! : i + 1;
    places.set(t.player, { place, points: pointsFor(CUP_POINTS, place) });
  });
  for (const t of times) if (t.time === null) places.set(t.player, { place: null, points: 0 });
  return places;
}
/** Times are finish times from a 60 Hz simulation; equal to the millisecond means the same tick. */
const sameTime = (a: number, b: number) => Math.round(a * 1000) === Math.round(b * 1000);

export function cupStandings(players: readonly string[], circuits: readonly string[], runs: readonly { player: string; circuit: string; time: number | null; status?: string }[]): CupStanding[] {
  const done = runs.filter(r => r.status === undefined || r.status === 'done');
  const table = new Map<string, CupStanding>(players.map(p => [p, { player: p, points: 0, finished: 0, totalTime: 0, perCircuit: {} }]));
  for (const circuit of circuits) {
    const here = done.filter(r => r.circuit === circuit && table.has(r.player));
    const places = circuitPlaces(here);
    for (const r of here) {
      const row = table.get(r.player)!, place = places.get(r.player)!;
      row.perCircuit[circuit] = { place: place.place, points: place.points, time: r.time };
      row.points += place.points;
      if (r.time !== null) { row.finished++; row.totalTime += r.time; }
    }
  }
  return [...table.values()].sort((a, b) => b.points - a.points || b.finished - a.finished || a.totalTime - b.totalTime || players.indexOf(a.player) - players.indexOf(b.player));
}
