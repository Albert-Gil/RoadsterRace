import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { RULES } from '../../src/core/rules';
import { RaceSimulation, type RacerCheckpoint } from '../../src/core/simulation';
import { createContactLog, stepRacers } from '../../src/core/stepping';
import { CONTACT_CHECKPOINT_SECONDS, OWN_CHECKPOINT_FRAMES, OwnPredictor, ownCheckpointDue, predictedCarView, rivalBody } from '../../src/duels/own-predictor';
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
  it('starts the rendered Hop effect with the predicted lift before the room confirms it', () => {
    const checkpoint = checkpointAt(90);
    const predictor = new OwnPredictor(route, track, 1, 1);
    expect(predictor.accept({ round: 1, tick: 90, checkpoint })).toBe(true);
    expect(predictor.press('hop', 1, 90)).toBe(true);
    const pose = predictor.pose(92, 1500);
    expect(pose?.y).toBeGreaterThan(checkpoint.state.elevation);
    expect(checkpoint.state.flightOrigin).toBeNull();
    const view = predictedCarView(checkpoint.state, predictor.state);
    expect(view).toMatchObject({ movement: 'airborne', flightOrigin: 'hop', hopCount: 1 });
    expect(view.time - view.flightStartedAt).toBeCloseTo(2 * RULES.dt);
    expect(view.recoveryCount).toBe(checkpoint.state.recoveryCount);
  });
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

describe('GAME-06.1 owner checkpoints after a contact', () => {
  it('come every third frame, and with every frame for a quarter second after a contact', () => {
    const { car } = pair(), contactTick = 600;
    const due = (tick: number) => { car.state.time = tick * RULES.dt; return ownCheckpointDue(tick, car.checkpoint()); };
    const frames = Array.from({ length: 20 }, (_, i) => contactTick + (i + 1) * 3);
    const ordinary = frames.filter(tick => tick % (3 * OWN_CHECKPOINT_FRAMES) === 0);
    expect(frames.filter(due)).toEqual(ordinary);
    car.markContact(contactTick * RULES.dt); // also fails if the simulation's own contact window changes
    const window = contactTick + CONTACT_CHECKPOINT_SECONDS / RULES.dt;
    expect(frames.filter(due)).toEqual(frames.filter(tick => tick < window - 1e-6 || ordinary.includes(tick)));
    expect(frames.filter(tick => tick < window - 1e-6).length).toBe(4);
  });
});

describe('SYNC-01.7 predicted contact with the nearest drawn rival', () => {
  const checkpointAt = (tick: number) => { const p = pair(); run(p, 0, tick); return { p, checkpoint: JSON.parse(JSON.stringify(p.car.checkpoint())) as RacerCheckpoint }; };
  /** Where the car would be at `tick` with no rival. */
  const freeAt = (tick: number) => { const p = pair(); run(p, 0, tick); return { ...p.car.state.position, heading: p.car.state.heading, elevation: p.car.state.elevation }; };
  const parked = (at: { x: number; z: number; heading: number; elevation: number }) => rivalBody({ speed: 0, movement: 'grounded' }, { x: at.x, z: at.z, y: at.elevation, heading: at.heading });

  it('bumps a rival parked on its line instead of driving through it, and the room still wins', () => {
    const base = 400, wall = freeAt(base + 40);
    const predictor = new OwnPredictor(route, track, 1, 1);
    predictor.accept({ round: 1, tick: base, ...checkpointAt(base) });
    predictor.contactRival(parked(wall), base + 60);
    predictor.pose(base + 60, 0);
    expect(predictor.contacts).toBeGreaterThan(0);
    // It stopped short of where it would have been: never more than half a car width into the rival.
    expect(Math.hypot(predictor.state.position.x - wall.x, predictor.state.position.z - wall.z)).toBeGreaterThan(track.carWidth / 2);
    const free = freeAt(base + 60);
    expect(Math.hypot(predictor.state.position.x - free.x, predictor.state.position.z - free.z)).toBeGreaterThan(1);
    // The room disagrees (no rival there): its checkpoint replaces the prediction once the rival is gone.
    predictor.contactRival(undefined, base + 66);
    predictor.accept({ round: 1, tick: base + 60, ...checkpointAt(base + 60) });
    predictor.pose(base + 60, 1000);
    expect(predictor.state.position).toEqual(checkpointAt(base + 60).p.car.state.position);
    expect(predictor.disabled).toBe(false);
  });

  it('keeps the ghost start: no contact before 3 s, and a rival overlapping when contacts begin stays ghosted until apart', () => {
    const early = new OwnPredictor(route, track, 1, 1);
    early.accept({ round: 1, tick: 100, ...checkpointAt(100) });
    early.contactRival(parked(freeAt(130)), 140);
    early.pose(140, 0);
    expect(early.contacts).toBe(0);
    const start = 180 - 2, overlapping = freeAt(180);
    const ghost = new OwnPredictor(route, track, 1, 1);
    ghost.accept({ round: 1, tick: start, ...checkpointAt(start) });
    ghost.contactRival(parked(overlapping), 182);
    ghost.pose(182, 0);
    expect(ghost.contacts).toBe(0);
  });

  it('does not give up on prediction while contacts explain the disagreement', () => {
    // The room never saw this rival, so every checkpoint after the bump disagrees with the prediction by metres.
    const base = 400, wall = freeAt(base + 20);
    const predictor = new OwnPredictor(route, track, 1, 1);
    predictor.accept({ round: 1, tick: base, ...checkpointAt(base) });
    for (let k = 0; k <= 10; k++) {
      predictor.contactRival(parked(wall), base + 30 + k * 3);
      predictor.pose(base + 30 + k * 3, k * 50);
      predictor.accept({ round: 1, tick: base + 24 + k * 3, ...checkpointAt(base + 24 + k * 3) });
    }
    expect(predictor.contacts).toBeGreaterThan(0);
    expect(predictor.disabled).toBe(false);
  });

  it('gives a drawn rival its drawn direction at the room speed', () => {
    const body = rivalBody({ speed: 20 }, { x: 3, z: 4, y: 0, heading: 0 }, { x: 0, z: 0 });
    expect(body.velocity.x).toBeCloseTo(12, 9); expect(body.velocity.z).toBeCloseTo(16, 9);
    expect(rivalBody({ speed: 10 }, { x: 0, z: 0, y: 0, heading: 0 }).velocity).toEqual({ x: 10, z: -0 });
  });
});
