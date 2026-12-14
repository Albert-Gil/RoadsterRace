import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples, sampleRoute } from '../../src/core/route';
import { lineProgress, ownCarAhead, routeDistanceNear, OFF_LINE_BLEND_M, OFF_LINE_WORLD_M, OWN_AHEAD_CAP_MS } from '../../src/duels/own-car';
import { RemoteCarDisplay } from '../../src/duels/car-pose';
import { FramePlayback } from '../../src/duels/playback';
import type { CarView, RaceFrame } from '../../src/duels/protocol';

const track = findCircuit('coastal-launch').track, compiled = compileRoute(createPracticeSamples(track, 7), track);
if (!compiled.ok) throw new Error(compiled.message);
const route = compiled.route;
const car = (distance: number, extra: Partial<CarView> = {}): CarView => {
  const p = sampleRoute(route, distance);
  return { position: { x: p.x, z: p.z }, elevation: 0, heading: p.heading, speed: 30, verticalVelocity: 0, time: 5, lap: 1, finished: false, finishTime: null,
    thrustUntil: -1, flightStartedAt: -1, recoveringUntil: -1, recoveryWaiting: false, recoveryCount: 0, movement: 'grounded', flightOrigin: null,
    surface: 'asphalt', sandAmount: 0, drifting: false, steeringRate: 0, acceleration: 0, slipAngle: 0, hopCount: 0, ...extra } as CarView;
};

describe('your own car drawn closer to the present', () => {
  it('moves along your own line by speed x time, capped at 200 ms', () => {
    const start = car(200), d0 = routeDistanceNear(route, start.position);
    expect(d0).toBeCloseTo(200, 0);
    const pose = ownCarAhead(route, start, 100)!;
    expect(routeDistanceNear(route, pose)).toBeCloseTo(203, 0);
    const capped = ownCarAhead(route, start, 1000)!;
    expect(routeDistanceNear(route, capped)).toBeCloseTo(200 + 30 * OWN_AHEAD_CAP_MS / 1000, 0);
  });
  it('never extrapolates in flight, during recovery, after the finish or with no lead', () => {
    expect(ownCarAhead(route, car(200, { movement: 'airborne' }), 100)).toBeNull();
    expect(ownCarAhead(route, car(200, { recoveringUntil: 6 }), 100)).toBeNull();
    expect(ownCarAhead(route, car(200, { recoveryWaiting: true }), 100)).toBeNull();
    expect(ownCarAhead(route, car(200, { finished: true }), 100)).toBeNull();
    expect(ownCarAhead(route, car(200), 0)).toBeNull();
  });
  it('leads the newest frame by the time a press sent now needs to reach the room', () => {
    const playback = new FramePlayback(), frame = (tick: number) => ({ round: 1, tick, countdown: 0, cars: [], order: [], events: [] }) as unknown as RaceFrame;
    // Frames arrive 80 ms after the server sent them; the newest is tick 60 (1 s).
    playback.push(frame(57), 1000 + 950 + 80); playback.push(frame(60), 1000 + 1000 + 80);
    // Reserve 100 ms of the 200 ms horizon for aging between packets.
    expect(playback.aheadOf(playback.latest!, 2130, 80)).toBeCloseTo(150, 0);
    expect(playback.aheadOf(playback.latest!, 2130)).toBeCloseTo(50, 0);
  });
});

import { OwnCarDisplay, lipDistances} from '../../src/duels/own-car';

describe('your own car near Fleet jumps', () => {
  const fleet = findCircuit('san-diego-fleet').track;
  const lines = [false, 'support-a-lane', 'support-b-lane'] as const;
  const routeOf = (lane: false | string) => { const r = compileRoute(createPracticeSamples(fleet, 7, lane), fleet); if (!r.ok) throw new Error(r.message); return r.route; };
  const carOn = (r: typeof route, distance: number, extra: Partial<CarView> = {}): CarView => {
    const p = sampleRoute(r, distance);
    return { ...car(0), position: { x: p.x, z: p.z }, heading: p.heading, speed: 30, ...extra } as CarView;
  };
  it('finds the car on its own section of the line, never a neighbouring deck', () => {
    for (const lane of lines) {
      const r = routeOf(lane);
      for (let d = 5; d < r.length - 5; d += 3) {
        const p = sampleRoute(r, d);
        expect(Math.abs(routeDistanceNear(r, p, d - 4) - d)).toBeLessThan(1.5);
      }
    }
  });
  it('stops the lead at every takeoff lip until the room confirms the flight', () => {
    for (const lane of lines) {
      const r = routeOf(lane), lips = lipDistances(r, fleet);
      expect(lips.length).toBeGreaterThan(0);
      for (const lip of lips) {
        const before = carOn(r, lip - 3);
        const pose = ownCarAhead(r, before, 200, undefined, lip - 3, lips)!;
        expect(routeDistanceNear(r, pose, lip - 3)).toBeLessThanOrEqual(lip + 0.01);
      }
    }
  });
  it('hands over to the authoritative flight and never steps backwards', () => {
    const r = routeOf('support-a-lane'), lip = lipDistances(r, fleet)[0], display = new OwnCarDisplay(r, fleet);
    let last = -Infinity;
    for (let t = 0; t <= 30; t++) {
      const d = lip - 12 + t * 0.5, airborne = d > lip;
      const c = carOn(r, d, airborne ? { movement: 'airborne', elevation: 26 } : {});
      const buffered = (() => { const p = sampleRoute(r, d - 3); return { x: p.x, z: p.z, y: 24, heading: p.heading }; })();
      const pose = display.update(t * 16.7, c, 200, buffered);
      const at = routeDistanceNear(r, pose, d);
      expect(at).toBeGreaterThanOrEqual(last - 1e-6);
      if (!airborne) expect(at).toBeLessThanOrEqual(lip + 0.01);
      last = at;
    }
    // Long after takeoff the drawn car is the room's own flight pose.
    const flying = carOn(r, lip + 10, { movement: 'airborne', elevation: 27 });
    const pose = display.update(5000, flying, 200, undefined);
    expect(pose.y).toBe(27);
    expect(Math.hypot(pose.x - flying.position.x, pose.z - flying.position.z)).toBeLessThan(0.01);
  });
});

describe('your own car after a landing', () => {
  it('blends the first grounded pose into the full lead', () => {
    const display = new OwnCarDisplay(route, track);
    let now = 0;
    for (let d = 100; d < 110; d += 2, now += 67) display.update(now, car(d), 200, undefined);
    for (let d = 110; d < 130; d += 2, now += 67) display.update(now, car(d, { movement: 'airborne', elevation: 2 }), 200, undefined);
    const initial = display.update(now, car(130), 200, undefined);
    expect(routeDistanceNear(route, initial, 130)).toBeGreaterThan(128);
    expect(routeDistanceNear(route, initial, 130)).toBeLessThan(135);
    for (let i = 1; i <= 30; i++) {
      const pose = display.update(now + i * 16, car(130 + i * 0.48), 200, undefined);
      if (i === 30) expect(routeDistanceNear(route, pose, 150)).toBeCloseTo(150.4, 0);
    }
    expect(display.state).toMatchObject({ mode: 'lead', catchingUp: false });
  });
});

describe('your own car when the lead shrinks', () => {
  it('slows to meet a lead that fell behind it instead of stopping, and stays close to the room', () => {
    const display = new OwnCarDisplay(route, track);
    let d = 100, last = -Infinity, now = 0, worst = 0;
    // 30 m/s; the lead is 200 ms, then drops to 0 for a moment (a shorter round trip), then returns.
    for (let i = 0; i < 90; i++, now += 1000 / 15) {
      d += 30 / 15;
      const lead = i >= 30 && i < 34 ? 1 : 200;
      const pose = display.update(now, car(d), lead, undefined);
      const at = routeDistanceNear(route, pose, d);
      expect(at).toBeGreaterThanOrEqual(last - 1e-6);
      if (i > 30 && i < 40) expect(at - last, `frame ${i}`).toBeGreaterThan(0.2);
      worst = Math.max(worst, Math.abs(at - (d + 30 * Math.min(lead, OWN_AHEAD_CAP_MS) / 1000)));
      last = at;
    }
    // Never further from its target than the lead that disappeared (6 m at 30 m/s).
    expect(worst).toBeLessThanOrEqual(6.1);
  });
  it('eases a predicted distance the room has not reached instead of surging', () => {
    const display = new OwnCarDisplay(route, track);
    let now = 0;
    const before = routeDistanceNear(route, display.update(now, car(100), 16, undefined), 100);
    const eased = routeDistanceNear(route, display.update(now += 16, car(100.5), 200, undefined), before);
    // A 200 ms lead at 30 m/s is 6 m. The room is still at 100.5 m, so the draw must not jump there.
    expect(eased).toBeGreaterThan(before);
    expect(eased).toBeLessThan(before + 2);
    expect(eased).toBeLessThan(104);
    let last = eased;
    for (let i = 1; i <= 24; i++) {
      now += 16;
      const pose = display.update(now, car(100.5 + i * 30 * 0.016), 200, undefined);
      const here = routeDistanceNear(route, pose, last);
      expect(here, `frame ${i}`).toBeGreaterThanOrEqual(last - 1e-6);
      expect(here - last, `frame ${i}`).toBeLessThan(30 * 0.016 + 1.5);
      last = here;
    }
    expect(last).toBeGreaterThan(100.5 + 24 * 30 * 0.016 + 2);
    expect(display.state).toMatchObject({ mode: 'lead', catchingUp: false });
  });
  it('gradually settles onto the authoritative pose after a stop', () => {
    const display = new OwnCarDisplay(route, track);
    display.update(0, car(100), 200, undefined);
    let pose = display.update(1, car(100, { speed: 0.5 }), 200, undefined);
    expect(routeDistanceNear(route, pose, 100)).toBeGreaterThan(105);
    for (let now = 50; now <= 1000; now += 50) pose = display.update(now, car(100, { speed: 0.5 }), 200, undefined);
    expect(routeDistanceNear(route, pose, 100)).toBeCloseTo(100.1, 1);
    for (let now = 1050, d = 100; now <= 2000; now += 50) { d += 1; pose = display.update(now, car(d), 200, undefined); }
    expect(display.state.catchingUp).toBe(false);
  });
});

it('absorbs an ordinary lateral and heading correction while keeping the car moving', () => {
  const display = new OwnCarDisplay(route, track);
  const before = display.update(0, car(100), 50, undefined);
  const next = car(100.48);
  next.position.x += 3 * Math.cos(next.heading);
  next.position.z -= 3 * Math.sin(next.heading);
  // Turned 0.7 rad while still travelling along the line (a slide): since SYNC-01.1b the lead follows the direction
  // of travel, and a car truly heading 40° off its line advances more slowly along it.
  next.heading += 0.7; next.slipAngle = 0.7;
  const after = display.update(16, next, 50, undefined);
  expect(Math.hypot(after.x - before.x, after.z - before.z)).toBeLessThan(1.1);
  expect(Math.abs(after.heading - before.heading)).toBeLessThan(0.25);
  const settled = display.update(320, next, 50, undefined);
  const target = ownCarAhead(route, next, 50)!;
  expect(Math.hypot(settled.x - target.x, settled.z - target.z)).toBeLessThan(0.03);
});

it.each([175, 400])('keeps up with normal travel while closing a lead correction across %i ms frames', frameMs => {
  const display = new OwnCarDisplay(route, track);
  const travel = 30 * frameMs / 1000;
  display.update(0, car(100), 16, undefined);
  let pose = display.update(frameMs, car(100 + travel), 200, undefined);
  expect(routeDistanceNear(route, pose, 100 + travel)).toBeGreaterThan(100 + travel);
  for (let i = 2; i <= 8; i++) pose = display.update(i * frameMs, car(100 + i * travel), 200, undefined);
  const target = 100 + 8 * travel + 6;
  expect(routeDistanceNear(route, pose, target)).toBeCloseTo(target, 0);
});

it.each(['steady', 'uneven', 'step'])('measures both display paths on the same %s arrivals', profile => {
  const clock = new FramePlayback(), own = new OwnCarDisplay(route, track), rival = new RemoteCarDisplay();
  let next = 0, prevOwn = 0, prevRival = 0;
  const steps: number[][] = [[], []];
  const arrival = (k: number) => 80 + 50 * k + (profile === 'step' && k >= 20 ? 200 :
    profile === 'uneven' ? [0, 37, 0, 16][k % 4] : 0);
  for (let i = 0; i <= 180; i++) {
    const now = i * 1000 / 60;
    while (arrival(next) <= now + 1e-8) {
      clock.push({ round: 1, tick: 3 * next, countdown: 0, cars: [car(200 + 1.5 * next)], order: [], events: [] }, arrival(next));
      next++;
    }
    const frame = clock.latest;
    if (!frame) continue;
    const sample = clock.sample(now)!;
    const other = rival.update(now, sample, 0);
    const mine = own.update(now, frame.cars[0], clock.aheadOf(frame, now, 80), other);
    const a = routeDistanceNear(route, mine), b = routeDistanceNear(route, other);
    if (now >= 950 && now <= 1700) { steps[0].push(a - prevOwn); steps[1].push(b - prevRival); }
    prevOwn = a; prevRival = b;
  }
  const metrics = steps.map(row => ({ short: row.filter(step => step < 0.05).length, max: Math.max(...row) }));
  if (process.env.MOTION_BENCH) console.log(profile, JSON.stringify(metrics));
  for (const m of metrics) {
    expect(m.short).toBeLessThanOrEqual(profile === 'step' ? 9 : 0);
    expect(m.max).toBeLessThan(0.56);
  }
});

it('bounds backward settling after missed renders and still reaches the stopped position', () => {
  const display = new OwnCarDisplay(route, track);
  const moving = display.update(0, car(100), 200, undefined);
  const stop = car(100, { speed: 0.5 });
  let previous = routeDistanceNear(route, moving, 100);
  expect(previous).toBeGreaterThan(105);
  for (let now = 310; now <= 3100; now += 310) {
    const pose = display.update(now, stop, 200, undefined);
    const distance = routeDistanceNear(route, pose, previous);
    expect(previous - distance).toBeLessThan(1.1);
    previous = distance;
  }
  expect(previous).toBeCloseTo(100.1, 1);
});

describe('your own car wide of its line in a bend (CI run #313)', () => {
  // A car `lat` metres beside its line at `distance`, heading `dh` off the line.
  const wide = (distance: number, lat: number, speed: number, time: number, dh = 0) => {
    const p = sampleRoute(route, distance);
    return car(distance, { position: { x: p.x + Math.cos(p.heading) * lat, z: p.z - Math.sin(p.heading) * lat }, heading: p.heading + dh, speed, time });
  };
  const sharpest = (() => {
    let best = 0, turn = 0;
    for (let d = 0; d < route.length - 10; d += 1) {
      const t = Math.abs(Math.atan2(Math.sin(sampleRoute(route, d + 10).heading - sampleRoute(route, d).heading), Math.cos(sampleRoute(route, d + 10).heading - sampleRoute(route, d).heading)));
      if (t > turn) { turn = t; best = d; }
    }
    return best;
  })();
  it('keeps the lead beside the same point of its line, advancing at its progress along the line (SYNC-01.1b)', () => {
    for (const lat of [-1.5, 1.5]) {
      const start = wide(sharpest, lat, 40, 5), d0 = routeDistanceNear(route, start.position, sharpest);
      const lead = ownCarAhead(route, start, OWN_AHEAD_CAP_MS)!;
      // Without the turn the lead drifted 5.5 m along the line here; at car speed it overshot wide of the bend.
      const { rate } = lineProgress(route, start, d0);
      expect(Math.abs(routeDistanceNear(route, lead, d0) - (d0 + rate * OWN_AHEAD_CAP_MS / 1000))).toBeLessThan(0.1);
    }
    // Wide of the bend the car covers less of its line than its speed, inside it more.
    const progress = (lat: number) => { const c = wide(sharpest, lat, 40, 5); return lineProgress(route, c, routeDistanceNear(route, c.position, sharpest)).rate; };
    const [inside, outside] = [progress(-1.5), progress(1.5)].sort((a, b) => b - a);
    expect(inside).toBeGreaterThan(40.2); expect(outside).toBeLessThan(39.8);
  });
  it('on its line and aligned with it, a car progresses at exactly its speed; heading 40° off, at speed × cos 40°', () => {
    const straight = (() => { for (let d = 0; d < route.length; d++) if (Math.abs(sampleRoute(route, d - 3).heading - sampleRoute(route, d + 3).heading) < 1e-4) return d; return 0; })();
    expect(lineProgress(route, car(straight), straight).rate).toBeCloseTo(30, 6);
    const turned = car(straight); turned.heading += 0.7;
    expect(lineProgress(route, turned, straight).rate).toBeCloseTo(30 * Math.cos(0.7), 3);
    turned.slipAngle = 0.7; // still travelling along the line
    expect(lineProgress(route, turned, straight).rate).toBeCloseTo(30, 6);
  });
  it('far from its line, leads straight along its direction of travel, blending in without a step (SYNC-01.1c)', () => {
    for (const lat of [-6, 6]) {
      const start = wide(sharpest, lat, 40, 5, 0.3), lead = ownCarAhead(route, start, OWN_AHEAD_CAP_MS)!;
      const reach = 40 * OWN_AHEAD_CAP_MS / 1000;
      expect(Math.hypot(lead.x - (start.position.x + Math.sin(start.heading) * reach), lead.z - (start.position.z + Math.cos(start.heading) * reach))).toBeLessThan(1e-6);
      expect(lead.heading).toBeCloseTo(start.heading, 9);
    }
    // Moving the car outwards 5 cm at a time through the blend never moves its lead by more than 0.25 m.
    for (const sign of [-1, 1]) {
      let previous: { x: number; z: number } | undefined, worst = 0;
      for (let lat = OFF_LINE_BLEND_M - 0.5; lat <= OFF_LINE_WORLD_M + 0.5; lat += 0.05) {
        const lead = ownCarAhead(route, wide(sharpest, sign * lat, 40, 5, 0.3), OWN_AHEAD_CAP_MS)!;
        if (previous) worst = Math.max(worst, Math.hypot(lead.x - previous.x, lead.z - previous.z));
        previous = lead;
      }
      expect(worst).toBeLessThan(0.25);
    }
  });
  it('far from its line in the sharpest bend, the drawn car never steps back against its motion (SYNC-01.1c)', () => {
    // The car runs 10 m wide of its line, turning more gently than the line; frames every 50 ms arrive 25 ms later and
    // are drawn at 60 FPS. Before SYNC-01.1c the line-distance easing turned and slid the drawn car backwards.
    const display = new OwnCarDisplay(route, track), start = sampleRoute(route, sharpest - 15);
    let x = start.x + Math.cos(start.heading) * 10, z = start.z - Math.sin(start.heading) * 10, heading = start.heading;
    const frames: CarView[] = [];
    for (let i = 0; i < 40; i++) {
      const c = car(sharpest, { position: { x, z }, heading, speed: 12, steeringRate: 0.6, time: i * 0.05 });
      frames.push(c);
      for (let k = 0; k < 3; k++) { heading += 0.6 / 60; x += Math.sin(heading) * 12 / 60; z += Math.cos(heading) * 12 / 60; }
    }
    let previous: { x: number; z: number } | undefined, worst = 0;
    for (let now = 25; now < 40 * 50; now += 1000 / 60) {
      const i = Math.min(frames.length - 1, Math.floor((now - 25) / 50)), latest = frames[i];
      const pose = display.update(now, latest, now - i * 50, undefined);
      if (previous) {
        const motion = latest.heading, back = -((pose.x - previous.x) * Math.sin(motion) + (pose.z - previous.z) * Math.cos(motion));
        worst = Math.max(worst, back);
      }
      previous = pose;
    }
    expect(worst).toBeLessThan(0.01); // 0.067 m without SYNC-01.1c
  });
  it('never draws the car more than 0.5 m backwards along its line, through jitter, speed changes and long frames', () => {
    let seed = 1;
    const rnd = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
    let worst = 0;
    for (let trial = 0; trial < 150; trial++) {
      // Room frames every 50 ms, arriving 75 ± 20 ms later; the car slows, surges, slides wide and is sometimes knocked back.
      const frames: { sent: number; arrive: number; car: CarView }[] = [];
      let s = 50 + rnd() * 1500, v = 10 + rnd() * 25, lat = (rnd() - 0.5) * 4, dh = 0;
      for (let t = 0; t < 8000; t += 50) {
        if (rnd() < 0.03) v = Math.max(2, v * (0.3 + rnd() * 0.5));
        if (rnd() < 0.03) v = Math.min(45, v + 15);
        v = Math.max(1.5, v + (rnd() - 0.5) * 2);
        lat = Math.max(-7, Math.min(7, lat + (rnd() - 0.5) * 1.2));
        dh = Math.max(-0.7, Math.min(0.7, dh + (rnd() - 0.5) * 0.15));
        if (rnd() < 0.01) s -= rnd() * 3;
        s += v * 0.05;
        frames.push({ sent: t, arrive: t + 75 + (rnd() - 0.5) * 40, car: wide(s % route.length, lat, v, t / 1000, dh) });
      }
      const display = new OwnCarDisplay(route, track);
      let now = 1000, previous: number | undefined;
      while (now < 7800) {
        now += rnd() < 0.05 ? 300 + rnd() * 400 : 40 + rnd() * 180;
        const latest = frames.filter(f => f.arrive <= now).reduce((a, b) => (b.sent > a.sent ? b : a));
        const old = frames.filter(f => f.sent <= now - 250).at(-1) ?? frames[0];
        const pose = display.update(now, latest.car, Math.max(0, now - latest.sent + 45),
          { x: old.car.position.x, z: old.car.position.z, y: 0, heading: old.car.heading });
        const distance = routeDistanceNear(route, pose, previous);
        if (previous !== undefined) {
          let back = previous - distance;
          if (back > route.length / 2) back -= route.length; else if (back < -route.length / 2) back += route.length;
          worst = Math.max(worst, back);
        }
        previous = distance;
      }
    }
    // Before the offset turned with the line this reached 2.6 m (seed 1); the browser bound is 1.5 m.
    expect(worst).toBeLessThan(0.5);
  });
});

describe('your own car when the lead reaches zero (SYNC-01.1)', () => {
  it('stays on the lead at the newest confirmed pose, while a countdown (never on the lead) stays buffered', () => {
    const display = new OwnCarDisplay(route, track), buffered = { x: 0, z: 0, y: 0, heading: 0 };
    display.update(0, car(100, { speed: 0 }), 0, buffered);
    expect(display.state.mode).toBe('buffer');
    display.update(100, car(120), 50, buffered);
    expect(display.state.mode).toBe('lead');
    const newest = car(121.5), pose = display.update(117, newest, 0, buffered);
    expect(display.state.mode).toBe('lead');
    expect(Math.hypot(pose.x - newest.position.x, pose.z - newest.position.z)).toBeLessThan(3);
    expect(Math.hypot(pose.x - buffered.x, pose.z - buffered.z)).toBeGreaterThan(50);
  });
});
