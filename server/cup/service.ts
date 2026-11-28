import { createHash, randomBytes, timingSafeEqual } from 'node:crypto';
import { circuits } from '../../src/content/circuits';
import { COMPILER_VERSION } from '../../src/core/route';
import { RULES } from '../../src/core/simulation';
import type { TrackDefinition } from '../../src/core/types';
import {
  CUP_CIRCUITS, CUP_DEADLINE_DAYS, CUP_MAX_LAPS, CUP_MAX_PLAYERS, CUP_PROTOCOL, CUP_RETENTION_MS, cupStandings,
  type CupErrorReason, type CupPress, type CupView,
} from '../../src/cup/protocol';
import { readLine, readPresses, runDeadlineMs, simulateRun } from './runs';
import type { CupStore, StoredCup, StoredRun } from './store';

/** A refused cup request: an HTTP status and a stable reason the game words (src/cup/protocol.ts). */
export class CupError extends Error {
  constructor(readonly reason: CupErrorReason, readonly status = 400) { super(reason); }
}
const ID_ALPHABET = '23456789ABCDEFGHJKMNPQRSTUVWXYZ';
const randomId = (length: number) => [...randomBytes(length)].map(b => ID_ALPHABET[b % ID_ALPHABET.length]).join('');
const hash = (token: string) => createHash('sha256').update(token).digest('hex');
const cleanName = (value: unknown, fallback: string) => String(value ?? '').replace(/[\u0000-\u001f]/g, '').trim().slice(0, 24) || fallback;
const cleanPaint = (value: unknown) => String(value ?? 'glacier').replace(/[^a-z0-9-]/gi, '').slice(0, 24) || 'glacier';

export interface CupServiceOptions { now?: () => number; tracks?: () => Map<string, TrackDefinition>; versions?: { physics: number; compiler: number } }

/**
 * The Weekend Cup rules (plan steps 6.1–6.2), independent of HTTP: create, join, one counted run per
 * circuit (the line locks when its countdown starts), the server's own time for each run, watching other
 * runs only after your own on that circuit, and the cleanup of overdue runs and expired cups.
 */
export class CupService {
  private readonly now: () => number;
  private readonly tracks: () => Map<string, TrackDefinition>;
  private readonly versions: { physics: number; compiler: number };
  /** One re-simulation at a time, so live duel rooms keep their CPU. */
  private queue: Promise<unknown> = Promise.resolve();
  constructor(readonly store: CupStore, options: CupServiceOptions = {}) {
    this.now = options.now ?? Date.now;
    this.tracks = options.tracks ?? (() => new Map(circuits.map(c => [c.id, c.track])));
    this.versions = options.versions ?? { physics: RULES.version, compiler: COMPILER_VERSION };
  }

  private async cup(id: unknown) {
    const cup = typeof id === 'string' && /^[0-9A-Z]{6,10}$/.test(id) ? await this.store.getCup(id) : undefined;
    if (!cup) throw new CupError('cup-not-found', 404);
    return cup;
  }
  private async player(cup: StoredCup, token: unknown) {
    if (typeof token !== 'string' || token.length < 20 || token.length > 100) throw new CupError('not-joined', 403);
    const digest = Buffer.from(hash(token));
    const player = (await this.store.players(cup.id)).find(p => { const stored = Buffer.from(p.tokenHash); return stored.length === digest.length && timingSafeEqual(stored, digest); });
    if (!player) throw new CupError('not-joined', 403);
    return player;
  }
  /** New runs need the versions the cup was made with (the same rules, compiler and circuits). */
  private current(cup: StoredCup) {
    const tracks = this.tracks();
    return cup.versions.physics === this.versions.physics && cup.versions.compiler === this.versions.compiler
      && cup.circuits.every(id => tracks.get(id)?.version === cup.versions.tracks[id]);
  }

  async view(id: string): Promise<CupView> {
    const cup = await this.cup(id);
    const [players, runs] = await Promise.all([this.store.players(cup.id), this.store.runs(cup.id)]);
    return {
      protocol: CUP_PROTOCOL, id: cup.id, name: cup.name, circuits: cup.circuits, laps: cup.laps, deadline: cup.deadline, created: cup.created, versions: cup.versions,
      players: players.map(p => ({ id: p.id, name: p.name, paint: p.paint })),
      runs: runs.map(r => ({ player: r.player, circuit: r.circuit, status: r.status, time: r.status === 'done' ? r.time : null })),
      standings: cupStandings(players.map(p => p.id), cup.circuits, runs),
      closed: this.now() >= cup.deadline,
    };
  }

  async create(input: { name?: unknown; circuits?: unknown; laps?: unknown; deadlineDays?: unknown; driver?: { name?: unknown; paint?: unknown } }) {
    const tracks = this.tracks(), list = Array.isArray(input.circuits) ? input.circuits.map(String) : [];
    const name = cleanName(input.name, ''), laps = Number(input.laps), days = Number(input.deadlineDays);
    if (!name || list.length !== CUP_CIRCUITS || new Set(list).size !== CUP_CIRCUITS || !list.every(id => tracks.has(id))
      || !Number.isInteger(laps) || laps < 1 || laps > CUP_MAX_LAPS || !(CUP_DEADLINE_DAYS as readonly number[]).includes(days)) throw new CupError('cup-invalid');
    const created = this.now();
    let id = randomId(8);
    while (await this.store.getCup(id)) id = randomId(8);
    const cup: StoredCup = { id, name, circuits: list, laps, created, deadline: created + days * 24 * 3600_000,
      versions: { ...this.versions, tracks: Object.fromEntries(list.map(c => [c, tracks.get(c)!.version])) } };
    await this.store.createCup(cup);
    const joined = await this.join(id, input.driver ?? {});
    return joined;
  }

  async join(id: string, driver: { name?: unknown; paint?: unknown }) {
    const cup = await this.cup(id);
    if (this.now() >= cup.deadline) throw new CupError('cup-closed', 409);
    const players = await this.store.players(cup.id);
    if (players.length >= CUP_MAX_PLAYERS) throw new CupError('cup-full', 409);
    const token = randomBytes(24).toString('base64url');
    let player = randomId(6);
    while (players.some(p => p.id === player)) player = randomId(6);
    await this.store.addPlayer({ cup: cup.id, id: player, name: cleanName(driver.name, 'Driver'), paint: cleanPaint(driver.paint), tokenHash: hash(token), joined: this.now() });
    return { player, token, cup: await this.view(cup.id) };
  }

  /** The counted attempt: the line is locked as the countdown starts. Quitting afterwards cannot buy a retry. */
  async start(id: string, input: { token?: unknown; circuit?: unknown; line?: unknown }) {
    const cup = await this.cup(id), player = await this.player(cup, input.token);
    if (this.now() >= cup.deadline) throw new CupError('cup-closed', 409);
    if (!this.current(cup)) throw new CupError('cup-version', 409);
    const circuit = String(input.circuit ?? ''), track = this.tracks().get(circuit);
    if (!track || !cup.circuits.includes(circuit)) throw new CupError('cup-invalid');
    const line = readLine(input.line, track);
    if (!line.ok) throw new CupError('line-invalid');
    const started = this.now();
    const stored: StoredRun = { cup: cup.id, player: player.id, circuit, line: line.samples.map(p => [p.x, p.z, p.time]), started, deadline: started + runDeadlineMs(track, cup.laps), status: 'running', presses: null, time: null, finished: null };
    if (!await this.store.startRun(stored)) throw new CupError('run-exists', 409);
    return { circuit, started, deadline: stored.deadline };
  }

  /** The presses arrive at the finish; the server's re-simulated time is recorded (once). */
  async finish(id: string, input: { token?: unknown; circuit?: unknown; presses?: unknown }) {
    const cup = await this.cup(id), player = await this.player(cup, input.token);
    const circuit = String(input.circuit ?? ''), presses = readPresses(input.presses);
    if (!presses) throw new CupError('run-invalid');
    const run = (await this.store.runs(cup.id)).find(r => r.player === player.id && r.circuit === circuit);
    if (!run) throw new CupError('run-not-found', 404);
    if (run.status === 'done') return { time: run.time, cup: await this.view(cup.id) };
    const time = await this.settle(cup, run, presses);
    return { time, cup: await this.view(cup.id) };
  }

  private settle(cup: StoredCup, run: StoredRun, presses: CupPress[]) {
    const task = this.queue.then(async () => {
      const track = this.tracks().get(run.circuit);
      const line = track && readLine(run.line, track);
      const time = line?.ok ? await simulateRun(line.route, track!, cup.laps, presses) : null;
      await this.store.finishRun(cup.id, run.player, run.circuit, { presses, time, finished: this.now() });
      const stored = (await this.store.runs(cup.id)).find(r => r.player === run.player && r.circuit === run.circuit);
      return stored?.time ?? time;
    });
    this.queue = task.catch(() => {});
    return task;
  }

  /** Another driver's run (line and presses) to watch, only after your own counted run on that circuit. */
  async watch(id: string, input: { token?: unknown; circuit?: unknown; player?: unknown }) {
    const cup = await this.cup(id), me = await this.player(cup, input.token);
    const runs = await this.store.runs(cup.id), circuit = String(input.circuit ?? '');
    if (!runs.some(r => r.player === me.id && r.circuit === circuit && r.status === 'done')) throw new CupError('watch-locked', 403);
    const run = runs.find(r => r.player === String(input.player ?? '') && r.circuit === circuit && r.status === 'done');
    if (!run) throw new CupError('run-not-found', 404);
    return { player: run.player, circuit, laps: cup.laps, line: run.line, presses: run.presses ?? [], time: run.time };
  }

  /** Runs whose presses never arrived are raced with what was received; expired cups are deleted. */
  async sweep() {
    for (const run of await this.store.overdueRuns(this.now())) {
      const cup = await this.store.getCup(run.cup);
      if (cup) await this.settle(cup, run, run.presses ?? []);
    }
    return this.store.purge(this.now() - CUP_RETENTION_MS);
  }
}
