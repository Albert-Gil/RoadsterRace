import { RULES } from './rules';
import { contactImpulse, vehicleContact, sweptContact, separateBody, CONTACT_RULES, type ContactBody } from './vehicle-contact';
import type { RaceSimulation } from './simulation';
import type { RaceEvent, TrackDefinition } from './types';

/** Car-to-car contact bookkeeping that persists across ticks of one race. */
export interface ContactLog {
  events: (RaceEvent & { player: number })[];
  lastImpact: Map<string, number>;
  lastScrape: Map<string, number>;
  count: number;
  /** Pairs (`i:j`) that overlapped when the ghost start ended; they stay ghosted until they separate (contact rules v2). */
  ghostPairs?: Set<string>;
}
export const createContactLog = (): ContactLog => ({ events: [], lastImpact: new Map(), lastScrape: new Map(), count: 0 });
const boxes = (n: number) => ({ x: new Float64Array(n), z: new Float64Array(n) });

/**
 * The only fixed-step implementation: advances one 60 Hz tick as two shared substeps.
 * Used by LocalRace for every race and by RaceSimulation.step for single-car tests/tools,
 * so they cannot diverge. All cars integrate, contacts resolve together, and only then is
 * progress credited. `time` is the race clock at the start of the tick.
 */
export function stepRacers(racers: readonly RaceSimulation[], track: TrackDefinition, time: number, log: ContactLog) {
  stepRacersUsing(BROAD_PHASE, racers, track, time, log);
}

/**
 * Car-pair candidate selection (plan §9 O6). `all-pairs` tests every enabled pair (the reference, kept for equivalence
 * tests); `boxes` first rejects a pair whose planar boxes are apart, in the same ascending `(i, j)` order. Sweep-and-prune
 * built the same candidates and measured no faster at eight cars (docs/benchmarks/2026-11-30-o6-car-pairs.md). Each box covers a car's centre over everything the pass tests — on the first pass from before
 * integration to the pass snapshot (the swept test interpolates centres linearly between them), on later passes the
 * snapshot — grown by half a car length plus a margin. Two capsules touch only when their centres are at most one car
 * length apart (each axis point lies within (length − width) / 2 of the centre, and contact needs axes within one width),
 * whatever the headings or heights, so a rejected pair is one whose swept and narrow tests would both return null. The
 * results, event order and cooldowns are therefore identical; only rejected work is skipped.
 */
export type BroadPhase = 'all-pairs' | 'boxes';
export const BROAD_PHASE: BroadPhase = 'boxes';
/** Opt-in counts from the solver itself (probes and tests; leave undefined when timing). */
export interface ContactCounters {
  /** Recovery occupancy narrow tests. */ occupancyTests: number;
  /** Pairs with both cars enabled, per pass. */ eligiblePairs: number;
  /** Eligible pairs skipped by the broad phase. */ broadRejects: number;
  /** Swept tests (first pass). */ sweptTests: number;
  /** Narrow tests at the pass snapshot. */ narrowTests: number;
  /** Pair contacts resolved. */ accepted: number;
  /** Optional ordered record `time:pass:i:j` of resolved pairs. */ acceptedPairs?: string[];
}
const BOX_MARGIN = 1e-3;
export function stepRacersUsing(mode: BroadPhase, racers: readonly RaceSimulation[], track: TrackDefinition, time: number, log: ContactLog, counters?: ContactCounters) {
  const active = racers.map(r => !r.state.finished), dt = RULES.dt / 2;
  for (let sub = 0; sub < 2; sub++) {
    const now = time + sub * dt;
    const contactsEnabled = racers.length === 1 || now >= CONTACT_RULES.ghostStartSeconds;
    const enabled = racers.map(r => !r.state.finished && now >= r.state.recoveringUntil);
    // A recovering car remains absent until its last safe position is unoccupied.
    racers.forEach((r, i) => {
      if (contactsEnabled && r.state.recoveringUntil >= 0 && now >= r.state.recoveringUntil && (r.state.recoveryWaiting || now < r.state.recoveringUntil + dt * 1.1)) {
        r.state.recoveryWaiting = racers.some((other, j) => j !== i && enabled[j] && (counters && counters.occupancyTests++, vehicleContact(r.state, other.state, track)) !== null);
        if (r.state.recoveryWaiting) { r.state.recoveringUntil = now + dt; enabled[i] = false; }
      }
    });
    // Contact rules v2: when contacts first apply, every pair already overlapping (positions at the end of the ghost start,
    // before this substep moves them) skips resolution until a pass finds it apart, so a bunched grid is not shoved apart
    // in one step.
    if (contactsEnabled && racers.length > 1 && !log.ghostPairs) {
      log.ghostPairs = new Set();
      for (let i = 0; i < racers.length; i++) for (let j = i + 1; j < racers.length; j++)
        if (enabled[i] && enabled[j] && vehicleContact(racers[i].state, racers[j].state, track)) log.ghostPairs.add(`${i}:${j}`);
    }
    // A ghosted pair is forgotten as soon as it no longer overlaps, wherever the cars are (the broad phase may not visit it).
    if (contactsEnabled && log.ghostPairs?.size) for (const key of log.ghostPairs) {
      const [i, j] = key.split(':').map(Number);
      if (!vehicleContact(racers[i].state, racers[j].state, track)) log.ghostPairs.delete(key);
    }
    const before = racers.map(r => ({ position: { ...r.state.position }, velocity: { ...r.state.velocity }, heading: r.state.heading, elevation: r.state.elevation, movement:r.state.movement }));
    const old = racers.map(r => r.integrate(dt, now));
    // A water failure can enter recovery during integration. Remove that car
    // from this very contact pass, not only from the following substep.
    racers.forEach((r, i) => { if (now < r.state.recoveringUntil || r.state.recoveryWaiting) enabled[i] = false; });
    const budgets = racers.map((r, i) => Math.hypot(r.state.position.x - before[i].position.x, r.state.position.z - before[i].position.z));
    for (let pass = 0; contactsEnabled && pass < CONTACT_RULES.passes; pass++) {
      // Jacobi corrections: all pair impulses read the same snapshot, then apply together.
      const bodies: ContactBody[] = racers.map(r => ({ position: { ...r.state.position }, velocity: { ...r.state.velocity }, heading: r.state.heading, elevation: r.state.elevation, movement:r.state.movement }));
      const deltas = bodies.map(() => ({ position: { x: 0, z: 0 }, velocity: { x: 0, z: 0 } }));
      const n = bodies.length;
      const visit = (i: number, j: number) => {
        const ghost = log.ghostPairs?.size ? `${i}:${j}` : undefined;
        if (ghost && log.ghostPairs!.has(ghost)) { if (vehicleContact(bodies[i], bodies[j], track)) return; log.ghostPairs!.delete(ghost); }
        const a = { ...bodies[i], position: { ...bodies[i].position }, velocity: { ...bodies[i].velocity } }, b = { ...bodies[j], position: { ...bodies[j].position }, velocity: { ...bodies[j].velocity } };
        if (counters) { if (pass === 0) counters.sweptTests++; counters.narrowTests++; }
        const sweep = pass === 0 ? sweptContact(before[i], a, before[j], b, track) : null;
        let contact = vehicleContact(a, b, track);
        if (!contact && sweep && sweep.t > 0) { a.position = sweep.a; b.position = sweep.b; contact = sweep; }
        if (!contact) return;
        if (counters) { counters.accepted++; counters.acceptedPairs?.push(`${now}:${pass}:${i}:${j}`); }
        racers[i].markLapIncident('carContacts');racers[j].markLapIncident('carContacts');
        const impact = contactImpulse(a, b, contact.normal), depth = Math.min(contact.depth + 0.002, track.carWidth) / 2;
        a.position.x -= contact.normal.x * depth; a.position.z -= contact.normal.z * depth;
        b.position.x += contact.normal.x * depth; b.position.z += contact.normal.z * depth;
        for (const [index, body] of [[i, a], [j, b]] as const) {
          deltas[index].position.x += body.position.x - bodies[index].position.x; deltas[index].position.z += body.position.z - bodies[index].position.z;
          deltas[index].velocity.x += body.velocity.x - bodies[index].velocity.x; deltas[index].velocity.z += body.velocity.z - bodies[index].velocity.z;
          racers[index].markContact(now);
        }
        const key = `${i}:${j}`;
        if (impact > 1.5 && now - (log.lastImpact.get(key) ?? -Infinity) >= 0.12) {
          log.lastImpact.set(key, now); log.count++; racers[i].state.collisionCount++; racers[j].state.collisionCount++;
          log.events.push({ type: 'car-impact', player: i, otherPlayer: j, time: now, point: contact.point, intensity: impact });
        } else if (Math.hypot(a.velocity.x - b.velocity.x, a.velocity.z - b.velocity.z) > 2 && now - (log.lastScrape.get(key) ?? -Infinity) >= 0.25) {
          log.lastScrape.set(key, now); log.events.push({ type: 'scrape', player: i, otherPlayer: j, time: now, intensity: 0.25 });
        }
      };
      if (mode === 'all-pairs') {
        for (let i = 0; i < n; i++) for (let j = i + 1; j < n; j++) if (enabled[i] && enabled[j]) { if (counters) counters.eligiblePairs++; visit(i, j); }
      } else {
        const reach = track.carLength / 2 + BOX_MARGIN, lo = boxes(n), hi = boxes(n);
        for (let i = 0; i < n; i++) {
          const p = bodies[i].position, q = pass === 0 ? before[i].position : p;
          lo.x[i] = Math.min(p.x, q.x) - reach; hi.x[i] = Math.max(p.x, q.x) + reach;
          lo.z[i] = Math.min(p.z, q.z) - reach; hi.z[i] = Math.max(p.z, q.z) + reach;
        }
        const overlap = (i: number, j: number) => lo.x[i] <= hi.x[j] && lo.x[j] <= hi.x[i] && lo.z[i] <= hi.z[j] && lo.z[j] <= hi.z[i];
        for (let i = 0; i < n; i++) for (let j = i + 1; j < n; j++) if (enabled[i] && enabled[j]) {
          if (counters) counters.eligiblePairs++;
          if (overlap(i, j)) visit(i, j); else if (counters) counters.broadRejects++;
        }
      }
      racers.forEach((r, i) => {
        if (!enabled[i]) return;
        r.state.velocity.x += deltas[i].velocity.x; r.state.velocity.z += deltas[i].velocity.z;
        // P1 (B33.4, contact rules v2): in a multi-car race a car this pass did not move skips its barrier sweep. A solo
        // car keeps it: that zero-length sweep can still nudge a car touching a barrier, and solo handling must not change.
        if (racers.length === 1 || deltas[i].position.x !== 0 || deltas[i].position.z !== 0) separateBody(r.state, deltas[i].position, track, r.allowedHopBarriers({ x: r.state.position.x + deltas[i].position.x, z: r.state.position.z + deltas[i].position.z }));
        const speed = Math.hypot(r.state.velocity.x, r.state.velocity.z);
        if (speed > RULES.maxSpeed) { r.state.velocity.x *= RULES.maxSpeed / speed; r.state.velocity.z *= RULES.maxSpeed / speed; }
        r.state.speed = Math.hypot(r.state.velocity.x, r.state.velocity.z);
      });
    }
    racers.forEach((r, i) => { if (old[i]) r.commitMotion(old[i]!, dt, now, budgets[i]); });
  }
  racers.forEach((r, i) => { if (active[i]) r.finishTick(); });
}
