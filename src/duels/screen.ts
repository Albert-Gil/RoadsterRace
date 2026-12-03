import { GRID_ROW_SIZE, ONLINE_MAX_SEATS, gridRow } from '../core/seat-limits';
import type { Standing } from '../core/local-race';
import { duelVenues, type DriverSeat, type GrandPrixView, type RoomView } from './protocol';

/**
 * What the Private Races paddock shows, decided without the DOM (plan paddock-circuits-cup, step 4.1).
 * The network client feeds it the room view and its own connection state; the paddock renders the result.
 */
export type DuelScreenKind = 'entry' | 'connecting' | 'room' | 'intro' | 'waiting' | 'loading' | 'race' | 'menu' | 'reconnecting' | 'results';
export type SeatStatus = 'joined' | 'drawing' | 'sending' | 'ready' | 'loading' | 'sitting-out' | 'reconnecting' | 'away' | 'racing' | 'finished' | 'out' | 'deciding' | 'race-again' | 'new-lines';
export const SEAT_STATUS_TEXT: Record<SeatStatus, string> = {
  joined: 'Joined', drawing: 'Drawing', sending: 'Sending line', ready: 'Ready', loading: 'Loading', 'sitting-out': 'Sitting out', reconnecting: 'Reconnecting', away: 'Away', racing: 'Racing',
  finished: 'Finished', out: 'DNF', deciding: 'Choosing', 'race-again': 'Ready to restart', 'new-lines': 'Ready to restart',
};
/** Seats a private room offers (src/core/seat-limits.ts). */
export const MAX_SEATS = ONLINE_MAX_SEATS;

export interface SeatCard {
  /** The room's stable seat id (session id): cards are updated in place by it. */
  id: string;
  /** Grid number shown on the car chip (1-based seat order). */
  number: number;
  name: string;
  paint: string;
  you: boolean;
  host: boolean;
  status: SeatStatus;
  /** Staging with more than four racers: the start row (B19 4.2). */
  row?: 1 | 2;
  /** Results only. */
  rank?: number;
  finishTime?: number | null;
}

export interface DuelScreen {
  kind: DuelScreenKind;
  title: string;
  circuit?: string;
  circuitName?: string;
  laps?: number;
  cards: SeatCard[];
  openSeats: number;
  /** Seats the room offers. */ capacity?: number;
  isHost: boolean;
  /** Host settings (circuit and laps) are offered on this screen. */
  settings: boolean;
  /** Start drawing: shown to the host in the lobby; `startBlocked` says why it is disabled. */
  canStart: boolean;
  startBlocked?: 'needs-two' | 'reconnecting' | 'away';
  /** Host-only targets that still occupy a live, reserved or Away seat. */
  removable?: { id: string; name: string }[];
  /** Results: drivers still choosing, and whether another race is possible. */
  waitingFor: string[];
  enoughForRematch: boolean;
  /** Results: the host's main action takes everyone back to the room to pick another circuit (plan §6.1). */
  canChangeCircuit: boolean;
  /** Your own seat's vote on Results. */
  ownVote: DriverSeat['vote'];
  /** Results: finishers placed first to third (shared places included), for the podium (B19 4.3). */
  podium?: SeatCard[];
  /** The room's race number. */
  round?: number;
  /** B22: the Grand Prix set in the lobby, or running. */
  grandPrix?: GrandPrixView;
  nextCircuit?: string;
  preparing?: boolean;
  preparationFailed?: boolean;
  /** B22 Results: races remain, so the host may start the next one before the deadline. */
  canNext?: boolean;
}

export interface DuelScreenInput {
  view?: RoomView;
  /** Your session id in the room. */
  sessionId?: string;
  connection: 'idle' | 'connecting' | 'connected' | 'reconnecting';
  /** The 3D scene can draw this room's circuit (course and grid). */
  sceneReady: boolean;
  /** Your line was sent and the room has not yet marked you ready. */
  sendingLine: boolean;
  /** The race menu (pause) is open on this device; the race continues. */
  menu: boolean;
  /** Final standings (Results). */
  order?: readonly Standing[];
  /** The 2 s track intro before your drawing is still showing on this device (B19 4.2; skippable). */
  intro?: boolean;
}

const plural = (n: number, word: string) => `${n} ${word}${n === 1 ? '' : 's'}`;

function seatStatus(view: RoomView, seat: DriverSeat, you: boolean, sendingLine: boolean, standing?: Standing): SeatStatus {
  if (seat.away) return 'away';
  if (!seat.connected) return seat.reconnecting !== false ? 'reconnecting' : standing?.finished && !seat.withdrawn ? 'finished' : 'out';
  switch (view.phase) {
    case 'lobby': return 'joined';
    case 'preparing': return view.preparation?.ready.includes(seat.id) ? 'ready' : 'loading';
    case 'drawing': return seat.sittingOut ? 'sitting-out' : seat.ready ? 'ready' : you && sendingLine ? 'sending' : 'drawing';
    case 'staging': return seat.sittingOut ? 'sitting-out' : seat.loaded ? 'ready' : 'loading';
    case 'countdown': return seat.sittingOut ? 'sitting-out' : 'ready';
    case 'racing': return seat.sittingOut ? 'sitting-out' : seat.withdrawn ? 'out' : standing?.finished ? 'finished' : 'racing';
    case 'results':
      if (view.grandPrix?.scored) return seat.sittingOut ? 'sitting-out' : seat.withdrawn || standing?.finishTime == null ? 'out' : 'finished';
      return seat.vote === 'same' ? 'race-again' : seat.vote === 'redraw' ? 'new-lines' : 'deciding';
  }
}

export function duelScreen(input: DuelScreenInput): DuelScreen {
  const { view, sessionId, connection } = input;
  const empty: DuelScreen = { kind: 'entry', title: 'Private Race', cards: [], openSeats: 0, isHost: false, settings: false, canStart: false, waitingFor: [], enoughForRematch: false, canChangeCircuit: false, ownVote: null };
  if (!view) return connection === 'connecting' ? { ...empty, kind: 'connecting', title: 'Connecting' } : empty;
  const isHost = !!sessionId && view.host === sessionId, seatIndex = view.drivers.findIndex(d => d.id === sessionId), own = view.drivers[seatIndex];
  const standings = new Map((input.order ?? []).map(s => [s.player, s]));
  // Row badges need more than four actual racers; the grid index and count stay the full seat order (startingGrid).
  const racers = view.drivers.filter(d => !d.sittingOut).length;
  const cards: SeatCard[] = view.drivers.map((d, i) => {
    const standing = standings.get(i);
    const card: SeatCard = { id: d.id, number: i + 1, name: d.name, paint: d.paint, you: d.id === sessionId, host: d.id === view.host, status: seatStatus(view, d, d.id === sessionId, input.sendingLine, standing) };
    if (view.phase === 'staging' && racers > GRID_ROW_SIZE && !d.sittingOut) card.row = gridRow(i, view.drivers.length, view.round - 1);
    if (view.phase === 'results') { card.rank = d.withdrawn ? 0 : standing?.rank; card.finishTime = d.withdrawn ? null : standing?.finishTime ?? null; }
    return card;
  });
  if (view.phase === 'results') cards.sort((a, b) => (a.rank || 99) - (b.rank || 99) || a.number - b.number);
  const base: DuelScreen = {
    ...empty, cards, isHost, preparationFailed: view.preparationFailed, circuit: view.circuit, circuitName: duelVenues[view.circuit] ?? view.circuit, laps: view.laps, round: view.round, ...(view.grandPrix ? { grandPrix: view.grandPrix } : {}),
    openSeats: view.phase === 'lobby' ? Math.max(0, (view.capacity ?? MAX_SEATS) - view.drivers.length) : 0, capacity: view.capacity ?? MAX_SEATS, ownVote: own?.vote ?? null,
  };
  if (isHost && connection === 'connected') {
    base.removable = view.drivers.filter(d => d.id !== sessionId && (d.connected || d.away || d.reconnecting !== false))
      .map(({ id, name }) => ({ id, name }));
  }
  if (connection === 'reconnecting') return { ...base, kind: 'reconnecting', title: 'Reconnecting…' };
  switch (view.phase) {
    case 'lobby': {
      const away = view.drivers.filter(d => d.away);
      const startBlocked = view.drivers.length < 2 ? 'needs-two' as const : away.length ? 'away' as const : view.drivers.some(d => !d.connected) ? 'reconnecting' as const : undefined;
      return { ...base, kind: 'room', title: 'Private room', settings: isHost, canStart: isHost, startBlocked };
    }
    case 'preparing': {
      const circuit = view.preparation?.circuit ?? view.circuit;
      return { ...base, preparing: true, circuit, circuitName: duelVenues[circuit],
        kind: input.intro ? 'intro' : input.sceneReady ? 'waiting' : 'loading',
        title: input.intro ? duelVenues[circuit] : input.sceneReady ? 'Waiting for drivers' : 'Loading circuit' };
    }
    case 'drawing':
      if (own?.sittingOut) return { ...base, kind: 'waiting', title: 'Sitting out this race' };
      // Your own drawing uses the full screen; once your line is in (or on its way), the paddock returns.
      if (own && !own.ready && !input.sendingLine && input.intro) return { ...base, kind: 'intro', title: base.circuitName ?? 'Next race' };
      return own && !own.ready && !input.sendingLine ? { ...base, kind: 'race', title: 'Draw your line' } : { ...base, kind: 'waiting', title: 'Waiting for lines' };
    // B16: every line is in; the countdown waits for each device to load the circuit (at most 10 s).
    case 'staging': return input.sceneReady ? { ...base, kind: 'waiting', title: 'Waiting for everyone to load' } : { ...base, kind: 'loading', title: 'Loading circuit' };
    case 'countdown': case 'racing':
      if (!input.sceneReady) return { ...base, kind: 'loading', title: 'Loading circuit' };
      return input.menu ? { ...base, kind: 'menu', title: 'Race menu' } : { ...base, kind: 'race', title: duelVenues[view.circuit] ?? 'Race' };
    case 'results': {
      const here = view.drivers.filter(d => d.connected), gp = view.grandPrix && view.grandPrix.scored > 0 ? view.grandPrix : undefined;
      if (gp) {
        const nextCircuit = gp.schedule[gp.scored];
        return { ...base, kind: 'results', title: nextCircuit ? `Race ${gp.scored} of ${gp.schedule.length}` : 'Grand Prix results', nextCircuit, canChangeCircuit: isHost, canNext: isHost && !!nextCircuit, enoughForRematch: false, podium: cards.filter(c => c.rank && c.rank <= 3 && c.finishTime != null) };
      }
      return {
        ...base, kind: 'results', title: 'Race results', canChangeCircuit: isHost, podium: cards.filter(c => c.rank && c.rank <= 3 && c.finishTime != null),
        waitingFor: here.filter(d => !d.vote).map(d => d.name), enoughForRematch: here.filter(d => !d.sittingOut).length >= 2,
      };
    }
  }
}

/** One line describing the room's settings, e.g. "Newport Island · 2 laps". */
export function settingsLine(screen: DuelScreen) {
  return screen.circuitName && screen.laps ? `${screen.circuitName} · ${plural(screen.laps, 'lap')}` : '';
}

/** B16: the round to report `loaded` for, or undefined: only in staging, once per round, and only when the scene is ready. */
export function loadedToReport(view: RoomView | undefined, reportedRound: number, sceneReady: boolean): number | undefined {
  return view?.phase === 'staging' && view.round !== reportedRound && sceneReady ? view.round : undefined;
}
