// U3.1.1: reference vectors for the offline logic the Unity `Game` assembly ports, recorded from the web game's own
// TypeScript into fixtures/native/ (format and known differences: fixtures/native/README.md).
// Usage (re-record after any rules, compiler, contact, computer, track, save or race-camera change):
//   node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/native-vectors.ts [--write]
// Without --write it regenerates and compares; a difference exits 1.
// Everything runs under the Q146 math twin (tools/determinism/harness.ts), because drawings and completed lines feed the
// compiler. Game modules are imported inside the task, after the loader hooks below are in place.
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { registerHooks } from 'node:module';
import { pathToFileURL } from 'node:url';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import type { ChallengeEvidence, ChallengeId, ChallengeRaceConfig } from '../src/core/challenges';
import type { LapRecord } from '../src/core/lap-replay';
import type { Progression, ProgressEvidence } from '../src/core/progression';
import type { CompiledRoute, DrawSample, DrawingTrim, Point, RaceEvent, RaceState, RouteResult, TrackDefinition } from '../src/core/types';
import type { CompileRequest, DrawingSession, StrokeEnd } from '../src/drawing/session';
import type { CourseFrame, RacePose, Vec3 } from '../src/presentation/race-camera';
import type { SavedTournament } from '../src/presentation/tournament-storage';
import type { TutorialProgress } from '../src/app/tutorial';
import type { DrawingFile, TraceEvent } from './drawing-traces';
import { runDeterministicTask, type DeterministicContext } from './determinism/harness';

export const NATIVE_VECTOR_VERSION = 1;
export type VectorKind = 'normal' | 'edge' | 'rejected';
/** One recorded call: `fn` names the web function (or a documented rule), `expected` is exactly what it returned. */
export interface VectorCase { id: string; kind: VectorKind; fn: string; input: unknown; expected: unknown; difference?: string }
export interface VectorFile { version: number; module: string; shared?: Record<string, unknown>; cases: VectorCase[] }
export interface VectorIndex {
  version: number; math: string;
  versions: { rules: number; compiler: number; contact: number; computer: number };
  trackChecksums: Record<string, string>;
  files: { file: string; sha256: string; functions: string[]; cases: Record<VectorKind, number> }[];
}

const ROOT = new URL('../', import.meta.url);
const DIRECTORY = new URL('fixtures/native/', ROOT);

// ---------------------------------------------------------------------------------------------------------------
// Encoding

/** JSON with member order kept, -0 written as -0, and Infinity/NaN as strings (JSON has no form for them). */
function encode(value: unknown): string {
  const rawJSON = (JSON as unknown as { rawJSON(text: string): unknown }).rawJSON;
  return JSON.stringify(value, (_key, v: unknown) => typeof v !== 'number' ? v : Object.is(v, -0) ? rawJSON('-0') : Number.isFinite(v) ? v : String(v));
}

/** Drawing samples as rows in this column order; missing values are null and trailing nulls are left out. */
const SAMPLE_FIELDS = ['x', 'z', 'time', 'inputTime', 'y', 'courseProgress', 'sectionId'] as const;
function row(point: object): unknown[] {
  const out: unknown[] = SAMPLE_FIELDS.map(field => (point as Record<string, unknown>)[field] ?? null);
  while (out.length && out.at(-1) === null) out.pop();
  return out;
}
const rows = (points: readonly object[]) => points.map(row);
const ROUTE_FIELDS = ['x', 'z', 'distance', 'desiredSpeed', 'curvature'] as const;
const routeRows = (route: CompiledRoute) => route.points.map(p => ROUTE_FIELDS.map(field => p[field]));

class Recorder {
  readonly cases: VectorCase[] = [];
  readonly shared: Record<string, unknown> = {};
  constructor(readonly module: string) {}
  /** Copies both sides now, so later changes to live objects cannot alter a recorded case. */
  add(kind: VectorKind, id: string, fn: string, input: unknown, expected: unknown, difference?: string) {
    if (this.cases.some(c => c.id === id)) throw new Error(`${this.module}: duplicate case ${id}`);
    this.cases.push({ id, kind, fn, input: structuredClone(input), expected: structuredClone(expected ?? null), ...(difference ? { difference } : {}) });
  }
  text() {
    const file: VectorFile = { version: NATIVE_VECTOR_VERSION, module: this.module, ...(Object.keys(this.shared).length ? { shared: this.shared } : {}), cases: this.cases };
    return encode(file);
  }
}

/**
 * Rules that exist only inline in src/main.ts or scene.ts are copied here (marked "copied") and their source text is
 * pinned, as tests/unit/reference-saves.test.ts does: a change there stops the recorder until the copy follows.
 */
function pin(file: string, ...texts: string[]) {
  const source = readFileSync(new URL(file, ROOT), 'utf8');
  for (const text of texts) if (!source.includes(text)) throw new Error(`${file} no longer contains the pinned rule: ${text}`);
}

/** The largest double below a positive finite number. */
function below(value: number) {
  const view = new DataView(new ArrayBuffer(8));
  view.setFloat64(0, value); view.setBigUint64(0, view.getBigUint64(0) - 1n);
  return view.getFloat64(0);
}

// ---------------------------------------------------------------------------------------------------------------
// The recording task (runs in the determinism worker)

/** Node lacks two things Vite provides: JSON imports without attributes, and import.meta.env (for asset URLs only). */
function installLoader() {
  registerHooks({
    load(url, context, next) {
      if (url.includes('/src/') && url.endsWith('.json')) return { format: 'module', shortCircuit: true, source: `export default ${readFileSync(new URL(url), 'utf8')}` };
      const loaded = next(url, context);
      if (!url.includes('/src/') || !url.endsWith('.ts') || !loaded.source) return loaded;
      const text = typeof loaded.source === 'string' ? loaded.source : new TextDecoder().decode(loaded.source as Uint8Array);
      return text.includes('import.meta.env') ? { ...loaded, source: text.replaceAll('import.meta.env', "({ BASE_URL: '/' })") } : loaded;
    },
  });
}

/** One browser-like store for the readers that use the global localStorage. */
const store = { data: new Map<string, string>(), /** Every call throws (full or blocked). */ blocked: false, /** Reading `localStorage` itself throws. */ absent: false };
function installStorage() {
  const guard = () => { if (store.blocked) throw new Error('storage unavailable'); };
  const storage = {
    getItem: (key: string) => { guard(); return store.data.get(key) ?? null; },
    setItem: (key: string, value: string) => { guard(); store.data.set(key, value); },
    removeItem: (key: string) => { guard(); store.data.delete(key); },
  };
  Object.defineProperty(globalThis, 'localStorage', { configurable: true, get: () => { if (store.absent) throw new Error('storage not allowed'); return storage; } });
}

export default async function record(context: DeterministicContext): Promise<Record<string, string>> {
  installLoader(); installStorage();
  const game = await loadGame();
  const out: Record<string, string> = {};
  for (const build of [drawingSession, sectors, partialLine, rampWarnings, lapRecorder, progression, challenges, tournamentResume, tutorial, raceCamera, saves]) {
    const recorder = await build(game);
    out[recorder.module] = recorder.text();
  }
  const files = Object.entries(out).map(([module, text]) => {
    const cases = (JSON.parse(text) as VectorFile).cases, count = (kind: VectorKind) => cases.filter(c => c.kind === kind).length;
    return { file: `${module}.json.gz`, sha256: createHash('sha256').update(text).digest('hex'), functions: [...new Set(cases.map(c => c.fn))].sort(), cases: { normal: count('normal'), edge: count('edge'), rejected: count('rejected') } };
  });
  const index: VectorIndex = {
    version: NATIVE_VECTOR_VERSION, math: 'q146',
    versions: { rules: game.rules.RULES.version, compiler: game.route.COMPILER_VERSION, contact: game.contact.CONTACT_RULES.version, computer: game.computer.COMPUTER_VERSION },
    trackChecksums: { ...context.trackChecksums }, files,
  };
  out.index = `${JSON.stringify(index, null, 2)}\n`;
  return out;
}

async function loadGame() {
  return {
    rules: await import('../src/core/rules'), route: await import('../src/core/route'), contact: await import('../src/core/vehicle-contact'),
    computer: await import('../src/core/computer'), circuits: await import('../src/content/circuits'), geometry: await import('../src/core/geometry'),
    session: await import('../src/drawing/session'), sectors: await import('../src/core/drawing-sectors'), mode: await import('../src/app/drawing-mode'),
    partial: await import('../src/core/partial-line'), ramps: await import('../src/core/ramp-warnings'), laps: await import('../src/core/lap-replay'),
    lapStorage: await import('../src/presentation/lap-storage'), race: await import('../src/core/local-race'), simulation: await import('../src/core/simulation'),
    support: await import('../src/core/support'), progression: await import('../src/core/progression'), progressionStorage: await import('../src/presentation/progression-storage'),
    challenges: await import('../src/core/challenges'), challengeStorage: await import('../src/presentation/challenge-storage'),
    series: await import('../src/core/series'), tournament: await import('../src/core/tournament'), tournamentStorage: await import('../src/presentation/tournament-storage'),
    tutorial: await import('../src/app/tutorial'), camera: await import('../src/presentation/race-camera'), settings: await import('../src/presentation/race-settings'),
    graphics: await import('../src/presentation/graphics'), themes: await import('../src/presentation/themes'),
    traces: await import('./drawing-traces'), challengeLines: await import('../tests/fixtures/challenge-lines'),
  };
}
type Game = Awaited<ReturnType<typeof loadGame>>;

const trackOf = (game: Game, id: string): TrackDefinition => {
  const circuit = game.circuits.circuits.find(c => c.id === id);
  if (!circuit) throw new Error(`Unknown circuit ${id}`);
  return circuit.track;
};
function compile(game: Game, samples: DrawSample[], track: TrackDefinition): CompiledRoute {
  const result = game.route.compileRoute(samples, track);
  if (!result.ok) throw new Error(`${track.id}: ${result.message}`);
  return result.route;
}
/** A compiler answer without its point lists: digests as in fixtures/reference/drawing (tools/drawing-traces.ts). */
function compiled(game: Game, result: RouteResult) {
  if (!result.ok) return { ok: false, message: result.message, point: result.point, section: result.section };
  const { points, ...route } = result.route, { digest } = game.traces, trim = result.drawing;
  return { ok: true, route: { ...route, points: digest(points) }, trim: trim && { leadIn: digest(trim.leadIn), tail: digest(trim.tail), joined: trim.joined } };
}

// ---------------------------------------------------------------------------------------------------------------
// 1. Drawing session

const readTraces = (id: string) => JSON.parse(gunzipSync(readFileSync(new URL(`fixtures/reference/drawing/${id}.json.gz`, ROOT))).toString('utf8')) as DrawingFile;
const drawingSettingsOf = (game: Game) => game.traces.drawingSettings(game.themes.sectorDrawingAppearance.zoomPerSector, game.themes.sectorDrawingAppearance.retakeMetres);

/** Drives a live session and records every call with its result and the state after it. */
class SessionScript {
  readonly steps: Record<string, unknown>[] = [];
  readonly session: DrawingSession;
  private pending?: { request: CompileRequest; result: RouteResult; progress: number };
  constructor(private readonly game: Game, readonly track: TrackDefinition, readonly sectorCount: number) {
    this.session = new game.session.DrawingSession(track, sectorCount, 0, drawingSettingsOf(game));
  }
  private state() {
    const s = this.session, samples = this.game.traces.digest(s.samples);
    return { pointer: s.pointer, samples: { count: samples.count, sha256: samples.sha256 }, revision: s.revision, dirty: s.dirty, preview: !!s.preview, overview: s.overview, sectorMode: s.sectorMode, zoom: s.zoom,
      sectorIndex: s.sectorIndex, sectorStarts: s.sectorStarts, strokeStarts: s.strokeStarts, canContinue: s.canContinue, view: s.sectorView(true) ?? null };
  }
  private step<T>(op: string, args: Record<string, unknown>, result: T): T { this.steps.push(structuredClone({ op, ...args, result: result ?? null, state: this.state() })); return result; }

  restart(index: number) { return this.step('restartSector', { index }, this.session.restartSector(index)); }
  whole() { return this.step('chooseWhole', {}, this.session.chooseWhole()); }
  undo() { return this.step('undo', {}, this.session.undo()); }
  cancel() { return this.step('cancel', {}, this.session.cancel()); }
  candidates() { return this.step('continueCandidates', {}, this.session.continueCandidates()); }
  restore(samples: readonly DrawSample[]) { this.session.restore(samples); this.step('restore', { samples: rows(samples) }, null); }
  begin(pointer: number, point: Point, time: number) { return this.step('begin', { pointer, point: row(point), time }, this.session.begin(pointer, point, time)); }
  /** Moves reach the session only for the pointer that owns the stroke, as the page does. */
  moves(pointer: number, points: readonly DrawSample[]) {
    if (this.session.pointer === pointer) for (const { time, ...point } of points) this.session.add(point, time);
    this.step('moves', { pointer, points: rows(points) }, null);
  }
  continueFrom(sample: number, pointer: number, time: number, point: Point | null) {
    this.session.continueFrom(sample, pointer, time, point);
    this.step('continueFrom', { sample, pointer, time, point: point && row(point) }, null);
  }
  /** Lifts, and compiles what the session hands over at that moment (the page posts a copy to its worker). */
  end(pointer: number, point: Point | null, time: number): StrokeEnd | null {
    const end = this.session.end(pointer, point, time);
    this.pending = end?.kind === 'compile' ? { request: end.request, progress: end.progress, result: this.game.route.compileRoute(structuredClone(end.request.samples), this.track) } : undefined;
    this.step('end', { pointer, point: point && row(point), time }, end && { kind: end.kind, progress: end.progress });
    return end;
  }
  /** Delivers the compile reply, optionally as a reply to another turn, revision or venue. */
  accept(change: Partial<Pick<CompileRequest, 'turn' | 'revision' | 'venue'>> = {}) {
    if (!this.pending) throw new Error('No compile to accept');
    const { request, result, progress } = this.pending, outcome = this.session.accept({ ...request, ...change }, result, progress);
    const seen = outcome.kind === 'preview' ? { kind: outcome.kind } : outcome;
    return this.step('accept', { change, compiled: compiled(this.game, result) }, seen);
  }
  /** One recorded touch (begin or continue, moves, end), shifted in time; `sample` overrides where it continues. */
  touch(events: readonly TraceEvent[], shift = 0, sample?: number) {
    const first = events[0], moves = events.filter(e => e.op === 'move'), end = events.at(-1)!;
    if (first.op === 'continue') this.continueFrom(sample ?? first.sample, first.pointer, first.time + shift, pointOf(first));
    else if (first.op === 'begin') this.begin(first.pointer, pointOf(first)!, first.time + shift);
    else throw new Error(`A touch cannot start with ${first.op}`);
    if (moves.length) this.moves(first.pointer, moves.map(e => ({ ...pointOf(e)!, time: (e as { time: number }).time + shift })));
    if (end.op !== 'end') return null;
    const result = this.end(end.pointer, pointOf(end), end.time + shift);
    if (result?.kind === 'compile') this.accept();
    return result;
  }
  save(recorder: Recorder, kind: VectorKind, id: string, difference?: string) {
    recorder.add(kind, id, 'DrawingSession', { trackId: this.track.id, sectors: this.sectorCount, steps: this.steps.map(({ result: _result, state: _state, ...call }) => call) },
      { steps: this.steps.map(({ result, state }) => ({ result, state })), samples: rows(this.session.samples) }, difference);
  }
}
function pointOf(e: TraceEvent): Point | null {
  const { x, z, y, sectionId, courseProgress } = e as Partial<Point>;
  if (x === undefined || z === undefined) return null;
  return { x, z, ...(y === undefined ? {} : { y }), ...(sectionId === undefined ? {} : { sectionId }), ...(courseProgress === undefined ? {} : { courseProgress }) };
}
/** Splits a recorded case into its touches (sector overview events left out). */
function touchesOf(game: Game, file: DrawingFile, id: string): TraceEvent[][] {
  const item = file.cases.find(c => c.id === id);
  if (!item) throw new Error(`${file.trackId} has no case ${id}`);
  const touches: TraceEvent[][] = [];
  for (const e of game.traces.decodeEvents(item.events)) {
    if (e.op === 'begin' || e.op === 'continue') touches.push([e]);
    else if (e.op === 'move' || e.op === 'end') touches.at(-1)!.push(e);
  }
  return touches;
}

function drawingSession(game: Game) {
  const out = new Recorder('drawing-session'), settings = drawingSettingsOf(game), { DrawingSession } = game.session;
  Object.assign(out.shared, { settings, sampleFields: SAMPLE_FIELDS, candidateFields: ['sample', 'screenX', 'screenY'] });

  // Every U0.4 drawing replayed under the twin: the stored files hold native-math results.
  const lift = DrawingSession.prototype.end;
  for (const { track } of game.circuits.circuits) {
    const file = readTraces(track.id);
    for (const item of file.cases) {
      const handed: unknown[][][] = [];
      DrawingSession.prototype.end = function (...args) { const end = lift.apply(this, args); if (end?.kind === 'compile') handed.push(rows(end.request.samples)); return end; };
      let steps;
      try { steps = game.traces.replay(track, settings, { sectors: item.sectors, events: game.traces.decodeEvents(item.events) }, false); }
      finally { DrawingSession.prototype.end = lift; }
      const expected = steps.map(step => {
        if (step.kind !== 'compile') return step;
        const { result, input, ...rest } = step;
        if (!result.ok) return { ...rest, samples: input, compiled: result };
        const { points, ...route } = result.route, { count, fields, sha256 } = points as { count: number; fields: string[]; sha256: string }, trim = result.drawing as DrawingTrim | undefined;
        return { ...rest, samples: input, compiled: { ok: true, route: { ...route, points: { count, fields, sha256 } }, trim: trim && { leadIn: game.traces.digest(trim.leadIn), tail: game.traces.digest(trim.tail), joined: trim.joined } } };
      });
      const last = steps.at(-1)!, accepted = last.kind === 'compile' && last.result.ok;
      out.add(accepted ? 'normal' : 'rejected', `u04/${track.id}/${item.id}`, 'replayDrawing', { trackId: track.id, file: `reference/drawing/${track.id}.json.gz`, case: item.id, sectors: item.sectors },
        { steps: expected, ...(item.sectors > 1 ? { samples: handed } : {}) }, ['wrong-way', 'reverse-u-turn'].includes(item.id) ? 'PAR-071' : undefined);
    }
  }

  // Sector tools: undo, restart, retake. Santa Monica has two sectors, San Diego Fleet three, LAX four.
  const fleet = readTraces('san-diego-fleet'), fleetTrack = trackOf(game, 'san-diego-fleet'), fleetTouches = touchesOf(game, fleet, 'sectors-3');
  {
    const s = new SessionScript(game, fleetTrack, 3);
    s.restart(0); s.touch(fleetTouches[0]); s.candidates(); s.touch(fleetTouches[1]);
    if (s.undo() !== 'continue') throw new Error('The second touch should undo to a continuing line');
    s.touch(fleetTouches[1], 4000);
    s.undo(); s.undo(); s.undo(); s.restart(0);
    s.save(out, 'edge', 'sector-undo-to-restart');
  }
  {
    const s = new SessionScript(game, fleetTrack, 3), last = fleetTouches.length - 1;
    s.restart(0); fleetTouches.slice(0, last).forEach(t => s.touch(t));
    const index = s.session.sectorStarts.length - 1, drawn = s.session.samples.slice(), join = s.session.sectorStarts[index];
    if (index < 1) throw new Error('The recorded line should reach a later sector');
    s.restart(index); s.candidates(); s.undo();
    // Draw that sector again over the same path, 9 s later, then finish with the last recorded touch.
    const again = drawn.slice(join + 1).map(({ inputTime, ...p }: DrawSample & { inputTime?: number }) => ({ ...p, time: inputTime! + 9000 })), lifted = again.at(-1)!;
    s.continueFrom(join, 31, again[0].time - 16, drawn[join]); s.moves(31, again); s.end(31, null, lifted.time + 16);
    s.touch(fleetTouches[last], 9000);
    if (!s.session.preview) throw new Error('The redrawn sector should complete the lap');
    s.save(out, 'edge', 'sector-restart-later-sector');
  }
  for (const [id, sectorCount] of [['santa-monica', 2], ['lax', 4]] as const) {
    const s = new SessionScript(game, trackOf(game, id), sectorCount), touches = touchesOf(game, readTraces(id), `sectors-${sectorCount}`);
    s.restart(0); s.touch(touches[0]);
    // Retake from well behind the glowing end, then finish the recorded touches from where they expect the line.
    const candidates = s.candidates(), back = candidates[Math.floor(candidates.length / 2)], end = (touches[0].at(-1) as { time: number }).time;
    s.continueFrom(back, 21, end + 700, s.session.samples[back]);
    s.moves(21, s.session.samples.slice(Math.max(0, back - 1), back + 1).map((p, i) => ({ x: p.x + 0.4 * (i + 1), z: p.z, time: end + 716 + i * 16 })));
    s.end(21, null, end + 760);
    s.undo();
    s.save(out, 'edge', `sector-retake-${id}`);
  }
  {
    // The overview offers the whole lap instead; the same touches then make one stroke.
    const track = trackOf(game, 'santa-monica'), s = new SessionScript(game, track, 2);
    s.whole(); s.whole(); s.touch(touchesOf(game, readTraces('santa-monica'), 'clean')[0]);
    s.save(out, 'edge', 'choose-whole-lap');
  }

  // Interrupted strokes.
  const newport = readTraces('coastal-launch'), newportTrack = trackOf(game, 'coastal-launch'), clean = touchesOf(game, newport, 'clean')[0];
  const cut = (touch: readonly TraceEvent[], share: number) => touch.slice(0, Math.floor(touch.length * share));
  {
    const s = new SessionScript(game, newportTrack, 1);
    s.cancel(); s.touch(cut(clean, 0.4)); s.cancel(); s.cancel(); s.touch(clean, 6000);
    s.save(out, 'edge', 'cancel-clears-a-new-lap');
  }
  {
    const s = new SessionScript(game, fleetTrack, 3);
    s.restart(0); s.touch(fleetTouches[0]); s.touch(cut(fleetTouches[1], 0.5)); s.cancel(); s.touch(fleetTouches[1], 3000);
    s.save(out, 'edge', 'cancel-restores-a-continued-line');
  }

  // A saved stroke: restore keeps only x, z and time, then continues from its end with raw timing.
  const samplesOf = (events: readonly TraceEvent[]) => events.map(e => ({ ...pointOf(e)!, time: (e as { time: number }).time }));
  for (const [id, share] of [['coastal-launch', 0.6], ['snowy-tahoe', 0.45]] as const) {
    const track = trackOf(game, id), stroke = touchesOf(game, readTraces(id), 'clean')[0], saved = samplesOf(cut(stroke, share)), s = new SessionScript(game, track, 1);
    s.restore(saved);
    const rest = stroke.slice(saved.length), at = saved.length - 1, start = 250_000 - (rest[0] as { time: number }).time;
    s.candidates(); s.continueFrom(at, 5, 250_000 - 16, saved[at]);
    s.moves(5, samplesOf(rest.slice(0, -1)).map(p => ({ ...p, time: p.time + start })));
    const last = rest.at(-1)! as { time: number };
    s.end(5, pointOf(rest.at(-1)!), last.time + start); s.accept();
    s.save(out, 'edge', `restore-whole-lap-${id}`);
  }
  {
    const s = new SessionScript(game, fleetTrack, 3), full = samplesOf(touchesOf(game, fleet, 'clean')[0]);
    s.restore(full.slice(0, Math.floor(full.length * 0.55))); s.restart(1); s.restore([]);
    s.save(out, 'edge', 'restore-in-sectors');
  }

  // Timestamps that go backwards or repeat, and points that do not move.
  {
    const s = new SessionScript(game, newportTrack, 1), stroke = samplesOf(cut(clean, 0.1)), at = stroke.at(-1)!;
    s.begin(1, stroke[0], stroke[0].time); s.moves(1, stroke.slice(1));
    s.moves(1, [{ ...at, time: at.time - 5 }, { ...at }, { x: at.x + 0.0005, z: at.z, time: at.time }, { x: at.x + 0.2, z: at.z, time: at.time }, { x: at.x + 0.2, z: at.z, time: at.time + 8 }]);
    s.moves(2, [{ x: at.x + 5, z: at.z, time: at.time + 20 }]);
    s.end(2, at, at.time + 30);
    s.save(out, 'rejected', 'out-of-order-and-foreign-touches');
  }
  {
    const s = new SessionScript(game, fleetTrack, 3), first = fleetTouches[0], end = first.at(-1) as { time: number };
    s.restart(0); s.touch(first);
    const at = s.session.samples.length - 1, p = s.session.samples[at];
    s.continueFrom(at, 9, end.time + 500, null);
    s.moves(9, [{ x: p.x + 1, z: p.z, time: end.time + 480 }, { x: p.x + 1, z: p.z, time: end.time + 500 }, { x: p.x + 2.5, z: p.z, time: end.time + 516 }]);
    s.undo(); s.restart(0); s.restart(-1);
    s.end(9, null, end.time + 540); s.restart(3); s.restart(-1);
    s.save(out, 'rejected', 'sector-tools-refused');
  }
  {
    const s = new SessionScript(game, newportTrack, 1), gate = newportTrack.start;
    s.begin(1, { x: gate.x + 200, z: gate.z + 200 }, 1000); s.whole(); s.undo(); s.restart(0); s.cancel(); s.end(1, null, 1200);
    s.save(out, 'rejected', 'nothing-to-act-on');
  }

  // Replies that arrive too late, or for another driver, line or circuit.
  {
    const s = new SessionScript(game, newportTrack, 1), end = clean.at(-1) as { pointer: number; time: number };
    s.touch(clean.slice(0, -1)); s.end(end.pointer, pointOf(clean.at(-1)!), end.time);
    s.accept({ turn: 1 }); s.accept({ revision: s.session.revision - 1 }); s.accept({ venue: 'coastal-launch:7' });
    s.begin(3, pointOf(clean[0])!, end.time + 100); s.accept({ revision: s.session.revision }); s.cancel(); s.accept();
    s.save(out, 'rejected', 'stale-compile-replies');
  }
  // Phone sectors: a rejected line that crossed the finish shows its reason, one that did not simply continues. A lap
  // drawn backwards never crosses it forwards, so the web shows only its usual hint to continue (related to PAR-071).
  for (const id of ['wrong-way', 'reverse-u-turn', 'incomplete', 'inside-cut'] as const) {
    const s = new SessionScript(game, trackOf(game, 'santa-monica'), 2);
    s.restart(0); s.touch(touchesOf(game, readTraces('santa-monica'), id)[0]);
    s.save(out, id === 'inside-cut' ? 'edge' : 'rejected', `sectors-${id}`, id === 'wrong-way' || id === 'reverse-u-turn' ? 'PAR-071' : undefined);
  }

  // Copied from src/main.ts continueStroke: which sample a new touch grabs, from on-screen positions in CSS pixels.
  pin('src/main.ts', 'for (const i of drawing.continueCandidates()) {', 'px = Math.hypot(p.x - e.clientX, p.y - e.clientY);', 'if (px < bestPx - 0.5) { bestPx = px; best = i; }', 'if (best < 0 || bestPx > sectorDrawingAppearance.continueRadiusPx)');
  const radius = game.themes.sectorDrawingAppearance.continueRadiusPx;
  out.shared.continueRadiusPx = radius;
  const pick = (kind: VectorKind, id: string, screen: [number, number, number][], x: number, y: number) => {
    let best = -1, bestPx = Infinity;
    for (const [i, sx, sy] of screen) { const px = Math.hypot(sx - x, sy - y); if (px < bestPx - 0.5) { bestPx = px; best = i; } }
    out.add(kind, id, 'pickContinueSample', { candidates: screen, touch: [x, y] }, best < 0 || bestPx > radius ? null : best);
  };
  const line: [number, number, number][] = [[40, 300, 200], [39, 296, 200], [38, 291, 201], [37, 285, 203]];
  pick('normal', 'continue-at-the-end', line, 303, 198); pick('normal', 'continue-behind-the-end', line, 286, 204);
  pick('edge', 'continue-prefers-later-within-half-a-pixel', [[12, 100, 100], [11, 100.5, 100]], 100.75, 100);
  pick('edge', 'continue-exactly-on-the-radius', [[5, 100, 100]], 100 + radius, 100);
  pick('rejected', 'continue-outside-the-radius', [[5, 100, 100]], 100 + radius + 0.001, 100); pick('rejected', 'continue-without-samples', [], 100, 100);
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 2. Sectors

function sectors(game: Game) {
  const out = new Recorder('sectors'), { drawingSectors, sectorAt, drawnProgress, upcomingCourse, joinSectorTail, sectorSampleDuration } = game.sectors, { phoneDrawingSectors } = game.circuits;
  Object.assign(out.shared, { sampleFields: SAMPLE_FIELDS, visitFields: ['point', 'progress'], phoneDrawingSectors });
  for (const { id, track } of game.circuits.circuits) for (const count of [1, 2, 3, 4]) out.add('normal', `split/${id}/${count}`, 'drawingSectors', { trackId: id, count }, drawingSectors(track, count));
  const newport = trackOf(game, 'coastal-launch'), fleet = trackOf(game, 'san-diego-fleet');
  for (const count of [-1, 0, 1.49, 2.5, 3.5, 9]) out.add('edge', `split/rounded-count/${count}`, 'drawingSectors', { trackId: fleet.id, count }, drawingSectors(fleet, count));

  const split = drawingSectors(fleet, 3);
  const positions: [VectorKind, number][] = [['normal', 10], ['normal', (split[1].from + split[1].to) / 2], ['edge', -5], ['edge', 0], ['edge', below(split[0].to)], ['edge', split[0].to], ['edge', split[1].to], ['edge', fleet.length], ['edge', fleet.length + 50]];
  positions.forEach(([kind, progress], i) => out.add(kind, `sector-at/${i}`, 'sectorAt', { trackId: fleet.id, count: 3, progress }, sectorAt(split, progress).index));

  // Progress along partial drawings, with the visits the session uses to find where each sector begins.
  for (const id of ['coastal-launch', 'canyon-south-rim', 'san-diego-fleet', 'lax']) {
    const track = trackOf(game, id), points = touchesOf(game, readTraces(id), 'clean')[0].map(e => pointOf(e)!);
    const progress = (kind: VectorKind, name: string, part: Point[]) => {
      const visits: [number, number][] = [], value = drawnProgress(part, track, (index, at) => visits.push([index, at]));
      out.add(kind, `progress/${id}/${name}`, 'drawnProgress', { trackId: id, points: rows(part.map(p => ({ ...p }))) }, { progress: value, visits });
    };
    progress('normal', 'half', points.slice(0, Math.floor(points.length / 2)));
    progress('edge', 'one-point', points.slice(0, 1)); progress('edge', 'whole-lap', points);
    progress('edge', 'backwards', points.slice(0, Math.floor(points.length / 3)).reverse()); progress('rejected', 'no-points', []);
  }
  for (const [kind, id, from, ahead, step] of [['normal', 'inside-the-lap', 100, 200, undefined], ['edge', 'before-the-line', -12, 60, undefined], ['edge', 'across-the-line', newport.length - 20, 60, undefined], ['edge', 'longer-than-a-lap', 0, 5000, 10]] as const)
    out.add(kind, `upcoming/${id}`, 'upcomingCourse', { trackId: newport.id, from, ahead, ...(step ? { step } : {}) }, rows(upcomingCourse(newport, from, ahead, step)));

  // The last five metres of a lifted stroke are retimed at the pace the finger came in with.
  const stroke = (count: number, spacing: number, ms: (i: number) => number) => { let time = 1000; return Array.from({ length: count }, (_, i): DrawSample => { if (i) time += ms(i); return { x: i * spacing, z: Math.sin(i / 5) * 2, time }; }); };
  const joins: [VectorKind, string, DrawSample[], number?][] = [
    ['normal', 'steady', stroke(40, 0.9, () => 16)], ['normal', 'slows-to-lift', stroke(40, 0.9, i => i > 33 ? 16 + (i - 33) * 30 : 16)],
    ['edge', 'preserved-samples-keep-their-time', stroke(40, 0.9, i => i > 33 ? 90 : 16), 38], ['edge', 'approach-shorter-than-a-metre', stroke(6, 1.1, () => 20)],
    ['edge', 'two-samples', stroke(2, 3, () => 40)], ['edge', 'resting-finger', stroke(3, 0.01, () => 200)], ['rejected', 'one-sample', stroke(1, 1, () => 16)],
  ];
  for (const [kind, id, samples, preserved] of joins) {
    const live = structuredClone(samples), pace = joinSectorTail(live, preserved);
    out.add(kind, `join/${id}`, 'joinSectorTail', { samples: rows(samples), preserved: preserved ?? 0 }, { msPerMetre: pace ?? null, samples: rows(live) });
  }
  const durations: [VectorKind, string, number, number, number, number, number?][] = [
    ['normal', 'no-incoming-pace', 16, 2, 0.8, 0], ['normal', 'blending', 16, 2, 0.8, 2.5, 11], ['normal', 'past-the-blend', 16, 1.6, 0.8, 7, 11],
    ['edge', 'first-event-at-the-join', 0, 2, 1.4, 0, 11], ['edge', 'blend-starts', 16, 2, 0, 1, 11], ['edge', 'six-metres', 16, 2, 0.8, 6, 11], ['edge', 'just-below-six-metres', 16, 2, 0.8, below(6), 11], ['edge', 'still-finger', 16, 2.3, 0, 0, 11],
  ];
  for (const [kind, id, rawMs, zoom, metres, fromJoin, incoming] of durations)
    out.add(kind, `duration/${id}`, 'sectorSampleDuration', { rawMs, zoom, metres, fromJoin, ...(incoming === undefined ? {} : { incoming }) }, sectorSampleDuration(rawMs, zoom, metres, fromJoin, incoming));

  // Which devices get sectors under Auto, and the count rule copied from src/main.ts beginDrawing.
  const devices: [VectorKind, string, { search?: string; webdriver?: boolean; coarse?: boolean; width: number; height: number }][] = [
    ['normal', 'iphone-portrait', { coarse: true, width: 393, height: 852 }], ['normal', 'iphone-landscape', { coarse: true, width: 932, height: 430 }],
    ['edge', 'short-side-500', { coarse: true, width: 500, height: 900 }], ['edge', 'forced-on', { search: '?sectors=on', webdriver: true, width: 1440, height: 900 }],
    ['rejected', 'short-side-501', { coarse: true, width: 501, height: 900 }], ['rejected', 'ipad', { coarse: true, width: 744, height: 1133 }], ['rejected', 'mouse', { width: 400, height: 700 }],
    ['rejected', 'forced-off', { search: '?sectors=off', coarse: true, width: 393, height: 852 }], ['rejected', 'automated-browser', { webdriver: true, coarse: true, width: 393, height: 852 }],
  ];
  for (const [kind, id, d] of devices) out.add(kind, `phone/${id}`, 'phoneSizedTouchScreen', d, game.mode.phoneSizedTouchScreen({
    innerWidth: d.width, innerHeight: d.height, matchMedia: () => ({ matches: !!d.coarse }), location: { search: d.search ?? '' }, navigator: { webdriver: !!d.webdriver },
  } as unknown as Parameters<typeof game.mode.phoneSizedTouchScreen>[0]));
  pin('src/main.ts', "const mode = preferences.drawingMode ?? 'auto';", "const count = mode === 'sectors' ? authored ?? 2 : mode === 'auto' && phoneSizedTouchScreen() ? authored ?? 1 : 1;", "count > 1 && sessionOptions.mode !== 'tutorial' ? count : 1");
  for (const circuitId of ['coastal-launch', 'santa-monica', 'lax']) for (const mode of ['auto', 'sectors', 'whole']) for (const phone of [true, false]) for (const isTutorial of [false, true]) {
    const authored = phoneDrawingSectors[circuitId] as number | undefined, count = mode === 'sectors' ? authored ?? 2 : mode === 'auto' && phone ? authored ?? 1 : 1, value = count > 1 && !isTutorial ? count : 1;
    out.add(value > 1 ? 'normal' : 'rejected', `count/${circuitId}/${mode}/${phone ? 'phone' : 'large'}${isTutorial ? '/tutorial' : ''}`, 'sectorCount', { circuitId, drawingMode: mode, phone, tutorial: isTutorial }, value);
  }
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 3. Partial line

function partialLine(game: Game) {
  const out = new Recorder('partial-line'), { completeWithReference, MIN_PARTIAL_SHARE } = game.partial, { createPracticeSamples } = game.route, { drawnProgress } = game.sectors;
  Object.assign(out.shared, { sampleFields: SAMPLE_FIELDS, minimumShare: MIN_PARTIAL_SHARE });
  const add = (kind: VectorKind, id: string, track: TrackDefinition, samples: DrawSample[]) => {
    const done = completeWithReference(samples, track);
    if (!done !== (kind === 'rejected')) throw new Error(`partial-line ${id}: expected ${kind}`);
    out.add(kind, id, 'completeWithReference', { trackId: track.id, samples: rows(samples) }, done ? { samples: rows(done), compiled: compiled(game, game.route.compileRoute(done, track)) } : null);
  };
  for (const id of ['coastal-launch', 'snowy-tahoe', 'san-diego-fleet']) {
    const track = trackOf(game, id), full = createPracticeSamples(track, 9), first = full.findIndex((_, i) => i > 0 && drawnProgress(full.slice(0, i + 1), track) >= track.length * MIN_PARTIAL_SHARE) + 1;
    for (const share of [0.25, 0.5, 0.9]) add('normal', `${id}/${share * 100}-percent`, track, full.slice(0, Math.ceil(full.length * share)));
    add('edge', `${id}/first-usable`, track, full.slice(0, first)); add('rejected', `${id}/last-unusable`, track, full.slice(0, first - 1));
  }
  const newport = trackOf(game, 'coastal-launch'), lap = createPracticeSamples(newport, 9), half = lap.slice(0, Math.ceil(lap.length / 2));
  add('edge', 'full-lap-is-returned-as-drawn', newport, lap);
  add('edge', 'no-elapsed-time-uses-the-reference-pace', newport, half.map(p => ({ ...p, time: 500 })));
  add('edge', 'drawn-off-the-centreline', newport, half.map((p, i) => ({ ...p, x: p.x + 3 * Math.min(1, i / 20), z: p.z + 3 * Math.min(1, i / 20) })));
  const saddle = trackOf(game, 'canyon-south-rim'), branch = createPracticeSamples(saddle, 9, true);
  add('edge', 'cut-after-a-branch', saddle, branch.slice(0, Math.ceil(branch.length * 0.7)));
  add('rejected', 'nothing-drawn', newport, []); add('rejected', 'one-sample', newport, lap.slice(0, 1));
  add('rejected', 'drawn-backwards', newport, lap.slice(0, Math.ceil(lap.length / 3)).map((_, i) => ({ ...lap[(lap.length - 1 - i) % lap.length], time: i * 16 })));
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 4. Ramp warnings (San Diego Fleet is the only circuit with a clearing table)

function rampWarnings(game: Game) {
  const out = new Recorder('ramp-warnings'), { clearingSpeeds, rampWarnings: warnings, RAMP_SPEED_MARGIN, RAMP_APPROACH } = game.ramps, fleet = trackOf(game, 'san-diego-fleet'), newport = trackOf(game, 'coastal-launch');
  const speeds = clearingSpeeds(fleet);
  if (!speeds) throw new Error('The ramp clearing table is stale: run tools/ramp-clearing.mjs first');
  const table = { rules: game.rules.RULES.version, tracks: { [fleet.id]: { version: fleet.version, crossings: { ...speeds } } } };
  const lines: [string, TrackDefinition, DrawSample[]][] = [
    ['fast', fleet, game.route.createPracticeSamples(fleet, 7)], ['slow', fleet, game.route.createPracticeSamples(fleet, 12)],
    ...(['support-a-lane', 'support-b-lane'] as const).flatMap((lane): [string, TrackDefinition, DrawSample[]][] => [[`${lane}-fast`, fleet, game.route.createPracticeSamples(fleet, 7, lane)], [`${lane}-slow`, fleet, game.route.createPracticeSamples(fleet, 8.5, lane)]]),
    ['both-lanes', fleet, game.challengeLines.fleetExplorerSamples(fleet)], ['newport-slow', newport, game.route.createPracticeSamples(newport, 12)],
  ];
  const routes = new Map(lines.map(([id, track, samples]) => [id, compile(game, samples, track)] as const));
  out.shared.table = table; out.shared.pointFields = ROUTE_FIELDS;
  out.shared.margins = { speed: RAMP_SPEED_MARGIN, approach: RAMP_APPROACH };
  out.shared.routes = Object.fromEntries([...routes].map(([id, r]) => [id, { trackId: r.trackId, length: r.length, crossings: r.crossings ?? null, points: routeRows(r) }]));
  for (const [id, route] of routes) if (id !== 'newport-slow') out.add('normal', `line/${id}`, 'rampWarnings', { route: id }, warnings(route, fleet, table));

  // Exactly at the asked speed there is no warning; one step below there is. Covers every crossing in the table.
  const limits = new Map<string, string>();
  for (const [id, route] of routes) for (const c of route.crossings ?? []) if (!limits.has(c.id)) limits.set(c.id, id);
  if (Object.keys(speeds).some(id => !limits.has(id))) throw new Error('A ramp crossing has no recorded line');
  for (const [crossing, id] of limits) {
    const route = routes.get(id)!, at = speeds[crossing] + RAMP_SPEED_MARGIN;
    for (const [name, speed] of [['at-the-limit', at], ['just-below', below(at)]] as const) {
      const flat: CompiledRoute = { ...route, points: route.points.map(p => ({ ...p, desiredSpeed: speed })) }, found = warnings(flat, fleet, table);
      if (found.some(w => w.id === crossing) !== (name === 'just-below')) throw new Error(`${crossing} ${name}: unexpected warning`);
      out.add('edge', `limit/${crossing}/${name}`, 'rampWarnings', { route: id, desiredSpeedEverywhere: speed }, found);
    }
  }
  const { 'carrier-a-crossing': _dropped, ...rest } = speeds;
  const partial = { rules: table.rules, tracks: { [fleet.id]: { version: fleet.version, crossings: rest } } };
  out.add('edge', 'table/one-crossing-missing', 'rampWarnings', { route: 'slow', table: partial }, warnings(routes.get('slow')!, fleet, partial));
  const stale = { ...table, rules: table.rules - 1 }, older = { rules: table.rules, tracks: { [fleet.id]: { version: fleet.version - 1, crossings: { ...speeds } } } };
  out.add('normal', 'speeds/current', 'clearingSpeeds', { trackId: fleet.id }, clearingSpeeds(fleet, table));
  for (const [id, t] of [['older-rules', stale], ['older-circuit', older]] as const) {
    out.add('rejected', `speeds/${id}`, 'clearingSpeeds', { trackId: fleet.id, table: t }, clearingSpeeds(fleet, t));
    out.add('rejected', `table/${id}`, 'rampWarnings', { route: 'slow', table: t }, warnings(routes.get('slow')!, fleet, t));
  }
  out.add('rejected', 'speeds/circuit-without-table', 'clearingSpeeds', { trackId: newport.id }, clearingSpeeds(newport, table));
  out.add('rejected', 'table/circuit-without-table', 'rampWarnings', { route: 'newport-slow' }, warnings(routes.get('newport-slow')!, newport, table));
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 5. Lap recorder and ghost pose

const FRAME_FIELDS = ['t', 'x', 'z', 'y', 'heading', 'thrust'] as const;
const STATE_FIELDS = ['time', 'x', 'z', 'elevation', 'heading', 'thrustUntil', 'finished'] as const;
const packRecord = (r: LapRecord) => ({ ...r, frames: r.frames.map(f => FRAME_FIELDS.map(k => f[k])) });
type LapState = Pick<RaceState, 'time' | 'position' | 'elevation' | 'heading' | 'thrustUntil' | 'finished' | 'lapTimes'>;

async function lapRecorder(game: Game) {
  const out = new Recorder('lap-recorder'), { LapRecorder, lapRecordKey, replayPose } = game.laps, newport = trackOf(game, 'coastal-launch'), key = lapRecordKey(newport);
  Object.assign(out.shared, { frameFields: FRAME_FIELDS, stateFields: STATE_FIELDS, lapFields: ['state', 'duration'] });
  for (const { id, track } of game.circuits.circuits) out.add('normal', `key/${id}`, 'lapRecordKey', { trackId: id }, lapRecordKey(track));
  const recordStates = (kind: VectorKind, id: string, states: LapState[], extra: Record<string, unknown> = {}) => {
    const recorder = new LapRecorder(key), records: { sample: number; record: LapRecord }[] = [], laps: [number, number][] = [];
    let seen = 0;
    states.forEach((s, i) => {
      for (; seen < s.lapTimes.length; seen++) laps.push([i, s.lapTimes[seen]]);
      const record = recorder.sample(s as RaceState);
      if (record) records.push({ sample: i, record: structuredClone(record) });
    });
    out.add(kind, id, 'LapRecorder', { key, ...extra, states: states.map(s => [s.time, s.position.x, s.position.z, s.elevation, s.heading, s.thrustUntil, s.finished]), laps }, records.map(r => ({ sample: r.sample, record: packRecord(r.record) })));
    return records.map(r => r.record);
  };
  // A real two-lap Time Trial on Newport, sampled as src/main.ts does: once before the first step, then after each step.
  pin('src/main.ts', 'recorder?.sample(race.racers[0].state)', 'const record=recorder?.sample(session.racers[0].state);');
  const race = new game.race.LocalRace([compile(game, game.route.createPracticeSamples(newport, 9), newport)], newport, 2), states: LapState[] = [], presses = [{ tick: 200, ability: 'thrust' }, { tick: 500, ability: 'hop' }, { tick: 1100, ability: 'thrust' }];
  const snapshot = () => { const { time, position, elevation, heading, thrustUntil, finished, lapTimes } = race.racers[0].state; states.push(structuredClone({ time, position, elevation, heading, thrustUntil, finished, lapTimes })); };
  snapshot();
  for (let tick = 0; tick < 12_000 && !race.finished; tick++) {
    for (const p of presses) if (p.tick === tick) { if (p.ability === 'hop') race.pressHop(0); else race.pressThrust(0); }
    race.step(); snapshot();
  }
  const records = recordStates('normal', 'time-trial-two-laps', states, { race: { trackId: newport.id, practiceSeconds: 9, laps: 2, presses } });
  if (records.length !== 2) throw new Error(`Expected two lap records, got ${records.length}`);

  const state = (time: number, x: number, heading: number, lapTimes: number[] = [], finished = false, thrustUntil = 0): LapState => ({ time, position: { x, z: -x / 2 }, elevation: x / 10, heading, thrustUntil, finished, lapTimes });
  const wrap = [state(0, 0, 3.0), state(1 / 60, 1, 3.05), state(2 / 60, 2, 3.1), state(3 / 60, 3, -3.1, [0.04]), state(4 / 60, 4, -3.05, [0.04]), state(5 / 60, 5, -3.0, [0.04])];
  const [turned] = recordStates('edge', 'finish-line-between-samples-across-the-heading-wrap', wrap);
  recordStates('edge', 'finish-exactly-on-a-sample', [state(0, 0, 0), state(0.05, 1, 0.1), state(0.1, 2, 0.2, [0.1], true), state(0.15, 3, 0.3, [0.1], true)]);
  recordStates('edge', 'frames-thirty-per-second', Array.from({ length: 13 }, (_, i) => state(i / 120, i, i / 50, i === 12 ? [0.0975] : [], i === 12, i > 6 ? 1 : 0)));
  recordStates('edge', 'race-that-starts-late', [state(2, 0, 0), state(2.05, 1, 0), state(2.1, 2, 0, [2.08], true)]);
  recordStates('rejected', 'unfinished-lap', wrap.slice(0, 3));

  const pose = (kind: VectorKind, id: string, record: LapRecord, name: string, time: number) => out.add(kind, `pose/${id}`, 'replayPose', { record: name, time }, replayPose(record, time));
  const [lap] = records, empty: LapRecord = { version: 1, key, duration: 3, frames: [] };
  out.shared.records = { lap: { case: 'time-trial-two-laps', index: 0 }, turned: { case: 'finish-line-between-samples-across-the-heading-wrap', index: 0 }, empty: packRecord(empty) };
  pose('normal', 'mid-lap', lap, 'lap', lap.duration * 0.43); pose('normal', 'while-thrusting', lap, 'lap', lap.frames.find(f => f.thrust)!.t + 0.01);
  pose('edge', 'start', lap, 'lap', 0); pose('edge', 'exactly-on-a-frame', lap, 'lap', lap.frames[30].t); pose('edge', 'end', lap, 'lap', lap.duration); pose('edge', 'heading-wrap', turned, 'turned', 0.036);
  pose('rejected', 'before-the-start', lap, 'lap', -0.001); pose('rejected', 'after-the-end', lap, 'lap', lap.duration + 0.001); pose('rejected', 'no-frames', empty, 'empty', 1);

  const frame = { t: 0, x: 1, z: 2, y: 0, heading: 0, thrust: false }, valid = { version: 1, key, duration: 1, frames: [frame, { ...frame, t: 0.5, thrust: true }, { ...frame, t: 1 }] };
  const stored: [VectorKind, string, unknown, string?][] = [
    ['normal', 'valid', valid], ['edge', 'end-within-a-microsecond', { ...valid, duration: 1.0000009 }], ['edge', 'two-frames-at-one-time', { ...valid, frames: [frame, { ...frame, t: 0.5 }, { ...frame, t: 0.5 }, { ...frame, t: 1 }] }],
    ['rejected', 'nothing', null], ['rejected', 'another-key', valid, 'coastal-launch:7:22:21'], ['rejected', 'newer-version', { ...valid, version: 2 }], ['rejected', 'zero-duration', { ...valid, duration: 0 }], ['rejected', 'text-duration', { ...valid, duration: '1' }],
    ['rejected', 'one-frame', { ...valid, frames: [frame] }], ['rejected', 'empty-frames', { ...valid, frames: [null, null] }], ['rejected', 'missing-heading', { ...valid, frames: [frame, { t: 1, x: 1, z: 2, y: 0, thrust: false }] }],
    ['rejected', 'thrust-not-a-flag', { ...valid, frames: [frame, { ...frame, t: 1, thrust: 1 }] }], ['rejected', 'time-goes-back', { ...valid, frames: [frame, { ...frame, t: 0.6 }, { ...frame, t: 0.5 }, { ...frame, t: 1 }] }],
    ['rejected', 'does-not-start-at-zero', { ...valid, frames: [{ ...frame, t: 0.1 }, { ...frame, t: 1 }] }], ['rejected', 'end-differs-from-duration', { ...valid, duration: 1.001 }],
  ];
  for (const [kind, id, value, k] of stored) out.add(kind, `stored/${id}`, 'validRecord', { value, key: k ?? key }, game.lapStorage.validRecord(value, k ?? key));

  // Fastest-lap memory while storage is unavailable (Node has no IndexedDB, like a private browser window).
  if ('indexedDB' in globalThis) throw new Error('This case needs a runtime without IndexedDB');
  const steps: ({ save: number } | { load: true })[] = [{ load: true }, ...[30, 31, 30, 29.5].flatMap(duration => [{ save: duration }, { load: true as const }])], kept: (number | null)[] = [];
  for (const step of steps) {
    if ('save' in step) await game.lapStorage.saveLap({ version: 1, key, duration: step.save, frames: [] });
    else kept.push((await game.lapStorage.loadLap(key))?.duration ?? null);
  }
  out.add('edge', 'memory/keeps-the-fastest-without-storage', 'saveLap', { key, steps }, { loaded: kept });
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 6. Progression

function progression(game: Game) {
  const out = new Recorder('progression'), p = game.progression, { ProgressionStore, PROGRESSION_KEY } = game.progressionStorage;
  Object.assign(out.shared, { medals: p.MEDALS, cups: p.CUPS, rewards: p.REWARDS });
  const lap = { lap: 1, duration: 20, barrierContacts: 0, carContacts: 0, recoveries: 0 }, win: ProgressEvidence = { trackId: 'golden-gate', human: true, source: 'live', mode: 'solo-race', difficulty: 'normal', finished: true, rank: 1, lap };
  const award = (kind: VectorKind, id: string, evidence: ProgressEvidence, before: Progression = p.emptyProgression()) => {
    const after = p.awardProgression(before, evidence);
    out.add(kind, `award/${id}`, 'awardProgression', { state: before, evidence }, { state: after, awards: p.newAwards(before, after) });
    return after;
  };
  const all = award('normal', 'finish-clean-and-rival', win);
  award('normal', 'hard-win', { ...win, difficulty: 'hard' }); award('normal', 'easy-has-no-rival', { ...win, difficulty: 'easy' }); award('normal', 'second-place', { ...win, rank: 2 }); award('normal', 'multiplayer', { ...win, mode: 'multiplayer' });
  award('normal', 'time-trial-clean-lap', { trackId: 'golden-gate', human: true, source: 'live', mode: 'time-trial', lap });
  for (const cup of p.CUPS) award('normal', `cup-complete/${cup.id}`, { ...win, cupId: cup.id, cupComplete: true });
  award('edge', 'repeat-awards-nothing', win, all); award('edge', 'second-circuit-keeps-the-first', { ...win, trackId: 'coastal-launch' }, all); award('edge', 'cup-not-complete', { ...win, cupId: 'frontier', cupComplete: false }); award('edge', 'unknown-cup', { ...win, cupId: 'moon', cupComplete: true });
  award('edge', 'zero-duration-lap', { ...win, finished: false, lap: { ...lap, duration: 0 } }); award('edge', 'live-but-nothing-earned', { trackId: 'lax', human: true, source: 'live', mode: 'solo-race' });
  for (const incident of ['barrierContacts', 'carContacts', 'recoveries'] as const) award('edge', `not-clean/${incident}`, { ...win, finished: false, lap: { ...lap, [incident]: 1 } });
  for (const source of ['tutorial', 'practice', 'ghost'] as const) award('rejected', `source/${source}`, { ...win, source });
  award('rejected', 'computer-driver', { ...win, human: false }); award('rejected', 'tutorial-mode', { ...win, mode: 'tutorial' });

  // Each reward threshold, one medal before it and exactly on it.
  const withMedals = (count: number): Progression => ({ version: 1, medals: Object.fromEntries(game.circuits.circuits.map((c, i) => [c.id, p.MEDALS.slice(0, Math.max(0, Math.min(3, count - i * 3)))] as const).filter(([, m]) => m.length)), cups: [] });
  for (const count of [...new Set([0, ...p.REWARDS.flatMap(r => [r.medals - 1, r.medals])])].sort((a, b) => a - b)) {
    const state = withMedals(count);
    out.add('edge', `rewards/${count}-medals`, 'unlockedRewards', { state }, { medals: p.medalCount(state), rewards: p.unlockedRewards(state).map(r => r.id), badges: p.badgeChoices(state), paints: p.REWARDS.filter(r => r.kind === 'finish' && p.paintUnlocked(r.id, state)).map(r => r.id) });
  }
  out.add('normal', 'awards/new-reward', 'newAwards', { before: withMedals(2), after: withMedals(3) }, p.newAwards(withMedals(2), withMedals(3)));
  out.add('normal', 'awards/order-follows-stored-circuits', 'newAwards', { before: p.emptyProgression(), after: { version: 1, medals: { 'snowy-tahoe': ['finish'], 'coastal-launch': ['finish', 'clean'] }, cups: ['fleet', 'pacific'] } }, p.newAwards(p.emptyProgression(), { version: 1, medals: { 'snowy-tahoe': ['finish'], 'coastal-launch': ['finish', 'clean'] }, cups: ['fleet', 'pacific'] }));
  out.add('edge', 'badges/with-cups', 'badgeChoices', { state: { ...withMedals(5), cups: ['fleet', 'pacific'] } }, p.badgeChoices({ ...withMedals(5), cups: ['fleet', 'pacific'] }));
  for (const id of ['glacier', 'reward-pearl', 'reward-titanium', 'explorer', 'reward-unknown']) out.add(id === 'glacier' ? 'normal' : p.paintUnlocked(id, withMedals(8)) ? 'normal' : 'rejected', `paint/${id}`, 'paintUnlocked', { id, state: withMedals(8) }, p.paintUnlocked(id, withMedals(8)));
  const a: Progression = { version: 1, medals: { lax: ['rival'], 'older-venue': ['clean'] }, cups: ['fleet'] }, b: Progression = { version: 1, medals: { 'coastal-launch': ['finish'], lax: ['finish'] }, cups: ['pacific', 'fleet'] };
  out.add('normal', 'merge/union', 'mergeProgression', { a, b }, p.mergeProgression(a, b)); out.add('edge', 'merge/empty', 'mergeProgression', { a: p.emptyProgression(), b: a }, p.mergeProgression(p.emptyProgression(), a));
  for (const mode of ['solo-race', 'tutorial']) for (const practice of [false, true]) for (const watching of [false, true]) {
    const source = p.evidenceSource({ mode, practice, watching });
    out.add(source === 'live' ? 'normal' : 'rejected', `source-rule/${mode}/${practice}/${watching}`, 'evidenceSource', { mode, practice, watching }, source);
  }
  // The store: merges what another copy wrote, and keeps working in memory when storage fails.
  for (const [kind, id, initial, mode] of [['normal', 'saved-medals', JSON.stringify(a), 'ok'], ['edge', 'nothing-saved', null, 'ok'], ['edge', 'damaged-save', '{', 'ok'], ['edge', 'storage-throws', null, 'throws'], ['edge', 'no-storage', null, 'none']] as const) {
    let text: string | null = initial, writes = 0;
    const storage = mode === 'none' ? undefined : { getItem: () => { if (mode === 'throws') throw new Error('blocked'); return text; }, setItem: (_key: string, value: string) => { if (mode === 'throws') throw new Error('full'); text = value; writes++; } };
    // Without an argument the store looks for localStorage, which a locked-down browser refuses to give.
    store.absent = mode === 'none'; const saved = new ProgressionStore(storage); store.absent = false;
    const evidence: ProgressEvidence[] = [win, { ...win, source: 'practice' }, { ...win, trackId: 'coastal-launch' }, win], results = [{ persistent: saved.persistent, state: structuredClone(saved.state) } as Record<string, unknown>];
    evidence.forEach((e, i) => { if (i === 2 && mode === 'ok') text = JSON.stringify(b); const awards = saved.record(e); results.push({ awards, persistent: saved.persistent, state: structuredClone(saved.state), stored: text, writes }); });
    out.add(kind, `store/${id}`, 'ProgressionStore', { key: PROGRESSION_KEY, storage: mode, initial, evidence, ...(mode === 'ok' ? { otherCopyWrites: { before: 2, text: JSON.stringify(b) } } : {}) }, results);
  }
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 7. Challenges

function challenges(game: Game) {
  const out = new Recorder('challenges'), c = game.challenges, fleet = trackOf(game, 'san-diego-fleet');
  out.shared.challenges = c.CHALLENGES;
  const pairs = ['support-a-hop', 'support-a-return', 'support-b-hop', 'support-b-return'], explorer: ChallengeRaceConfig = { trackId: fleet.id, mode: 'time-trial', laps: 1, human: true, source: 'live' };
  const landing = (crossingId: string, flightOrigin: RaceEvent['flightOrigin'] = crossingId.endsWith('hop') ? 'hop' : 'ramp'): RaceEvent => ({ type: 'landing', time: 10, crossingId, flightOrigin });
  const finish: RaceEvent = { type: 'finish', time: 30, lapSummary: { lap: 1, duration: 30, barrierContacts: 0, carContacts: 0, recoveries: 0 } }, traverse = (side: 'a' | 'b') => [landing(`support-${side}-hop`), landing(`support-${side}-return`)];
  const track = (kind: VectorKind, id: string, challenge: ChallengeId, config: ChallengeRaceConfig, crossings: string[] | null, events: RaceEvent[]) => {
    const tracker = new c.ChallengeLapTracker(challenge, config, crossings ? { crossings: crossings.map(crossing => ({ id: crossing, entryDistance: 1, exitDistance: 2, activation: crossing.endsWith('hop') ? 'hop' as const : 'automatic' as const })) } : {});
    const observed = events.map(e => ({ success: tracker.observe(e), vessels: tracker.vessels, completed: tracker.completed }));
    if (tracker.completed === (kind === 'rejected')) throw new Error(`challenges ${id}: expected ${kind}`);
    out.add(kind, `lap/${id}`, 'ChallengeLapTracker', { challenge, config, crossings, events }, { eligible: tracker.eligible, observed });
  };
  // A real Fleet lap over both support ships: every event the race reported, in order.
  const route = compile(game, game.challengeLines.fleetExplorerSamples(fleet), fleet), race = new game.race.LocalRace([route], fleet, 1), hops = fleet.jumps!.filter(j => j.activation === 'hop'), events: RaceEvent[] = [];
  for (let tick = 0; tick < 12_000 && !race.finished; tick++) {
    for (const jump of hops) { const at = game.support.jumpCoordinates(race.racers[0].state.position, jump); if (at.along >= -5 && at.along <= -4 && Math.abs(at.across) < 5) race.pressHop(0); }
    race.step();
    for (const { player: _player, ...event } of race.drainEvents()) events.push(event);
  }
  track('normal', 'fleet-real-race', 'fleet-explorer', explorer, (route.crossings ?? []).map(x => x.id), events);
  track('normal', 'fleet-both-ships', 'fleet-explorer', explorer, pairs, [...traverse('a'), ...traverse('b'), finish]);
  const alpine = { ...explorer, trackId: 'snowy-tahoe' };
  track('normal', 'alpine-with-abilities', 'alpine-precision', alpine, null, [{ type: 'hop', time: 3 }, { type: 'thrust', time: 4 }, { type: 'drift', time: 5 }, finish]);
  track('edge', 'second-attempt-succeeds', 'fleet-explorer', explorer, pairs, [...traverse('a'), finish, ...traverse('b'), finish, ...traverse('a'), ...traverse('b'), finish, finish]);
  track('edge', 'recovery-then-entered-again', 'fleet-explorer', explorer, pairs, [landing('support-a-hop'), { type: 'recovery', time: 11 }, ...traverse('a'), ...traverse('b'), finish]);
  for (const [id, sequence] of [['return-without-entry', [landing('support-a-return')]], ['entered-by-ramp', [landing('support-a-hop', 'ramp'), landing('support-a-return')]], ['returned-by-hop', [landing('support-a-hop'), landing('support-a-return', 'hop')]], ['recovery-between-landings', [landing('support-a-hop'), { type: 'recovery', time: 11 } as RaceEvent, landing('support-a-return')]]] as const)
    track('rejected', `fleet-${id}`, 'fleet-explorer', explorer, pairs, [...sequence, ...traverse('b'), finish]);
  track('rejected', 'fleet-line-misses-a-ship', 'fleet-explorer', explorer, pairs.slice(0, 2), [...traverse('a'), ...traverse('b'), finish]);
  for (const [id, change] of Object.entries({ 'computer-driver': { human: false }, practice: { source: 'practice' }, tutorial: { source: 'tutorial' }, ghost: { source: 'ghost' }, 'wrong-mode': { mode: 'solo-race' }, 'wrong-circuit': { trackId: 'golden-gate' }, 'two-laps': { laps: 2 } } satisfies Record<string, Partial<ChallengeRaceConfig>>))
    track('rejected', `not-eligible/${id}`, 'fleet-explorer', { ...explorer, ...change }, pairs, [...traverse('a'), ...traverse('b'), finish]);
  track('rejected', 'not-eligible/frontier-is-not-a-lap', 'frontier-champion', { ...explorer, trackId: 'canyon-south-rim' }, null, [finish]);
  for (const incident of ['barrierContacts', 'carContacts', 'recoveries'] as const) track('rejected', `alpine-${incident}`, 'alpine-precision', alpine, null, [{ ...finish, lapSummary: { ...finish.lapSummary!, [incident]: 1 } }]);
  track('rejected', 'alpine-lap-without-a-time', 'alpine-precision', alpine, null, [{ ...finish, lapSummary: { ...finish.lapSummary!, duration: NaN } }]);

  // Frontier Champion: the real three-round schedule, Hard, one lap, first or shared first.
  const cup = game.progression.CUPS.find(x => x.id === 'frontier')!, rounds = cup.rounds.map(id => ({ circuitId: id, trackVersion: trackOf(game, id).version })), config = { mode: 'solo-race', difficulty: 'hard', laps: 1, cupId: 'frontier', rounds };
  const ofConfig = (kind: VectorKind, id: string, value: Parameters<typeof c.frontierChallengeConfig>[0]) => out.add(kind, `frontier-config/${id}`, 'frontierChallengeConfig', value, c.frontierChallengeConfig(value));
  ofConfig('normal', 'valid', config);
  for (const [id, change] of Object.entries({ normal: { difficulty: 'normal' }, multiplayer: { mode: 'multiplayer' }, 'two-laps': { laps: 2 }, 'other-cup': { cupId: 'pacific' }, 'no-cup': { cupId: undefined }, 'other-order': { rounds: [...rounds].reverse() }, 'short-schedule': { rounds: rounds.slice(0, 2) } })) ofConfig('rejected', id, { ...config, ...change });
  const seats = ['p0', 'p1', 'p2', 'p3'];
  const series = (times: number[], played = 3) => rounds.slice(0, played).reduce((state, r, i) => game.series.finalizeSeriesRound(state, i, r, times.map((finishTime, n) => ({ seat: seats[n], finishTime, rank: times.filter(t => t < finishTime).length + 1 }))), game.series.createSeries(rounds, seats, 1, 'local'));
  for (const [kind, id, state, options, cupId] of [['normal', 'outright-title', series([20, 21, 22, 23]), config, 'frontier'], ['edge', 'shared-title', series([20, 20, 22, 23]), config, 'frontier'], ['rejected', 'second-place', series([21, 20, 22, 23]), config, 'frontier'], ['rejected', 'two-rounds-played', series([20, 21, 22, 23], 2), config, 'frontier'], ['rejected', 'normal-difficulty', series([20, 21, 22, 23]), { ...config, difficulty: 'normal' }, 'frontier'], ['rejected', 'no-cup', series([20, 21, 22, 23]), config, undefined]] as const)
    out.add(kind, `frontier/${id}`, 'frontierChallengeComplete', { state, options: { mode: options.mode, difficulty: options.difficulty }, ...(cupId ? { cupId } : {}) }, c.frontierChallengeComplete(state, options, cupId));

  const evidence: ChallengeEvidence = { id: 'alpine-precision', human: true, source: 'live', completed: true };
  for (const [id, change] of Object.entries({ valid: {}, practice: { source: 'practice' }, tutorial: { source: 'tutorial' }, ghost: { source: 'ghost' }, computer: { human: false }, incomplete: { completed: false }, unknown: { id: 'moon' } })) {
    const value = { ...evidence, ...change } as ChallengeEvidence, ok = c.validChallengeEvidence(value);
    out.add(ok ? 'normal' : 'rejected', `evidence/${id}`, 'validChallengeEvidence', value, ok);
  }
  for (const [kind, id, initial, mode] of [['normal', 'one-saved', '{"version":1,"completed":["fleet-explorer"]}', 'ok'], ['edge', 'nothing-saved', null, 'ok'], ['edge', 'storage-throws', null, 'throws']] as const) {
    let text: string | null = initial, writes = 0;
    const saved = new game.challengeStorage.ChallengeStore({ getItem: () => { if (mode === 'throws') throw new Error('blocked'); return text; }, setItem: (_key, value) => { if (mode === 'throws') throw new Error('full'); text = value; writes++; } });
    const given: ChallengeEvidence[] = [{ ...evidence, source: 'practice' }, evidence, evidence, { ...evidence, id: 'fleet-explorer' }], results = [{ persistent: saved.persistent, state: structuredClone(saved.state) } as Record<string, unknown>];
    for (const e of given) { const fresh = saved.record(e); results.push({ fresh, persistent: saved.persistent, state: structuredClone(saved.state), stored: text, writes }); }
    out.add(kind, `store/${id}`, 'ChallengeStore', { key: game.challengeStorage.CHALLENGE_KEY, storage: mode, initial, evidence: given }, results);
  }
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 8. Tournament resume

function tournamentResume(game: Game) {
  const out = new Recorder('tournament-resume'), t = game.tournamentStorage, { createSeries, finalizeSeriesRound, seriesStandings } = game.series, KEY = t.TOURNAMENT_KEY;
  out.shared.key = KEY;
  const schedule = (...ids: string[]) => ids.map(id => ({ circuitId: id, trackVersion: trackOf(game, id).version }));
  const driver = (i: number, controller?: 'human' | 'computer') => ({ name: `Driver ${i + 1}`, paint: ['glacier', 'cobalt', 'solar', 'verdant'][i], ...(controller ? { controller } : {}) });
  const finishes = (times: (number | null)[]) => times.map((finishTime, i) => ({ seat: `p${i}`, finishTime, rank: finishTime === null ? null : times.filter(x => x !== null && Math.round(x * 100) < Math.round(finishTime * 100)).length + 1 }));
  const clear = () => { store.data.clear(); store.blocked = false; };

  // Whole tours, saved after every round and read back as a restarted app would. Copied from src/main.ts: the next
  // round is the number of results, the grid rotates by round, an unfinished tour is saved on exit, a finished one is discarded.
  pin('src/main.ts', 'roundIndex = activeTour.state.results.length;', 'activeTour ? roundIndex % playerCount : 0', 'if (activeTour && activeTour.state.results.length < activeTour.state.rounds.length && !force)', 'if (activeTour && activeTour.state.results.length === activeTour.state.rounds.length) { savedTour = null; discardTournament(); }');
  const tours: [string, SavedTournament, (number | null)[][]][] = [
    ['solo-pacific-cup', { state: createSeries(schedule('coastal-launch', 'santa-monica', 'golden-gate'), ['p0', 'p1', 'p2', 'p3'], 1, 'local'), drivers: [0, 1, 2, 3].map(i => driver(i, i ? 'computer' : 'human')), options: { mode: 'solo-race', difficulty: 'normal', seed: 7 }, cupId: 'pacific', cupVersion: 1 }, [[41.27, 42.05, 42.054, 43], [50, 49, 51, null], [61.2, 60.1, 63, 62]]],
    ['multiplayer-custom', { state: createSeries(schedule('lax', 'snowy-tahoe'), ['p0', 'p1', 'p2'], 3, 'local'), drivers: [0, 1, 2].map(i => driver(i, 'human')), options: { mode: 'multiplayer', difficulty: 'hard', seed: 99 } }, [[190.5, 180.25, 200], [150, 151, 150]]],
  ];
  for (const [id, start, times] of tours) {
    clear();
    let saved: SavedTournament | null = start;
    const steps: unknown[] = [];
    const persist = () => { t.storeTournament(saved!); const text = store.data.get(KEY)!; saved = t.loadTournament(); if (!saved) throw new Error(`${id}: the saved tour did not load`); const next = saved.state.results.length, done = next === saved.state.rounds.length; steps.push({ stored: text, resumed: saved, nextRound: done ? null : next, gridRotation: done ? null : next % saved.state.seats.length, standings: seriesStandings(saved.state), onExit: done ? 'discard' : 'save' }); };
    persist();
    times.forEach((round, i) => { saved = { ...saved!, state: finalizeSeriesRound(saved!.state, i, saved!.state.rounds[i], finishes(round)) }; persist(); });
    t.discardTournament();
    out.add('normal', `tour/${id}`, 'tournamentRounds', { start, rounds: times.map(finishes) }, { steps, storedAfterDiscard: store.data.get(KEY) ?? null });
  }

  const [, solo] = tours[0], played: SavedTournament = { ...solo, state: finalizeSeriesRound(solo.state, 0, solo.state.rounds[0], finishes([41.27, 42.05, 42.05, null])), computerVersion: game.computer.COMPUTER_VERSION };
  const human: SavedTournament = { ...tours[1][1], state: finalizeSeriesRound(tours[1][1].state, 0, tours[1][1].state.rounds[0], finishes([190.5, 180.25, 200])) };
  const v1 = game.tournament.finalizeRound(game.tournament.createTournament(schedule('snowy-tahoe', 'lax'), 2, 2), 0, schedule('snowy-tahoe')[0], [{ player: 1, rank: 1, finishTime: 88.4 }, { player: 0, rank: 2, finishTime: 90.12 }]);
  const legacy = { state: v1, drivers: [{ name: 'Ana', paint: 'crimson' }, { name: 'Ben', paint: 'glacier' }] };
  const frontier: SavedTournament = { state: createSeries(schedule('canyon-south-rim', 'capitan-yosemite', 'snowy-tahoe'), ['p0', 'p1', 'p2', 'p3'], 1, 'local'), drivers: solo.drivers, options: { mode: 'solo-race', difficulty: 'hard', seed: 3 }, computerVersion: game.computer.COMPUTER_VERSION, cupId: 'frontier', cupVersion: 1, challengeId: 'frontier-champion', challengeEligible: true };
  /** Reads one stored text through loadTournament, with the text left in storage and the "cannot resume" notice. */
  const load = (kind: VectorKind, id: string, value: unknown, blocked = false) => {
    clear();
    const text = typeof value === 'string' || value === null ? value : JSON.stringify(value);
    if (text !== null) store.data.set(KEY, text);
    const parsed = t.parseTournament(text); store.blocked = blocked;
    const loaded = t.loadTournament(), incompatible = t.incompatibleTournament(); store.blocked = false;
    if (!loaded !== (kind === 'rejected')) throw new Error(`tournament ${id}: expected ${kind}`);
    out.add(kind, `load/${id}`, 'loadTournament', { stored: text, ...(blocked ? { storage: 'throws' } : {}) }, { parsed, loaded, storedAfter: store.data.get(KEY) ?? null, incompatible });
    clear();
  };
  const state = (saved: { state: object }, change: object) => ({ ...saved, state: { ...saved.state, ...change } });
  load('normal', 'solo-after-one-round', played); load('normal', 'multiplayer-after-one-round', human); load('normal', 'frontier-challenge', frontier);
  load('edge', 'v1-migrates-and-is-stored-as-v2', legacy); load('edge', 'v1-without-results', { ...legacy, state: { ...v1, results: [] } });
  load('edge', 'before-contact-rules-were-saved', state(played, { contactRules: undefined })); load('edge', 'no-options-means-multiplayer', { ...human, options: undefined });
  load('edge', 'challenge-already-invalid', { ...frontier, challengeEligible: false }); load('edge', 'challenge-flag-missing', { ...frontier, challengeEligible: undefined }); load('edge', 'challenge-on-another-difficulty', { ...frontier, options: { ...frontier.options!, difficulty: 'normal' } });
  load('edge', 'cup-label-on-another-schedule', state(played, { rounds: schedule('coastal-launch', 'golden-gate', 'santa-monica') })); load('edge', 'newer-cup-version', { ...played, cupVersion: 2 }); load('edge', 'identity-is-kept', state(human, { identity: 'tour-1' }));
  load('edge', 'names-are-cleaned', { ...human, drivers: [{ name: '  Ana\u202e  María  ', paint: 'glacier', badge: 'explorer' }, { name: '\u0007', paint: 'cobalt' }, { name: 'x'.repeat(30), paint: 'solar', badge: 7 }] });
  load('rejected', 'nothing-saved', null); load('rejected', 'broken-json', '{"state":'); load('rejected', 'empty-object', '{}'); load('rejected', 'storage-unavailable', played, true);
  for (const [id, change] of Object.entries({ 'older-rules': { rulesVersion: game.rules.RULES.version - 1 }, 'older-compiler': { compilerVersion: game.route.COMPILER_VERSION - 1 }, 'older-contact-rules': { contactRules: game.contact.CONTACT_RULES.version - 1 }, 'newer-save': { version: 3 }, 'online-table': { table: 'online' }, 'seven-laps': { laps: 7 },
    'older-circuit': { rounds: played.state.rounds.map(r => ({ ...r, trackVersion: r.trackVersion - 1 })) }, 'unknown-circuit': { rounds: [{ circuitId: 'moon', trackVersion: 1 }, ...played.state.rounds.slice(1)] }, 'circuit-alias': { rounds: [{ ...played.state.rounds[0], circuitId: 'newport' }, ...played.state.rounds.slice(1)] }, 'one-round': { rounds: played.state.rounds.slice(0, 1) },
    'more-results-than-rounds': { results: Array(4).fill(played.state.results[0]) }, 'round-repeated': { results: [played.state.results[0], played.state.results[0]] }, 'renamed-seat': { seats: ['p0', 'p1', 'p2', 'x'] }, 'one-seat': { seats: ['p0'] }, 'identity-not-text': { identity: 5 } })) load('rejected', id, state(played, change));
  const result = played.state.results[0], altered = (change: object) => state(played, { results: [{ ...result, ...change }] });
  load('rejected', 'altered-points', altered({ points: { ...result.points, p0: 99 } })); load('rejected', 'points-for-an-extra-seat', altered({ points: { ...result.points, p4: 0 } })); load('rejected', 'points-as-a-list', altered({ points: [10, 6, 6, 0] }));
  load('rejected', 'wrong-places', altered({ finishes: result.finishes.map(f => ({ ...f, rank: 1 })) })); load('rejected', 'missing-finish', altered({ finishes: result.finishes.slice(1) })); load('rejected', 'time-without-a-place', altered({ finishes: result.finishes.map(f => f.rank === null ? { ...f, finishTime: 50 } : f) })); load('rejected', 'negative-time', altered({ finishes: result.finishes.map(f => f.rank === 1 ? { ...f, finishTime: -1 } : f) }));
  load('rejected', 'older-computer-drivers', { ...played, computerVersion: game.computer.COMPUTER_VERSION - 1 }); load('rejected', 'computer-version-missing', { ...played, computerVersion: undefined }); load('rejected', 'solo-with-three-seats', { ...human, options: { mode: 'solo-race', difficulty: 'normal', seed: 1 }, computerVersion: game.computer.COMPUTER_VERSION });
  load('rejected', 'time-trial-tour', { ...human, options: { mode: 'time-trial', difficulty: 'normal', seed: 1 } }); load('rejected', 'unknown-difficulty', { ...human, options: { ...human.options!, difficulty: 'extreme' } }); load('rejected', 'seed-not-whole', { ...human, options: { ...human.options!, seed: 1.5 } });
  load('rejected', 'driver-missing', { ...human, drivers: human.drivers.slice(1) }); load('rejected', 'unknown-paint', { ...human, drivers: human.drivers.map((d, i) => i ? d : { ...d, paint: 'chrome' }) }); load('rejected', 'name-not-text', { ...human, drivers: human.drivers.map((d, i) => i ? d : { ...d, name: 5 }) }); load('rejected', 'wrong-controller', { ...played, drivers: played.drivers.map(d => ({ ...d, controller: 'computer' as const })) });
  load('rejected', 'v1-altered-order', { ...legacy, state: { ...v1, results: [{ ...v1.results[0], finishes: v1.results[0].finishes.map(f => ({ ...f, rank: 1 })) }] } }); load('rejected', 'v1-five-drivers', { ...legacy, state: { ...v1, playerCount: 5 } });
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 9. Tutorial prompts

function tutorial(game: Game) {
  const out = new Recorder('tutorial'), t = game.tutorial, newport = trackOf(game, t.TUTORIAL_CIRCUIT), T = t.TUTORIAL_TIMING;
  const packRoute = (r: CompiledRoute) => ({ length: r.length, points: routeRows(r) });
  const TICK_FIELDS = ['tick', 'time', 'distance', 'speed', 'movement', 'recoveringUntil', 'recoveryWaiting', 'finished', 'thrustReadyAt', 'hopReadyAt'] as const;
  type PromptState = Pick<RaceState, typeof TICK_FIELDS[number]>;
  const routes: Record<string, CompiledRoute> = Object.fromEntries([3, 7, 12, 30].map(seconds => [`practice-${seconds}`, compile(game, game.route.createPracticeSamples(newport, seconds), newport)]));
  Object.assign(out.shared, { circuit: t.TUTORIAL_CIRCUIT, laps: t.TUTORIAL_LAPS, timing: T, turnRate: game.rules.RULES.flightTurnRate, tickFields: TICK_FIELDS, pointFields: ROUTE_FIELDS, routes: Object.fromEntries(Object.entries(routes).map(([id, r]) => [id, packRoute(r)])) });

  // The Tutorial lap with the Example line. As in src/main.ts: check after a step, freeze, answer, press, one step at once.
  pin('src/main.ts', 'const due = duePrompt(tutorial, session.racers[0].state, confirmedRoutes[0]);', 'if (due) { tutorial.awaiting = due;', "if (ability === 'hop') race.pressHop(player); else race.pressThrust(player);");
  for (const [kind, seconds] of [['normal', 7], ['edge', 3], ['edge', 12], ['edge', 30]] as const) {
    const id = `practice-${seconds}`, race = new game.race.LocalRace([routes[id]], newport, t.TUTORIAL_LAPS), progress = t.freshTutorial(), ticks: unknown[][] = [], prompts: unknown[] = [];
    for (let i = 0; i < 6000 && !race.finished; i++) {
      race.step();
      const s = race.racers[0].state, due = t.duePrompt(progress, s, routes[id]);
      ticks.push(TICK_FIELDS.map(k => s[k]));
      if (!due) continue;
      progress.awaiting = due;
      const refused = t.answerPrompt(progress, due === 'hop' ? 'thrust' : 'hop', s.time), accepted = t.answerPrompt(progress, due, s.time);
      prompts.push({ tick: s.tick, ability: due, otherAbility: refused, answered: accepted, progress: structuredClone(progress) });
      if (due === 'hop') race.pressHop(0); else race.pressThrust(0);
      // This step runs before the next check, so its state is recorded without one.
      race.step(); ticks.push(TICK_FIELDS.map(k => race.racers[0].state[k]));
    }
    if (prompts.length !== 2) throw new Error(`Tutorial ${id}: expected two prompts, got ${prompts.length}`);
    out.add(kind, `lap/${id}`, 'tutorialLap', { route: id, practiceSeconds: seconds, ticks }, { prompts, finishTime: race.racers[0].state.finishTime, lapTimes: race.racers[0].state.lapTimes });
  }

  const base: PromptState = { tick: 1800, time: 30, distance: 0, speed: 20, movement: 'grounded', recoveringUntil: 0, recoveryWaiting: false, finished: false, thrustReadyAt: 0, hopReadyAt: 0 }, fresh = t.freshTutorial(), afterThrust: TutorialProgress = { thrustAt: 2, hopAt: null, awaiting: null };
  const due = (kind: VectorKind, id: string, change: Partial<PromptState>, progress: TutorialProgress = fresh, route = 'practice-7') => {
    const s = { ...base, ...change }, ability = t.duePrompt(progress, s as RaceState, routes[route]);
    if (!ability !== (kind === 'rejected')) throw new Error(`tutorial ${id}: expected ${kind}, got ${ability}`);
    out.add(kind, `prompt/${id}`, 'duePrompt', { route, progress, state: s }, ability);
  };
  due('normal', 'thrust', {}); due('normal', 'hop', {}, afterThrust);
  due('edge', 'exactly-at-the-earliest-relaxed-moment', { time: T.thrustAfter + T.relaxAfter }); due('edge', 'exactly-the-minimum-speed', { speed: T.minSpeed }); due('edge', 'recovery-just-over', { recoveringUntil: 30 }); due('edge', 'thrust-just-ready', { thrustReadyAt: 30 });
  const slow = game.route.sampleRoute(routes['practice-30'], 0).desiredSpeed * T.minPaceShare;
  if (slow >= T.minSpeed) throw new Error('The slow line should ask for less than the minimum speed');
  due('edge', 'slow-line-at-ninety-percent', { speed: slow }, fresh, 'practice-30'); due('rejected', 'slow-line-below-ninety-percent', { speed: below(slow) }, fresh, 'practice-30');
  due('rejected', 'too-early', { time: T.thrustAfter - 0.1 }); due('rejected', 'too-slow', { speed: below(T.minSpeed) }); due('rejected', 'airborne', { movement: 'airborne' }); due('rejected', 'recovering', { recoveringUntil: 30.5 }); due('rejected', 'waiting-to-recover', { recoveryWaiting: true });
  due('rejected', 'finished', { finished: true }); due('rejected', 'already-waiting', {}, { ...fresh, awaiting: 'thrust' }); due('rejected', 'both-used', {}, { thrustAt: 2, hopAt: 8, awaiting: null }); due('rejected', 'hop-too-soon', { time: 2 + T.hopGap - 0.1 }, afterThrust); due('rejected', 'hop-recharging', { hopReadyAt: 31 }, afterThrust);
  // A bend the strict limit refuses and the relaxed one accepts, found on the real line; and one both refuse.
  const line = routes['practice-7'], at = (test: (d: number) => boolean) => { for (let d = 0; d < line.length; d += 1) if (test(d)) return d; throw new Error('No such stretch on the practice line'); };
  const gentle = at(d => !t.straightAhead(line, d, 15) && t.straightAhead(line, d, 15, T.relaxedTurnShare)), sharp = at(d => !t.straightAhead(line, d, 25, T.relaxedTurnShare));
  due('rejected', 'bend-before-relaxing', { distance: gentle, speed: 15, time: T.thrustAfter + 0.5 }); due('edge', 'same-bend-after-relaxing', { distance: gentle, speed: 15 }); due('rejected', 'sharp-bend', { distance: sharp, speed: 25 });
  const ahead = (kind: VectorKind, id: string, distance: number, speed: number, share?: number) => out.add(kind, `ahead/${id}`, 'straightAhead', { route: 'practice-7', distance, speed, ...(share === undefined ? {} : { share }) }, t.straightAhead(line, distance, speed, share));
  ahead('normal', 'start', 0, 20); ahead('normal', 'gentle-relaxed', gentle, 15, T.relaxedTurnShare); ahead('edge', 'across-the-line', line.length - 5, 20); ahead('edge', 'standing-still', 0, 0); ahead('rejected', 'gentle-strict', gentle, 15); ahead('rejected', 'sharp', sharp, 25, T.relaxedTurnShare);
  for (const [kind, id, progress, ability] of [['normal', 'thrust', { ...fresh, awaiting: 'thrust' }, 'thrust'], ['normal', 'hop', { ...afterThrust, awaiting: 'hop' }, 'hop'], ['rejected', 'wrong-ability', { ...fresh, awaiting: 'thrust' }, 'hop'], ['rejected', 'nothing-awaited', fresh, 'thrust']] as const) {
    const live = structuredClone(progress) as TutorialProgress, answered = t.answerPrompt(live, ability, 4.25);
    out.add(kind, `answer/${id}`, 'answerPrompt', { progress, ability, time: 4.25 }, { answered, progress: live });
  }
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 10. Race camera (compared within 1e-9: zoom smoothing uses Math.log, which is outside the Q146 twin)

function raceCamera(game: Game) {
  const out = new Recorder('race-camera'), c = game.camera, R = c.RACE_CAMERA;
  const frame = (degrees: number, aspect: number, rx: number, ry: number, distance = 520): CourseFrame => {
    const angle = degrees * Math.PI / 180, away = { x: 0, y: Math.sin(angle), z: -Math.cos(angle) }, right = { x: 1, y: 0, z: 0 };
    return { away, right, up: { x: 0, y: -away.z, z: away.y }, cx: 0.02, cy: -0.05, rx, ry, tangent: 0.42279321873816176, aspect, distance, center: { x: 10, y: 0, z: -20 } };
  };
  const frames: Record<string, CourseFrame> = { landscape: frame(50, 2.1, 0.9, 0.75), portrait: frame(58, 0.47, 0.92, 0.7), tablet: frame(50, 1.33, 0.95, 0.9), close: frame(50, 2.1, 0.9, 0.75, 90) };
  Object.assign(out.shared, { settings: R, frames, followInputFields: ['dtMs', 'x', 'y', 'z'], followResultFields: ['velocityX', 'velocityZ', 'centerX', 'centerY', 'centerZ', 'distance'] });
  for (const [kind, length] of [['normal', 351], ['normal', 717], ['edge', 500], ['edge', 781.25], ['edge', 1313], ['edge', 0], ['rejected', -10]] as const) out.add(kind, `default-span/${length}`, 'defaultSpanFor', { length }, c.defaultSpanFor(length));
  for (const [id, f] of Object.entries(frames)) {
    out.add('normal', `limits/${id}`, 'distanceLimits', { frame: id }, { ...c.distanceLimits(f), spanAtCourse: c.spanForDistance(f, f.distance), distanceAt86: c.distanceForSpan(f, R.defaultSpanM) });
    out.add('normal', `pose/${id}/course`, 'poseOf', { frame: id, pose: { center: f.center, distance: f.distance } }, c.poseOf(f, { center: f.center, distance: f.distance }));
    out.add('normal', `pose/${id}/car`, 'poseOf', { frame: id, pose: { center: { x: 40, y: 1.2, z: -31 }, distance: 140 } }, c.poseOf(f, { center: { x: 40, y: 1.2, z: -31 }, distance: 140 }));
    const follow = (kind: VectorKind, name: string, car: Vec3, velocity: { x: number; z: number }, span: number) => out.add(kind, `follow/${id}/${name}`, 'followPose', { frame: id, car, velocity, span }, c.followPose(f, car, velocity, span));
    follow('normal', 'default', { x: 100, y: 0, z: 50 }, { x: 18, z: -9 }, R.defaultSpanM); follow('normal', 'airborne', { x: -30, y: 6, z: 12 }, { x: 3, z: 25 }, 100);
    follow('edge', 'look-ahead-cap', { x: 0, y: 0, z: 0 }, { x: 30, z: 40 }, 90); follow('edge', 'below-the-minimum', { x: 5, y: 0, z: 5 }, { x: 0, z: 0 }, 1); follow('edge', 'blends-into-the-course', { x: 80, y: 0, z: 80 }, { x: 0, z: 0 }, c.spanForDistance(f, f.distance) * 0.85); follow('edge', 'whole-course', { x: 200, y: 0, z: 200 }, { x: 0, z: 0 }, 1e6);
    const shared = (kind: VectorKind, name: string, points: Vec3[]) => out.add(kind, `shared/${id}/${name}`, 'sharedPose', { frame: id, points }, c.sharedPose(f, points));
    shared('normal', 'pack', [{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 3 }, { x: -3, y: 0, z: 5 }]); shared('normal', 'four-cars', [{ x: -40, y: 0, z: 10 }, { x: 30, y: 5, z: 22 }, { x: 12, y: 0, z: -30 }, { x: 0, y: 1, z: 0 }]);
    shared('edge', 'one-car', [{ x: 25, y: 2, z: -14 }]); shared('edge', 'spread-to-the-course', [{ x: -400, y: 0, z: 0 }, { x: 400, y: 0, z: 300 }]); shared('rejected', 'no-cars', []);
  }
  const pose = (x: number, distance: number): RacePose => ({ center: { x, y: 0, z: x / 3 }, distance });
  for (const [kind, id, current, goal, dtMs, hysteresis] of [['normal', 'sixty-hertz', pose(0, 300), pose(100, 100), 1000 / 60, false], ['normal', 'zoom-out', pose(0, 100), pose(20, 300), 8, true], ['edge', 'no-time', pose(0, 300), pose(100, 100), 0, false], ['edge', 'negative-time', pose(0, 300), pose(100, 100), -5, false], ['edge', 'long-frame', pose(0, 300), pose(100, 100), 250, false], ['edge', 'small-zoom-in-waits', pose(0, 300), pose(0, 290), 16, true], ['edge', 'exactly-at-the-hysteresis', pose(0, 300), pose(0, 300 * R.zoomInHysteresis), 16, true], ['edge', 'clear-zoom-in', pose(0, 300), pose(0, 200), 16, true]] as const)
    out.add(kind, `smooth/${id}`, 'smoothPose', { current, goal, dtMs, hysteresis }, c.smoothPose(current, goal, dtMs, hysteresis));

  // Copied from src/main.ts updateRaceCamera: the car's velocity from drawn positions, then follow and smooth.
  pin('src/main.ts', 'dt=followed.at?Math.min(250,now-followed.at):16', 'if(followed.car!==i||jump>25||dt<=0){followed.vx=followed.vz=0;}', 'else{const k=1-Math.exp(-dt/150);followed.vx+=((car.x-followed.x)/(dt/1000)-followed.vx)*k;followed.vz+=((car.z-followed.z)/(dt/1000)-followed.vz)*k;}');
  pin('src/presentation/scene.ts', 'this.racePose=smoothPose(this.racePose??{center:{x:f.center.x,y:f.center.y,z:f.center.z},distance:f.distance},goalPose,dtMs,goal.mode===\'shared\');');
  for (const id of ['landscape', 'portrait']) {
    const f = frames[id], cars = Array.from({ length: 90 }, (_, i): [number, Vec3] => [i === 0 ? 16 : i === 50 ? 250 : i % 7 === 0 ? 33 : 1000 / 60, { x: 40 * Math.sin(i / 30) + (i >= 70 ? 60 : 0), y: i > 20 && i < 30 ? 2 : 0, z: 40 * Math.cos(i / 30) }]);
    const last = { car: -1, x: 0, z: 0, vx: 0, vz: 0 }; let current: RacePose = { center: { ...f.center }, distance: f.distance };
    const expected = cars.map(([dt, car]) => {
      if (last.car !== 0 || Math.hypot(car.x - last.x, car.z - last.z) > 25 || dt <= 0) last.vx = last.vz = 0;
      else { const k = 1 - Math.exp(-dt / 150); last.vx += ((car.x - last.x) / (dt / 1000) - last.vx) * k; last.vz += ((car.z - last.z) / (dt / 1000) - last.vz) * k; }
      last.car = 0; last.x = car.x; last.z = car.z;
      current = c.smoothPose(current, c.followPose(f, car, { x: last.vx, z: last.vz }, R.defaultSpanM), dt);
      return [last.vx, last.vz, current.center.x, current.center.y, current.center.z, current.distance];
    });
    out.add('normal', `sequence/${id}`, 'followSequence', { frame: id, span: R.defaultSpanM, frames: cars.map(([dt, car]) => [dt, car.x, car.y, car.z]) }, expected);
  }

  // Copied from src/main.ts and scene.ts: the live zoom. It does not use pinchSpan or clampSpan, which only tests call,
  // so those are not recorded. Where the whole course is narrower than 73 m the stored factor would differ, not the view.
  pin('src/main.ts', 'const raceSpan=()=>Math.max(RACE_CAMERA.minSpanM,raceZoom*defaultSpanFor(activeTrack.length));', 'function setRaceSpan(span:number){const {min,max}=world.raceSpanLimits();raceZoom=Math.max(min,Math.min(max,span))/defaultSpanFor(activeTrack.length);}', 'if(gap>0&&pinchStart.gap>0)setRaceSpan(pinchStart.span*pinchStart.gap/gap);', 'setRaceSpan(raceSpan()*Math.exp(Math.max(-200,Math.min(200,e.deltaY))*0.002));', 'setRaceSpan(raceSpan()*(zoomIn?1/1.25:1.25));', 'String(Math.round(raceZoom*1000)/1000)', "if (action === 'race-zoom-reset' && settingsDialog.open) { raceZoom = 1;");
  pin('src/presentation/scene.ts', 'min:Math.min(RACE_CAMERA.minSpanM,spanForDistance(f,f.distance)),max:spanForDistance(f,f.distance)');
  type Zoom = { pinch: [number, number] } | { wheel: number } | { key: 'in' | 'out' } | { reset: true };
  const zoom = (kind: VectorKind, id: string, name: string, length: number, start: number, ops: Zoom[]) => {
    const f = frames[name], base = c.defaultSpanFor(length); let factor = start;
    const span = () => Math.max(R.minSpanM, factor * base), set = (value: number) => { const whole = c.spanForDistance(f, f.distance); factor = Math.max(Math.min(R.minSpanM, whole), Math.min(whole, value)) / base; };
    const after = ops.map(op => {
      if ('pinch' in op) { const [from, to] = op.pinch; if (to > 0 && from > 0) set(span() * from / to); }
      else if ('wheel' in op) set(span() * Math.exp(Math.max(-200, Math.min(200, op.wheel)) * 0.002));
      else if ('key' in op) set(span() * (op.key === 'in' ? 1 / 1.25 : 1.25));
      else factor = 1;
      return { factor, span: span(), stored: String(Math.round(factor * 1000) / 1000) };
    });
    out.add(kind, `zoom/${id}`, 'raceZoom', { frame: name, length, factor: start, ops }, after);
  };
  zoom('normal', 'pinch-out-and-in', 'landscape', 351, 1, [{ pinch: [200, 120] }, { pinch: [120, 180] }]); zoom('normal', 'wheel', 'tablet', 717, 1, [{ wheel: 53 }, { wheel: -120 }]); zoom('normal', 'keys-and-reset', 'portrait', 1313, 1, [{ key: 'out' }, { key: 'in' }, { key: 'out' }, { reset: true }]);
  zoom('edge', 'closest', 'landscape', 351, 1, [{ pinch: [100, 1000] }, { key: 'in' }]); zoom('edge', 'whole-course', 'landscape', 351, 1, [{ pinch: [1000, 10] }, { key: 'out' }]); zoom('edge', 'wheel-is-capped', 'landscape', 351, 1, [{ wheel: 5000 }, { wheel: -5000 }]); zoom('edge', 'course-narrower-than-the-minimum', 'close', 351, 1, [{ key: 'in' }, { key: 'out' }]); zoom('edge', 'stored-factor-below-the-minimum', 'landscape', 351, 0.2, [{ key: 'out' }]);
  zoom('rejected', 'fingers-together', 'landscape', 351, 1.1, [{ pinch: [0, 100] }, { pinch: [100, 0] }]);
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// 11. Save parsing

function saves(game: Game) {
  const out = new Recorder('saves'), s = game.settings, g = game.graphics;
  Object.assign(out.shared, { paints: [...game.themes.paintFinishes, ...game.themes.rewardPaintFinishes].map(p => p.id), graphicsChoices: g.graphicsChoices, keys: { preferences: s.PREFERENCES_KEY, graphics: g.GRAPHICS_KEY, raceCamera: 'roadster.raceCamera', raceZoom: 'roadster.raceZoomFactor', progression: game.progressionStorage.PROGRESSION_KEY, challenges: game.challengeStorage.CHALLENGE_KEY } });
  /** Names a stored text or value passes through `read`; `text` keeps the exact stored characters. */
  const reads = (fn: string, read: (text: string | null) => unknown, list: [VectorKind, string, string | null][]) => { for (const [kind, id, text] of list) out.add(kind, `${fn}/${id}`, fn, { text }, read(text)); };
  const json = JSON.stringify, drivers = [{ name: 'Ana', paint: 'glacier', badge: 'explorer' }, { name: 'Ben', paint: 'reward-pearl' }, { name: 'Cleo', paint: 'solar' }, { name: 'Dan', paint: 'verdant' }], preferences = { version: 1, laps: 4, circuitId: 'lax', ghost: false, drawingMode: 'whole', drivers };
  reads('parsePreferences', s.parsePreferences, [
    ['normal', 'complete', json(preferences)], ['normal', 'sectors', json({ ...preferences, drawingMode: 'sectors', ghost: true })], ['normal', 'nothing-stored', null],
    ['edge', 'laps-1', json({ ...preferences, laps: 1 })], ['edge', 'laps-6', json({ ...preferences, laps: 6 })], ['edge', 'laps-written-as-decimal', '{"version":1.0,"laps":3.0}'], ['edge', 'laps-written-as-exponent', '{"version":1,"laps":3e0}'], ['edge', 'repeated-member-last-wins', '{"version":1,"laps":3,"laps":5}'],
    ['edge', 'circuit-alias', json({ ...preferences, circuitId: 'launchsite' })], ['edge', 'retired-circuit', json({ ...preferences, circuitId: 'grand-canyon' })], ['edge', 'auto-drawing-is-not-stored', json({ ...preferences, drawingMode: 'auto' })], ['edge', 'five-drivers', json({ ...preferences, drivers: [...drivers, { name: 'Eve', paint: 'cobalt' }] })], ['edge', 'unknown-members-dropped', json({ ...preferences, extra: 1 })], ['edge', 'unknown-badge-is-kept', json({ ...preferences, drivers: [{ ...drivers[0], badge: 'nobody' }] })],
    ['rejected', 'laps-0', json({ ...preferences, laps: 0 })], ['rejected', 'laps-7', json({ ...preferences, laps: 7 })], ['rejected', 'laps-2.5', json({ ...preferences, laps: 2.5 })], ['rejected', 'laps-as-text', json({ ...preferences, laps: '3' })], ['rejected', 'laps-too-large-for-a-double', '{"version":1,"laps":1e999}'], ['rejected', 'unknown-circuit', json({ ...preferences, circuitId: 'moon' })], ['rejected', 'circuit-not-text', json({ ...preferences, circuitId: 5 })], ['rejected', 'ghost-not-a-flag', json({ ...preferences, ghost: 0 })],
    ['rejected', 'drivers-not-a-list', json({ ...preferences, drivers: { 0: drivers[0] } })], ['rejected', 'driver-values-wrong', json({ ...preferences, drivers: [null, 7, { name: 5, paint: 5, badge: 5 }, { paint: 'chrome' }] })], ['rejected', 'newer-version', json({ ...preferences, version: 2 })], ['rejected', 'version-as-text', json({ ...preferences, version: '1' })],
    ['rejected', 'broken-json', '{"version":1,"laps":'], ['rejected', 'trailing-comma', '{"version":1,"laps":3,}'], ['rejected', 'single-quotes', "{'version':1}"], ['rejected', 'not-a-number-literal', '{"version":1,"laps":NaN}'], ['rejected', 'byte-order-mark', `\ufeff${json(preferences)}`], ['rejected', 'empty-text', ''], ['rejected', 'a-list', '[1]'], ['rejected', 'a-number', '1'], ['rejected', 'null-text', 'null'],
  ]);
  // Names: at most 18 code points, control and direction characters removed, whitespace joined, never empty.
  const names: [VectorKind, string, string][] = [['normal', 'plain', 'Ana'], ['normal', 'accents', 'José Ñandú'], ['normal', 'inner-space', 'Ana   María'], ['edge', '18-letters', 'x'.repeat(18)], ['edge', '19-letters', 'x'.repeat(19)], ['edge', '19-emoji', '🚗'.repeat(19)], ['edge', 'joined-emoji-split', '👨‍👩‍👧'.repeat(5)], ['edge', 'cut-leaves-a-space', `${'x'.repeat(17)} yz`],
    ['edge', 'no-break-space', '\u00a0Ana\u00a0\u00a0B\u00a0'], ['edge', 'byte-order-mark-is-space', '\ufeffAna\ufeffB'], ['edge', 'ideographic-and-line-separators', 'A\u3000B\u2028C'], ['edge', 'zero-width-space-stays', 'A\u200bB'], ['edge', 'next-line-control-removed', 'A\u0085B'], ['edge', 'tab-removed-not-spaced', 'A\tB\nC'], ['edge', 'direction-overrides-removed', '\u202eAna\u2066B\u2069'], ['edge', 'markup-kept-as-text', '<b>A&B</b>'],
    ['rejected', 'empty', ''], ['rejected', 'only-spaces', '   '], ['rejected', 'only-controls', '\u0000\u0007\u001f'], ['rejected', 'only-direction-marks', '\u202a\u202c']];
  for (const [kind, id, value] of names) out.add(kind, `name/${id}`, 'cleanDriverName', { value, index: 2 }, s.cleanDriverName(value, 2));

  const stored = <T>(key: string, text: string | null, read: () => T, blocked = false): T => { store.data.clear(); if (text !== null) store.data.set(key, text); store.blocked = blocked; try { return read(); } finally { store.blocked = false; store.data.clear(); } };
  reads('loadGraphicsPreference', text => stored(g.GRAPHICS_KEY, text, () => g.loadGraphicsPreference('')), [
    ...g.graphicsChoices.map((choice): [VectorKind, string, string] => ['normal', choice, json({ choice, renderer: 'webgl2' })]), ['normal', 'nothing-stored', null], ['edge', 'renderer-kept', json({ choice: 'low', renderer: 'webgpu' })], ['edge', 'choice-missing', json({ renderer: 'webgl2' })],
    ['rejected', 'unknown-tier', json({ choice: 'extreme', renderer: 'metal' })], ['rejected', 'wrong-case', json({ choice: 'High' })], ['rejected', 'tier-not-text', json({ choice: 2 })], ['rejected', 'broken-json', '{'], ['rejected', 'a-number', '5'], ['rejected', 'null-text', 'null'],
  ]);
  // Copied from src/main.ts, which reads both values inline. Automated browsers start on the whole course; a phone app does not.
  pin('src/main.ts', "const saved=localStorage.getItem(RACE_CAMERA_KEY);return saved==='course'||saved==='follow'?saved:navigator.webdriver?'course':'follow';", 'const v=Number(localStorage.getItem(RACE_ZOOM_KEY));return Number.isFinite(v)&&v>0?v:1;');
  reads('raceCameraChoice', text => text === 'course' || text === 'follow' ? text : 'follow', [['normal', 'follow', 'follow'], ['normal', 'course', 'course'], ['normal', 'nothing-stored', null], ['rejected', 'wrong-case', 'Course'], ['rejected', 'json-text', '"course"'], ['rejected', 'empty', '']]);
  reads('raceZoomFactor', text => { const v = Number(text); return Number.isFinite(v) && v > 0 ? v : 1; }, [['normal', 'zoomed-out', '1.25'], ['normal', 'nothing-stored', null], ['edge', 'surrounding-space', ' 1.5\n'], ['edge', 'exponent', '1e-1'], ['edge', 'hexadecimal', '0x2'], ['edge', 'leading-dot', '.5'], ['edge', 'tiny', '5e-324'],
    ['rejected', 'empty', ''], ['rejected', 'zero', '0'], ['rejected', 'negative', '-1'], ['rejected', 'infinity', 'Infinity'], ['rejected', 'too-large', '1e999'], ['rejected', 'comma-decimal', '1,5'], ['rejected', 'words', 'wide'], ['rejected', 'trailing-unit', '1.5x']]);
  const medals = { version: 1, medals: { 'coastal-launch': ['rival', 'finish'], 'older-venue': ['clean'] }, cups: ['fleet', 'pacific'] };
  reads('parseProgression', game.progressionStorage.parseProgression, [
    ['normal', 'saved', json(medals)], ['normal', 'nothing-stored', null], ['edge', 'repeats-and-unknown-medals', json({ ...medals, medals: { lax: ['clean', 'clean', 'gold'] } })], ['edge', 'circuit-with-no-known-medal', json({ ...medals, medals: { lax: ['gold'], 'golden-gate': [] } })], ['edge', 'unknown-cup', json({ ...medals, cups: ['moon', 'frontier'] })], ['edge', 'longest-circuit-id', json({ ...medals, medals: { ['a'.repeat(64)]: ['finish'], ['b'.repeat(65)]: ['finish'] } })],
    ['edge', 'only-the-first-500-circuits', json({ ...medals, medals: Object.fromEntries(Array.from({ length: 502 }, (_, i) => [`venue-${i}`, ['finish']])) })], ['edge', 'medals-as-a-list', json({ ...medals, medals: [['finish']] })],
    ['rejected', 'bad-circuit-ids', json({ ...medals, medals: { 'Lax': ['finish'], 'a b': ['finish'], '': ['finish'], lax: 'finish' } })], ['rejected', 'medals-missing', json({ version: 1, cups: ['fleet'] })], ['rejected', 'cups-not-a-list', json({ ...medals, cups: 'fleet' })], ['rejected', 'newer-version', json({ ...medals, version: 2 })], ['rejected', 'broken-json', '{'],
  ]);
  reads('parseChallenges', game.challengeStorage.parseChallenges, [['normal', 'saved', '{"version":1,"completed":["frontier-champion","fleet-explorer"]}'], ['normal', 'nothing-stored', null], ['edge', 'repeats-and-unknown', '{"version":1,"completed":["alpine-precision","alpine-precision","moon",4]}'], ['rejected', 'not-a-list', '{"version":1,"completed":"fleet-explorer"}'], ['rejected', 'newer-version', '{"version":2,"completed":["fleet-explorer"]}'], ['rejected', 'broken-json', '{'], ['rejected', 'null-text', 'null']]);

  // What is written back, and what every reader answers when storage is blocked.
  const parsed = s.parsePreferences(json(preferences));
  out.add('normal', 'write/preferences', 'savePreferences', { preferences: parsed }, stored(s.PREFERENCES_KEY, null, () => { s.savePreferences(parsed); return store.data.get(s.PREFERENCES_KEY)!; }));
  out.add('normal', 'write/graphics', 'saveGraphicsPreference', { choice: 'high', renderer: 'webgl2' }, stored(g.GRAPHICS_KEY, null, () => { g.saveGraphicsPreference({ choice: 'high', renderer: 'webgl2' }); return store.data.get(g.GRAPHICS_KEY)!; }));
  out.add('rejected', 'blocked/preferences', 'loadPreferences', { storage: 'throws' }, stored(s.PREFERENCES_KEY, json(preferences), () => { s.savePreferences(parsed); return s.loadPreferences(); }, true));
  out.add('rejected', 'blocked/graphics', 'loadGraphicsPreference', { storage: 'throws' }, stored(g.GRAPHICS_KEY, '{"choice":"low"}', () => g.loadGraphicsPreference(''), true));
  return out;
}

// ---------------------------------------------------------------------------------------------------------------
// Command line

const nameOf = (module: string) => module === 'index' ? 'index.json' : `${module}.json.gz`;
const readStored = (file: string) => {
  const url = new URL(file, DIRECTORY);
  if (!existsSync(url)) return null;
  const bytes = readFileSync(url);
  return file.endsWith('.gz') ? gunzipSync(bytes).toString('utf8') : bytes.toString('utf8').replaceAll('\r\n', '\n');
};

async function main() {
  const write = process.argv.includes('--write'), { result } = await runDeterministicTask<Record<string, string>>(new URL(import.meta.url));
  const expected = new Set(Object.keys(result).map(nameOf));
  let changed = false;
  if (write) mkdirSync(DIRECTORY, { recursive: true });
  for (const file of existsSync(DIRECTORY) ? readdirSync(DIRECTORY) : []) if (file !== 'README.md' && !expected.has(file)) { if (write) rmSync(new URL(file, DIRECTORY)); else { changed = true; console.log(`${file}: not produced any more`); } }
  for (const [module, text] of Object.entries(result)) {
    const file = nameOf(module);
    if (write) writeFileSync(new URL(file, DIRECTORY), file.endsWith('.gz') ? gzipSync(text, { level: 9 }) : text);
    const same = readStored(file) === text;
    changed ||= !same;
    console.log(`${file}: ${text.length} characters of JSON, ${same ? 'matches' : 'DIFFERS'}`);
  }
  if (changed) process.exitCode = 1;
}
if (isMainThread && process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) await main();
