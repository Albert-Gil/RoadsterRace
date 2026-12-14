import { expect, test } from 'vitest';
import { FramePlayback, OTHER_EXTRAPOLATE_MS } from '../../src/duels/playback';
import { RemoteCarDisplay, sampleCarPose } from '../../src/duels/car-pose';
import type { CarView, RaceFrame } from '../../src/duels/protocol';

const frame = (tick: number): RaceFrame => ({ round: 1, tick, countdown: 0, cars: [], order: [], events: [] });
const shownTick = (p: FramePlayback, now: number) => { const s = p.sample(now)!; return s.from.tick + (s.to.tick - s.from.tick) * s.alpha; };

test('countdown packets at tick zero do not age the race clock, including on rematch', () => {
  const p = new FramePlayback();
  for (const round of [1, 2]) {
    const start = round * 10_000;
    for (let tick = 0; tick < 180; tick += 3) {
      p.push({ ...frame(0), round, countdown: 180 - tick }, start + tick * 1000 / 60);
    }
    for (let tick = 0; tick <= 12; tick += 3) {
      p.push({ ...frame(tick), round }, start + 3000 + tick * 1000 / 60);
    }
    expect(shownTick(p, start + 3200)).toBeCloseTo(6, 6);
    expect(p.aheadOf(p.latest!, start + 3225, 10)).toBeCloseTo(45, 6);
  }
});

test('steady frames play back smoothly 100 ms behind the server', () => {
  const p = new FramePlayback();
  for (let k = 0; k <= 10; k++) p.push(frame(k * 3), 1000 + k * 50);
  // At arrival of tick 30 (t=1500) the display shows tick 30 - 6 (100 ms).
  expect(shownTick(p, 1500)).toBeCloseTo(24, 6);
  expect(shownTick(p, 1525)).toBeCloseTo(25.5, 6);
});
test('a late frame does not freeze the cars, and bunched frames do not jump them', () => {
  const p = new FramePlayback();
  for (let k = 0; k <= 4; k++) p.push(frame(k * 3), 1000 + k * 50);     // ticks 0..12, on time
  const before = [1200, 1230, 1260, 1290].map(t => shownTick(p, t));    // frame 15 is late
  for (let i = 1; i < before.length; i++) expect(before[i]).toBeGreaterThan(before[i - 1]);
  p.push(frame(15), 1300); p.push(frame(18), 1302);                        // arrives bunched with 18
  const after = [1300, 1330, 1360].map(t => shownTick(p, t));
  expect(after[0]).toBeGreaterThanOrEqual(before.at(-1)! - 1e-9);
  for (let i = 1; i < after.length; i++) expect(after[i] - after[i - 1]).toBeCloseTo(1.8, 6);
});
test('extrapolation stops after one 50 ms broadcast and a new round starts clean', () => {
  const p = new FramePlayback();
  for (let k = 0; k <= 4; k++) p.push(frame(k * 3), 1000 + k * 50);
  // The 100 ms buffer reaches tick 12 at t=1300. The coast is one broadcast (3 ticks), then a hold.
  expect(OTHER_EXTRAPOLATE_MS).toBe(50);
  const beforeCoast = shownTick(p, 1300);
  expect(shownTick(p, 1325)).toBeGreaterThan(beforeCoast);
  expect(shownTick(p, 1350)).toBeCloseTo(12 + 3, 6);
  expect(shownTick(p, 5000)).toBeCloseTo(12 + 3, 6);
  p.push({ ...frame(0), round: 2 }, 5000);
  expect(p.sample(5000)!.to.round).toBe(2);
});
test('a snapshot that arrives during the coast does not freeze the field', () => {
  const p = new FramePlayback();
  for (let k = 0; k <= 4; k++) p.push(frame(k * 3), 1000 + k * 50);
  const moving = shownTick(p, 1330);
  expect(moving).toBeGreaterThan(12);
  p.push(frame(15), 1340);
  const after = [1340, 1370, 1400].map(t => shownTick(p, t));
  expect(after[0]).toBeGreaterThanOrEqual(moving - 1e-9);
  for (let i = 1; i < after.length; i++) expect(after[i]).toBeGreaterThan(after[i - 1]);
});

const movingFrame = (tick: number, x = tick / 2, car: Partial<CarView> = {}): RaceFrame => ({
  ...frame(tick),
  cars: [{ position: { x, z: 0 }, elevation: 0, heading: 0, recoveryCount: 0, movement: 'grounded', ...car } as CarView],
});

test.each([30, 60, 120])('movement returns to a steady cadence after a sustained latency increase at %i FPS', fps => {
  const playback = new FramePlayback(), car = new RemoteCarDisplay();
  const interval = 1000 / fps;
  let next = 0, previous = 0;
  const settled: number[] = [];
  for (let i = 0; i <= fps * 3; i++) {
    const now = i * interval;
    const arrival = (k: number) => k * 50 + (k < 20 ? 0 : 200);
    while (arrival(next) <= now + 1e-8) {
      playback.push(movingFrame(next * 3), arrival(next));
      next++;
    }
    const pose = car.update(now, playback.sample(now)!, 0);
    if (now >= 2000) settled.push(pose.x - previous);
    previous = pose.x;
  }
  for (const step of settled) {
    expect(step).toBeGreaterThan(0.89 * 30 / fps);
    expect(step).toBeLessThan(1.11 * 30 / fps);
  }
});

test('a late braking frame reconciles the coast and recovery still snaps', () => {
  const playback = new FramePlayback(), car = new RemoteCarDisplay();
  for (let k = 0; k <= 4; k++) playback.push(movingFrame(k * 3), 1000 + k * 50);
  const before = car.update(1349, playback.sample(1349)!, 0);
  playback.push(movingFrame(15, 6), 1350);
  const after = car.update(1350, playback.sample(1350)!, 0);
  expect(before.x).toBeCloseTo(7.47);
  expect(after.x).toBeGreaterThan(7.4);
  for (let now = 1370; now <= 1700; now += 20) {
    if (now % 100 === 50) playback.push(movingFrame((now - 1100) * 0.06, 6), now);
    car.update(now, playback.sample(now)!, 0);
  }
  expect(car.update(1710, playback.sample(1710)!, 0).x).toBeCloseTo(6, 2);
  const respawn = movingFrame(90, 100, { recoveryCount: 1 });
  expect(car.update(1720, { from: movingFrame(87, 6), to: respawn, alpha: 0.5 }, 0).x).toBe(100);
});

test('confirmed flight still advances between packets', () => {
  const playback = new FramePlayback();
  let next = 0, previous = 0;
  for (let i = 0; i < 37; i++) {
    const now = i * 1000 / 60;
    while (next * 50 <= now + 1e-8) {
      playback.push(movingFrame(next * 3, next * 1.5, {
        movement: 'airborne', flightStartedAt: 0, elevation: next * 0.25, verticalVelocity: 5,
      }), next * 50);
      next++;
    }
    playback.sample(now);
    const pose = sampleCarPose(playback.sampleFlight(0)!, 0);
    if (i > 6) expect(pose.x - previous).toBeCloseTo(0.5, 6);
    previous = pose.x;
  }
});

test('extra buffer is bounded during repeated jitter and drains on a stable connection', () => {
  const clock = new FramePlayback();
  for (let k = 0; k < 80; k++) clock.push(frame(3 * k), 50 * k + (k % 2) * 38);
  expect(clock.bufferTargetMs).toBeGreaterThan(130);
  expect(clock.bufferTargetMs).toBeLessThanOrEqual(160);
  for (let k = 80; k < 240; k++) clock.push(frame(3 * k), 50 * k);
  expect(clock.bufferTargetMs).toBe(100);
});

test('a backlog drained after the first packet cannot put the estimated clock behind a confirmed tick', () => {
  const clock = new FramePlayback();
  for (let k = 0; k < 12; k++) clock.push(frame(3 * k), 1000 + k);
  expect(clock.aheadOf(clock.latest!, 1021, 40)).toBeGreaterThanOrEqual(90);
});

test.each([
  ['steady', [0]],
  ['uneven', [0, 37, 0, 16]],
  ['bunched', [0, 49, 0, 0]],
  ['delay increase', [0]],
] as const)('compares rival buffers through %s delivery', (profile, delays) => {
  const control = new FramePlayback(), trial = FramePlayback.withShortRivalBuffer();
  const cars = [new RemoteCarDisplay(), new RemoteCarDisplay()];
  const motion = cars.map(() => ({ previous: 0, nearStops: 0, hold: 0, longestHold: 0, largestStep: 0 }));
  const abilityDelay = cars.map(() => [] as number[]);
  const seen = cars.map(() => new Set<number>());
  const arrival = (k: number) => 50 * k + delays[k % delays.length] + (profile === 'delay increase' && k >= 40 ? 200 : 0);
  let next = 0;
  for (let i = 0; i <= 360; i++) {
    const now = i * 1000 / 60;
    while (arrival(next) <= now + 1e-8) {
      const hop = next >= 15 && next < 20;
      const snapshot = movingFrame(next * 3, next * 1.5, {
        movement: hop ? 'airborne' : 'grounded', flightStartedAt: hop ? 0.75 : -1,
        flightOrigin: hop ? 'hop' : null, time: next * 0.05, thrustUntil: next >= 30 ? 1.9 : -1,
      });
      control.push(snapshot, arrival(next));
      trial.push(snapshot, arrival(next));
      next++;
    }
    const normal = control.sample(now)!, same = trial.sample(now)!;
    expect(same).toEqual(normal);
    const faster = trial.sampleRivals(same);
    for (const [j, sample] of [normal, faster].entries()) {
      const pose = cars[j].update(now, sample, 0);
      const car = sample.to.cars[0];
      for (const [k, active] of [[15, car.movement === 'airborne'], [30, car.time < car.thrustUntil]] as const) {
        if (active && !seen[j].has(k)) {
          abilityDelay[j].push(now - arrival(k));
          seen[j].add(k);
        }
      }
      const stats = motion[j];
      const step = pose.x - stats.previous;
      stats.previous = pose.x;
      if (now < 400) continue;
      expect(step).toBeGreaterThanOrEqual(-1e-8);
      stats.nearStops += Number(step < 0.05);
      stats.hold = step < 1e-8 ? stats.hold + 1 : 0;
      stats.longestHold = Math.max(stats.longestHold, stats.hold);
      stats.largestStep = Math.max(stats.largestStep, step);
    }
  }
  if (process.env.MOTION_BENCH) console.log(profile, JSON.stringify({ motion, abilityDelay }));
  if (profile === 'steady') {
    expect(trial.rivalTiming().targetMs).toBe(80);
    expect(abilityDelay[1]).toHaveLength(2);
    for (const [i, delay] of abilityDelay[1].entries()) expect(abilityDelay[0][i] - delay).toBeGreaterThanOrEqual(1000 / 60 - 1e-8);
  }
  expect(motion[1].nearStops).toBeLessThanOrEqual(motion[0].nearStops);
  expect(motion[1].longestHold).toBeLessThanOrEqual(motion[0].longestHold);
  expect(motion[1].largestStep).toBeLessThanOrEqual(Math.max(0.56, motion[0].largestStep + 1e-8));
});

test('a late packet restores the standard rival target without reversing the clock', () => {
  const playback = FramePlayback.withShortRivalBuffer();
  for (let t = 0; t <= 1000; t += 10) {
    if (t % 50 === 0) playback.push(frame(t * 0.06), t);
    playback.sample(t);
  }
  expect(playback.rivalTiming().targetMs).toBe(80);
  for (let t = 1010; t <= 1190; t += 10) {
    const previous = playback.rivalTiming().tick;
    playback.sample(t);
    expect(playback.rivalTiming().tick).toBeGreaterThanOrEqual(previous);
  }
  expect(playback.rivalTiming().targetMs).toBe(100);
  playback.push({ ...frame(0), round: 2 }, 1200);
  expect(playback.rivalTiming().targetMs).toBe(100);
});
