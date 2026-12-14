import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { RaceSimulation } from '../../src/core/simulation';
import { createContactLog, stepRacersUsing, type BroadPhase, type ContactCounters } from '../../src/core/stepping';
import { RULES } from '../../src/core/rules';
import { gridPose } from '../../src/core/local-race';
import { CONTACT_RULES, sweptContact, vehicleContact, type ContactBody } from '../../src/core/vehicle-contact';
import type { TrackDefinition } from '../../src/core/types';

/**
 * Plan §9 O6; review docs/reviews/2026-11-30-codex-b05-centre-line-o6.md (next step). The box broad phase must leave the
 * all-pairs solver's results untouched (the sweep-and-prune candidate passed the same suite before it was dropped): ordered accepted pairs, per-tick poses and velocities, laps, progress, finish
 * order, incidents, and the full ordered impact/scrape streams with their cooldown maps.
 */
const counters = (): ContactCounters => ({ occupancyTests: 0, eligiblePairs: 0, broadRejects: 0, sweptTests: 0, narrowTests: 0, accepted: 0, acceptedPairs: [] });

function setup(circuit: string, n: number, start: 'pack' | 'spread') {
  const track = findCircuit(circuit).track;
  const racers = Array.from({ length: n }, (_, seat) => {
    const compiled = compileRoute(createPracticeSamples(track, start === 'pack' ? undefined : 7 + seat * 0.75), track);
    if (!compiled.ok) throw Error(compiled.message);
    const racer = new RaceSimulation(compiled.route, track, 1);
    const pose = gridPose(track, 0, ((seat % 4) - 1.5) * (track.carWidth + 0.45), Math.floor(seat / 4));
    racer.state.position = { x: pose.x, z: pose.z }; racer.state.heading = pose.heading; racer.gridPending = true;
    return racer;
  });
  return { track, racers };
}

/** Runs one scenario and returns everything a broad phase could disturb. */
function trace(mode: BroadPhase, make: () => { track: TrackDefinition; racers: RaceSimulation[] }, ticks: number, t0 = 0, perTick?: (racers: RaceSimulation[], tick: number) => void) {
  const { track, racers } = make(), log = createContactLog(), c = counters(), frames: string[] = [];
  // Fixtures that start after the ghost start begin with no ghosted pairs (contact rules v2 seeds them only at the end of it).
  if (t0 >= CONTACT_RULES.ghostStartSeconds) log.ghostPairs = new Set();
  for (let tick = 0; tick < ticks && !racers.every(r => r.state.finished); tick++) {
    perTick?.(racers, tick);
    // Hop and thrust presses give airborne bodies, height gaps and ramps their share of contacts.
    racers.forEach((r, i) => { if ((tick + i * 37) % 211 === 0) r.pressHop(); if ((tick + i * 53) % 307 === 0) r.pressThrust(); });
    stepRacersUsing(mode, racers, track, t0 + tick * RULES.dt, log, c);
    frames.push(JSON.stringify(racers.map(r => r.state)));
  }
  return { frames, events: JSON.stringify(log.events), impacts: [...log.lastImpact], scrapes: [...log.lastScrape], count: log.count, accepted: c.acceptedPairs, counters: c,
    finish: racers.map(r => r.state.finishTime) };
}

function expectSame(make: () => { track: TrackDefinition; racers: RaceSimulation[] }, ticks: number, t0 = 0, perTick?: (racers: RaceSimulation[], tick: number) => void) {
  const reference = trace('all-pairs', make, ticks, t0, perTick);
  for (const mode of ['boxes'] as const) {
    const candidate = trace(mode, make, ticks, t0, perTick);
    expect(candidate.accepted).toEqual(reference.accepted);
    expect(candidate.events).toBe(reference.events);
    expect(candidate.impacts).toEqual(reference.impacts);
    expect(candidate.scrapes).toEqual(reference.scrapes);
    expect(candidate.count).toBe(reference.count);
    expect(candidate.finish).toEqual(reference.finish);
    expect(candidate.frames.length).toBe(reference.frames.length);
    candidate.frames.forEach((f, i) => { if (f !== reference.frames[i]) expect(f, `tick ${i} (${mode})`).toBe(reference.frames[i]); });
    // Same narrow work on every pair the broad phase keeps; rejected pairs are the only difference.
    expect(candidate.counters.eligiblePairs).toBe(reference.counters.eligiblePairs);
    expect(candidate.counters.narrowTests + candidate.counters.broadRejects).toBe(reference.counters.narrowTests);
    expect(candidate.counters.occupancyTests).toBe(reference.counters.occupancyTests);
  }
  return reference;
}

describe('car-pair broad phase (O6)', () => {
  it('a rejected pair never touches: random, boundary and swept cases on flat and terrain tracks', () => {
    let seed = 7; const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    for (const id of ['golden-gate', 'snowy-tahoe', 'capitan-yosemite']) {
      const track = findCircuit(id).track, L = track.carLength, reach = L / 2 + 1e-3;
      let rejected = 0, touchingNearBoundary = 0;
      for (let k = 0; k < 6000; k++) {
        const base = track.centerline[k % track.centerline.length];
        const body = (x: number, z: number, heading: number, elevation: number): ContactBody => ({ position: { x, z }, velocity: { x: 0, z: 0 }, heading, elevation, movement: rnd() < 0.3 ? 'airborne' : 'grounded' });
        // Separations straddle one car length; headings include tip-to-tip alignment; moves include fast
        // translation and spins (swept-only contacts) and height gaps that close during the sweep.
        const d = k % 3 === 0 ? L + (rnd() - 0.5) * 0.02 : rnd() * 3 * L, angle = rnd() * Math.PI * 2;
        const aligned = k % 5 === 0;
        const a = body(base.x, base.z, aligned ? angle : rnd() * 7, rnd() < 0.5 ? 0 : rnd() * 2);
        const b = body(base.x + Math.sin(angle) * d, base.z + Math.cos(angle) * d, aligned ? angle : rnd() * 7, rnd() < 0.5 ? 0 : rnd() * 2);
        const move = rnd() < 0.5 ? 0 : rnd() * 3;
        const a0 = body(a.position.x - (rnd() - 0.5) * move, a.position.z - (rnd() - 0.5) * move, a.heading - (rnd() - 0.5), (a.elevation ?? 0) + rnd());
        const b0 = body(b.position.x - (rnd() - 0.5) * move, b.position.z - (rnd() - 0.5) * move, b.heading - (rnd() - 0.5), b.elevation ?? 0);
        const box = (p: ContactBody, q: ContactBody) => ({ lx: Math.min(p.position.x, q.position.x) - reach, hx: Math.max(p.position.x, q.position.x) + reach, lz: Math.min(p.position.z, q.position.z) - reach, hz: Math.max(p.position.z, q.position.z) + reach });
        for (const swept of [true, false]) {
          const A = swept ? box(a0, a) : box(a, a), B = swept ? box(b0, b) : box(b, b);
          const apart = !(A.lx <= B.hx && B.lx <= A.hx && A.lz <= B.hz && B.lz <= A.hz);
          const touches = !!vehicleContact(a, b, track) || (swept && !!sweptContact(a0, { ...a }, b0, { ...b }, track));
          if (apart) { rejected++; expect(touches, `${id} case ${k}`).toBe(false); }
          if (touches && Math.abs(Math.hypot(b.position.x - a.position.x, b.position.z - a.position.z) - L) < 0.01) touchingNearBoundary++;
        }
      }
      expect(rejected).toBeGreaterThan(1000);
      expect(touchingNearBoundary).toBeGreaterThan(0); // the boundary cases include real tip-to-tip contacts
    }
  });

  it('one car length is the tight bound: tip-to-tip touches just inside it and not just outside', () => {
    const track = findCircuit('golden-gate').track, L = track.carLength;
    const at = (z: number) => vehicleContact({ position: { x: 0, z: 0 }, velocity: { x: 0, z: 0 }, heading: 0 }, { position: { x: 0, z }, velocity: { x: 0, z: 0 }, heading: 0 }, track);
    expect(at(L - 1e-6)).not.toBeNull();
    expect(at(L + 1e-6)).toBeNull();
  });

  it('a fast crossing caught only by the first-pass sweep resolves in both modes (endpoint-only boxes would miss it)', () => {
    // Review 2026-11-30 (O6) finding 3. Car 0 crosses car 1 within one substep: both endpoint pairs are planar-separated
    // by more than a car length, so only boxes spanning pre-integration to snapshot keep the pair.
    const make = () => {
      const made = setup('golden-gate', 2, 'pack'), p = made.track.centerline[12], L = made.track.carLength, span = 1.5 * L;
      const [a, b] = made.racers;
      for (const r of made.racers) { r.gridPending = false; r.state.heading = 0; r.state.velocity = { x: 0, z: 0 }; r.state.speed = 0; }
      a.state.position = { x: p.x - span, z: p.z }; b.state.position = { x: p.x, z: p.z };
      let moved = false;
      // Scripted motion stands in for integration: car 0 jumps across in the first substep, car 1 stays put.
      a.integrate = function () { const old = { ...this.state.position }; if (!moved) { moved = true; this.state.position = { x: p.x + span, z: p.z }; this.state.velocity = { x: 2 * span * 120, z: 0 }; } return old; };
      b.integrate = function () { return { ...this.state.position }; };
      return made;
    };
    const { track, racers } = make(), L = track.carLength;
    const endpoints = [[racers[0].state.position, racers[1].state.position], [{ x: racers[0].state.position.x + 3 * L, z: racers[0].state.position.z }, racers[1].state.position]];
    for (const [p, q] of endpoints) expect(Math.abs(p.x - q.x)).toBeGreaterThan(L + 2e-3);
    const reference = expectSame(make, 1, 5);
    expect(reference.accepted?.[0]).toBe('5:0:0:1');
  });

  for (const circuit of ['golden-gate', 'la-nights', 'coastal-launch'])
    for (const start of ['pack', 'spread'] as const)
      it(`${circuit} 8 seats ${start}: identical replay through ghost expiry, contacts, Hops and the finish`, () => {
        const reference = expectSame(() => setup(circuit, 8, start), 60 * 75);
        expect(reference.counters.accepted).toBeGreaterThan(0);
      }, 120_000);

  for (const circuit of ['snowy-tahoe', 'capitan-yosemite', 'san-diego-fleet'])
    it(`${circuit} 8 seats pack: terrain heights, jumps, decks and recoveries replay identically`, () => {
      expectSame(() => setup(circuit, 8, 'pack'), 60 * 40);
    }, 120_000);

  for (const circuit of ['golden-gate', 'snowy-tahoe'])
    it(`${circuit}: overlapping eight-car pile-up with recovering and finished cars`, () => {
      const make = () => {
        const made = setup(circuit, 8, 'pack'), p = made.track.centerline[3];
        made.racers.forEach((r, i) => {
          r.gridPending = false;
          r.state.position = { x: p.x + (i % 3) * 1.1, z: p.z + Math.floor(i / 3) * 0.9 }; r.state.heading = i * 0.7;
          r.state.velocity = { x: Math.sin(i) * 12, z: Math.cos(i * 1.3) * 12 }; r.state.speed = Math.hypot(r.state.velocity.x, r.state.velocity.z);
        });
        // A car whose recovery ends inside the pile waits for its spot; another recovers into a clear spot; one has finished.
        made.racers[2].state.recoveringUntil = 5.05; made.racers[5].state.recoveringUntil = 5.2;
        made.racers[5].state.position = { x: p.x + 40, z: p.z + 40 };
        made.racers[7].state.finished = true;
        return made;
      };
      // Contact rules v2 ghosts a pile that already overlaps when the ghost start ends, so this pile is dropped in just
      // after it (no ghosted pairs) to keep its many resolutions for the broad-phase comparison.
      const reference = expectSame(make, 240, 5);
      expect(reference.counters.accepted).toBeGreaterThan(10);
      expect(reference.counters.occupancyTests).toBeGreaterThan(0);
    }, 120_000);
});
