// U0.4: drawing input traces and the compiler output they must reproduce, for the Unity port (plan
// docs/plans/pending/unity-u0-u1-delivery.md, U0.4). A trace is what the page passes to DrawingSession: world points
// with pointer timestamps (screen-to-world projection stays with the host camera). Replay runs the same
// DrawingSession and compileRoute the game uses. Shared by tools/record-drawing-traces.mjs and
// tests/unit/reference-drawing.test.ts. Format: fixtures/reference/drawing/README.md.
import { createHash } from 'node:crypto';
import { circuits, phoneDrawingSectors } from '../src/content/circuits';
import { drawingRay } from '../src/core/elevation';
import { clamp, cumulative, distance, modulo, samplePolyline } from '../src/core/geometry';
import { COMPILER_VERSION, compileRoute } from '../src/core/route';
import { DRAWING_RULES, projectCourse } from '../src/core/route-cleanup';
import { RULES } from '../src/core/rules';
import { GATE_RULES, gateCoordinates, gatePoint, startGate } from '../src/core/start-finish';
import { DrawingSession, type DrawingSettings, type StrokeEnd } from '../src/drawing/session';
import type { CompiledRoute, DrawSample, Point, RouteResult, TrackDefinition } from '../src/core/types';

export const DRAWING_TRACE_VERSION = 1;
export const DRAWING_DIR = 'fixtures/reference/drawing/';
/** Every Nth route point is kept beside the digest of a hashed route (about 25 m at the compiler's 0.7 m spacing). */
export const SAMPLE_EVERY = 36;
/** Cases whose compiled route points are stored in full (owner decision 1 A); every other route is hashed. */
export const isFullCase = (id: string) => id === 'clean';

// ---------------------------------------------------------------------------------------------------------------
// Trace format

/** World point as the page's projection returns it (sectioned and terrain tracks add y, sectionId, courseProgress). */
export type TracePoint = Point;
export type TraceEvent =
  | { op: 'start-sector' }
  | { op: 'whole' }
  | ({ op: 'begin' | 'move'; pointer: number; time: number } & TracePoint)
  | ({ op: 'continue'; pointer: number; time: number; sample: number } & Partial<TracePoint>)
  | ({ op: 'end'; pointer: number; time: number } & Partial<TracePoint>);

export interface DrawingCase {
  id: string;
  /** What the case exercises (plain words). */
  note: string;
  /** DrawingSession sector count: 1 is the single-stroke overview, 2–4 phone sectors. */
  sectors: number;
  events: TraceEvent[];
  expected: ExpectedStep[];
}
export type ExpectedStep =
  | { event: number; kind: 'begin-rejected' }
  | { event: number; kind: 'sector'; progress: number }
  | { event: number; kind: 'compile'; progress: number | null; input: Digest; result: EncodedResult; outcome: string };

export interface Digest { count: number; fields: string[]; sha256: string }
export type EncodedRoute = Omit<CompiledRoute, 'points'> & { points: CompiledRoute['points'] | (Digest & { every: number; sampled: CompiledRoute['points'] }) };
export type EncodedResult =
  | { ok: false; message: string; point?: Point; section?: Point[] }
  | { ok: true; drawing?: unknown; route: EncodedRoute };

/**
 * Events as stored: one column per field, aligned with `op` (one letter per event: s start-sector, w whole, b begin,
 * m move, c continue, e end), null where an event has no value. Numeric columns hold whole numbers, delta-coded over
 * the column's non-null entries starting from 0: time in hundredths of a millisecond, positions, y and
 * courseProgress in millimetres. Decoding (running sum / 100 or / 1000) gives the exact doubles the session saw.
 * Columns that would be all null are left out.
 */
export interface EncodedEvents {
  op: string;
  pointer?: (number | null)[]; sample?: (number | null)[]; sectionId?: (string | null)[];
  time?: (number | null)[]; x?: (number | null)[]; z?: (number | null)[]; y?: (number | null)[]; courseProgress?: (number | null)[];
}
export type StoredCase = Omit<DrawingCase, 'events'> & { events: EncodedEvents };

export interface DrawingFile {
  traceVersion: number;
  compilerVersion: number;
  rulesVersion: number;
  trackId: string;
  trackVersion: number;
  settings: DrawingSettings;
  cases: StoredCase[];
}

const OPS: Record<string, TraceEvent['op']> = { s: 'start-sector', w: 'whole', b: 'begin', m: 'move', c: 'continue', e: 'end' };
const SCALED = [['time', 100], ['x', 1000], ['z', 1000], ['y', 1000], ['courseProgress', 1000]] as const;
const PLAIN = ['pointer', 'sample', 'sectionId'] as const;

export function encodeEvents(events: readonly TraceEvent[]): EncodedEvents {
  const out: EncodedEvents = { op: events.map(e => Object.entries(OPS).find(([, op]) => op === e.op)![0]).join('') };
  const rows = events as readonly Record<string, unknown>[];
  for (const key of PLAIN) if (rows.some(e => e[key] !== undefined)) (out[key] as unknown[]) = rows.map(e => e[key] ?? null);
  for (const [key, scale] of SCALED) {
    if (!rows.some(e => e[key] !== undefined)) continue;
    let previous = 0;
    (out as unknown as Record<string, unknown>)[key] = rows.map(e => {
      const v = e[key] as number | undefined;
      if (v === undefined) return null;
      const whole = Math.round(v * scale);
      if (whole / scale !== v || Object.is(v, -0)) throw new Error(`encodeEvents: ${key} ${v} is not a whole multiple of 1/${scale}`);
      const delta = whole - previous; previous = whole;
      return delta;
    });
  }
  return out;
}

export function decodeEvents(stored: EncodedEvents): TraceEvent[] {
  const events = [...stored.op].map(letter => ({ op: OPS[letter] }) as Record<string, unknown>);
  for (const key of PLAIN) stored[key]?.forEach((v, i) => { if (v !== null) events[i][key] = v; });
  for (const [key, scale] of SCALED) {
    let sum = 0;
    stored[key]?.forEach((v, i) => { if (v !== null) { sum += v as number; events[i][key] = sum / scale; } });
  }
  return events as unknown as TraceEvent[];
}

// ---------------------------------------------------------------------------------------------------------------
// Canonical encoding and digests

/**
 * Canonical JSON: sorted keys, shortest round-trip numbers, -0 written as -0, undefined members dropped. Two values
 * encode to the same text exactly when every number is bit-identical (NaN and infinities are refused).
 */
export function canonical(value: unknown): string {
  if (typeof value === 'number') {
    if (!Number.isFinite(value)) throw new Error(`non-finite number ${value}`);
    return Object.is(value, -0) ? '-0' : String(value);
  }
  if (value === null || typeof value !== 'object') return JSON.stringify(value);
  if (Array.isArray(value)) return `[${value.map(v => canonical(v === undefined ? null : v)).join(',')}]`;
  const keys = Object.keys(value).filter(k => (value as Record<string, unknown>)[k] !== undefined).sort();
  return `{${keys.map(k => `${JSON.stringify(k)}:${canonical((value as Record<string, unknown>)[k])}`).join(',')}}`;
}

const NUMERIC_FIELDS = ['x', 'z', 'y', 'courseProgress', 'time', 'inputTime', 'distance', 'desiredSpeed', 'curvature'];
const TEXT_FIELDS = ['sectionId'];

/**
 * SHA-256 over a point list, column by column, in the order above. For each column any point has: the field name,
 * a NUL byte, then one float64 little-endian per point (NaN 0x7FF8000000000000 where the point lacks it). sectionId
 * follows as name, NUL, the values joined by LF (empty where absent), NUL. Reproducible in any language.
 */
export function digest(points: readonly object[]): Digest {
  const hash = createHash('sha256'), rows = points as readonly Record<string, unknown>[], fields: string[] = [];
  for (const name of NUMERIC_FIELDS) {
    if (!rows.some(p => p[name] !== undefined)) continue;
    fields.push(name);
    const view = new DataView(new ArrayBuffer(rows.length * 8));
    rows.forEach((p, i) => view.setFloat64(i * 8, typeof p[name] === 'number' ? p[name] as number : Number.NaN, true));
    hash.update(`${name}\0`); hash.update(new Uint8Array(view.buffer));
  }
  for (const name of TEXT_FIELDS) {
    if (!rows.some(p => p[name] !== undefined)) continue;
    fields.push(name);
    hash.update(`${name}\0${rows.map(p => (p[name] as string | undefined) ?? '').join('\n')}\0`);
  }
  const known = new Set([...NUMERIC_FIELDS, ...TEXT_FIELDS]), extra = new Set(rows.flatMap(p => Object.keys(p)).filter(k => !known.has(k)));
  if (extra.size) throw new Error(`digest: unknown point fields ${[...extra].join(', ')}`);
  return { count: rows.length, fields, sha256: hash.digest('hex') };
}

export function encodeResult(result: RouteResult, fullPoints: boolean): EncodedResult {
  if (!result.ok) return { ok: false, message: result.message, point: result.point, section: result.section };
  const { points, ...route } = result.route;
  return {
    ok: true, drawing: result.drawing,
    route: { ...route, points: fullPoints ? points : { ...digest(points), every: SAMPLE_EVERY, sampled: points.filter((_, i) => i % SAMPLE_EVERY === 0 || i === points.length - 1) } },
  };
}

// ---------------------------------------------------------------------------------------------------------------
// Replay

/**
 * Plays a trace through DrawingSession exactly as src/main.ts does (pointerdown/move/up, sector start and continue)
 * and compiles each stroke the session hands over, synchronously (the game uses a worker running the same function).
 */
export function replay(track: TrackDefinition, settings: DrawingSettings, item: Pick<DrawingCase, 'sectors' | 'events'>, fullPoints: boolean): ExpectedStep[] {
  const session = new DrawingSession(track, item.sectors, 0, settings), steps: ExpectedStep[] = [];
  item.events.forEach((e, index) => {
    const end = applyEvent(session, e);
    if (end === 'rejected') steps.push({ event: index, kind: 'begin-rejected' });
    else if (end?.kind === 'sector') steps.push({ event: index, kind: 'sector', progress: end.progress });
    else if (end?.kind === 'compile') {
      const input = digest(end.request.samples), result = compileRoute(end.request.samples, track);
      const outcome = session.accept(end.request, result, end.progress);
      steps.push({ event: index, kind: 'compile', progress: Number.isFinite(end.progress) ? end.progress : null, input, result: encodeResult(result, fullPoints), outcome: outcome.kind });
    }
  });
  return steps;
}

function pointOf(e: TraceEvent): Point | null {
  const { op: _op, pointer: _pointer, time: _time, sample: _sample, ...point } = e as Record<string, unknown>;
  return point.x === undefined || point.z === undefined ? null : point as unknown as Point;
}

/** One trace event, as src/main.ts forwards it (moves only for the pointer that owns the stroke). */
function applyEvent(session: DrawingSession, e: TraceEvent): StrokeEnd | 'rejected' | null {
  switch (e.op) {
    case 'start-sector': session.restartSector(0); return null;
    case 'whole': session.chooseWhole(); return null;
    case 'begin': return session.begin(e.pointer, pointOf(e)!, e.time) ? null : 'rejected';
    case 'move': if (session.pointer === e.pointer) session.add(pointOf(e)!, e.time); return null;
    case 'continue': session.continueFrom(e.sample, e.pointer, e.time, pointOf(e)); return null;
    case 'end': return session.end(e.pointer, pointOf(e), e.time);
  }
}

// ---------------------------------------------------------------------------------------------------------------
// Case generation (recorder only; the test replays the stored events)

/** Small deterministic generator (mulberry32) seeded from a string. */
function random(seedText: string) {
  let seed = 0;
  for (const c of seedText) seed = Math.imul(seed ^ c.charCodeAt(0), 0x9e3779b1) >>> 0;
  return () => {
    seed = (seed + 0x6d2b79f5) >>> 0;
    let t = seed; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
const round = (v: number, step: number) => { const r = Math.round(v / step) * step; return Number(r.toFixed(step < 0.01 ? 3 : 2)) + 0; };

/** Branches a case can take: Hop lanes and authored jumps/crests (same structure; see createPracticeSamples). */
type Branch = { id: string; entryProgress: number; exitProgress: number; branch: Point[] };

interface PathOptions {
  /** Course distance where the pen starts (may be negative: before the line) and stops (may pass the lap). */
  from: number; to: number;
  /** Lateral offset (m, positive left) at course distance s. */
  offset?: (s: number) => number;
  branches?: Branch[];
  /** Direction: -1 draws the circuit backwards. */
  direction?: 1 | -1;
}

/** A dense pen path (about 0.5 m spacing) in world x/z. */
function penPath(track: TrackDefinition, o: PathOptions): Point[] {
  const L = track.length, at = (s: number) => samplePolyline(track.centerline, track.distances, ((s % L) + L) % L);
  const out: Point[] = [], offset = o.offset ?? (() => 0), branches = [...(o.branches ?? [])].sort((a, b) => a.entryProgress - b.entryProgress);
  const centre = (s: number) => {
    const c = at(s), a = at(s - 1), b = at(s + 1), d = distance(a, b) || 1, n = { x: -(b.z - a.z) / d, z: (b.x - a.x) / d }, k = offset(s);
    return { x: c.x + n.x * k, z: c.z + n.z * k };
  };
  const step = 0.5 * (o.direction ?? 1);
  for (let s = o.from; (o.direction ?? 1) > 0 ? s <= o.to : s >= o.to; s += step) {
    const lap = ((s % L) + L) % L, branch = branches.find(b => lap >= b.entryProgress && lap < b.exitProgress);
    if (branch) {
      const ds = cumulative(branch.branch), n = Math.max(2, Math.ceil(ds.at(-1)! / 0.5));
      for (let i = 0; i <= n; i++) out.push(samplePolyline(branch.branch, ds, i / n * ds.at(-1)!));
      s += branch.exitProgress - lap;
      continue;
    }
    out.push(centre(s));
  }
  return out;
}

interface TimingOptions {
  /** Pen time for the whole path, ms. */
  duration: number;
  /** Event interval in ms for the n-th event (default 60 Hz with slight jitter). */
  interval?: (n: number) => number;
  /** Resting-finger holds: path fraction where the finger stops, and for how long (ms). */
  pauses?: { at: number; ms: number }[];
  /** Pointer timestamp of the first event (page clock), ms. */
  start: number;
}

/** Turns a path into timed pen positions: steady pace with a gentle swing, holds with sub-0.35 m jitter. */
function timeline(path: Point[], t: TimingOptions, r: () => number): { time: number; x: number; z: number }[] {
  const ds = cumulative(path), total = ds.at(-1)!, out: { time: number; x: number; z: number }[] = [];
  const holds = [...(t.pauses ?? [])].sort((a, b) => a.at - b.at);
  const moving = t.duration, interval = t.interval ?? (() => 1000 / 60 + (r() - 0.5) * 1.2);
  // Pen distance after `elapsed` ms of movement: pace swings ±25% over the lap.
  const swing = (u: number) => u + 0.04 * Math.sin(u * Math.PI * 6);
  let clock = 0, held = 0, n = 0, hold = 0;
  for (;;) {
    const movingTime = clock - held, u = Math.min(1, movingTime / moving), s = swing(u) * total;
    const h = holds[hold];
    if (h && s >= h.at * total) {
      const p = samplePolyline(path, ds, h.at * total);
      for (let rest = 0; rest < h.ms; rest += interval(n++)) out.push({ time: t.start + clock + rest, x: p.x + (r() - 0.5) * 0.3, z: p.z + (r() - 0.5) * 0.3 });
      clock += h.ms; held += h.ms; hold++;
      continue;
    }
    const p = samplePolyline(path, ds, Math.min(total, s));
    out.push({ time: t.start + clock, x: p.x, z: p.z });
    if (u >= 1) break;
    clock += interval(n++);
  }
  return out;
}

/**
 * The page's projection of a pen position: a top-down ray through drawingRay on sectioned and terrain tracks (as
 * groundPoint does with its camera ray), the bare x/z otherwise. Null means the page would drop the event.
 */
function project(track: TrackDefinition, x: number, z: number, previous?: Point): TracePoint | null {
  const flat = { x: round(x, 0.001), z: round(z, 0.001) };
  if (!track.sections && !track.terrain) return flat;
  const hit = drawingRay({ origin: { x: flat.x, y: 2000, z: flat.z }, direction: { x: 0, y: -1, z: 0 } }, track, previous);
  if (!hit) return null;
  const out: TracePoint = { x: round(hit.x, 0.001), z: round(hit.z, 0.001) };
  if (hit.y !== undefined) out.y = round(hit.y, 0.001);
  if (hit.sectionId !== undefined) out.sectionId = hit.sectionId;
  if (hit.courseProgress !== undefined) out.courseProgress = round(hit.courseProgress, 0.001);
  return out;
}

/** One continuous touch: begin, moves, end. Drops positions the projection rejects, like the page. */
function touch(track: TrackDefinition, pen: { time: number; x: number; z: number }[], pointer: number, previous?: Point): TraceEvent[] {
  const events: TraceEvent[] = [];
  let last = previous;
  pen.forEach((p, i) => {
    const point = project(track, p.x, p.z, last), time = round(p.time, 0.01);
    if (i === pen.length - 1) { events.push({ op: 'end', pointer, time, ...(point ?? {}) }); return; }
    if (!point) return;
    events.push({ op: events.length ? 'move' : 'begin', pointer, time, ...point });
    last = point;
  });
  return events;
}

interface CaseSpec { id: string; note: string; sectors?: number; build: (ctx: Ctx) => TraceEvent[] }
interface Ctx { track: TrackDefinition; settings: DrawingSettings; r: () => number; start: number; duration: number }

const lapDuration = (track: TrackDefinition) => round(7000 + track.length * 2, 1);

/** A whole-lap touch from course distance `from` to `to` along the given path options. */
function lap(ctx: Ctx, o: Partial<PathOptions> & { pauses?: TimingOptions['pauses']; interval?: TimingOptions['interval']; startPoint?: Point; endPoints?: Point[]; share?: number }): TraceEvent[] {
  const path = penPath(ctx.track, { from: o.from ?? 0, to: o.to ?? ctx.track.length + 6, offset: o.offset, branches: o.branches, direction: o.direction });
  if (o.startPoint) path.unshift(o.startPoint);
  if (o.endPoints) path.push(...o.endPoints);
  const pen = timeline(path, { duration: ctx.duration * (o.share ?? 1), interval: o.interval, pauses: o.pauses, start: ctx.start }, ctx.r);
  return touch(ctx.track, pen, 1);
}

/** Course distance of the sharpest bend (largest heading change over 40 m). */
function sharpestBend(track: TrackDefinition) {
  const L = track.length, at = (s: number) => samplePolyline(track.centerline, track.distances, ((s % L) + L) % L);
  let best = { s: L / 2, turn: 0 };
  for (let s = 60; s < L - 60; s += 4) {
    const a = at(s - 20), b = at(s), c = at(s + 20);
    const turn = Math.abs(Math.atan2((b.x - a.x) * (c.z - b.z) - (b.z - a.z) * (c.x - b.x), (b.x - a.x) * (c.x - b.x) + (b.z - a.z) * (c.z - b.z)));
    if (turn > best.turn) best = { s, turn };
  }
  return best.s;
}

/** Signed turn direction at s (positive = left). */
function turnSign(track: TrackDefinition, s: number) {
  const L = track.length, at = (v: number) => samplePolyline(track.centerline, track.distances, ((v % L) + L) % L);
  const a = at(s - 15), b = at(s), c = at(s + 15);
  return Math.sign((b.x - a.x) * (c.z - b.z) - (b.z - a.z) * (c.x - b.x)) || 1;
}

const bump = (centre: number, half: number, size: number) => (s: number) => {
  const u = Math.abs(s - centre) / half;
  return u >= 1 ? 0 : size * 0.5 * (1 + Math.cos(Math.PI * u));
};

/** The centerline point with `left` m of road to the line, moved forward by whole half-millimetres until its
 * millimetre-rounded position projects to at most `left` m (the page rounds every event to 0.001 m). */
function atRoadLeft(track: TrackDefinition, left: number): Point {
  for (let nudge = 0; ; nudge += 0.0005) {
    const p = samplePolyline(track.centerline, track.distances, track.length - left + nudge), rounded = { x: round(p.x, 0.001), z: round(p.z, 0.001) };
    if (modulo(track.length - projectCourse(rounded, track).progress, track.length) <= left) return rounded;
  }
}

function baseCases(track: TrackDefinition): CaseSpec[] {
  const L = track.length, w = track.roadWidth, gateHalf = w / 2;
  const bend = sharpestBend(track), side = turnSign(track, bend);
  const specs: CaseSpec[] = [
    { id: 'clean', note: 'Centerline lap from the gate centre at 60 Hz, lifting 6 m past the line (route points stored in full).', build: ctx => lap(ctx, {}) },
    {
      id: 'lead-in-overshoot',
      note: `Starts ${GATE_RULES.leadIn - 8} m behind the line and ${GATE_RULES.lateralTolerance - 3} m beyond the gate end, then overshoots 20 m and wanders sideways (raw lead-in and ignored tail).`,
      build: ctx => lap(ctx, {
        startPoint: gatePoint(track, gateHalf + GATE_RULES.lateralTolerance - 3, -(GATE_RULES.leadIn - 8)), from: 4, to: L + 20,
        endPoints: [gatePoint(track, -6, 24), gatePoint(track, -14, 26), gatePoint(track, -18, 20)],
      }),
    },
    { id: 'lift-before-line', note: `Lifts 30 m before the line (closed onto the gate within ${GATE_RULES.closeDistance} m).`, build: ctx => lap(ctx, { to: L - 30, share: (L - 30) / L }) },
    {
      id: 'pauses-resting-finger',
      note: `Three resting-finger holds (0.3, 1.5 and 3 s, jitter under 0.35 m; counted as at most ${DRAWING_RULES.longestPause} s) at an irregular 30–120 Hz event rate with sub-millisecond coalesced pairs.`,
      build: ctx => lap(ctx, {
        pauses: [{ at: 0.2, ms: 300 }, { at: 0.5, ms: 1500 }, { at: 0.8, ms: 3000 }],
        interval: n => n % 37 === 5 ? 0.5 : 1000 / (30 + 90 * (0.5 + 0.5 * Math.sin(n * 0.11))),
      }),
    },
    {
      id: 'loose-human',
      note: 'Wandering hand-drawn line that cuts towards the inside of bends (seeded); may produce route hazards.',
      build: ctx => {
        const phase = ctx.r() * Math.PI * 2, wander = (s: number) => 0.35 * w * Math.sin(s / L * Math.PI * 2 * 5 + phase) + 0.12 * w * Math.sin(s / L * Math.PI * 2 * 13);
        const cut = bump(bend, 30, side * 0.8 * w);
        return lap(ctx, { offset: s => (s < 20 || s > L - 15 ? 0 : wander(s) + cut(s)) });
      },
    },
    {
      id: 'off-road',
      note: `A 60 m excursion 1.5 road widths outside the sharpest bend (raced on loose ground, kept as drawn).`,
      build: ctx => lap(ctx, { offset: bump(bend, 30, -side * 1.5 * w) }),
    },
    {
      id: 'inside-cut',
      note: 'Cuts 2.5 road widths inside the sharpest bend, across any protected infield (accepted; blocked stretches become hazards).',
      build: ctx => lap(ctx, { offset: bump(bend, 40, side * 2.5 * w) }),
    },
    { id: 'wrong-way', note: 'Draws the circuit backwards from the gate (rejected).', build: ctx => lap(ctx, { from: 0, to: -L - 6, direction: -1 }) },
    {
      id: 'reverse-u-turn',
      note: 'Draws the circuit backwards, then U-turns forward across the line (a finished but backward lap; rejected).',
      build: ctx => lap(ctx, { from: 0, to: -L + 12, direction: -1, endPoints: [gatePoint(track, 4, -14), gatePoint(track, 2, -4), gatePoint(track, 0, 6)] }),
    },
    { id: 'incomplete', note: 'Lifts at 60% of the lap (rejected or, on phones, would continue).', build: ctx => lap(ctx, { to: L * 0.6, share: 0.6 }) },
    { id: 'lift-too-early', note: `Lifts 60 m before the line, beyond the ${GATE_RULES.closeDistance} m closing distance (rejected).`, build: ctx => lap(ctx, { to: L - 60, share: (L - 60) / L }) },
    // OI-17 (NET-02.2a.5.1): the 40 m early-lift close is measured as road left to drive. Each lift ends on the
    // centerline at that road left (at most `left` m once the page rounds it to the millimetre), so the synthetic
    // closing step is the chord to the gate.
    ...[35, 40, 41].map(left => {
      const end = atRoadLeft(track, left), across = gateCoordinates(end, track).across;
      const gate = startGate(track), chord = distance(end, gatePoint(track, clamp(across, -gate.width / 2, gate.width / 2)));
      const limit = DRAWING_RULES.longestStepRoadWidths * w;
      // NET-02.2a.5.1.2 F1: a step within the touch-step limit is an ordinary step, so the road-left limit only
      // decides the verdict for a longer synthetic closing step (Golden Gate's 41 m case is accepted).
      const verdict = left <= GATE_RULES.closeDistance ? 'accepted'
        : chord <= limit ? 'accepted: a closing step within the touch-step limit is not lost contact, so the road-left limit does not apply'
        : `rejected: more than ${GATE_RULES.closeDistance} m of road left`;
      return {
        id: `lift-road-${left}`,
        note: `Lifts on the centerline with ${left} m of road left before the line; the closing step to the gate is ${chord.toFixed(2)} m${chord > limit ? `, over the ${limit} m touch-step limit` : `, within the ${limit} m touch-step limit on this gate`} (${verdict}).`,
        build: (ctx: Ctx) => lap(ctx, { to: L - left - 0.5, endPoints: [end], share: (L - left) / L }),
      };
    }),
    {
      id: 'start-outside',
      note: `First touch ${GATE_RULES.leadIn + 15} m behind the line, outside the start box (the session refuses the touch).`,
      build: ctx => lap(ctx, { startPoint: gatePoint(track, 0, -(GATE_RULES.leadIn + 15)), from: 2 }).slice(0, 1),
    },
    {
      id: 'lost-contact',
      note: `Skips ${2.5 * w} m between two events mid-lap, more than ${DRAWING_RULES.longestStepRoadWidths} road widths (rejected).`,
      build: ctx => {
        // Drop the events after mid-lap until the pen is 2.5 road widths away in a straight line (lost contact).
        const events = lap(ctx, {}), at = (e: TraceEvent) => e as { x: number; z: number };
        let travelled = 0, first = -1, last = -1;
        for (let i = 1; i < events.length - 1; i++) {
          travelled += Math.hypot(at(events[i]).x - at(events[i - 1]).x, at(events[i]).z - at(events[i - 1]).z);
          if (first < 0 && travelled >= L * 0.45) first = i;
          if (first >= 0 && Math.hypot(at(events[i]).x - at(events[first]).x, at(events[i]).z - at(events[first]).z) >= 2.5 * w) { last = i; break; }
        }
        return [...events.slice(0, first + 1), ...events.slice(last)];
      },
    },
  ];
  const branches: Branch[] = [...(track.hopShortcuts ?? []), ...(track.jumps ?? []).filter(j => (j as Partial<Branch>).branch)] as Branch[];
  for (const b of branches) {
    const kind = track.hopShortcuts?.some(h => h.id === b.id) ? 'hop' : 'jump';
    specs.push({ id: `${kind}-${b.id}`, note: `Centerline lap through the ${b.id} ${kind === 'hop' ? 'Hop lane' : 'authored jump/crest'} branch.`, build: ctx => lap(ctx, { branches: [b] }) });
  }
  return specs;
}

/** Phone sectors: overview, start, lift near each sector end, one retake 10 m back, final stroke over the line. */
function sectorCase(track: TrackDefinition, count: number): CaseSpec {
  return {
    id: `sectors-${count}`, sectors: count,
    note: `${count} phone sectors: lifts before each sector end and once mid-sector, continues from the glowing end (one continue retakes 10 m back), joined clocks across the sector zoom.`,
    build: ctx => {
      const L = track.length, events: TraceEvent[] = [{ op: 'start-sector' }];
      const live = new DrawingSession(track, count, 0, ctx.settings);
      applyEvent(live, events[0]);
      const stops = [...Array.from({ length: count - 1 }, (_, i) => L * (i + 1) / count - 6), L * 0.45].sort((a, b) => a - b).concat([L + 6]);
      let from = 0, clock = ctx.start;
      stops.forEach((to, i) => {
        const retake = i === 1 ? 10 : 0, path = penPath(track, { from: from - retake, to });
        const pen = timeline(path, { duration: ctx.duration * (to - from + retake) / L, start: clock }, ctx.r);
        const stroke = touch(track, pen, i + 1, live.last);
        if (i > 0) {
          // The page continues from the candidate sample nearest the touch (on screen; top-down here); the trace records it.
          const first = stroke[0] as TraceEvent & { pointer: number; time: number; x: number; z: number };
          let best = -1, bestGap = Infinity;
          for (const k of live.continueCandidates()) { const p = live.samples[k], gap = Math.hypot(p.x - first.x, p.z - first.z); if (gap < bestGap) { bestGap = gap; best = k; } }
          const { op: _op, ...body } = first;
          stroke[0] = { ...body, op: 'continue', sample: best };
        }
        for (const e of stroke) applyEvent(live, e);
        events.push(...stroke);
        from = to; clock = (stroke.at(-1) as { time: number }).time + 900;
      });
      return events;
    },
  };
}

export const drawingSettings = (zoomPerSector: Readonly<Record<number, number>>, retakeMetres: number): DrawingSettings =>
  ({ zoomPerSector: { ...zoomPerSector }, retakeMetres });

/** Builds every case for one circuit and records what the current compiler makes of it. */
export function recordCircuit(track: TrackDefinition, settings: DrawingSettings): DrawingFile {
  const specs = baseCases(track), sectors = phoneDrawingSectors[track.id] ?? 1;
  if (sectors > 1) specs.push(sectorCase(track, sectors));
  const cases = specs.map(spec => {
    const r = random(`${track.id}:${spec.id}`), ctx: Ctx = { track, settings, r, start: round(1000 + r() * 20000, 0.01), duration: lapDuration(track) };
    // Record from the decoded events, exactly what the test replays.
    const stored = encodeEvents(spec.build(ctx)), sectors = spec.sectors ?? 1;
    return { id: spec.id, note: spec.note, sectors, events: stored, expected: replay(track, settings, { sectors, events: decodeEvents(stored) }, isFullCase(spec.id)) };
  });
  return { traceVersion: DRAWING_TRACE_VERSION, compilerVersion: COMPILER_VERSION, rulesVersion: RULES.version, trackId: track.id, trackVersion: track.version, settings, cases };
}

/** One coverage row per case for index.json. */
export function coverage(file: DrawingFile) {
  return file.cases.map(c => {
    const last = c.expected.at(-1);
    const result = last?.kind === 'compile' ? last.result : undefined;
    return {
      case: c.id, sectors: c.sectors, events: c.events.op.length,
      outcome: !last ? 'none' : last.kind === 'compile' ? (result!.ok ? 'accepted' : 'rejected') : last.kind,
      ...(result && !result.ok ? { message: result.message } : {}),
      ...(result?.ok ? { hazards: result.route.hazards?.length ?? 0, jumps: result.route.jumps ?? [], hopShortcuts: (result.route.hopShortcuts ?? []).map(h => (h as { id?: string }).id ?? '') } : {}),
    };
  });
}

export const registeredTracks = () => circuits.map(c => c.track);
