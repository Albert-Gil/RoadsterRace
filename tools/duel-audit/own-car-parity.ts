/**
 * SYNC-04.3 local parity baseline (docs/plans/pending/online-prediction-refresh.md). One deterministic race, drawn
 * twice on the same simulated device at a fixed frame rate:
 *  - local: the game's own loop (60 Hz steps, previous → current interpolation, a press applies at the next step);
 *  - private: a room running the same rules sends a frame every 3 ticks; frames reach the client through an in-order
 *    link with a fixed one-way delay and optional jitter; the client draws your car exactly as main.ts does
 *    (FramePlayback, sampleCarPose, sampleFlight, OwnCarDisplay with aheadOf and the measured one-way time).
 * Both runs use the same inputs, so the room and the local race are the same simulation. Frames are paired by
 * simulation tick: at client time t the local game shows tick t − 1 tick; the private display aims at the room tick
 * where a press sent now lands, so its ideal is the local pose one nominal one-way time later (identical at 0 ms).
 * The metrics are per-frame travel error, position and heading error, holds, reversals, display mode switches and
 * press-to-first-rendered rise (Hop) or speed-up (Thrust) on the driver's clock. SYNC-01.1b/c adds the local car's
 * distance from its own line per frame and reversals measured in world space (the drawn step against the local car's
 * motion), because far from the line a route distance is not well defined.
 *
 * CLI: node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/own-car-parity.ts [--frames out.jsonl]
 */
import { findCircuit } from '../../src/content/circuits.ts';
import { compileRoute, createPracticeSamples, sampleRoute } from '../../src/core/route.ts';
import { LocalRace } from '../../src/core/local-race.ts';
import { angleDelta } from '../../src/core/geometry.ts';
import { FramePlayback } from '../../src/duels/playback.ts';
import { sampleCarPose } from '../../src/duels/car-pose.ts';
import { OwnCarDisplay, routeDistanceNear, type OwnPose } from '../../src/duels/own-car.ts';
import { packFrame, unpackFrame, type RaceFrame } from '../../src/duels/protocol.ts';
import type { CompiledRoute } from '../../src/core/types.ts';
import { OwnPredictor, ownCheckpointDue, type OwnCheckpointMessage } from '../../src/duels/own-predictor.ts';

const TICK_MS = 1000 / 60;
/** Room countdown ticks simulated before the start (frames warm the playback clock, as in a real round). */
const COUNTDOWN = 60;

/** A press applied by the room at race tick `tick` (both runs use the same inputs). The local driver presses one tick
 * earlier; the private driver presses one tick earlier minus the nominal one-way time, so the room applies it at the same tick. */
export interface Press { tick: number; ability: 'hop' | 'thrust' }
export interface ParityScenario {
  name: string;
  /** One-way network delay in ms (both directions). */
  oneWayMs: number;
  /** Uniform jitter, ± ms, per message. */
  jitterMs?: number;
  seed?: number;
  fps?: number;
}
export interface ParityOptions {
  circuit?: string; seats?: number; own?: number; rotation?: number; ticks?: number;
  presses?: Press[];
  /** The own-car display to test (default: the shipped OwnCarDisplay). */
  display?: (route: CompiledRoute, track: ReturnType<typeof findCircuit>['track']) => Pick<OwnCarDisplay, 'update' | 'state'>;
  /** SYNC-01 candidate: predict your own car from the room's owner checkpoints (one per frame); fall back to `display`. */
  predict?: boolean;
  /** Room frames per owner checkpoint away from contacts (default: the shipped OWN_CHECKPOINT_FRAMES). */
  checkpointEvery?: number;
}
/** A local car at least this far from its own line counts as off-line (SYNC-01.1c). */
export const OFF_LINE_M = 3;
export interface ParityFrame {
  t: number; dt: number; tick: number; bend: boolean; offLineM: number; mode?: string;
  local: OwnPose; shown: OwnPose; travelError: number; positionError: number; headingErrorDeg: number;
}
/** Newport (coastal-launch), four cars, own seat 0: a straight start, bends, Hop, Thrust and a landing in 15 s. */
export const DEFAULT_PRESSES: Press[] = [{ tick: 240, ability: 'hop' }, { tick: 480, ability: 'thrust' }, { tick: 720, ability: 'hop' }];

const quantile = (values: number[], p: number) => {
  if (!values.length) return 0;
  const sorted = [...values].sort((a, b) => a - b);
  return sorted[Math.min(sorted.length - 1, Math.floor(p * sorted.length))];
};
const round = (value: number, digits = 3) => +value.toFixed(digits);
const lerp = (a: number, b: number, t: number) => a + (b - a) * t;
const poseOf = (s: { position: { x: number; z: number }; elevation: number; heading: number }): OwnPose =>
  ({ x: s.position.x, z: s.position.z, y: s.elevation, heading: s.heading });
function mulberry(seed: number) {
  return () => { seed |= 0; seed = (seed + 0x6d2b79f5) | 0; let t = Math.imul(seed ^ (seed >>> 15), 1 | seed); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
}

export function runParity(scenario: ParityScenario, options: ParityOptions = {}) {
  const { circuit = 'coastal-launch', seats = 4, own = 0, rotation = 0, ticks = 900, presses = DEFAULT_PRESSES } = options;
  const fps = scenario.fps ?? 60, frameMs = 1000 / fps, rnd = mulberry(scenario.seed ?? 1);
  const track = findCircuit(circuit).track;
  const routes = Array.from({ length: seats }, (_, s) => {
    const compiled = compileRoute(createPracticeSamples(track, 7 + s * 0.15), track);
    if (!compiled.ok) throw new Error(compiled.message);
    return compiled.route;
  });
  const route = routes[own];
  const delay = () => scenario.oneWayMs + (scenario.jitterMs ? (rnd() * 2 - 1) * scenario.jitterMs : 0);
  // Race tick k (after the countdown) happens at time (COUNTDOWN + k) · TICK_MS on both clocks.
  const at = (tick: number) => (COUNTDOWN + tick) * TICK_MS;

  // Local reference: the press applies at the first step whose time is after the press.
  const local = new LocalRace(routes, track, 3, rotation);
  const localPoses: OwnPose[] = [poseOf(local.racers[own].state)];
  const localPress = new Map(presses.map(p => [p.tick, p.ability]));
  for (let k = 1; k <= ticks + 2; k++) {
    const ability = localPress.get(k);
    if (ability) ability === 'hop' ? local.pressHop(own) : local.pressThrust(own);
    local.step(); local.drainEvents();
    localPoses.push(poseOf(local.racers[own].state));
  }
  // The game draws previous → current: at time t it shows race tick t / TICK_MS − COUNTDOWN − 1.
  const localAt = (t: number): OwnPose => {
    const f = Math.max(0, Math.min(localPoses.length - 1, t / TICK_MS - COUNTDOWN - 1)), i = Math.floor(f), a = f - i;
    const p = localPoses[i], q = localPoses[Math.min(localPoses.length - 1, i + 1)];
    return { x: lerp(p.x, q.x, a), z: lerp(p.z, q.z, a), y: lerp(p.y, q.y, a), heading: p.heading + angleDelta(p.heading, q.heading) * a };
  };

  // Room: presses arrive one way later and apply at the next step; replies return one way later.
  const room = new LocalRace(routes, track, 3, rotation);
  const arrivals: { at: number; frame?: RaceFrame; reply?: number; own?: OwnCheckpointMessage; sequence?: number; applied?: number }[] = [];
  let lastArrival = 0;
  const send = (sentAt: number, item: Omit<(typeof arrivals)[number], 'at'>) => {
    lastArrival = Math.max(lastArrival, sentAt + delay()); // one ordered socket
    arrivals.push({ at: lastArrival, ...item });
  };
  const roomPress = new Map<number, { ability: Press['ability']; sentAt: number; sequence: number }>();
  presses.forEach((p, i) => roomPress.set(p.tick, { ability: p.ability, sentAt: at(p.tick - 1) - scenario.oneWayMs, sequence: i + 1 }));
  const pack = (countdown: number) => unpackFrame(JSON.parse(JSON.stringify(packFrame({ round: 1, tick: room.tick, countdown,
    cars: room.racers.map(r => r.state), order: room.standings(), events: [] }))));
  for (let c = COUNTDOWN; c > 0; c--) if (c % 3 === 0) send((COUNTDOWN - c) * TICK_MS, { frame: pack(c) });
  send(at(0), { frame: pack(0) }); // the countdown's last tick sends the start frame
  const replies: number[] = [];
  for (let k = 1; k <= ticks + 30; k++) {
    const pressed = roomPress.get(k);
    if (pressed) { pressed.ability === 'hop' ? room.pressHop(own) : room.pressThrust(own); }
    room.step(); room.drainEvents();
    if (pressed) replies.push(pressed.sentAt), send(at(k), { reply: pressed.sentAt, sequence: pressed.sequence, applied: k });
    if (k % 3 === 0) { send(at(k), { frame: pack(0) }); const checkpoint = options.predict && room.racers[own].checkpoint(); if (checkpoint && ownCheckpointDue(k, checkpoint, options.checkpointEvery)) send(at(k), { own: { round: 1, tick: room.tick, checkpoint: JSON.parse(JSON.stringify(checkpoint)) } }); }
  }
  arrivals.sort((a, b) => a.at - b.at);

  // Client: arrivals before each drawn frame, then the main.ts drawing path for your own car.
  const playback = new FramePlayback();
  const display = options.display ? options.display(route, track) : new OwnCarDisplay(route, track);
  const predictor = options.predict ? new OwnPredictor(route, track, 3, 1) : undefined;
  const driverPresses = [...roomPress.values()].sort((a, b) => a.sentAt - b.sentAt);
  let pressed = 0;
  let oneWayMs = 0, next = 0, previous: { shown: OwnPose; local: OwnPose; d: number; t: number } | undefined;
  const frames: ParityFrame[] = [], modes: string[] = [];
  const end = at(ticks);
  for (let t = frameMs; t <= end; t += frameMs) {
    while (next < arrivals.length && arrivals[next].at <= t) {
      const item = arrivals[next++];
      if (item.frame) playback.push(item.frame, item.at);
      if (item.reply !== undefined) { const roundTrip = item.at - item.reply; oneWayMs = oneWayMs ? oneWayMs * 0.8 + roundTrip / 2 * 0.2 : roundTrip / 2; }
      if (item.own) predictor?.accept(item.own);
      if (item.sequence !== undefined) predictor?.confirm(item.sequence, true, item.applied!);
    }
    // The private driver's presses go to the predictor at the tick it is drawing (main.ts does the same on a press).
    while (pressed < driverPresses.length && driverPresses[pressed].sentAt <= t) {
      const p = driverPresses[pressed++], last = playback.latest;
      if (predictor && last) predictor.press(p.ability, p.sequence, predictor.target(last.tick + playback.predictionLead(last, p.sentAt, oneWayMs) / TICK_MS, p.sentAt));
    }
    const sample = playback.sample(t), latest = playback.latest;
    if (!sample || !latest || !playback.sampleRivals(sample)) continue;
    const ownCar = latest.cars[own];
    const buffered = sample.to.cars[own] && sampleCarPose(sample, own);
    const flight = playback.sampleFlight(own);
    const lead = playback.aheadOf(latest, t, oneWayMs);
    const fallback = display.update(t, ownCar, lead, buffered, undefined, flight && sampleCarPose(flight, own));
    const predicted = predictor && !latest.countdown ? predictor.pose(predictor.target(latest.tick + playback.predictionLead(latest, t, oneWayMs) / TICK_MS, t), t) : undefined;
    const shown = predicted ?? fallback;
    const localPose = localAt(t + scenario.oneWayMs), raceTick = t / TICK_MS - COUNTDOWN;
    const d = routeDistanceNear(route, shown, previous?.d);
    if (raceTick >= 30 && previous) {
      const shownStep = Math.hypot(shown.x - previous.shown.x, shown.z - previous.shown.z);
      const localStep = Math.hypot(localPose.x - previous.local.x, localPose.z - previous.local.z);
      const near = sampleRoute(route, routeDistanceNear(route, localPose, d));
      frames.push({ t: round(t, 2), dt: round(t - previous.t, 2), tick: round(raceTick, 2), bend: Math.abs(near.curvature) > 0.01,
        offLineM: round(Math.hypot(localPose.x - near.x, localPose.z - near.z), 2), mode: predicted ? 'predict' : display.state.mode,
        local: localPose, shown, travelError: Math.abs(shownStep - localStep),
        positionError: Math.hypot(shown.x - localPose.x, shown.z - localPose.z),
        headingErrorDeg: Math.abs(angleDelta(localPose.heading, shown.heading)) * 180 / Math.PI });
      modes.push(predicted ? 'predict' : display.state.mode ?? 'none');
    }
    previous = { shown, local: localPose, d, t };
  }

  // Holds and reversals of the drawn car while the local car moves.
  let holds = 0, reversals = 0, reversalsWorld = 0, offLineFrames = 0, offLineReversals = 0, offLineReversalsWorld = 0;
  for (let i = 1; i < frames.length; i++) {
    const a = frames[i - 1], b = frames[i];
    const localStep = Math.hypot(b.local.x - a.local.x, b.local.z - a.local.z);
    if (localStep < 0.05) continue;
    const da = routeDistanceNear(route, a.shown), db = routeDistanceNear(route, b.shown, da);
    let moved = db - da; if (moved < -route.length / 2) moved += route.length; if (moved > route.length / 2) moved -= route.length;
    // World space: the drawn step along the local car's direction of motion.
    const ux = (b.local.x - a.local.x) / localStep, uz = (b.local.z - a.local.z) / localStep;
    const back = (b.shown.x - a.shown.x) * ux + (b.shown.z - a.shown.z) * uz < -0.05;
    const off = b.offLineM >= OFF_LINE_M;
    if (moved < -0.05) reversals++; else if (moved < 0.25 * localStep) holds++;
    if (back) reversalsWorld++;
    if (off) { offLineFrames++; if (moved < -0.05) offLineReversals++; if (back) offLineReversalsWorld++; }
  }
  let switches = 0;
  for (let i = 1; i < modes.length; i++) if (modes[i] !== modes[i - 1]) switches++;

  // Press to first drawn rise (Hop: height +5 cm) or speed-up (Thrust: per-frame travel +3 % over the previous 10 frames).
  const framesShown = frames.map(f => f.shown);
  // Local frames are re-sampled at the local clock (no one-way shift) for the local response.
  const localFrames = frames.map(f => ({ ...f, local: localAt(f.t) }));
  const response = (track: 'local' | 'shown', press: Press) => {
    const frames = track === 'local' ? localFrames : localFrames.map((f, i) => ({ ...f, shown: framesShown[i] }));
    const t0 = at(press.tick - 1) - (track === 'shown' ? scenario.oneWayMs : 0), i0 = frames.findIndex(f => f.t > t0);
    if (i0 < 11) return null;
    const pose = (f: ParityFrame) => f[track];
    if (press.ability === 'hop') {
      const base = pose(frames[i0 - 1]).y;
      const hit = frames.slice(i0).find(f => pose(f).y > base + 0.05 && f.t - t0 < 1000);
      return hit ? round(hit.t - t0, 1) : null;
    }
    const step = (i: number) => Math.hypot(pose(frames[i]).x - pose(frames[i - 1]).x, pose(frames[i]).z - pose(frames[i - 1]).z);
    const before = Array.from({ length: 10 }, (_, j) => step(i0 - 1 - j)).reduce((s, v) => s + v, 0) / 10;
    for (let i = i0; i < frames.length && frames[i].t - t0 < 1000; i++) if (step(i) > before * 1.03) return round(frames[i].t - t0, 1);
    return null;
  };
  const pick = (filter: (f: ParityFrame) => boolean) => frames.filter(filter).map(f => f.travelError);
  return {
    scenario: scenario.name, oneWayMs: scenario.oneWayMs, jitterMs: scenario.jitterMs ?? 0, fps, circuit, seats, own, ticks, frames: frames.length,
    travelErrorM: { p50: round(quantile(frames.map(f => f.travelError), 0.5)), p95: round(quantile(frames.map(f => f.travelError), 0.95)), max: round(Math.max(0, ...frames.map(f => f.travelError))) },
    travelErrorP95M: { straight: round(quantile(pick(f => !f.bend && f.offLineM < OFF_LINE_M), 0.95)), bend: round(quantile(pick(f => f.bend && f.offLineM < OFF_LINE_M), 0.95)),
      offLine: round(quantile(pick(f => f.offLineM >= OFF_LINE_M), 0.95)) },
    positionErrorM: { p50: round(quantile(frames.map(f => f.positionError), 0.5)), p95: round(quantile(frames.map(f => f.positionError), 0.95)) },
    headingErrorDegP95: round(quantile(frames.map(f => f.headingErrorDeg), 0.95), 2),
    holds, reversals, reversalsWorld,
    offLine: { frames: offLineFrames, reversals: offLineReversals, reversalsWorld: offLineReversalsWorld },
    modeSwitches: switches, modeShare: Object.fromEntries([...new Set(modes)].map(m => [m, round(modes.filter(x => x === m).length / Math.max(1, modes.length), 3)])),
    measuredOneWayMs: round(oneWayMs, 1),
    responsesMs: presses.map(p => ({ tick: p.tick, ability: p.ability, local: response('local', p), private: response('shown', p) })),
    frameSamples: frames,
  };
}

/** The baseline set: the SYNC-01.1 gate replay (one grounded car, no presses, aligned arrivals), then four cars with
 * Hop, Thrust and a landing at 0, 50, 150 ± 40 and 250 ms round trips. */
export const SCENARIOS: [ParityScenario, ParityOptions][] = [
  [{ name: 'gate-aligned-0ms-one-car-no-press', oneWayMs: 0 }, { seats: 1, presses: [] }],
  [{ name: 'aligned-0ms', oneWayMs: 0 }, {}],
  [{ name: 'rtt-50ms', oneWayMs: 25 }, {}],
  [{ name: 'rtt-150ms-jitter-40', oneWayMs: 75, jitterMs: 20, seed: 7 }, {}],
  [{ name: 'rtt-250ms', oneWayMs: 125 }, {}],
  // SYNC-01 candidate (owner prediction) on the same scenarios.
  [{ name: 'predict-gate-aligned-0ms-one-car-no-press', oneWayMs: 0 }, { seats: 1, presses: [], predict: true }],
  [{ name: 'predict-aligned-0ms', oneWayMs: 0 }, { predict: true }],
  [{ name: 'predict-rtt-50ms', oneWayMs: 25 }, { predict: true }],
  [{ name: 'predict-rtt-150ms-jitter-40', oneWayMs: 75, jitterMs: 20, seed: 7 }, { predict: true }],
  [{ name: 'predict-rtt-250ms', oneWayMs: 125 }, { predict: true }],
];

// pathToFileURL: on Windows import.meta.url is file:///C:/..., which a plain `file://${argv[1]}` never matches.
if (process.argv[1] && import.meta.url === (await import('node:url')).pathToFileURL(process.argv[1]).href) {
  const { writeFileSync } = await import('node:fs');
  const out = process.argv.includes('--frames') ? process.argv[process.argv.indexOf('--frames') + 1] : undefined;
  const lines: string[] = [];
  for (const [scenario, options] of SCENARIOS) {
    const { frameSamples, ...summary } = runParity(scenario, options);
    console.log(JSON.stringify(summary));
    if (out) for (const f of frameSamples) lines.push(JSON.stringify({ scenario: scenario.name, ...f }));
  }
  if (out) writeFileSync(out, lines.join('\n') + '\n');
}
