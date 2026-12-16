/**
 * U0.3: offline reference races for the native (Unity) port. Solo Race against CPU drivers, Time Trial laps and one
 * four-round tournament, each replayed tick by tick against `stateHash` 1 (tools/duel-audit/net-corpus.ts), plus the
 * championship rule cases (src/core/tournament.ts, src/core/series.ts). Multiplayer is not recorded again: the NET
 * corpus (fixtures/net/corpus) already holds every circuit at 1, 2, 4 and 6 seats with contact ghosting.
 * Recorder: tools/record-reference-races.mjs. Test: tests/unit/reference-races.test.ts. Reads the simulation only.
 */
import { circuits, findCircuit } from '../src/content/circuits.ts';
import { compileRoute, createPracticeSamples } from '../src/core/route.ts';
import { LocalRace } from '../src/core/local-race.ts';
import { COMPUTER_VERSION, computerRoute, stepComputers } from '../src/core/computer.ts';
import { championshipStandings, createTournament, finalizeRound, type TournamentState } from '../src/core/tournament.ts';
import { createSeries, finalizeSeriesRound, seriesStandings, type SeriesFinish, type SeriesState } from '../src/core/series.ts';
import type { Difficulty } from '../src/core/session.ts';
import type { Ability, CompiledRoute, TrackDefinition } from '../src/core/types.ts';
import { currentVersions, fnv64Hex, stateHash, type CorpusVersions } from './duel-audit/net-corpus.ts';

export const REFERENCE_RACES_VERSION = 1;
export const SIZE_LIMIT_BYTES = Math.round(1.1 * 1024 * 1024); // Q60 A: stop for the owner above about 1.1 MB
/** Circuits whose normal solo race also records the four-car position trace (U1.4 Newport, U1.4.1 Tahoe). */
const TRACED_CIRCUITS = ['coastal-launch', 'snowy-tahoe'];
export const POSITION_EVERY_TICKS = 2;
const MAX_TICKS = 12000;
const HUMAN_DURATION = 7;

export type ReferenceKind = 'solo-race' | 'time-trial';
export interface ReferenceScenario {
  id: string; kind: ReferenceKind; circuit: string; difficulty: Difficulty | null; seed: number; laps: number; gridRotation: number;
  /** The human line is `createPracticeSamples(track, 7, lane ?? false)`; lane is a Hop lane id. */
  lane: string | null; positions?: boolean; /** Part of the tournament in tournament.json, with its round index. */ round?: number;
}
export type ReferenceVersions = CorpusVersions & { computer: number };
export interface ReferencePress { tick: number; seat: number; ability: Ability; source: 'human' | 'computer' }
export interface ReferenceStanding { player: number; rank: number; finishTime: number }
export interface ReferenceSummary {
  finished: boolean; finishTimes: (number | null)[]; lapTimes: number[][]; standings: ReferenceStanding[];
  contacts: number; recoveries: number; hazardCrashes: number; hops: number; thrusts: number; takeoffs: number; landings: number; splashes: number;
}
/** Per car, delta coded after the first value: x and z in cm, heading in milliradians, elevation in cm, every 2nd tick. */
export interface PositionTrace { every: number; cars: { x: number[]; z: number[]; yaw: number[]; y: number[] }[] }
export interface ReferenceRace {
  id: string; kind: ReferenceKind; versions: ReferenceVersions; circuit: string; difficulty: Difficulty | null; seed: number; laps: number;
  gridRotation: number; lane: string | null; round?: number;
  routes: { seat: number; controller: 'human' | 'computer'; digest: string }[];
  presses: ReferencePress[]; ticks: number;
  /** 16 lowercase hex characters per tick: the hash before the first step (index 0), then after each step. */
  hashes: string; summary: ReferenceSummary; positions?: PositionTrace;
}

// ---------------------------------------------------------------------------------------------------------------
// Scenarios

const SOLO_SEED_BASE = 20261213;
/** Circuits with a ramp, crest, deck or Hop lane: they also run `easy` and `hard`. */
const FEATURE_CIRCUITS = ['santa-monica', 'canyon-south-rim', 'snowy-tahoe', 'san-diego-fleet', 'capitan-yosemite'];
const TOURNAMENT_CIRCUITS = ['coastal-launch', 'golden-gate', 'santa-monica', 'san-diego-fleet'];
const TOURNAMENT_SEED = 777;
const DIFFICULTIES: Difficulty[] = ['easy', 'normal', 'hard'];

const soloSeed = (circuit: string, difficulty: Difficulty) => SOLO_SEED_BASE + circuits.findIndex(c => c.id === circuit) * 10 + DIFFICULTIES.indexOf(difficulty);

export function referenceScenarios(): ReferenceScenario[] {
  const list: ReferenceScenario[] = [];
  for (const { id } of circuits) {
    for (const difficulty of DIFFICULTIES) {
      if (difficulty !== 'normal' && !FEATURE_CIRCUITS.includes(id)) continue;
      list.push({ id: `solo-${difficulty}-${id}-1l`, kind: 'solo-race', circuit: id, difficulty, seed: soloSeed(id, difficulty), laps: 1, gridRotation: 0,
        lane: null, positions: difficulty === 'normal' && TRACED_CIRCUITS.includes(id) });
    }
  }
  const lane = findCircuit('canyon-south-rim').track.hopShortcuts?.[0]?.id ?? null;
  list.push({ id: 'time-trial-coastal-launch-3l', kind: 'time-trial', circuit: 'coastal-launch', difficulty: null, seed: 0, laps: 3, gridRotation: 0, lane: null });
  list.push({ id: 'time-trial-snowy-tahoe-2l', kind: 'time-trial', circuit: 'snowy-tahoe', difficulty: null, seed: 0, laps: 2, gridRotation: 0, lane: null });
  list.push({ id: 'time-trial-canyon-south-rim-2l-hop-lane', kind: 'time-trial', circuit: 'canyon-south-rim', difficulty: null, seed: 0, laps: 2, gridRotation: 0, lane });
  // main.ts: CPU plans use `seed + roundIndex`; the grid rotates by `roundIndex % players`.
  TOURNAMENT_CIRCUITS.forEach((circuit, round) => list.push({ id: `tournament-solo-normal-r${round + 1}-${circuit}`, kind: 'solo-race', circuit, difficulty: 'normal',
    seed: TOURNAMENT_SEED + round, laps: 1, gridRotation: round % 4, lane: null, round }));
  return list;
}

// ---------------------------------------------------------------------------------------------------------------
// Running one race

/** The human seat's fixed press schedule (the shape tools/check-legacy-handling.mjs and the NET corpus use). */
const humanPressesAt = (tick: number): Ability[] => {
  const out: Ability[] = [];
  if (tick > 0 && tick % 300 === 0) out.push('thrust');
  if (tick % 480 === 240) out.push('hop');
  return out;
};

const digestOf = (route: CompiledRoute) => fnv64Hex(new TextEncoder().encode(JSON.stringify(route.points)));
const num = (value: number) => Math.round(value) || 0; // never -0

function humanRoute(track: TrackDefinition, lane: string | null): CompiledRoute {
  const compiled = compileRoute(createPracticeSamples(track, HUMAN_DURATION, lane ?? false), track);
  if (!compiled.ok) throw new Error(`reference line rejected on ${track.id}: ${compiled.message}`);
  return compiled.route;
}

export function referenceRoutes(s: ReferenceScenario, track: TrackDefinition) {
  const list: { seat: number; controller: 'human' | 'computer'; route: CompiledRoute }[] = [{ seat: 0, controller: 'human', route: humanRoute(track, s.lane) }];
  if (s.kind === 'solo-race') for (let i = 0; i < 3; i++) list.push({ seat: i + 1, controller: 'computer', route: computerRoute(track, s.difficulty!, i, s.seed) });
  return list;
}

export function encodePositions(samples: number[][][]): PositionTrace {
  const delta = (values: number[]) => values.map((v, i) => i ? v - values[i - 1] : v);
  return { every: POSITION_EVERY_TICKS, cars: samples.map(car => ({ x: delta(car.map(s => s[0])), z: delta(car.map(s => s[1])), yaw: delta(car.map(s => s[2])), y: delta(car.map(s => s[3])) })) };
}
export function decodePositions(trace: PositionTrace) {
  const sum = (values: number[]) => { let n = 0; return values.map(v => n += v); };
  return trace.cars.map(car => ({ x: sum(car.x), z: sum(car.z), yaw: sum(car.yaw), y: sum(car.y) }));
}

/** Runs a scenario from its inputs on `track` (the registered track, or one loaded from the U0.5 contract). */
export function runReference(s: ReferenceScenario, track: TrackDefinition = findCircuit(s.circuit).track): ReferenceRace {
  const routes = referenceRoutes(s, track);
  const race = new LocalRace(routes.map(r => r.route), track, s.laps, s.gridRotation);
  const hashes = [stateHash(race)], presses: ReferencePress[] = [];
  const counts = { contacts: 0, recoveries: 0, hazardCrashes: 0, hops: 0, thrusts: 0, takeoffs: 0, landings: 0, splashes: 0 };
  const samples: number[][][] | null = s.positions ? routes.map(() => []) : null;
  const sample = () => samples?.forEach((car, i) => { const st = race.racers[i].state;
    car.push([num(st.position.x * 100), num(st.position.z * 100), num(st.heading * 1000), num(st.elevation * 100)]); });
  sample();
  while (!race.finished && race.tick < MAX_TICKS) {
    for (const ability of humanPressesAt(race.tick)) {
      ability === 'hop' ? race.pressHop(0) : race.pressThrust(0);
      presses.push({ tick: race.tick, seat: 0, ability, source: 'human' });
    }
    if (s.kind === 'solo-race') computerStep(race, s.difficulty!, presses);
    race.step();
    for (const event of race.drainEvents()) {
      if (event.type === 'car-impact') counts.contacts++;
      else if (event.type === 'recovery') { counts.recoveries++; if ((event.penalty ?? 0) > 0) counts.hazardCrashes++; }
      else if (event.type === 'hop') counts.hops++;
      else if (event.type === 'thrust') counts.thrusts++;
      else if (event.type === 'takeoff') counts.takeoffs++;
      else if (event.type === 'landing') counts.landings++;
      else if (event.type === 'splash') counts.splashes++;
    }
    hashes.push(stateHash(race));
    if (race.tick % POSITION_EVERY_TICKS === 0) sample();
  }
  if (!race.finished) throw new Error(`${s.id} did not finish within ${MAX_TICKS} ticks`);
  if (samples && race.tick % POSITION_EVERY_TICKS !== 0) sample();
  const standings = race.standings().map(({ player, rank, finishTime }) => ({ player, rank, finishTime: finishTime! }));
  const record: ReferenceRace = { id: s.id, kind: s.kind, versions: { ...currentVersions(track), computer: COMPUTER_VERSION }, circuit: s.circuit, difficulty: s.difficulty,
    seed: s.seed, laps: s.laps, gridRotation: s.gridRotation, lane: s.lane, ...(s.round === undefined ? {} : { round: s.round }),
    routes: routes.map(r => ({ seat: r.seat, controller: r.controller, digest: digestOf(r.route) })), presses, ticks: race.tick, hashes: hashes.join(''),
    summary: { finished: true, finishTimes: race.racers.map(r => r.state.finishTime), lapTimes: race.racers.map(r => [...r.state.lapTimes]), standings, ...counts } };
  if (samples) record.positions = encodePositions(samples);
  return record;
}

/** Runs the CPU controller for one tick and logs the commands it issues (its pace limits are not logged: hashes verify them). */
function computerStep(race: LocalRace, difficulty: Difficulty, presses: ReferencePress[]) {
  const target = race as unknown as Record<string, unknown>;
  const original = { thrust: race.pressThrust, hop: race.pressHop };
  const wrap = (ability: Ability) => (player: number) => {
    presses.push({ tick: race.tick, seat: player, ability, source: 'computer' });
    return (ability === 'hop' ? original.hop : original.thrust).call(race, player);
  };
  target.pressThrust = wrap('thrust'); target.pressHop = wrap('hop');
  try { stepComputers(race, difficulty); } finally { delete target.pressThrust; delete target.pressHop; }
}

/**
 * The scenario a stored race was recorded from, read from its own header (U0.11a finding 1). A port replays from these
 * stored inputs, never from a scenario looked up by ID; the test also checks every header against `referenceScenarios()`.
 */
export function scenarioFromRace(race: ReferenceRace): ReferenceScenario {
  return { id: race.id, kind: race.kind, circuit: race.circuit, difficulty: race.difficulty, seed: race.seed, laps: race.laps, gridRotation: race.gridRotation,
    lane: race.lane, positions: race.positions !== undefined, ...(race.round === undefined ? {} : { round: race.round }) };
}

const HEADER_FIELDS = ['id', 'kind', 'versions', 'circuit', 'difficulty', 'seed', 'laps', 'gridRotation', 'lane', 'round'] as const;

/** The first stored input or version field that differs between two races, or null. */
export function compareHeader(recorded: ReferenceRace, fresh: ReferenceRace): string | null {
  for (const field of HEADER_FIELDS) {
    const expected = JSON.stringify(recorded[field]), actual = JSON.stringify(fresh[field]);
    if (expected !== actual) return `header differs: ${field} ${expected} expected, ${actual} actual`;
  }
  return null;
}

/** Compares a stored race with a fresh run: the first difference in the header (inputs and versions), then the outputs, or null. */
export function compareReference(recorded: ReferenceRace, fresh: ReferenceRace): string | null {
  return compareHeader(recorded, fresh) ?? compareOutputs(recorded, fresh);
}

/** Compares only the outputs (routes, hashes, presses, summary, positions): the first difference, or null. */
export function compareOutputs(recorded: ReferenceRace, fresh: ReferenceRace): string | null {
  if (JSON.stringify(recorded.routes) !== JSON.stringify(fresh.routes)) return 'route digests differ';
  const expected = (tick: number) => recorded.hashes.slice(tick * 16, tick * 16 + 16), actual = (tick: number) => fresh.hashes.slice(tick * 16, tick * 16 + 16);
  const common = Math.min(recorded.ticks, fresh.ticks);
  for (let tick = 0; tick <= common; tick++) if (expected(tick) !== actual(tick)) return `state hash differs at tick ${tick}: ${expected(tick)} expected, ${actual(tick)} actual`;
  if (recorded.ticks !== fresh.ticks) return `${recorded.ticks} ticks expected, ${fresh.ticks} actual`;
  if (JSON.stringify(recorded.presses) !== JSON.stringify(fresh.presses)) return 'press log differs';
  if (JSON.stringify(recorded.summary) !== JSON.stringify(fresh.summary)) return 'summary differs';
  if (JSON.stringify(recorded.positions) !== JSON.stringify(fresh.positions)) return 'position trace differs';
  return null;
}

// ---------------------------------------------------------------------------------------------------------------
// Tournament and championship rules

export interface RuleStep { op: 'finalize'; round: number; circuit: number; finishes: { player: number; finishTime: number; rank: number }[] }
export interface RuleCase {
  name: string; why: string; kind: 'tournament' | 'series'; table?: 'local' | 'online';
  players: number; rounds: number; steps: RuleStep[]; /** Overrides applied to the state before the steps, for the incompatible-save case. */ rulesVersionDelta?: number;
}
export interface RuleOutcome { error?: string; results?: unknown; standings?: unknown }
const CASE_CIRCUITS = [{ circuitId: 'coastal-launch', trackVersion: 0 }, { circuitId: 'golden-gate', trackVersion: 0 }];

const fin = (player: number, finishTime: number, rank: number) => ({ player, finishTime, rank });
const step = (round: number, circuit: number, finishes: RuleStep['finishes']): RuleStep => ({ op: 'finalize', round, circuit, finishes });
const roundOne = (...times: number[]) => step(0, 0, times.map((t, player) => fin(player, t, 0)));

/**
 * Hand-written championship cases. `expected` is derived by hand here (10/6/4/0 points, ranks share hundredths ties and
 * skip the next place), and the recorder checks the live code against it before it writes anything.
 */
export const RULE_CASES: { case: RuleCase; expectedPoints?: number[][]; expectedError?: string[]; expectedRanks?: number[] }[] = [
  { case: { name: 'tie-for-first-skips-second', why: 'Two drivers inside one hundredth share rank 1 (10 each); the next driver is rank 3 (4); last is rank 4 (0).', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 60.004, 1), fin(1, 60.001, 1), fin(2, 61, 3), fin(3, 62, 4)])] }, expectedPoints: [[10, 10, 4, 0]] },
  { case: { name: 'three-way-tie-for-second', why: 'Three drivers inside one hundredth share rank 2 (6 each).', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 50, 1), fin(1, 51, 2), fin(2, 51.004, 2), fin(3, 51.002, 2)])] }, expectedPoints: [[10, 6, 6, 6]] },
  { case: { name: 'three-way-tie-for-first', why: 'Three drivers on the same time share rank 1 (10 each); the last is rank 4 (0).', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 50, 1), fin(1, 50, 1), fin(2, 50, 1), fin(3, 53, 4)])] }, expectedPoints: [[10, 10, 10, 0]] },
  { case: { name: 'equal-totals-share-the-title', why: 'Each driver wins one round, so both have 16 points and share rank 1; the others share rank 3 on 4 points.', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 60, 1), fin(1, 61, 2), fin(2, 62, 3), fin(3, 63, 4)]), step(1, 1, [fin(0, 61, 2), fin(1, 60, 1), fin(2, 63, 4), fin(3, 62, 3)])] },
    expectedPoints: [[10, 6, 4, 0], [6, 10, 0, 4]], expectedRanks: [1, 1, 3, 3] },
  { case: { name: 'round-committed-once', why: 'A committed round cannot be scored again.', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 60, 1), fin(1, 61, 2), fin(2, 62, 3), fin(3, 63, 4)]), step(0, 0, [fin(0, 60, 1), fin(1, 61, 2), fin(2, 62, 3), fin(3, 63, 4)])] }, expectedError: ['', 'This round cannot be scored.'] },
  { case: { name: 'rounds-in-schedule-order', why: 'Round 2 cannot be committed before round 1.', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(1, 1, [fin(0, 60, 1), fin(1, 61, 2), fin(2, 62, 3), fin(3, 63, 4)])] }, expectedError: ['This round cannot be scored.'] },
  { case: { name: 'wrong-circuit', why: 'A result for a different circuit than the scheduled one is refused.', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 1, [fin(0, 60, 1), fin(1, 61, 2), fin(2, 62, 3), fin(3, 63, 4)])] }, expectedError: ['This round cannot be scored.'] },
  { case: { name: 'wrong-places', why: 'Ranks must follow the finish times at displayed hundredths.', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 60, 2), fin(1, 61, 1), fin(2, 62, 3), fin(3, 63, 4)])] }, expectedError: ['Invalid finishing places.'] },
  { case: { name: 'every-driver-must-finish', why: 'A round needs one result per driver.', kind: 'tournament', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 60, 1), fin(1, 61, 2), fin(2, 62, 3)])] }, expectedError: ['Every driver must finish.'] },
  { case: { name: 'incompatible-rules-version', why: 'A save from other rules is refused, never scored.', kind: 'tournament', players: 4, rounds: 2, rulesVersionDelta: -1,
    steps: [step(0, 0, [fin(0, 60, 1), fin(1, 61, 2), fin(2, 62, 3), fin(3, 63, 4)])] }, expectedError: ['Incompatible tournament rules.'] },
  { case: { name: 'series-local-ties', why: 'The local series table scores a tie like the tournament: both share rank 1 (10 each), then rank 3 (4) and rank 4 (0).', kind: 'series', table: 'local', players: 4, rounds: 2,
    steps: [step(0, 0, [fin(0, 60.004, 1), fin(1, 60.001, 1), fin(2, 61, 3), fin(3, 62, 4)])] }, expectedPoints: [[10, 10, 4, 0]] },
  { case: { name: 'series-online-six-places', why: 'The online table pays 10/6/4/3/2/1; a tied pair shares rank 2 and both score 6, then ranks 4, 5 and 6 score 3, 2 and 1.', kind: 'series', table: 'online', players: 6, rounds: 2,
    steps: [step(0, 0, [fin(0, 70, 1), fin(1, 71, 2), fin(2, 71.004, 2), fin(3, 73, 4), fin(4, 74, 5), fin(5, 75, 6)])] }, expectedPoints: [[10, 6, 6, 3, 2, 1]] },
];

const seatId = (i: number) => 'p' + i;

/** Plays a rule case against the live code. */
export function playRuleCase(c: RuleCase): RuleOutcome[] {
  const rounds = CASE_CIRCUITS.slice(0, c.rounds);
  const outcomes: RuleOutcome[] = [];
  if (c.kind === 'tournament') {
    let state: TournamentState = createTournament(rounds, c.players, 1);
    if (c.rulesVersionDelta) state = { ...state, rulesVersion: state.rulesVersion + c.rulesVersionDelta };
    for (const s of c.steps) {
      try { state = finalizeRound(state, s.round, rounds[s.circuit], s.finishes); outcomes.push({ results: state.results.at(-1), standings: championshipStandings(state) }); }
      catch (error) { outcomes.push({ error: (error as Error).message }); }
    }
    return outcomes;
  }
  let state: SeriesState = createSeries(rounds, Array.from({ length: c.players }, (_, i) => seatId(i)), 1, c.table!);
  for (const s of c.steps) {
    const finishes: SeriesFinish[] = s.finishes.map(f => ({ seat: seatId(f.player), rank: f.rank, finishTime: f.finishTime }));
    try { state = finalizeSeriesRound(state, s.round, rounds[s.circuit], finishes); outcomes.push({ results: state.results.at(-1), standings: seriesStandings(state) }); }
    catch (error) { outcomes.push({ error: (error as Error).message }); }
  }
  return outcomes;
}

export interface TournamentRecord {
  players: number; laps: number; rounds: { circuitId: string; trackVersion: number; race: string }[];
  /** After each committed round: that round's result and the championship standings. */
  afterRound: { results: unknown; standings: unknown }[];
  series: { afterRound: { points: Record<string, number>; standings: unknown }[] };
}

/** Commits the four recorded solo rounds through the tournament and series cores. */
export function playTournament(races: ReferenceRace[]): TournamentRecord {
  const ordered = [...races].sort((a, b) => a.round! - b.round!);
  const rounds = ordered.map(r => ({ circuitId: r.circuit, trackVersion: r.versions.track.version }));
  let state = createTournament(rounds, 4, 1), series = createSeries(rounds, [0, 1, 2, 3].map(seatId), 1, 'local');
  const afterRound: TournamentRecord['afterRound'] = [], seriesAfter: TournamentRecord['series']['afterRound'] = [];
  ordered.forEach((race, round) => {
    const finishes = race.summary.standings.map(({ player, rank, finishTime }) => ({ player, rank, finishTime }));
    state = finalizeRound(state, round, rounds[round], finishes);
    afterRound.push({ results: state.results.at(-1), standings: championshipStandings(state) });
    series = finalizeSeriesRound(series, round, rounds[round], finishes.map(f => ({ seat: seatId(f.player), rank: f.rank, finishTime: f.finishTime })));
    seriesAfter.push({ points: series.results.at(-1)!.points, standings: seriesStandings(series) });
  });
  return { players: 4, laps: 1, rounds: ordered.map((r, i) => ({ ...rounds[i], race: r.id })), afterRound, series: { afterRound: seriesAfter } };
}

/** Problems between the live outcomes of a rule case and the hand-derived expectations written above (empty when they agree). */
export function ruleCaseProblems(entry: typeof RULE_CASES[number], outcomes: RuleOutcome[]): string[] {
  const problems: string[] = [], name = entry.case.name;
  outcomes.forEach((outcome, i) => {
    const wanted = entry.expectedError?.[i];
    if (wanted === undefined) { if (outcome.error) problems.push(`${name} step ${i}: unexpected error ${outcome.error}`); }
    else if (wanted === '' ? outcome.error : outcome.error !== wanted) problems.push(`${name} step ${i}: expected ${wanted === '' ? 'no error' : wanted}, got ${outcome.error ?? 'no error'}`);
    const expected = entry.expectedPoints?.[i];
    if (expected) {
      const raw = (outcome.results as { points: number[] | Record<string, number> } | undefined)?.points;
      const points = Array.isArray(raw) ? raw : Object.values(raw ?? {});
      if (JSON.stringify(points) !== JSON.stringify(expected)) problems.push(`${name} step ${i}: points ${JSON.stringify(points)}, expected ${JSON.stringify(expected)}`);
    }
  });
  if (entry.expectedRanks) {
    const rows = ((outcomes.at(-1)?.standings ?? []) as { player?: number; seat?: string; rank: number }[]).map(r => ({ id: r.player ?? Number((r.seat ?? 'p0').slice(1)), rank: r.rank }));
    const ranks = rows.sort((a, b) => a.id - b.id).map(r => r.rank);
    if (JSON.stringify(ranks) !== JSON.stringify(entry.expectedRanks)) problems.push(`${name}: ranks ${JSON.stringify(ranks)}, expected ${JSON.stringify(entry.expectedRanks)}`);
  }
  return problems;
}
