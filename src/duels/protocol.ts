import type { RaceState, RaceEvent, Ability } from '../core/types';
import type { Standing } from '../core/local-race';

/**
 * 3: room codes became one English word. 4: private ability results, typed errors, word+digit codes and
 * invite stamps (`RoomView.created`). 5: the host's `lobby` message on Results (back to the lobby to change circuit).
 * Frames are unchanged since 2. 11: the host may kick any other seat. The guest loses that seat and cannot reconnect.
 */
/**
 * 12 (2026-12-06): contact rules v2 (overlapping pairs stay ghosted until clear) — every online seat must match.
 * 13 (2026-12-15, GAME-06.1): contact rules v3 (cars touch after three seconds, not five). Messages are unchanged.
 */
export const DUEL_PROTOCOL = 13;
export const duelVenues = {
  'coastal-launch': 'Newport Island', 'golden-gate': 'Golden Gate', 'santa-monica': 'Santa Monica', 'san-diego-fleet': 'San Diego Fleet',
  'orbital-launchyard': 'Launchsite', 'canyon-south-rim': 'Grand Canyon', 'la-nights': 'LA Nights', 'snowy-tahoe': 'Snowy Tahoe',
  'capitan-yosemite': 'Capitan Yosemite', 'lax': 'LAX',
} as const;
/**
 * Offered by every room server. The others need the server's DUEL_EXTRA_VENUES flag (comma-separated ids);
 * /health lists what is on and the app offers only those. Each is enabled once /stats shows the free
 * server can run it (server/capacity.ts weights it).
 */
export const defaultDuelVenues = ['coastal-launch', 'golden-gate', 'santa-monica'] as const;
/** Circuits to offer, from a /health body: its venue list (known ids only), else the defaults. */
export function offeredVenues(health: unknown): string[] {
  const listed = (health as { venues?: unknown } | null)?.venues;
  if (!Array.isArray(listed)) return [...defaultDuelVenues];
  const known = listed.filter((id): id is string => typeof id === 'string' && Object.prototype.hasOwnProperty.call(duelVenues, id));
  return known.length ? known : [...defaultDuelVenues];
}
/** Seats each circuit may offer, from /health.maxSeatsByCircuit (B11; protocol 6). Missing or invalid entries mean four. */
export function offeredMaxSeats(health: unknown): Record<string, number> {
  const listed = (health as { maxSeatsByCircuit?: unknown } | null)?.maxSeatsByCircuit;
  if (!listed || typeof listed !== 'object') return {};
  return Object.fromEntries(Object.entries(listed).filter(([, n]) => Number.isInteger(n) && (n as number) >= 2 && (n as number) <= 8)) as Record<string, number>;
}
export type DuelVenue = keyof typeof duelVenues;
/** Optional protocol 11 capability, negotiated for every seat in the room. */
export const DRAWING_PREPARATION = 1;
export type DuelPhase = 'lobby' | 'preparing' | 'drawing' | 'staging' | 'countdown' | 'racing' | 'results';
/**
 * Owner 2026-12-09 (replaces Q12's lobby-and-Results rule): Roadster Radio stays on in every phase of an open room,
 * drawing and racing included, so one voice window lasts until the room closes.
 */
export function radioAvailableIn(phase: DuelPhase | 'closed'): phase is DuelPhase {
  return phase !== 'closed';
}
export type Rematch = 'same' | 'redraw';
export interface DriverSeat {
  /** Whether a disconnected non-Away seat still has a live transport reservation. */
  reconnecting?: boolean;
  id: string;
  name: string;
  paint: string;
  connected: boolean;
  ready: boolean;
  withdrawn: boolean;
  vote: Rematch | null;
  /** Staging (protocol 7, B16): this seat's device has loaded the circuit. */
  loaded?: boolean;
  /** No usable drawing at the deadline: this seat sits out the race and keeps its seat (protocol 8, B15). */
  sittingOut?: boolean;
  /** B18a: the reconnect window ran out; the seat is held for its device's seat key (or freed by the host in the lobby). */
  away?: boolean;
}
export interface RoomView {
  /** Additive lobby profile editing capability. */
  driverProfiles?: true;
  preparation?: { attempt: number; circuit: DuelVenue; ready: string[] };
  preparedDrawing?: true;
  /** B35.3: the first accepted line fixed this round's final cutoff. */
  finalDrawing?: true;
  preparationFailed?: true;
  /** The running phase deadline, computed at send time (protocol 7; B16 staging, B15 drawing). */
  deadline?: { phase: DuelPhase; remainingMs: number } | null;
  /** Seats this room offers (2 to the server's `/health.maxSeats`; protocol 6, B10). */
  capacity: number;
  phase: DuelPhase;
  circuit: DuelVenue;
  laps: number;
  round: number;
  host: string;
  drivers: DriverSeat[];
  physics: number;
  compiler: number;
  trackVersion: number;
  /** When the room was created (seconds); invite links carry it so a reused code cannot admit an old link. */
  created: number;
  /** B22 (protocol 10): the host's Grand Prix schedule in the lobby, then the running series. */
  grandPrix?: GrandPrixView;
  /** Opt-in voice is offered only while this lobby generation accepts new grants. */
  radio?: { generation: string };
}
export interface RadioGrant { generation: string; url: string; token: string; identity: string; request?: number }
export type RadioState = { generation: string; kind: 'closed' }
  | { generation: string; kind: 'unavailable'; request?: number }
  | { generation: string; kind: 'mic'; enabled: boolean; attempt?: number };
export interface GrandPrixView {
  /** Circuit ids, race 1 first (2–6). */ schedule: string[];
  /** Races scored so far. */ scored: number;
  /** Roster seat ids, frozen at race 1. Empty in the lobby. */ roster: string[];
  /** Totals ranked by points, races finished and total time. Positive movement means places gained. */
  standings: { seat: string; points: number; finished: number; rank: number; movement?: number }[];
  /** Frozen name and paint for every series seat, including drivers who left. */
  drivers?: Record<string, { name: string; paint: string }>;
  /** Points each seat earned in the last scored race. */ last: Record<string, number>;
}
// Axes in metres, heading in radians clockwise from +Z. Times in seconds except drawing timestamps (ms).
export interface RaceFrame {
  round: number;
  tick: number;
  countdown: number;
  cars: CarView[];
  order: Standing[];
  events: (RaceEvent & { player: number })[];
}
// Protocol 2 and later: each car is a flat array of integers in this order, quantized to what the display
// needs (positions in cm, angles in mrad, times in ms). Thrust/Hop cooldowns are not broadcast;
// each seat receives its own through the 'cooldowns' message. Additions require a protocol bump.
type Codec = readonly [key: string, kind: 'scale', factor: number] | readonly [key: string, kind: 'bool'] | readonly [key: string, kind: 'enum', values: readonly (string | null)[]];
const movements = ['grounded', 'airborne'] as const;
const origins = [null, 'hop', 'ramp', 'crest', 'ski', 'fall'] as const;
const surfaces = ['asphalt', 'sand', 'packed-dirt', 'packed-snow', 'deep-snow'] as const;
export const carCodec = [
  ['position.x', 'scale', 100], ['position.z', 'scale', 100], ['elevation', 'scale', 100], ['heading', 'scale', 1000],
  ['speed', 'scale', 100], ['verticalVelocity', 'scale', 100], ['time', 'scale', 1000], ['lap', 'scale', 1],
  ['finished', 'bool'], ['finishTime', 'scale', 1000], ['thrustUntil', 'scale', 1000], ['flightStartedAt', 'scale', 1000],
  ['recoveringUntil', 'scale', 1000], ['recoveryWaiting', 'bool'], ['recoveryCount', 'scale', 1], ['movement', 'enum', movements],
  ['flightOrigin', 'enum', origins], ['surface', 'enum', surfaces], ['sandAmount', 'scale', 1000], ['drifting', 'bool'],
  ['steeringRate', 'scale', 1000], ['acceleration', 'scale', 100], ['slipAngle', 'scale', 1000],
  ['hopCount', 'scale', 1],
] as const satisfies readonly Codec[];
type Broadcast = 'position' | 'elevation' | 'heading' | 'speed' | 'verticalVelocity' | 'time' | 'lap' | 'finished' | 'finishTime' | 'thrustUntil' | 'flightStartedAt'
  | 'recoveringUntil' | 'recoveryWaiting' | 'recoveryCount' | 'movement' | 'flightOrigin' | 'surface' | 'sandAmount' | 'drifting' | 'steeringRate' | 'acceleration' | 'slipAngle' | 'hopCount';
/** What every device renders; cooldowns are present only for your own seat. */
export type CarView = Pick<RaceState, Broadcast> & Partial<Pick<RaceState, 'hopReadyAt' | 'thrustReadyAt' | 'lapStartedAt'>>;
export interface Cooldowns { round: number; hopReadyAt: number; thrustReadyAt: number }
export type WireCar = (number | null)[];
export type WireStanding = [player: number, rank: number, progressCm: number, finished: 0 | 1, finishMs: number | null];
export interface WireFrame { round: number; tick: number; countdown: number; cars: WireCar[]; order: WireStanding[]; events: RaceFrame['events'] }

const read = (car: Record<string, unknown>, key: string) => key.startsWith('position.') ? (car.position as Record<string, number>)[key.slice(9)] : car[key];
export function packCar(car: CarView): WireCar {
  return carCodec.map(([key, kind, arg]) => {
    const value = read(car as unknown as Record<string, unknown>, key);
    if (kind === 'bool') return value ? 1 : 0;
    if (kind === 'enum') return (arg as readonly (string | null)[]).indexOf(value as string | null);
    return value === null || value === undefined ? null : Math.round((value as number) * (arg as number));
  });
}
export function unpackCar(row: WireCar): CarView {
  const car: Record<string, unknown> = { position: { x: 0, z: 0 } };
  carCodec.forEach(([key, kind, arg], i) => {
    const raw = row[i], value = kind === 'bool' ? raw === 1 : kind === 'enum' ? (arg as readonly (string | null)[])[raw ?? -1] ?? null : raw === null ? null : raw / (arg as number);
    if (key.startsWith('position.')) (car.position as Record<string, number>)[key.slice(9)] = value as number;
    else car[key] = value;
  });
  return car as unknown as CarView;
}
export function packFrame(frame: RaceFrame): WireFrame {
  return { round: frame.round, tick: frame.tick, countdown: frame.countdown, cars: frame.cars.map(packCar), events: frame.events,
    order: frame.order.map(s => [s.player, s.rank, Math.round(s.progress * 100), s.finished ? 1 : 0, s.finishTime === null ? null : Math.round(s.finishTime * 1000)]) };
}
export function unpackFrame(frame: WireFrame): RaceFrame {
  return { round: frame.round, tick: frame.tick, countdown: frame.countdown, cars: frame.cars.map(unpackCar), events: frame.events,
    order: frame.order.map(([player, rank, progress, finished, finish]) => ({ player, rank, progress: progress / 100, finished: finished === 1, finishTime: finish === null ? null : finish / 1000 })) };
}
export interface AbilityCommand { round: number; sequence: number; tick: number; ability: Ability }
/**
 * Private reply to the seat that sent an ability command (protocol 4). `fired`, `recharging` and `unavailable`
 * are decided at the fixed step that applies the real rules; `too-late` (outside the tick window or not racing)
 * and `duplicate` (an old sequence, or the same ability already queued) are decided on receipt.
 */
export type AbilityOutcome = 'fired' | 'recharging' | 'too-late' | 'unavailable' | 'duplicate';
export interface AbilityResult { round: number; sequence: number; ability: Ability; outcome: AbilityOutcome; /** Server tick at which it was decided. */ tick: number }
export type DrawingPacket = [x: number, z: number, milliseconds: number][];
