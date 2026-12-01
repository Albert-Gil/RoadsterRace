import { describe, expect, test, vi } from 'vitest';
import { championshipStandings, createTournament, finalizeRound } from '../../src/core/tournament';
import { createSeries, finalizeSeriesRound, fromTournamentV1, seriesStandings } from '../../src/core/series';
import { circuits, findCircuit } from '../../src/content/circuits';
import { loadTournament, parseTournament, TOURNAMENT_KEY } from '../../src/presentation/tournament-storage';
import { defaultPreferences } from '../../src/presentation/race-settings';
import { COMPUTER_VERSION } from '../../src/core/computer';
const rounds = circuits.map(c => ({ circuitId: c.id, trackVersion: c.track.version }));
const finishes = (times: number[]) => times.map((finishTime, player) => ({ player, finishTime, rank: 1 + times.filter(t => Math.round(t * 100) < Math.round(finishTime * 100)).length }));
const seatFinishes = (times: number[]) => finishes(times).map(({ player, ...finish }) => ({ ...finish, seat: `p${player}` }));
describe('local championship', () => {
  test.each([2, 3, 4])('%i drivers score a complete four-circuit tour', count => {
    let state = createTournament(rounds, count, 6);
    for (let i = 0; i < rounds.length; i++) state = finalizeRound(state, i, rounds[i], finishes(Array.from({ length: count }, (_, p) => 30 + (p + i) % count)));
    expect(state.results).toHaveLength(rounds.length); expect(state.results[0].points).toEqual([10, 6, 4, 0].slice(0, count));
    expect(championshipStandings(state).reduce((sum, p) => sum + p.points, 0)).toBe([16, 20, 20][count - 2] * rounds.length);
  });
  test('hundredth ties share points, skip places and share champions', () => {
    let state = createTournament(rounds.slice(0, 2), 4, 1);
    state = finalizeRound(state, 0, rounds[0], finishes([30.001, 30.004, 31, 32]));
    expect(state.results[0].points).toEqual([10, 10, 4, 0]);
    state = finalizeRound(state, 1, rounds[1], finishes([30, 30, 31, 32]));
    expect(championshipStandings(state).map(r => r.rank)).toEqual([1, 1, 3, 4]);
  });
  test('custom repeated visits, minimum/maximum schedules and all lap lengths', () => {
    for (const n of [2, 12]) for (let laps = 1; laps <= 6; laps++) expect(createTournament(Array(n).fill(rounds[0]), 2, laps).rounds).toHaveLength(n);
    for (const n of [0, 1, 13]) expect(() => createTournament(Array(n).fill(rounds[0]), 2, 1)).toThrow();
    expect(() => createTournament(rounds, 1, 1)).toThrow(); expect(() => createTournament(rounds, 4, 7)).toThrow();
  });
  test('a complete round scores once and mismatched/incomplete results are rejected', () => {
    const state = createTournament(rounds, 4, 2), result = finishes([30, 31, 32, 33]);
    expect(() => finalizeRound(state, 0, rounds[1], result)).toThrow();
    expect(() => finalizeRound(state, 1, rounds[1], result)).toThrow();
    expect(() => finalizeRound(state, 0, rounds[0], result.slice(0, 3))).toThrow();
    expect(() => finalizeRound(state, 0, rounds[0], result.map(r => ({ ...r, player: 0 })))).toThrow();
    expect(() => finalizeRound(state, 0, rounds[0], result.map(r => ({ ...r, rank: 1 })))).toThrow();
    const next = finalizeRound(state, 0, rounds[0], result);
    expect(state.results).toHaveLength(0); expect(() => finalizeRound(next, 0, rounds[0], result)).toThrow();
  });
  test('saved rounds are revalidated; arbitrary points and incompatible rules are never trusted', () => {
    const saved = { state: finalizeRound(createTournament(rounds, 2, 2), 0, rounds[0], finishes([30, 31])), drivers: defaultPreferences().drivers.slice(0, 2) };
    saved.state.results[0].points[0] = 999;
    expect(parseTournament(JSON.stringify(saved))!.state.results[0].points).toEqual({ p0: 10, p1: 6 });
    expect(parseTournament(JSON.stringify({ ...saved, state: { ...saved.state, rulesVersion: 0 } }))).toBeNull();
    expect(parseTournament(JSON.stringify({ ...saved, state: { ...saved.state, rounds: [{ circuitId: 'unknown', trackVersion: 1 }] } }))).toBeNull();
    for (const value of [null, '{', '{}']) expect(parseTournament(value)).toBeNull();
  });
  test.each([2, 3, 4])('a new v2 tour with %i drivers matches v1 through the final results', count => {
    const schedule = rounds.slice(0, 2);
    let old = createTournament(schedule, count, 2);
    let current = createSeries(schedule, Array.from({ length: count }, (_, i) => `p${i}`), 2, 'local');
    const times = [[30.001, 30.004, 31, 32], [42, 41, 43, 44]];
    schedule.forEach((circuit, i) => {
      old = finalizeRound(old, i, circuit, finishes(times[i].slice(0, count)));
      current = finalizeSeriesRound(current, i, circuit, seatFinishes(times[i].slice(0, count)));
    });
    expect(current).toEqual(fromTournamentV1(old));
    expect(seriesStandings(current).map(({ seat, rank, points }) => ({ player: current.seats.indexOf(seat), rank, points }))).toEqual(championshipStandings(old));
  });
  test('loading a mid-tour v1 save upgrades the same key, preserves metadata and resumes to a shared title', () => {
    const schedule = rounds.slice(0, 2);
    const first = finalizeRound(createTournament(schedule, 2, 3), 0, schedule[0], finishes([30, 31]));
    const drivers = defaultPreferences().drivers.slice(0, 2);
    const options = { mode: 'multiplayer', difficulty: 'hard', seed: 921 };
    const storage = new Map([[TOURNAMENT_KEY, JSON.stringify({ state: first, drivers, options })]]);
    const setItem = vi.fn((key: string, value: string) => { storage.set(key, value); });
    vi.stubGlobal('localStorage', { getItem: (key: string) => storage.get(key) ?? null, setItem });
    try {
      const saved = loadTournament()!;
      expect(saved).toMatchObject({ state: fromTournamentV1(first), drivers, options });
      expect(JSON.parse(storage.get(TOURNAMENT_KEY)!).state).toEqual(saved.state);
      expect(loadTournament()).toEqual(saved);
      expect(setItem).toHaveBeenCalledTimes(1);
      const continued = finalizeSeriesRound(saved.state, 1, schedule[1], seatFinishes([43, 40]));
      expect(continued).toEqual(fromTournamentV1(finalizeRound(first, 1, schedule[1], finishes([43, 40]))));
      expect(seriesStandings(continued).map(({ rank }) => rank)).toEqual([1, 1]);
    } finally { vi.unstubAllGlobals(); }
  });
  test('unknown versions and corrupt v2 data never load as a local tournament', () => {
    const schedule = rounds.slice(0, 2);
    const state = finalizeSeriesRound(createSeries(schedule, ['p0', 'p1'], 1, 'local'), 0, schedule[0], seatFinishes([30, 31]));
    const drivers = defaultPreferences().drivers.slice(0, 2);
    expect(parseTournament(JSON.stringify({ state, drivers }))?.state).toEqual(state);
    const [round] = state.results;
    for (const corrupt of [
      { version: 3 }, { table: 'online' }, { seats: ['p1', 'p0'] },
      { rounds: [{ circuitId: 'unknown' }, schedule[1]] },
      { results: [{ ...round, round: 1 }] }, { results: [{ ...round, points: { p0: 999, p1: 6 } }] },
      { results: [{ ...round, finishes: [round.finishes[0], round.finishes[0]] }] },
    ]) expect(parseTournament(JSON.stringify({ state: { ...state, ...corrupt }, drivers }))).toBeNull();
  });
  test('Launchsite aliases preserve old preferences and Golden Gate has a distinct map and length', () => {
    expect(findCircuit('launchsite').id).toBe('orbital-launchyard'); expect(findCircuit('launchsite').track.name).toBe('Launchsite');
    expect(findCircuit('newport').id).toBe('coastal-launch'); expect(findCircuit('newport').track.name).toBe('Newport Island');
    expect(findCircuit('newport-island').id).toBe('coastal-launch');
    const track = findCircuit('golden-gate').track;
    expect(track.name).toBe('Golden Gate'); expect(track.length).toBeGreaterThan(430); expect(track.length).toBeLessThan(520);
  });
  test('solo save retains CPU controllers, difficulty and seed and rejects contradictory controllers',()=>{
    const drivers=defaultPreferences().drivers.map((d,i)=>({...d,controller:i===0?'human':'computer'}));
    const saved={state:createTournament(rounds,4,3),drivers,options:{mode:'solo-race',difficulty:'hard',seed:103},computerVersion:COMPUTER_VERSION};
    const restored=parseTournament(JSON.stringify(saved));expect(restored?.options).toEqual(saved.options);expect(restored?.drivers).toEqual(drivers);
    expect(parseTournament(JSON.stringify({...saved,drivers:drivers.map(d=>({...d,controller:'computer'}))}))).toBeNull();
    expect(parseTournament(JSON.stringify({...saved,options:{...saved.options,seed:NaN}}))).toBeNull();
    expect(parseTournament(JSON.stringify({...saved,computerVersion:COMPUTER_VERSION-1}))).toBeNull();
    expect(parseTournament(JSON.stringify({...saved,computerVersion:undefined}))).toBeNull();
  });
});
