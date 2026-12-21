/**
 * NET-02.5.3: the Solo Race corpus for the native (C#) port. Seat 0 is the human, seats 1-3 the CPU drivers
 * (computerRoute(track, difficulty, i, seed) for i = 0, 1, 2), four physical cars with contact v3 and the 3 s starting
 * ghost (Q173 A). Each tick does what tools/reference-races.ts does (Q180 A): the human presses, then stepComputers,
 * then race.step(). The CPU pace limits are internal controller state: a port must reproduce the planner and the
 * controller, and the CPU press log, the route digests and the hashes are the check.
 * Scenarios (Q179 A): every circuit at easy, normal and hard (seeds as tools/reference-races.ts), plus the four
 * tournament rounds (seed 777 + round, grid rotation round % 4). Recorder: tools/duel-audit/record-solo-u2.mjs, under
 * the Q146 twin. Test: tests/unit/net-solo-u2.test.ts. Reads the TypeScript simulation only; src/core is not changed.
 */
import { createHash } from 'node:crypto';
import { circuits, findCircuit } from '../../src/content/circuits.ts';
import { COMPUTER_VERSION, computerRoute, stepComputers } from '../../src/core/computer.ts';
import { compileRoute, createPracticeSamples } from '../../src/core/route.ts';
import { LocalRace } from '../../src/core/local-race.ts';
import type { Difficulty } from '../../src/core/session.ts';
import type { Ability, CompiledRoute, DrawSample, TrackDefinition } from '../../src/core/types.ts';
import { currentVersions, encodeSnapshot, raceSnapshot, stateHash, SNAPSHOT_EVERY_TICKS, type CorpusSnapshot, type CorpusVersions } from './net-corpus.ts';

const MAX_TICKS = 12000;
const HUMAN_DURATION = 7;
const SOLO_SEED_BASE = 20261213;
const TOURNAMENT_SEED = 777;
const TOURNAMENT_CIRCUITS = ['coastal-launch', 'golden-gate', 'santa-monica', 'san-diego-fleet'];
const DIFFICULTIES: Difficulty[] = ['easy', 'normal', 'hard'];

export interface SoloScenario { id: string; circuit: string; difficulty: Difficulty; seed: number; laps: number; gridRotation: number; round?: number }
export interface SoloPress { tick: number; seat: number; ability: Ability; source: 'human' | 'computer' }
export interface SoloSummary {
  finished: boolean; contacts: number; recoveries: number; hazardCrashes: number; hops: number; thrusts: number;
  computerPresses: number; finishTimes: (number | null)[];
}
export interface SoloRace {
  id: string; kind: 'solo-race'; versions: CorpusVersions & { computer: number }; circuit: string; difficulty: Difficulty; seed: number;
  laps: number; gridRotation: number; round?: number;
  /** The human line (seat 0): createPracticeSamples(track, 7, false). */
  line: DrawSample[];
  /** Per seat: controller and routeDigest of its compiled route (the CPU routes are regenerated from the inputs). */
  routes: { seat: number; controller: 'human' | 'computer'; digest: string }[];
  /** Every press in issue order within its tick: the human schedule, then the commands the CPU controller issued. */
  presses: SoloPress[]; ticks: number;
  /** 16 lowercase hex characters per tick: the hash before the first step (index 0), then after each step. */
  hashes: string; snapshots: CorpusSnapshot[]; summary: SoloSummary;
}

const soloSeed = (circuit: string, difficulty: Difficulty) =>
  SOLO_SEED_BASE + circuits.findIndex(c => c.id === circuit) * 10 + DIFFICULTIES.indexOf(difficulty);

export function soloScenarios(): SoloScenario[] {
  const list: SoloScenario[] = [];
  for (const { id } of circuits) for (const difficulty of DIFFICULTIES)
    list.push({ id: `solo-${difficulty}-${id}-1l`, circuit: id, difficulty, seed: soloSeed(id, difficulty), laps: 1, gridRotation: 0 });
  // main.ts: CPU plans use `seed + roundIndex`; the grid rotates by `roundIndex % players`.
  TOURNAMENT_CIRCUITS.forEach((circuit, round) => list.push({ id: `tournament-solo-normal-r${round + 1}-${circuit}`, circuit,
    difficulty: 'normal', seed: TOURNAMENT_SEED + round, laps: 1, gridRotation: round % 4, round }));
  return list;
}

/** The human seat's fixed press schedule (as tools/reference-races.ts). */
const humanPressesAt = (tick: number): Ability[] => {
  const out: Ability[] = [];
  if (tick > 0 && tick % 300 === 0) out.push('thrust');
  if (tick % 480 === 240) out.push('hop');
  return out;
};

/**
 * SHA-256 of the route header and points as little-endian binary: version, track version, length, point count, then per
 * point x, z, y, courseProgress (NaN when unset), distance, desiredSpeed, curvature and the UTF-8 sectionId with its byte
 * length (-1 when unset). Engine-neutral: a port computes it without JavaScript number formatting.
 */
export function routeDigest(route: CompiledRoute) {
  const hash = createHash('sha256');
  const number = (v: number | undefined) => { const b = Buffer.alloc(8); b.writeDoubleLE(v ?? Number.NaN); hash.update(b); };
  const text = (t: string | undefined) => {
    if (t === undefined) { number(-1); return; }
    const bytes = Buffer.from(t, 'utf8');
    number(bytes.length); hash.update(bytes);
  };
  number(route.version); number(route.trackVersion); number(route.length); number(route.points.length);
  for (const p of route.points) {
    number(p.x); number(p.z); number(p.y); number(p.courseProgress); number(p.distance); number(p.desiredSpeed); number(p.curvature);
    text(p.sectionId);
  }
  return hash.digest('hex');
}

const humanLine = (track: TrackDefinition) => createPracticeSamples(track, HUMAN_DURATION, false);

function routesFor(s: { difficulty: Difficulty; seed: number }, track: TrackDefinition, line: DrawSample[]) {
  const compiled = compileRoute(line, track);
  if (!compiled.ok) throw new Error(`human line rejected on ${track.id}: ${compiled.message}`);
  return [compiled.route, ...[0, 1, 2].map(i => computerRoute(track, s.difficulty, i, s.seed))];
}

/** Runs a Solo Race from its inputs, calling `onTick` with the hash before the first step and after every step. */
export function runSolo(s: { circuit: string; difficulty: Difficulty; seed: number; laps: number; gridRotation: number }, line: DrawSample[],
  onTick: (tick: number, hash: string, race: LocalRace) => void, maxTicks = MAX_TICKS) {
  const track = findCircuit(s.circuit).track;
  if (track.id !== s.circuit) throw new Error(`unknown circuit ${s.circuit}`);
  const routes = routesFor(s, track, line);
  const race = new LocalRace(routes, track, s.laps, s.gridRotation);
  const presses: SoloPress[] = [];
  const summary = { contacts: 0, recoveries: 0, hazardCrashes: 0, hops: 0, thrusts: 0 };
  const target = race as unknown as Record<string, unknown>;
  const original = { thrust: race.pressThrust, hop: race.pressHop };
  const logged = (ability: Ability) => (player: number) => {
    presses.push({ tick: race.tick, seat: player, ability, source: 'computer' });
    return (ability === 'hop' ? original.hop : original.thrust).call(race, player);
  };
  onTick(0, stateHash(race), race);
  while (!race.finished && race.tick < maxTicks) {
    for (const ability of humanPressesAt(race.tick)) {
      ability === 'hop' ? race.pressHop(0) : race.pressThrust(0);
      presses.push({ tick: race.tick, seat: 0, ability, source: 'human' });
    }
    target.pressThrust = logged('thrust'); target.pressHop = logged('hop');
    try { stepComputers(race, s.difficulty); } finally { delete target.pressThrust; delete target.pressHop; }
    race.step();
    for (const event of race.drainEvents()) {
      if (event.type === 'car-impact') summary.contacts++;
      else if (event.type === 'recovery') { summary.recoveries++; if ((event.penalty ?? 0) > 0) summary.hazardCrashes++; }
      else if (event.type === 'hop') summary.hops++;
      else if (event.type === 'thrust') summary.thrusts++;
    }
    onTick(race.tick, stateHash(race), race);
  }
  return { race, routes, presses, summary };
}

export function recordSolo(s: SoloScenario): SoloRace {
  const track = findCircuit(s.circuit).track;
  const line = humanLine(track);
  const hashes: string[] = [], snapshots: CorpusSnapshot[] = [];
  const { race, routes, presses, summary } = runSolo(s, line, (tick, hash, r) => {
    hashes.push(hash);
    if (tick % SNAPSHOT_EVERY_TICKS === 0) snapshots.push({ tick, state: encodeSnapshot(raceSnapshot(r)) });
  });
  if (!race.finished) throw new Error(`${s.id} did not finish within ${MAX_TICKS} ticks`);
  return { id: s.id, kind: 'solo-race', versions: { ...currentVersions(track), computer: COMPUTER_VERSION }, circuit: s.circuit,
    difficulty: s.difficulty, seed: s.seed, laps: s.laps, gridRotation: s.gridRotation, ...(s.round === undefined ? {} : { round: s.round }),
    line, routes: routes.map((route, seat) => ({ seat, controller: seat ? 'computer' : 'human', digest: routeDigest(route) })),
    presses, ticks: race.tick, hashes: hashes.join(''), snapshots,
    summary: { finished: race.finished, ...summary, computerPresses: presses.filter(p => p.source === 'computer').length,
      finishTimes: race.racers.map(r => r.state.finishTime) } };
}

/** Replays a recording from its stored inputs (header, human line). Returns null when everything matches, else the first difference. */
export function replaySolo(recorded: SoloRace) {
  const expected = (tick: number) => recorded.hashes.slice(tick * 16, tick * 16 + 16);
  let divergence: { tick: number; expected: string; actual: string } | null = null;
  const snapshots = new Map(recorded.snapshots.map(s => [s.tick, JSON.stringify(s.state)]));
  const { race, routes, presses } = runSolo(recorded, recorded.line, (tick, hash, r) => {
    if (divergence) return;
    if (hash !== expected(tick)) divergence = { tick, expected: expected(tick), actual: hash };
    else if (snapshots.has(tick) && JSON.stringify(encodeSnapshot(raceSnapshot(r))) !== snapshots.get(tick))
      divergence = { tick, expected: 'stored snapshot', actual: 'different snapshot' };
  }, recorded.ticks);
  if (divergence) return divergence;
  if (race.tick !== recorded.ticks) return { tick: race.tick, expected: `${recorded.ticks} ticks`, actual: `${race.tick} ticks` };
  const digests = routes.map(routeDigest), stored = recorded.routes.map(r => r.digest);
  if (JSON.stringify(digests) !== JSON.stringify(stored)) return { tick: -1, expected: stored.join(','), actual: digests.join(',') };
  if (JSON.stringify(presses) !== JSON.stringify(recorded.presses)) return { tick: -1, expected: 'stored presses', actual: 'different presses' };
  return null;
}
