import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { describe, expect, test } from 'vitest';
import { circuits, findCircuit } from '../../src/content/circuits';
import { COMPUTER_VERSION } from '../../src/core/computer';
import { CONTACT_RULES } from '../../src/core/vehicle-contact';
import { COMPILER_VERSION, createPracticeSamples } from '../../src/core/route';
import { RULES } from '../../src/core/rules';
import type { TrackDefinition } from '../../src/core/types';
import {
  compareOutputs, compareReference, decodePositions, playRuleCase, playTournament, POSITION_EVERY_TICKS, REFERENCE_RACES_VERSION, referenceScenarios,
  RULE_CASES, ruleCaseProblems, runReference, scenarioFromRace, SIZE_LIMIT_BYTES, type ReferenceRace, type ReferenceScenario, type RuleOutcome, type TournamentRecord,
} from '../../tools/reference-races';
import { contractToTrack, type TrackContract } from '../../tools/track-contract';

// U0.3: every race in fixtures/reference/races/ replays tick by tick (stateHash 1) to the stored hashes, press log, results and
// positions, on the registered tracks and on tracks loaded from the U0.5 contract; the tournament and the championship rule
// cases replay through src/core/tournament.ts and series.ts. After a rules, compiler, contact, computer or track version
// change, run `node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/record-reference-races.mjs`
// and then `node tools/reference-manifest.mjs` (see fixtures/reference/races/README.md).
const dir = new URL('../../fixtures/reference/races/', import.meta.url);
interface Index {
  version: number; stateHash: number; versions: ReferenceRace['versions']; totalBytes: number; limitBytes: number; coverage: Record<string, number>;
  races: { id: string; file: string; bytes: number; kind: string; circuit: string; difficulty: string | null; round: number | null; ticks: number; positions: boolean }[];
  tournamentFile: string; ruleCases: string[];
}
const index = JSON.parse(readFileSync(new URL('index.json', dir), 'utf8')) as Index;
const raceOf = (file: string) => JSON.parse(gunzipSync(readFileSync(new URL(file, dir))).toString('utf8')) as ReferenceRace;
const stored = { version: 0, tournament: {} as TournamentRecord, ruleCases: [] as (typeof RULE_CASES[number]['case'] & { outcomes: RuleOutcome[] })[] };
Object.assign(stored, JSON.parse(readFileSync(new URL(index.tournamentFile, dir), 'utf8')));
const contractTrack = (id: string) => contractToTrack(JSON.parse(readFileSync(new URL(`../../fixtures/reference/tracks/${id}.json`, import.meta.url), 'utf8')) as TrackContract);
const scenarioOf = (race: ReferenceRace): ReferenceScenario => referenceScenarios().find(s => s.id === race.id)!;
// U0.11a finding 1: the replay runs from the race's own stored inputs, as a port would, and compares header and outputs.
const replayOn = (race: ReferenceRace, track: TrackDefinition) => compareReference(race, runReference(scenarioFromRace(race), track));
const sameInputs = (s: ReferenceScenario) => ({ ...s, positions: !!s.positions });
const json = <T>(value: T): T => JSON.parse(JSON.stringify(value));

describe('U0.3 reference races: index', () => {
  test('lists exactly the scenarios the recorder defines, within the size budget, at the current versions', () => {
    expect(index.version).toBe(REFERENCE_RACES_VERSION);
    expect(index.stateHash).toBe(1);
    expect(index.races.map(r => r.id)).toEqual(referenceScenarios().map(s => s.id));
    expect(index.totalBytes).toBeLessThanOrEqual(SIZE_LIMIT_BYTES);
    expect(index.limitBytes).toBe(SIZE_LIMIT_BYTES);
    expect(index.versions).toMatchObject({ rules: RULES.version, compiler: COMPILER_VERSION, contact: CONTACT_RULES.version, computer: COMPUTER_VERSION, stateHash: 1 });
    for (const entry of index.races) expect(readFileSync(new URL(entry.file, dir)).length).toBe(entry.bytes);
  });

  test('covers all ten circuits for Solo Race, every difficulty, Time Trial and a four-round tournament', () => {
    const solo = index.races.filter(r => r.kind === 'solo-race' && r.round === null);
    expect(new Set(solo.filter(r => r.difficulty === 'normal').map(r => r.circuit))).toEqual(new Set(circuits.map(c => c.id)));
    expect(new Set(solo.map(r => r.difficulty))).toEqual(new Set(['easy', 'normal', 'hard']));
    expect(index.races.filter(r => r.kind === 'time-trial').length).toBeGreaterThanOrEqual(3);
    expect(index.races.filter(r => r.round !== null)).toHaveLength(4);
    for (const key of ['contacts', 'recoveries', 'hazardCrashes', 'hops', 'thrusts', 'takeoffs', 'landings', 'splashes']) expect(index.coverage[key], key).toBeGreaterThan(0);
  });

  test('is the same file set the manifest hashes: no stray files', () => {
    const expected = new Set([...index.races.map(r => r.file), 'index.json', index.tournamentFile, 'README.md']);
    // readdir is avoided on purpose: the manifest test hashes the directory, this checks only the listed files exist.
    for (const name of expected) expect(() => readFileSync(new URL(name, dir)), name).not.toThrow();
  });
});

describe('U0.3 reference races: tick-exact replay', () => {
  for (const entry of index.races) {
    test(`${entry.id}: shape, then registered track and contract track replay bit for bit`, () => {
      const race = raceOf(entry.file);
      expect(race.id).toBe(entry.id);
      expect(race.hashes).toHaveLength((race.ticks + 1) * 16);
      expect(race.summary.finished).toBe(true);
      const seats = race.kind === 'solo-race' ? 4 : 1;
      expect(race.routes.map(r => r.seat)).toEqual(Array.from({ length: seats }, (_, i) => i));
      expect(race.routes.map(r => r.controller)).toEqual(Array.from({ length: seats }, (_, i) => i === 0 ? 'human' : 'computer'));
      // Only the human seat has scheduled presses; every other seat's presses come from the CPU controller.
      for (const press of race.presses) expect(press.source).toBe(press.seat === 0 ? 'human' : 'computer');
      if (race.kind === 'time-trial') {
        expect(race.summary.lapTimes[0]).toHaveLength(race.laps);
        expect(race.presses.every(p => p.source === 'human')).toBe(true);
      } else expect(race.summary.standings.map(s => s.rank)[0]).toBe(1);
      expect(replayOn(race, findCircuit(race.circuit).track)).toBeNull();
      expect(replayOn(race, contractTrack(race.circuit))).toBeNull();
    }, 120_000);
  }

  // Versions are checked by the replay itself: compareReference compares the stored header with the fresh run's.
  test('every stored input equals the scenario the recorder defines', () => {
    for (const entry of index.races) {
      const race = raceOf(entry.file);
      expect(sameInputs(scenarioFromRace(race)), entry.id).toEqual(sameInputs(scenarioOf(race)));
    }
  });

  test('the human line of a Solo Race is the NET corpus line of the same circuit', () => {
    for (const race of index.races.filter(r => r.kind === 'solo-race').map(r => raceOf(r.file))) {
      const corpus = JSON.parse(gunzipSync(readFileSync(new URL(`../../fixtures/net/corpus/${race.circuit}-1p-1l.json.gz`, import.meta.url))).toString('utf8')) as { lines: unknown[] };
      expect(createPracticeSamples(findCircuit(race.circuit).track, 7, false)).toEqual(corpus.lines[0]);
    }
  });

  test('position trace: four cars, a sample every two ticks, ending on the finish', () => {
    const traced = index.races.filter(r => r.positions);
    expect(traced.map(r => r.id)).toEqual(['solo-normal-coastal-launch-1l', 'solo-normal-snowy-tahoe-1l']);
    for (const entry of traced) {
      const race = raceOf(entry.file), cars = decodePositions(race.positions!);
      expect(race.positions!.every).toBe(POSITION_EVERY_TICKS);
      expect(cars).toHaveLength(4);
      const samples = Math.ceil(race.ticks / POSITION_EVERY_TICKS) + 1;
      for (const car of cars) for (const axis of [car.x, car.z, car.yaw, car.y]) expect(axis).toHaveLength(samples);
      // No car moves further than 80 m/s allows in two ticks (cm).
      for (const car of cars) for (let i = 1; i < samples; i++) expect(Math.hypot(car.x[i] - car.x[i - 1], car.z[i] - car.z[i - 1])).toBeLessThan(80 * 2 / 60 * 100);
    }
  });
});

describe('U0.3 tournament and championship rules', () => {
  test('the four recorded rounds commit through the tournament and series cores to the stored standings', () => {
    const rounds = index.races.filter(r => r.round !== null).map(r => raceOf(r.file));
    expect(json(playTournament(rounds))).toEqual(stored.tournament);
    expect(stored.tournament.afterRound).toHaveLength(4);
    // Points are 10/6/4/0 per round, so four rounds hand out 80 points between four drivers.
    const total = (stored.tournament.afterRound.at(-1)!.standings as { points: number }[]).reduce((n, r) => n + r.points, 0);
    expect(total).toBe(80);
  });

  test('the stored rule cases list every case, and the live code reproduces each outcome', () => {
    expect(index.ruleCases).toEqual(RULE_CASES.map(e => e.case.name));
    expect(stored.ruleCases.map(c => c.name)).toEqual(index.ruleCases);
    for (const entry of RULE_CASES) {
      const live = json(playRuleCase(entry.case));
      expect(live, entry.case.name).toEqual(stored.ruleCases.find(c => c.name === entry.case.name)!.outcomes);
      expect(ruleCaseProblems(entry, live), entry.case.name).toEqual([]);
    }
  });
});

describe('negative controls: a disagreement is reported', () => {
  const coastal = () => raceOf(index.races.find(r => r.id === 'tournament-solo-normal-r1-coastal-launch')!.file);

  test('a different seed changes the CPU plans', () => {
    const race = coastal(), scenario = { ...scenarioOf(race), seed: race.seed + 1 };
    expect(compareOutputs(race, runReference(scenario))).toMatch(/route digests differ|state hash differs/);
  });

  test('one flipped hash digit is found at its tick', () => {
    const race = coastal(), at = 40 * 16 + 3;
    const flipped = { ...race, hashes: race.hashes.slice(0, at) + (race.hashes[at] === '0' ? '1' : '0') + race.hashes.slice(at + 1) };
    expect(compareReference(flipped, runReference(scenarioOf(race)))).toContain('tick 40');
  });

  test('a different difficulty changes the CPU plans', () => {
    const race = coastal();
    expect(compareOutputs(race, runReference({ ...scenarioOf(race), difficulty: 'hard' }))).not.toBeNull();
  });

  test('grid rotation is recorded but changes none of these races (the CPU lanes never tie), so it is not a control', () => {
    // Rotation only orders cars whose gate anchors tie. The NET corpus records 4-seat races at rotations 1 and 2.
    for (const entry of index.races.filter(r => r.round !== null)) {
      const race = raceOf(entry.file), alternate = (race.gridRotation + 1) % 4;
      expect(compareOutputs(race, runReference({ ...scenarioOf(race), gridRotation: alternate }))).toBeNull();
    }
  }, 60_000);

  // U0.11a finding 1: a stored input that disagrees with the recorder must fail, both in the replay from the stored header
  // and in the header check against referenceScenarios(). The mutation is made to the stored race, never to the scenario.
  test('a changed stored seed fails the replay and the header check', () => {
    const race = { ...coastal(), seed: 123 };
    expect(replayOn(race, findCircuit(race.circuit).track)).toMatch(/route digests differ|state hash differs/);
    expect(sameInputs(scenarioFromRace(race))).not.toEqual(sameInputs(scenarioOf(race)));
    expect(compareReference(race, runReference(scenarioOf(race)))).toBe('header differs: seed 123 expected, 777 actual');
  });

  test('a changed stored version is reported as a header difference', () => {
    const race = coastal(), stale = { ...race, versions: { ...race.versions, rules: race.versions.rules - 1 } };
    expect(compareReference(stale, runReference(scenarioFromRace(race)))).toMatch(/^header differs: versions/);
  });

  test('a wrong hand expectation is reported by the rule checker', () => {
    const entry = RULE_CASES[0], outcomes = json(playRuleCase(entry.case));
    outcomes[0].results = { ...(outcomes[0].results as object), points: [10, 10, 6, 0] };
    expect(ruleCaseProblems(entry, outcomes)).toHaveLength(1);
  });
});
