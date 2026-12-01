import { controllerFor, type DriverController, type SessionOptions } from '../core/session';
import { circuits } from '../content/circuits';
import { createSeries, finalizeSeriesRound, fromTournamentV1, seriesCompatible, type SeriesState } from '../core/series';
import { LOCAL_MAX_SEATS, MIN_SEATS } from '../core/seat-limits';
import type { TournamentState } from '../core/tournament';
import { cleanDriverName, finishFor, type DriverProfile } from './race-settings';
import { COMPUTER_VERSION } from '../core/computer';
import {CUPS} from '../core/progression';
import { frontierChallengeConfig } from '../core/challenges';

export interface SavedTournament { state: SeriesState; drivers: (DriverProfile & {controller?: DriverController})[]; options?: SessionOptions; computerVersion?: number;cupId?:string;cupVersion?:number; challengeId?: 'frontier-champion'; challengeEligible?: boolean }
// Keep the storage key so a valid v1 save can be upgraded in place.
export const TOURNAMENT_KEY = 'roadster-race.tournament.v1';

function readLocalSeries(source: TournamentState | SeriesState): SeriesState | null {
  if (!source || (source.version !== 1 && source.version !== 2)) return null;
  if (!Array.isArray(source.rounds) || source.rounds.length < 2 || source.rounds.length > 12 ||
      source.rounds.some(r => typeof r.circuitId !== 'string' || !Number.isInteger(r.trackVersion)) ||
      !Array.isArray(source.results) || source.results.length > source.rounds.length) return null;
  const playerCount = source.version === 1 ? source.playerCount : Array.isArray(source.seats) ? source.seats.length : 0;
  if (!Number.isInteger(playerCount) || playerCount < MIN_SEATS || playerCount > LOCAL_MAX_SEATS) return null;
  if (source.version === 1) {
    if (source.results.some(r => !Array.isArray(r.points) || !Array.isArray(r.finishes) || r.finishes.some(f =>
      !Number.isInteger(f.player) || f.rank === null))) return null;
  } else if (source.table !== 'local' || source.seats.some((seat, i) => seat !== `p${i}`) ||
             (source.identity !== undefined && typeof source.identity !== 'string')) return null;

  const series = source.version === 1 ? fromTournamentV1(source) : source;
  if (!seriesCompatible(series, id => circuits.find(c => c.id === id)?.track.version)) return null;
  let state = createSeries(series.rounds, series.seats, series.laps, 'local', series.identity);
  for (const result of series.results) {
    if (!Array.isArray(result.finishes) || result.finishes.some(f => f.rank === null && f.finishTime !== null)) return null;
    state = finalizeSeriesRound(state, result.round, state.rounds[result.round], result.finishes);
    // Legacy saves already rebuilt points from finishes. Check the canonical points of v2 saves too.
    const points = state.results[result.round].points;
    if (source.version === 2 && (!result.points || Array.isArray(result.points) ||
        Object.keys(result.points).length !== playerCount || state.seats.some(seat => result.points[seat] !== points[seat]))) return null;
  }
  return state;
}

function readTournament(value: string | null) {
  try {
    const data = JSON.parse(value ?? 'null') as (Omit<SavedTournament, 'state'> & { state: TournamentState | SeriesState }) | null;
    if (!data) return null;
    const state = readLocalSeries(data.state);
    if (!state || !Array.isArray(data.drivers) || data.drivers.length !== state.seats.length) return null;
    const options:SessionOptions=data.options??{mode:'multiplayer',difficulty:'normal',seed:1};
    if(!['solo-race','multiplayer'].includes(options.mode)||!['easy','normal','hard'].includes(options.difficulty)||!Number.isInteger(options.seed)||options.mode==='solo-race'&&state.seats.length!==4)return null;
    if(options.mode==='solo-race'&&data.computerVersion!==COMPUTER_VERSION)return null;
    const drivers = data.drivers.map((driver, i) => {
      if (driver.controller!==undefined&&driver.controller!==controllerFor(options.mode,i))throw new Error('Invalid controller');
      if (typeof driver.name !== 'string' || finishFor(driver.paint).id !== driver.paint) throw new Error('Invalid driver');
      return { name: cleanDriverName(driver.name, i), paint: driver.paint, ...(typeof driver.badge==='string'?{badge:driver.badge}:{}), controller:controllerFor(options.mode,i) };
    });
    const cup=CUPS.find(c=>c.id===data.cupId&&data.cupVersion===1&&c.rounds.length===state.rounds.length&&c.rounds.every((id,i)=>id===state.rounds[i].circuitId));
    const challenge = data.challengeId === 'frontier-champion' && typeof data.challengeEligible === 'boolean' && frontierChallengeConfig({ ...options, laps: state.laps, cupId: cup?.id, rounds: state.rounds });
    const saved: SavedTournament = { state, drivers, options, ...(options.mode==='solo-race'?{computerVersion:COMPUTER_VERSION}:{}),...(cup?{cupId:cup.id,cupVersion:1}:{}), ...(challenge ? { challengeId: 'frontier-champion' as const, challengeEligible: data.challengeEligible } : {}) };
    return { saved, migrated: data.state.version === 1 };
  } catch { return null; }
}
export function parseTournament(value: string | null): SavedTournament | null { return readTournament(value)?.saved ?? null; }
export function loadTournament(): SavedTournament | null {
  try {
    const raw = localStorage.getItem(TOURNAMENT_KEY);
    const result = readTournament(raw);
    if (result?.migrated && localStorage.getItem(TOURNAMENT_KEY) === raw) storeTournament(result.saved);
    return result?.saved ?? null;
  } catch { return null; }
}
export function storeTournament(value: SavedTournament): boolean { try { localStorage.setItem(TOURNAMENT_KEY, JSON.stringify({...value,...(value.options?.mode==='solo-race'?{computerVersion:COMPUTER_VERSION}:{})})); return true; } catch { return false; } }
export function discardTournament() { try { localStorage.removeItem(TOURNAMENT_KEY); } catch { /* In-memory session still works. */ } }

export function incompatibleTournament(){try{return !!localStorage.getItem(TOURNAMENT_KEY)&&!loadTournament();}catch{return false;}}
