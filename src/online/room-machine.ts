import { cleanDriverName } from '../core/driver-name';
import { MIN_SEATS } from '../core/seat-limits';
import type { CompiledRoute, DrawSample } from '../core/types';
import { resolveBallot } from '../core/rematch-vote';
import { createSeries, finalizeSeriesRound, seriesStandings, type SeriesState } from '../core/series';
import type { DuelReason } from '../duels/errors';
import type { DriverSeat, DuelPhase, DuelVenue, Rematch, RoomView } from '../duels/protocol';

/**
 * The private room's rules as a pure state machine (plan `docs/plans/pending/private-multiplayer-2.md` §5.1, backlog
 * B08). It owns phases, seats, host, lines and readiness, votes, reconnect reservations and the drawing grace period.
 * It never touches sockets, timers or the simulation: the adapter (`server/duel-room.ts`) turns messages and
 * Colyseus callbacks into commands, passes the clock in, and carries out the returned effects in order. Wire messages
 * and their order are unchanged (protocol 5).
 */

/** Seconds a dropped driver keeps their seat (Colyseus `allowReconnection`); expiry arrives as a `leave`. */
export const RECONNECT_SECONDS = 30;
/** Minimum milliseconds between one seat's line uploads. */
export const LINE_UPLOAD_INTERVAL_MS = 800;
/** Seconds staging waits for every connected device to load the circuit before the countdown starts anyway (B16). */
export const STAGING_SECONDS = 10;
/** B34.5 (owner 2026-12-08: waiting screens longer): staging shows at least this long even when everyone has loaded. */
export const STAGING_MIN_MS = 4_000;
/** Seconds each drawing phase lasts (owner decision Q6, changed from 45 to 30 on 2026-11-30; B15), and the grace after it for a cut-off stroke to arrive. */
export const DRAWING_SECONDS = 30;
/** Owner 2026-12-09: seconds added to every private-room drawing window (loading allowance); nobody's time is cut short. */
export const DRAWING_EXTRA_SECONDS = 5;
const FINAL_DRAWING_MS = 5_000;
const PREPARATION_MS = 10_000;
/** B34.5: the circuit preparation before drawing shows at least this long even when every device is ready. */
export const PREPARATION_MIN_MS = 3_000;
/** B22: Results of a Grand Prix race wait this long (or for the host's Next) before the next race's drawing. */
export const INTERMISSION_SECONDS = 30;
export const PARTIAL_GRACE_MS = 1500;
/** A dropped host keeps the role this long; then the next connected seat takes it until the host returns (B17, plan 3.3). */
export const HOST_MIGRATION_MS = 10_000;

export interface Venue { id: string; version: number }
export interface MachineSeat extends DriverSeat {
  versions: Record<string, number>;
  preparesDrawing?: boolean;
  route?: CompiledRoute;
  samples?: DrawSample[];
  validatingLine?: true;
  /** Highest ability sequence seen this round. */ lastSequence: number;
  /** Clock of the last accepted line upload (ms). */ lastUpload: number;
  /** Staging: this seat's device has loaded the circuit. */ loaded?: boolean;
  /** The last cut-off stroke sent before the drawing deadline (raw, completed at resolution). */ partial?: unknown;
}
export type CompiledLine = { ok: true; route: CompiledRoute; samples: DrawSample[] } | { ok: false; reason: 'line-unreadable' | 'line-invalid'; detail?: string };

/** Server-side services the rules consult; pure functions of their inputs and the server's configuration. */
export interface RoomContext<V extends Venue> {
  /** An offered circuit, or undefined. */ venue(id: unknown): V | undefined;
  /** Whether this room may become a `capacity`-seat room on circuit `id` (server load; B11). */ canSwitchTo(id: string, capacity: number): boolean;
  /** The most seats a room on circuit `id` may offer (`DUEL_MAX_SEATS` and the seat budget). */ maxSeats(id: string): number;
  /** Completes a cut-off stroke with the reference line and compiles it; not ok when it is not usable (B15). */
  complete(samples: unknown, venue: V): { ok: true; route: CompiledRoute; samples: DrawSample[] } | { ok: false };
  /** The circuit's reference route, driven by a seat that sits out (its car is withdrawn at the start). */
  reference(venue: V): CompiledRoute;
  /** Optional inline compiler for deterministic callers. The room server handles compileLine asynchronously. */
  compile?(samples: unknown, venue: V): CompiledLine;
}
export type RoomCommand =
  | { type: 'join'; id: string; name: unknown; paint: unknown; versions?: Record<string, number>; preparesDrawing?: boolean }
  | { type: 'driver-profile'; by: string; name?: unknown; paint?: unknown }
  | { type: 'start'; by: string }
  | { type: 'drawing-ready'; by: string; round?: unknown; attempt?: unknown }
  | { type: 'settings'; by: string; circuit?: unknown; laps?: unknown; capacity?: unknown; grandPrix?: unknown }
  /** B22: the host moves a Grand Prix on from Results before the intermission deadline. */
  | { type: 'next'; by: string; round: unknown }
  | { type: 'remove'; by: string; id?: unknown; carRunning?: boolean }
  | { type: 'line'; by: string; round?: unknown; samples?: unknown; partial?: unknown }
  | { type: 'line-compiled'; by: string; round: number; result: CompiledLine }
  | { type: 'press'; by: string; round?: unknown; sequence?: unknown }
  | { type: 'lobby'; by: string; round?: unknown }
  | { type: 'rematch'; by: string; round?: unknown; vote?: unknown }
  | { type: 'drop'; id: string }
  | { type: 'reconnect'; id: string; preparesDrawing?: boolean }
  /** The seat leaves for good (Home, removal, or an expired reservation); `carRunning`: its car is racing and unfinished. */
  | { type: 'leave'; id: string; carRunning: boolean }
  /** The reconnect window ran out without an explicit leave: the seat stays as Away (B18a, plan §7.1). */
  | { type: 'away'; id: string; carRunning: boolean }
  /** The adapter ended this seat's unfinished car (15-minute race cap). */
  | { type: 'withdraw'; id: string }
  /** A device reports the circuit loaded for `round` (staging). */
  | { type: 'loaded'; by: string; round?: unknown }
  /** Clock input for deadlines (staging); the adapter sends it while a deadline runs. */
  | { type: 'tick' }
  | { type: 'countdownEnded' }
  /** `finishes`: this round's result per seat id (rank and time only for finishers; B22 scores it once). */
  | { type: 'raceFinished'; finishes?: { seat: string; finishTime: number | null }[] };
export type RoomEffect<V extends Venue = Venue> =
  | { type: 'publish' }
  | { type: 'fail'; to: string; reason: DuelReason; detail?: string }
  | { type: 'compileLine'; by: string; round: number; venue: V; samples: unknown }
  | { type: 'lock' }
  | { type: 'unlock' }
  /** Build the race from the seats' routes (phase is `staging`), publish, send the first frame; the clock waits. */
  | { type: 'startRace' }
  /** Staging ended: start the 3 s countdown. */
  | { type: 'beginCountdown' }
  /** Drop the race, pending ability commands and events. */
  | { type: 'resetRace' }
  | { type: 'clearAbilities' }
  | { type: 'kick'; id: string }
  /** The room's circuit changed (recount capacity). */
  | { type: 'circuit'; venue: V }
  /** The room's seat count changed (Colyseus `maxClients`). */
  | { type: 'capacity'; capacity: number }
  /** A different Grand Prix schedule may change the room's reserved load. */
  | { type: 'schedule' }
  /** End this seat's car now (clear its commands, mark it finished). */
  | { type: 'withdrawCar'; id: string };
export interface RoomOutcome<V extends Venue = Venue> {
  effects: RoomEffect<V>[];
  /** `join`: why the seat was refused. */ refused?: DuelReason;
  /** `press`: what the adapter does next. `ignore` = drop silently; `racing` = check the race and apply. */
  press?: 'ignore' | 'duplicate' | 'unavailable' | 'racing';
  /** `drop`: whether to hold the seat for a reconnect. */ reconnect?: boolean;
}
export interface RoomInit<V extends Venue> { created: number; venue: V; laps: number; physics: number; compiler: number; capacity: number; finalDrawingWindow?: boolean }

export class RoomMachine<V extends Venue = Venue> {
  phase: DuelPhase = 'lobby';
  private preparation?: { attempt: number; venue: V; since: number; until: number; ready: Set<string>; start(now: number): RoomOutcome<V> };
  private preparationAttempt = 0;
  private preparedRound = -1;
  private preparationFailed = false;
  get visiblePhase(): DuelPhase { return this.preparation ? 'preparing' : this.phase; }
  round = 0;
  host = '';
  laps: number;
  venue: V;
  capacity: number;
  seats: MachineSeat[] = [];
  /** Seats inside their reconnect window. */ readonly reserved = new Set<string>();
  /** B22: the host's Grand Prix schedule (lobby) and, from race 1, the series keyed by seat id. */
  schedule?: V[]; series?: SeriesState; resultsSince = 0; private scoredRound = -1; intermissionSeconds = INTERMISSION_SECONDS;
  private seriesDrivers: NonNullable<NonNullable<RoomView['grandPrix']>['drivers']> = {};
  private previousRanks = new Map<string, number>();
  /** Seats the host removed: their drop gets no reconnect window. */ readonly removed = new Set<string>();
  drawingSince = 0;
  private finalDrawingUntil?: number;
  private get drawingDeadline() { return this.finalDrawingUntil ?? this.drawingSince + this.drawingSeconds * 1000; }
  stagingSince = 0;
  /** B17: when the host dropped (undefined while connected), and the host to hand the role back to on reconnect. */
  hostDroppedAt?: number;
  homeHost?: string;
  /** The host who held the role while connected and dropped; only they may reclaim it after a migration (B21 review 3). */
  private droppedHost?: string;
  /** Drawing phase length in seconds (tests shorten it). */
  drawingSeconds = DRAWING_SECONDS;
  /** Staging length in seconds (tests shorten it). */
  stagingSeconds = STAGING_SECONDS;
  /** Minimum staging and preparation display in ms (B34.5; tests may shorten them). */
  stagingMinMs = STAGING_MIN_MS; preparationMinMs = PREPARATION_MIN_MS;
  readonly created: number;
  private readonly physics: number;
  private readonly compiler: number;
  private readonly finalDrawingWindow: boolean;

  constructor(init: RoomInit<V>, private readonly context: RoomContext<V>) {
    this.created = init.created; this.venue = init.venue; this.laps = init.laps; this.capacity = init.capacity; this.physics = init.physics; this.compiler = init.compiler;
    this.finalDrawingWindow = init.finalDrawingWindow === true;
  }

  /** The `room` message. */
  view(now = Date.now()): RoomView {
    const preparation = this.preparation;
    const phase = this.visiblePhase;
    const ends = preparation?.until ?? (this.phase === 'staging' ? this.stagingSince + this.stagingSeconds * 1000 : this.phase === 'drawing' ? this.drawingDeadline : this.intermission() && !this.preparationFailed ? this.resultsSince + this.intermissionSeconds * 1000 : undefined);
    return { deadline: ends === undefined ? null : { phase, remainingMs: Math.max(0, Math.round(ends - now)) }, created: this.created, capacity: this.capacity, phase,
      ...(preparation ? { preparation: { attempt: preparation.attempt, circuit: preparation.venue.id as DuelVenue, ready: [...preparation.ready] } } : {}),
      ...(phase === 'drawing' && this.preparedRound === this.round ? { preparedDrawing: true } : {}),
      ...(phase === 'drawing' && this.finalDrawingUntil !== undefined ? { finalDrawing: true } : {}),
      ...(this.preparationFailed ? { preparationFailed: true } : {}), circuit: this.venue.id as DuelVenue, laps: this.laps, round: this.round, host: this.host,
      drivers: this.seats.map(({ id, name, paint, ready, connected, withdrawn, vote, loaded, sittingOut, away }) => ({ ...(away ? { away: true } : {}), ...(!connected && !away ? { reconnecting: this.reserved.has(id) } : {}), id, name, paint, ready, connected, withdrawn, vote, loaded: !!loaded, sittingOut: !!sittingOut })),
      driverProfiles: true, physics: this.physics, compiler: this.compiler, trackVersion: this.venue.version, ...(this.schedule ? { grandPrix: this.grandPrixView() } : {}) };
  }
  seat(id: string) { return this.seats.find(s => s.id === id); }

  apply(command: RoomCommand, now: number): RoomOutcome<V> {
    // Keep the originating lobby or results intact until preparation succeeds.
    if (this.preparation && (command.type === 'start' || command.type === 'next' || command.type === 'rematch' ||
      command.type === 'lobby' || command.type === 'settings' || command.type === 'driver-profile')) return none();
    switch (command.type) {
      case 'join': {
        if (this.visiblePhase !== 'lobby') return { effects: [], refused: 'room-started' };
        // Seats held for reconnection count; a transport join racing a capacity cut is refused here (B10 review).
        if (this.seats.length >= this.capacity) return { effects: [], refused: 'room-full' };
        if (this.schedule?.some(v => command.versions?.[v.id] !== v.version)) return { effects: [], refused: 'circuit-version' };
        this.seats.push({ versions: { ...(command.versions ?? {}) }, preparesDrawing: command.preparesDrawing, id: command.id, name: String(command.name ?? 'Driver').trim().slice(0, 24) || 'Driver',
          paint: String(command.paint ?? 'glacier').slice(0, 24), ready: false, connected: true, withdrawn: false, vote: null, lastSequence: 0, lastUpload: -Infinity });
        if (!this.host) this.host = command.id;
        return publish();
      }
      case 'driver-profile': {
        const seat = this.seat(command.by);
        if (this.phase !== 'lobby' || !seat?.connected ||
          typeof command.name !== 'string' || typeof command.paint !== 'string' ||
          !/^[a-z][a-z0-9-]{0,23}$/.test(command.paint)) return none();
        const name = cleanDriverName(command.name, this.seats.indexOf(seat));
        if (seat.name === name && seat.paint === command.paint) return none();
        seat.name = name;
        seat.paint = command.paint;
        return publish();
      }
      case 'start': {
        if (command.by !== this.host || this.phase !== 'lobby' || this.seats.length < 2 || this.seats.some(s => !s.connected)) return none();
        return this.prepareDrawing(this.schedule?.[0] ?? this.venue, now, time => this.startDrawing(time));
      }
      case 'drawing-ready': {
        const prep = this.preparation, seat = this.seat(command.by);
        if (!prep || !seat?.connected || command.round !== this.round || command.attempt !== prep.attempt) return none();
        if (now >= prep.until) return this.finishPreparation(now);
        if (prep.ready.has(seat.id)) return none();
        prep.ready.add(seat.id);
        return this.finishPreparation(now);
      }
      // The host changes circuit and laps in the lobby; from Results the host's `lobby` message comes back here first.
      case 'settings': {
        if (command.by !== this.host || this.phase !== 'lobby') return none();
        const venue = this.context.venue(command.circuit), laps = command.laps;
        if (!venue || !Number.isInteger(laps) || (laps as number) < 1 || (laps as number) > 6) return fail(command.by, 'settings-invalid');
        // Capacity (protocol 6) is optional; it must fit the server's limit and every seated driver.
        const capacity = command.capacity === undefined ? this.capacity : command.capacity;
        if (!Number.isInteger(capacity) || (capacity as number) < MIN_SEATS || (capacity as number) > this.context.maxSeats(venue.id) || (capacity as number) < this.seats.length) return fail(command.by, 'settings-invalid');
        if (this.seats.some(s => s.versions[venue.id] !== venue.version)) return fail(command.by, 'circuit-version');
        // B22: null clears the format; a list of 2–6 offered circuits sets a Grand Prix (each must seat the room).
        let schedule = this.schedule;
        if (command.grandPrix === null) schedule = undefined;
        else if (command.grandPrix !== undefined) {
          if (!Array.isArray(command.grandPrix) || command.grandPrix.length < 2 || command.grandPrix.length > 6) return fail(command.by, 'settings-invalid');
          const list = Array.from(command.grandPrix, id => this.context.venue(id));
          if (list.some(v => !v)) return fail(command.by, 'settings-invalid');
          schedule = list as V[];
        }
        if (schedule?.some(v => this.context.maxSeats(v.id) < (capacity as number))) return fail(command.by, 'settings-invalid');
        if (schedule?.some(v => this.seats.some(s => s.versions[v.id] !== v.version))) return fail(command.by, 'circuit-version');
        const effects: RoomEffect<V>[] = [];
        // Circuit and seats are checked together, also for a seats-only change (B10 review).
        if (venue.id !== this.venue.id || capacity !== this.capacity || schedule !== this.schedule) {
          const circuits = new Set([venue.id, ...(schedule ?? []).map(v => v.id)]);
          if ([...circuits].some(id => !this.context.canSwitchTo(id, capacity as number))) return fail(command.by, 'circuit-busy');
        }
        if (venue.id !== this.venue.id) effects.push({ type: 'circuit', venue });
        if (capacity !== this.capacity) effects.push({ type: 'capacity', capacity: capacity as number });
        if (!effects.length && schedule !== this.schedule) effects.push({ type: 'schedule' });
        this.schedule = schedule; this.venue = venue; this.laps = laps as number; this.capacity = capacity as number;
        return { effects: [...effects, { type: 'publish' }] };
      }
      // Commit removal before notifying the socket. Keep the race roster indices until the round ends.
      case 'remove': {
        const target = this.seats.find(s => s.id === command.id);
        if (command.by !== this.host || !target || target.id === command.by || this.removed.has(target.id) ||
          !(target.connected || target.away || this.reserved.has(target.id))) return none();
        if (target.connected || this.reserved.has(target.id)) this.removed.add(target.id);
        const gone = this.leave(target.id, command.carRunning === true, now);
        return { effects: [{ type: 'kick', id: target.id }, ...gone.effects] };
      }
      case 'line': {
        const seat = this.seat(command.by);
        if (!seat || this.phase !== 'drawing' || command.round !== this.round || seat.ready) return none();
        // Nothing arrives after the deadline's grace, on either path, even if the resolving tick is late (B15 review 1).
        if (now > this.drawingDeadline + PARTIAL_GRACE_MS) return none();
        // A stroke cut off by the deadline is only kept for completion when the drawing phase resolves (B15).
        if (command.partial === true) { seat.partial = command.samples; return none(); }
        if (seat.validatingLine || (this.finalDrawingUntil !== undefined && now >= this.drawingDeadline)) return none();
        if (now - seat.lastUpload < LINE_UPLOAD_INTERVAL_MS) return fail(command.by, 'line-too-soon');
        seat.lastUpload = now;
        if (this.context.compile) return this.acceptLine(seat, this.context.compile(command.samples, this.venue), now);
        seat.validatingLine = true;
        return { effects: [{ type: 'compileLine', by: seat.id, round: this.round, venue: this.venue, samples: command.samples }] };
      }
      case 'line-compiled': {
        const seat = this.seat(command.by);
        if (this.phase !== 'drawing' || command.round !== this.round || !seat?.validatingLine || seat.ready) return none();
        seat.validatingLine = undefined;
        return this.acceptLine(seat, command.result, now);
      }
      case 'press': {
        // A command from an earlier round is dropped: that client already cleared it on the round change.
        const seat = this.seat(command.by), sequence = command.sequence as number;
        if (command.round !== this.round || !seat?.connected || !Number.isSafeInteger(sequence)) return { effects: [], press: 'ignore' };
        if (sequence <= seat.lastSequence) return { effects: [], press: 'duplicate' };
        seat.lastSequence = sequence;
        return { effects: [], press: this.phase !== 'racing' || seat.withdrawn ? 'unavailable' : 'racing' };
      }
      // After a race the host can take everyone back to the lobby to choose another circuit (owner request 2026-11-29,
      // plan §6.1): seats, names and paints stay, lines and votes are cleared, and the room accepts joins again.
      case 'lobby': {
        if (command.by !== this.host || this.phase !== 'results' || command.round !== this.round) return none();
        this.series = undefined;
        this.preparationFailed = false;
        // Drivers who left for good drop out; seats still inside their reconnect window are kept.
        this.seats = this.seats.filter(s => s.connected || s.away || this.reserved.has(s.id));
        for (const s of this.seats) { s.ready = false; s.vote = null; s.withdrawn = false; s.lastSequence = 0; s.route = undefined; s.samples = undefined; s.sittingOut = false; }
        this.phase = 'lobby';
        return { effects: [{ type: 'resetRace' }, { type: 'unlock' }, { type: 'publish' }] };
      }
      case 'rematch': {
        if (this.series) return none(); // B22: a Grand Prix moves on by deadline or Next; the host's lobby ends it
        const seat = this.seat(command.by);
        if (!seat?.connected || this.phase !== 'results' || command.round !== this.round || (command.vote !== 'same' && command.vote !== 'redraw')) return none();
        seat.vote = command.vote as Rematch;
        return this.checkVotes(now);
      }
      case 'drop': {
        // A driver the host removed gets no reconnect window.
        const seat = this.seat(command.id);
        if (!seat?.connected || this.removed.has(command.id)) return { effects: [], reconnect: false };
        this.reserved.add(command.id); if (seat) seat.connected = false;
        this.preparation?.ready.delete(command.id);
        if (command.id === this.host) { this.hostDroppedAt = now; this.droppedHost = command.id; }
        if (this.phase === 'staging' && this.stagingDone(now)) return { effects: [...this.toCountdown().effects], reconnect: true };
        return { effects: [{ type: 'publish' }], reconnect: true };
      }
      case 'reconnect': {
        this.reserved.delete(command.id); const seat = this.seat(command.id); if (seat) {
          seat.connected = true; seat.away = false;
          if (command.preparesDrawing !== undefined) seat.preparesDrawing = command.preparesDrawing;
        }
        if (command.id === this.host) { this.hostDroppedAt = undefined; this.droppedHost = undefined; }
        // The original host returns to the role after a migration (deadlines keep running; nothing else changes).
        if (command.id === this.homeHost) { this.host = command.id; this.homeHost = undefined; this.hostDroppedAt = undefined; }
        if (this.preparation) return this.finishPreparation(now);
        // A complete ballot waited only for this reservation (B18a follow-up 5).
        return this.phase === 'results' ? this.checkVotes(now) : publish();
      }
      case 'leave': return this.removed.delete(command.id) ? none() : this.leave(command.id, command.carRunning, now);
      case 'away': {
        // A removed seat, or one already gone, leaves for good; otherwise it stays (counted against capacity) until its
        // device rejoins with its seat key or the host frees it in the lobby. Mid-race its car keeps following its line.
        const seat = this.seat(command.id);
        if (this.removed.delete(command.id) || !seat) return none();
        this.reserved.delete(command.id); seat.connected = false; seat.away = true;
        this.preparation?.ready.delete(seat.id);
        if (this.preparation) return this.finishPreparation(now);
        // While drawing, an Away seat without a line sits out at once, so the others need not wait for the deadline.
        if (this.phase === 'drawing' && !seat.ready) { this.sitOut(seat); if (this.seats.every(s => s.ready)) return this.resolveDrawing(now); }
        if (this.phase === 'staging' && this.stagingDone(now)) return this.toCountdown();
        if (this.phase === 'results') return this.checkVotes(now);
        return publish();
      }
      case 'withdraw': {
        const seat = this.seat(command.id); if (!seat) return none();
        seat.withdrawn = true;
        return { effects: [{ type: 'withdrawCar', id: seat.id }] };
      }
      case 'loaded': {
        const seat = this.seat(command.by);
        if (!seat || this.phase !== 'staging' || command.round !== this.round || seat.loaded) return none();
        seat.loaded = true;
        return this.stagingDone(now) ? this.toCountdown() : publish();
      }
      // Staging also rechecks eligibility on every tick, so a last pending seat that drops never holds the countdown (B16 review 1).
      case 'tick': {
        const migrated = this.migrateHost(now), phased = this.phaseTick(now);
        return migrated && !phased.effects.length ? publish() : phased;
      }
      case 'countdownEnded': this.phase = 'racing'; return publish();
      case 'raceFinished': if (this.phase === 'results') return none(); this.phase = 'results'; this.resultsSince = now; this.score(command.finishes ?? []); return publish();
      case 'next': return command.by === this.host && command.round === this.round && this.intermission() ? this.nextRace(now) : none();
    }
  }

  private acceptLine(seat: MachineSeat, result: CompiledLine, now: number): RoomOutcome<V> {
    if (!result.ok) return fail(seat.id, result.reason, result.detail);
    seat.route = result.route; seat.samples = result.samples; seat.ready = true;
    if (this.finalDrawingWindow && this.finalDrawingUntil === undefined && now < this.drawingDeadline)
      this.finalDrawingUntil = Math.min(this.drawingDeadline, now + FINAL_DRAWING_MS);
    return this.seats.every(s => s.ready) ? this.resolveDrawing(now) : publish();
  }

  private phaseTick(now: number): RoomOutcome<V> {
    const prep = this.preparation;
    if (prep) return now >= prep.until || (now >= prep.since + this.preparationMinMs && this.preparationReady(prep)) ? this.finishPreparation(now) : none();
    if (this.intermission() && !this.preparationFailed && now - this.resultsSince >= this.intermissionSeconds * 1000) return this.nextRace(now);
    if (this.phase === 'drawing') {
      // The deadline closes receipt. A submission already in validation still counts for this round.
      return now >= this.drawingDeadline + PARTIAL_GRACE_MS && !this.seats.some(s => s.validatingLine && !s.ready)
        ? this.resolveDrawing(now) : none();
    }
    return this.phase === 'staging' && (now - this.stagingSince >= this.stagingSeconds * 1000 || this.stagingDone(now)) ? this.toCountdown() : none();
  }
  /** B17: after HOST_MIGRATION_MS the next connected seat takes the host role; true when it changed. */
  private migrateHost(now: number) {
    if (this.hostDroppedAt === undefined || now - this.hostDroppedAt < HOST_MIGRATION_MS) return false;
    const next = this.seats.find(s => s.connected && s.id !== this.host); if (!next) return false;
    if (this.droppedHost === this.host) this.homeHost ??= this.host;
    this.droppedHost = undefined; this.host = next.id; this.hostDroppedAt = undefined; return true;
  }

  /** Every line is in: the race is built and waits until each connected device has loaded the circuit (B16). */
  private toStaging(now: number): RoomOutcome<V> {
    this.phase = 'staging'; this.stagingSince = now; this.seats.forEach(s => { s.loaded = false; if (s.sittingOut) s.withdrawn = true; });
    return { effects: [{ type: 'startRace' }, ...this.seats.filter(s => s.sittingOut).map(s => ({ type: 'withdrawCar' as const, id: s.id }))] };
  }
  /**
   * The drawing deadline (B15): confirmed lines stay; a usable cut-off stroke is completed with the reference line; a
   * seat with neither sits out this race on the reference route, its car withdrawn at the start, so seat and car indices
   * stay aligned. Fewer than two racers send the room back to the lobby.
   */
  private resolveDrawing(now: number): RoomOutcome<V> {
    for (const seat of this.seats.filter(s => !s.ready)) {
      const done = seat.partial === undefined ? { ok: false as const } : this.context.complete(seat.partial, this.venue);
      if (done.ok) { seat.route = done.route; seat.samples = done.samples; } else { seat.sittingOut = true; seat.route = this.context.reference(this.venue); seat.samples = undefined; }
      seat.ready = true; seat.partial = undefined;
    }
    if (this.seats.filter(s => !s.sittingOut).length < 2) {
      for (const s of this.seats) { s.ready = false; s.route = undefined; s.samples = undefined; s.sittingOut = false; }
      this.phase = 'lobby'; this.series = undefined;
      return { effects: [{ type: 'unlock' }, { type: 'publish' }] };
    }
    return this.toStaging(now);
  }
  /** B22: Results of a Grand Prix race with races left (votes are not used; the deadline or the host moves on). */
  private intermission() { return this.phase === 'results' && !!this.series && this.series.results.length < this.series.rounds.length; }
  /** Scores the race once: one result per roster seat; sit-outs, withdrawals, DNFs and seats gone get no rank or time. */
  private score(finishes: { seat: string; finishTime: number | null }[]) {
    const series = this.series; if (!series || series.results.length >= series.rounds.length || this.scoredRound === this.round) return;
    this.scoredRound = this.round;
    const raced = new Map(finishes.map(f => [f.seat, f.finishTime]));
    const rows = series.seats.map(seat => {
      const s = this.seat(seat), t = raced.get(seat);
      return { seat, finishTime: s && !s.sittingOut && !s.withdrawn && typeof t === 'number' && Number.isFinite(t) && t > 0 ? t : null };
    });
    const timed = rows.filter(r => r.finishTime !== null).sort((a, b) => Math.round(a.finishTime! * 100) - Math.round(b.finishTime! * 100));
    const rank = new Map<string, number>(); let place = 0, last: number | null = null;
    timed.forEach((r, i) => { const h = Math.round(r.finishTime! * 100); if (h !== last) place = i + 1; last = h; rank.set(r.seat, place); });
    const round = series.results.length;
    this.previousRanks = new Map(round ? seriesStandings(series).map(row => [row.seat, row.rank]) : []);
    this.series = finalizeSeriesRound(series, round, series.rounds[round], rows.map(r => ({ seat: r.seat, rank: rank.get(r.seat) ?? null, finishTime: r.finishTime })));
  }
  private prepareDrawing(venue: V, now: number, start: (now: number) => RoomOutcome<V>): RoomOutcome<V> {
    this.preparationFailed = false;
    // Clients without the capability retain the existing drawing flow.
    if (this.seats.some(s => (s.connected || this.reserved.has(s.id)) && !s.preparesDrawing)) return start(now);
    this.preparation = { attempt: ++this.preparationAttempt, venue, since: now, until: now + PREPARATION_MS, ready: new Set(), start };
    return publish();
  }

  private finishPreparation(now: number): RoomOutcome<V> {
    const prep = this.preparation!;
    const ready = this.seats.filter(s => s.connected && prep.ready.has(s.id));
    if (now < prep.until && (now < prep.since + this.preparationMinMs || !this.preparationReady(prep))) return publish();
    this.preparation = undefined;
    if (ready.length < MIN_SEATS) {
      this.preparationFailed = true;
      for (const seat of this.seats) seat.vote = null;
      return publish();
    }
    const result = prep.start(now);
    this.preparedRound = this.round;
    for (const seat of this.seats) if (!seat.connected || !prep.ready.has(seat.id)) this.sitOut(seat);
    return result;
  }

  private openDrawing(now: number) {
    this.phase = 'drawing';
    this.drawingSince = now;
    this.finalDrawingUntil = undefined;
    for (const seat of this.seats) seat.validatingLine = undefined;
  }

  private startDrawing(now: number): RoomOutcome<V> {
    // A new round starts its ability sequences from zero (clients reset theirs on the round change), so a late
    // press accepted while in the lobby cannot turn the next round's first presses into duplicates.
    this.seats.forEach(s => { s.lastSequence = 0; s.sittingOut = false; s.partial = undefined; });
    const effects: RoomEffect<V>[] = [];
    if (this.schedule) {
      // B22: the roster is frozen by seat id; joins stay closed until the series ends (Q7).
      this.series = createSeries(this.schedule.map(v => ({ circuitId: v.id, trackVersion: v.version })), this.seats.map(s => s.id), this.laps, 'online');
      this.seriesDrivers = Object.fromEntries(this.seats.map(s => [s.id, { name: s.name, paint: s.paint }]));
      this.previousRanks.clear();
      if (this.schedule[0].id !== this.venue.id) { this.venue = this.schedule[0]; effects.push({ type: 'circuit', venue: this.venue }); }
    }
    this.round++; this.openDrawing(now);
    return { effects: [...effects, { type: 'lock' }, { type: 'clearAbilities' }, { type: 'publish' }] };
  }

  /** B22: the next Grand Prix race: its circuit, fresh lines for everyone (Away seats sit out). */
  private nextRace(now: number): RoomOutcome<V> {
    const venue = this.schedule![this.series!.results.length];
    return this.prepareDrawing(venue, now, time => this.advanceGrandPrix(time, venue));
  }
  private advanceGrandPrix(now: number, venue: V): RoomOutcome<V> {
    this.seats = this.seats.filter(s => s.connected || s.away || this.reserved.has(s.id));
    for (const s of this.seats) { s.vote = null; s.withdrawn = false; s.lastSequence = 0; s.ready = false; s.samples = undefined; s.route = undefined; s.sittingOut = false; s.partial = undefined; s.loaded = false; }
    const effects: RoomEffect<V>[] = [{ type: 'resetRace' }];
    if (venue.id !== this.venue.id) { this.venue = venue; effects.push({ type: 'circuit', venue }); }
    for (const s of this.seats.filter(s => s.away)) this.sitOut(s);
    this.round++; this.openDrawing(now);
    return { effects: [...effects, { type: 'clearAbilities' }, { type: 'publish' }] };
  }
  private grandPrixView() {
    const series = this.series, last = series?.results.at(-1);
    return { schedule: this.schedule!.map(v => v.id), scored: series?.results.length ?? 0, roster: series ? [...series.seats] : [],
      standings: series ? seriesStandings(series).map(row => ({ ...row, movement: (this.previousRanks.get(row.seat) ?? row.rank) - row.rank })) : [],
      ...(series ? { drivers: this.seriesDrivers } : {}), last: last ? { ...last.points } : {} };
  }
  /** A seat that sits out this round: ready, on the reference route, its car withdrawn at the start. */
  private sitOut(seat: MachineSeat) {
    seat.validatingLine = undefined;
    Object.assign(seat, { ready: true, sittingOut: true, route: this.context.reference(this.venue), samples: undefined, partial: undefined, vote: null, withdrawn: false, lastSequence: 0 });
  }
  private stagingDone(now: number) { return now - this.stagingSince >= this.stagingMinMs && this.seats.filter(s => s.connected && !s.withdrawn).every(s => s.loaded); }
  private preparationReady(prep: NonNullable<typeof this.preparation>) {
    return this.seats.filter(s => s.connected && prep.ready.has(s.id)).length >= MIN_SEATS &&
      !this.seats.some(s => (s.connected || this.reserved.has(s.id)) && !prep.ready.has(s.id));
  }
  private toCountdown(): RoomOutcome<V> { this.phase = 'countdown'; return { effects: [{ type: 'beginCountdown' }, { type: 'publish' }] }; }

  private leave(id: string, carRunning: boolean, now: number): RoomOutcome<V> {
    this.reserved.delete(id);
    this.preparation?.ready.delete(id);
    const seat = this.seat(id); if (!seat) return none();
    seat.connected = false;
    seat.away = false;
    const effects: RoomEffect<V>[] = [];
    // A race exists from the countdown until Results end; before it, a leaving seat simply goes.
    if (this.phase === 'lobby' || this.phase === 'drawing') {
      this.seats = this.seats.filter(other => other !== seat);
      if (this.phase === 'drawing' && this.seats.length < 2) {
        this.phase = 'lobby'; this.series = undefined; this.seats.forEach(s => { s.ready = false; s.route = undefined; s.samples = undefined; });
        effects.push({ type: 'unlock' });
      }
    } else if (carRunning) { seat.withdrawn = true; effects.push({ type: 'withdrawCar', id }); }
    if (this.host === seat.id) {
      const next = this.seats.find(s => s.connected) ?? this.seats[0]; this.host = next?.id ?? '';
      // A host chosen while everyone is away starts the migration clock, so whoever reconnects first gets authority (B17 review 1).
      this.hostDroppedAt = next && !next.connected ? now : undefined; this.droppedHost = undefined;
    }
    if (this.homeHost === seat.id) this.homeHost = undefined;
    if (this.preparation) return { effects: [...effects, ...this.finishPreparation(now).effects] };
    if (this.phase === 'drawing' && this.seats.every(s => s.ready)) { const next = this.resolveDrawing(now); return { effects: [...effects, ...next.effects] }; }
    if (this.phase === 'staging' && this.stagingDone(now)) { const next = this.toCountdown(); return { effects: [...effects, ...next.effects] }; }
    if (this.phase === 'results') { const next = this.checkVotes(now); return { effects: [...effects, ...next.effects] }; }
    return { effects: [...effects, { type: 'publish' }] };
  }

  /**
   * Resolves the results vote with the same rule as local play (src/core/rematch-vote.ts): once every connected driver
   * has voted, any redraw means fresh lines, otherwise the same lines. Seats still inside their reconnect window keep
   * the vote open; seats that leave (Home or an expired reconnect) drop out of it. Another race needs two drivers.
   */
  private checkVotes(now: number): RoomOutcome<V> {
    const remaining = this.seats.filter(s => s.connected), outcome = resolveBallot(remaining.map(s => s.vote));
    if (remaining.length >= 2 && !this.reserved.size && outcome !== 'pending') {
      // Same lines need two seats that drew their own; otherwise everyone draws again (B15 review 2).
      const redraw = outcome === 'redraw' || remaining.filter(s => !s.sittingOut).length < 2;
      if (redraw) return this.prepareDrawing(this.venue, now, time => this.restartDrawing(time, true));
      return this.restartDrawing(now, false);
    }
    return publish();
  }

  private restartDrawing(now: number, redraw: boolean): RoomOutcome<V> {
    this.preparationFailed = false;
    this.seats = this.seats.filter(s => s.connected || s.away || this.reserved.has(s.id)); this.round++;
    for (const s of this.seats) { s.vote = null; s.withdrawn = false; s.lastSequence = 0; s.ready = !redraw; if (redraw) { s.samples = undefined; s.route = undefined; s.sittingOut = false; s.partial = undefined; } }
    // Away seats sit out the new round on either choice (B18a review 1): never their previous route.
    for (const s of this.seats.filter(s => s.away)) this.sitOut(s);
    if (!redraw) { const next = this.toStaging(now); return { effects: [{ type: 'resetRace' }, ...next.effects] }; }
    this.openDrawing(now);
    return { effects: [{ type: 'resetRace' }, { type: 'publish' }] };
  }
}

const none = <V extends Venue>(): RoomOutcome<V> => ({ effects: [] });
const publish = <V extends Venue>(): RoomOutcome<V> => ({ effects: [{ type: 'publish' }] });
const fail = <V extends Venue>(to: string, reason: DuelReason, detail?: string): RoomOutcome<V> => ({ effects: [{ type: 'fail', to, reason, ...(detail === undefined ? {} : { detail }) }] });
