import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { RULES } from '../../src/core/rules';
import { RaceSimulation, type RacerCheckpoint } from '../../src/core/simulation';
import { createContactLog, stepRacers } from '../../src/core/stepping';
import { OwnPredictor } from '../../src/duels/own-predictor';
import { runParity, SCENARIOS } from '../../tools/duel-audit/own-car-parity.ts';

const track = findCircuit('coastal-launch').track;
const compiled = compileRoute(createPracticeSamples(track, 7), track);
if (!compiled.ok) throw new Error(compiled.message);
const route = compiled.route;

/** The owner's car beside a finished stand-in: the multi-car rules without contacts (as the predictor steps it). */
function pair() {
  const car = new RaceSimulation(route, track, 1), standIn = new RaceSimulation(route, track, 1);
  standIn.state.finished = true;
  return { car, racers: [car, standIn], log: createContactLog() };
}
const presses = new Map([[240, 'hop'], [480, 'thrust'], [720, 'hop'], [1500, 'thrust']] as const);
function run(from: ReturnType<typeof pair>, start: number, end: number) {
  for (let k = start + 1; k <= end && !from.car.state.finished; k++) {
    const p = presses.get(k as 240); if (p) p === 'hop' ? from.car.pressHop() : from.car.pressThrust();
    stepRacers(from.racers, track, (k - 1) * RULES.dt, from.log); from.car.drainEvents();
  }
}

describe('SYNC-01.2 owner checkpoint', () => {
  it('restores bit-exactly after a JSON round trip mid-flight, mid-corner and under Thrust, through the finish', () => {
    const reference = pair(); run(reference, 0, 20_000);
    expect(reference.car.state.finished).toBe(true);
    for (const at of [250, 300, 500, 760]) {
      const original = pair(); run(original, 0, at);
      if (at === 250) expect(original.car.state.movement).toBe('airborne');
      const wire = JSON.parse(JSON.stringify(original.car.checkpoint())) as RacerCheckpoint;
      const resumed = pair(); resumed.car.restore(wire); run(resumed, at, 20_000);
      expect(resumed.car.state).toEqual(reference.car.state);
    }
  });
  it('stays small enough to send with each frame', () => {
    const p = pair(); run(p, 0, 600);
    expect(JSON.stringify(p.car.checkpoint()).length).toBeLessThan(1500); // about 1.2 KB as JSON
  });
});

describe('SYNC-01.3–01.5 owner prediction', () => {
  const checkpointAt = (tick: number) => { const p = pair(); run(p, 0, tick); return JSON.parse(JSON.stringify(p.car.checkpoint())) as RacerCheckpoint; };
  it('ignores other rounds, older checkpoints and duplicate presses; drops a press the room refused', () => {
    const predictor = new OwnPredictor(route, track, 1, 2);
    expect(predictor.accept({ round: 1, tick: 30, checkpoint: checkpointAt(30) })).toBe(false);
    expect(predictor.accept({ round: 2, tick: 30, checkpoint: checkpointAt(30) })).toBe(true);
    expect(predictor.accept({ round: 2, tick: 27, checkpoint: checkpointAt(27) })).toBe(false);
    expect(predictor.press('hop', 1, 33)).toBe(true);
    expect(predictor.press('hop', 1, 34)).toBe(false);
    predictor.pose(40, 0); expect(predictor.state.hopCount).toBe(1); // predicted at once
    predictor.confirm(1, false, 34); predictor.pose(40, 16);
    expect(predictor.state.hopCount).toBe(0); // the room refused it: the replay drops it
    expect(predictor.usable(30 + 151)).toBe(false);
  });
  it('a Hop starts on the next predicted step and replays once at the tick the room applied it', () => {
    const predictor = new OwnPredictor(route, track, 1, 1);
    predictor.accept({ round: 1, tick: 234, checkpoint: checkpointAt(234) });
    predictor.press('hop', 7, 239);
    predictor.pose(245, 0);
    expect(predictor.state.hopCount).toBe(1);
    // The room applied it at 240 as predicted: the next checkpoint contains it and the replay adds no second Hop.
    predictor.confirm(7, true, 240);
    const room = pair(); run(room, 0, 243);
    predictor.accept({ round: 1, tick: 243, checkpoint: JSON.parse(JSON.stringify(room.car.checkpoint())) });
    predictor.pose(250, 33);
    expect(predictor.state.hopCount).toBe(1);
    const truth = pair(); run(truth, 0, 250);
    expect(predictor.state.position).toEqual(truth.car.state.position);
  });
  it('SYNC-01.6: a predicted Hop sounds once, replays stay silent, and the room\'s copy is skipped once', () => {
    const predictor = new OwnPredictor(route, track, 1, 1);
    predictor.accept({ round: 1, tick: 234, checkpoint: checkpointAt(234) });
    predictor.press('hop', 3, 239);
    predictor.pose(244, 0);
    expect(predictor.takeCues()).toEqual(['hop']);
    predictor.accept({ round: 1, tick: 237, checkpoint: checkpointAt(237) });
    predictor.pose(246, 16);
    expect(predictor.takeCues()).toEqual([]);
    expect(predictor.heardFromRoom('hop')).toBe(true);
    expect(predictor.heardFromRoom('hop')).toBe(false);
    expect(predictor.heardFromRoom('thrust')).toBe(false);
  });
  it('the drawing clock never runs backwards when a new round-trip measurement shrinks the lead (CI run #325)', () => {
    const predictor = new OwnPredictor(route, track, 1, 1);
    let now = 0, last = predictor.target(100, now);
    for (const desired of [102, 104, 84, 86, 88, 90, 150, 151]) {
      now += 1000 / 60;
      const t = predictor.target(desired, now);
      expect(t).toBeGreaterThan(last);
      if (desired === 84) expect(t - last).toBeCloseTo(0.5, 6); // slows to half speed instead of jumping back 20 ticks
      last = t;
    }
    expect(last).toBeCloseTo(151, 6); // a jump of more than 30 ticks forward is taken at once
  });
  it('matched replay: driver response within one frame of local, no reversals, travel p95 within 5 cm at 0–250 ms', () => {
    for (const [scenario, options] of SCENARIOS.filter(([s]) => s.name.startsWith('predict-'))) {
      const r = runParity(scenario, options);
      expect(r.reversals).toBe(0);
      expect(r.travelErrorM.p95).toBeLessThanOrEqual(0.05);
      for (const press of r.responsesMs) expect(press.private!).toBeLessThanOrEqual(press.local! + 1000 / 60 + 1e-6);
    }
  });
});
