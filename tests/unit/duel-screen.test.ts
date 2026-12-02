import { describe, expect, it } from 'vitest';
import { duelScreen, settingsLine, type DuelScreenInput, loadedToReport } from '../../src/duels/screen';
import type { DriverSeat, RoomView } from '../../src/duels/protocol';

const seat = (id: string, extra: Partial<DriverSeat> = {}): DriverSeat => ({ id, name: id.toUpperCase(), paint: 'glacier', connected: true, ready: false, withdrawn: false, vote: null, ...extra });
const room = (extra: Partial<RoomView> = {}): RoomView => ({ capacity: 4, phase: 'lobby', circuit: 'coastal-launch', laps: 2, round: 0, host: 'a', drivers: [seat('a'), seat('b')], physics: 22, compiler: 21, trackVersion: 8, created: 1, ...extra });
const input = (extra: Partial<DuelScreenInput> = {}): DuelScreenInput => ({ view: room(), sessionId: 'a', connection: 'connected', sceneReady: true, sendingLine: false, menu: false, ...extra });

describe('Private Races screen model', () => {
  it('shows the upcoming Grand Prix circuit to everyone and the advance action to the host only', () => {
    const grandPrix = { schedule: ['coastal-launch', 'golden-gate'], scored: 1, roster: ['a', 'b'], standings: [], last: {} };
    const view = room({ phase: 'results', grandPrix });
    expect(duelScreen(input({ view }))).toMatchObject({ title: 'Race 1 of 2', nextCircuit: 'golden-gate', canNext: true });
    expect(duelScreen(input({ view, sessionId: 'b' }))).toMatchObject({ nextCircuit: 'golden-gate', canNext: false });
    expect(duelScreen(input({ view })).cards.map(c => c.status)).toEqual(['out', 'out']);
    expect(duelScreen(input({ view: { ...view, grandPrix: { ...grandPrix, scored: 2 } } }))).toMatchObject({ title: 'Grand Prix results', nextCircuit: undefined, canNext: false });
  });
  it('starts on the entry screen and shows Connecting while a room is being reached', () => {
    expect(duelScreen(input({ view: undefined, connection: 'idle' })).kind).toBe('entry');
    expect(duelScreen(input({ view: undefined, connection: 'connecting' }))).toMatchObject({ kind: 'connecting', title: 'Connecting' });
  });

  it('lobby: numbered cards, open seats, and Start only for the host with two connected drivers', () => {
    const host = duelScreen(input());
    expect(host).toMatchObject({ kind: 'room', isHost: true, settings: true, canStart: true, openSeats: 2 });
    expect(host.startBlocked).toBeUndefined();
    expect(host.cards.map(c => [c.number, c.name, c.you, c.host, c.status])).toEqual([[1, 'A', true, true, 'joined'], [2, 'B', false, false, 'joined']]);
    expect(settingsLine(host)).toBe('Newport Island · 2 laps');
    const guest = duelScreen(input({ sessionId: 'b' }));
    expect(guest).toMatchObject({ isHost: false, settings: false, canStart: false });
    expect(duelScreen(input({ view: room({ drivers: [seat('a')] }) })).startBlocked).toBe('needs-two');
    expect(duelScreen(input({ view: room({ drivers: [seat('a'), seat('b', { connected: false })] }) }))).toMatchObject({ startBlocked: 'reconnecting', cards: [{}, { status: 'reconnecting' }] });
  });

  it('drawing: your own drawing is full screen; after sending, the paddock shows who is still drawing', () => {
    const drawing = room({ phase: 'drawing', round: 1, drivers: [seat('a'), seat('b', { ready: true })] });
    expect(duelScreen(input({ view: drawing })).kind).toBe('race');
    const sending = duelScreen(input({ view: drawing, sendingLine: true }));
    expect(sending).toMatchObject({ kind: 'waiting', title: 'Waiting for lines' });
    expect(sending.cards.map(c => c.status)).toEqual(['sending', 'ready']);
    const ready = duelScreen(input({ view: room({ phase: 'drawing', round: 1, drivers: [seat('a', { ready: true }), seat('b')] }) }));
    expect(ready.cards.map(c => c.status)).toEqual(['ready', 'drawing']);
    expect(ready.openSeats).toBe(0);
  });

  it('a device still loading its circuit shows Loading circuit through the countdown and the race, never a replayed start', () => {
    for (const phase of ['countdown', 'racing'] as const) {
      expect(duelScreen(input({ view: room({ phase, round: 1 }), sceneReady: false }))).toMatchObject({ kind: 'loading', title: 'Loading circuit' });
      expect(duelScreen(input({ view: room({ phase, round: 1 }) })).kind).toBe('race');
    }
    expect(duelScreen(input({ view: room({ phase: 'racing', round: 1 }), menu: true })).kind).toBe('menu');
  });

  it('reconnecting keeps the room context', () => {
    const screen = duelScreen(input({ view: room({ phase: 'racing', round: 1 }), connection: 'reconnecting' }));
    expect(screen).toMatchObject({ kind: 'reconnecting', circuit: 'coastal-launch', laps: 2 });
    expect(screen.cards).toHaveLength(2);
  });

  it('results: cards by rank with times and DNF, votes, who is still choosing, and only the host can change circuit', () => {
    const view = room({ phase: 'results', round: 1, drivers: [seat('a', { vote: 'same' }), seat('b'), seat('c', { withdrawn: true })] });
    const order = [{ player: 1, rank: 1, progress: 1, finished: true, finishTime: 31.5 }, { player: 0, rank: 2, progress: 1, finished: true, finishTime: 33.25 }, { player: 2, rank: 3, progress: 0.5, finished: false, finishTime: null }];
    const screen = duelScreen(input({ view, order }));
    expect(screen).toMatchObject({ kind: 'results', settings: false, canChangeCircuit: true, enoughForRematch: true, ownVote: 'same' });
    expect(screen.cards.map(c => [c.name, c.rank, c.finishTime, c.status])).toEqual([['B', 1, 31.5, 'deciding'], ['A', 2, 33.25, 'race-again'], ['C', 0, null, 'deciding']]);
    expect(screen.waitingFor).toEqual(['B', 'C']);
    const alone = duelScreen(input({ view: room({ phase: 'results', round: 1, drivers: [seat('a'), seat('b', { connected: false })] }), order }));
    expect(alone.enoughForRematch).toBe(false);
    expect(alone.waitingFor).toEqual(['A']);
    expect(duelScreen(input({ view, order, sessionId: 'b' })).canChangeCircuit).toBe(false);
    // The host can take a lone driver back to the room to invite others.
    expect(alone.canChangeCircuit).toBe(true);
  });
  it('B19 4.2: the track intro precedes your own drawing only, and staging shows start rows with more than four racers', () => {
    const drawing = room({ phase: 'drawing', round: 2, drivers: [seat('a'), seat('b', { ready: true })] });
    expect(duelScreen(input({ view: drawing, intro: true }))).toMatchObject({ kind: 'intro', title: 'Newport Island', round: 2, laps: 2 });
    expect(duelScreen(input({ view: drawing })).kind).toBe('race');
    expect(duelScreen(input({ view: drawing, sessionId: 'b', intro: true })).kind).toBe('waiting');
    const six = ['a', 'b', 'c', 'd', 'e', 'f'].map(id => seat(id, { ready: true }));
    expect(duelScreen(input({ view: room({ phase: 'staging', round: 1, capacity: 6, drivers: six }) })).cards.map(c => c.row)).toEqual([1, 1, 1, 1, 2, 2]);
    expect(duelScreen(input({ view: room({ phase: 'staging', round: 2, capacity: 6, drivers: six }) })).cards.map(c => c.row)).toEqual([1, 1, 1, 2, 2, 1]);
    expect(duelScreen(input({ view: room({ phase: 'staging', round: 1, drivers: six.slice(0, 4) }) })).cards.every(c => c.row === undefined)).toBe(true);
    // B19 review 2: badges need more than four actual racers; a sit-out has none, and the grid index stays the full seat order.
    const out = (n: number) => six.slice(0, n).map((d, i) => i === 1 ? { ...d, sittingOut: true } : d);
    expect(duelScreen(input({ view: room({ phase: 'staging', round: 1, capacity: 6, drivers: out(5) }) })).cards.every(c => c.row === undefined)).toBe(true);
    expect(duelScreen(input({ view: room({ phase: 'staging', round: 1, capacity: 6, drivers: out(6) }) })).cards.map(c => c.row)).toEqual([1, undefined, 1, 1, 2, 2]);
  });
  it('B19 4.3: the podium holds finishers placed first to third, shared places included, never a DNF', () => {
    const view = room({ phase: 'results', round: 1, capacity: 6, drivers: ['a', 'b', 'c', 'd', 'e'].map(id => seat(id, { withdrawn: id === 'e' })) });
    const order = [{ player: 0, rank: 1, progress: 1, finished: true, finishTime: 30 }, { player: 1, rank: 1, progress: 1, finished: true, finishTime: 30 },
      { player: 2, rank: 3, progress: 1, finished: true, finishTime: 31 }, { player: 3, rank: 4, progress: 1, finished: true, finishTime: 32 }, { player: 4, rank: 5, progress: 0.4, finished: false, finishTime: null }];
    expect(duelScreen(input({ view, order })).podium?.map(c => [c.name, c.rank])).toEqual([['A', 1], ['B', 1], ['C', 3]]);
  });
  it('offers a reconnecting seat for removal and leaves removed finishers in Results', () => {
    const view = room({ phase: 'results', drivers: [
      seat('a'), seat('b', { connected: false, reconnecting: true }), seat('c', { connected: false, reconnecting: false }),
    ] });
    const order = [{ player: 2, rank: 1, progress: 1, finished: true, finishTime: 30 }];
    const screen = duelScreen(input({ view, order }));
    expect(screen.removable).toEqual([{ id: 'b', name: 'B' }]);
    expect(screen.cards.find(card => card.id === 'c')).toMatchObject({ status: 'finished', rank: 1 });
  });
  it('B18a: an Away seat reads Away, blocks the start and is offered to the host to free', () => {
    const view = room({ drivers: [seat('a'), seat('b'), seat('c', { connected: false, away: true })] });
    const host = duelScreen(input({ view }));
    expect([host.startBlocked, host.removable, host.cards[2].status]).toEqual(['away', [{ id: 'b', name: 'B' }, { id: 'c', name: 'C' }], 'away']);
    expect(duelScreen(input({ view, sessionId: 'b' })).removable).toBeUndefined();
  });
  it('B16: reports loaded once per round, only in staging and only once the scene is ready', () => {
    const staging = room({ phase: 'staging', round: 2 });
    expect(loadedToReport(staging, -1, false)).toBeUndefined(); // not ready yet
    expect(loadedToReport(staging, -1, true)).toBe(2);          // false -> true
    expect(loadedToReport(staging, 2, true)).toBeUndefined();   // repeat callback
    expect(loadedToReport(room({ phase: 'staging', round: 3 }), 2, true)).toBe(3); // fresh round
    expect(loadedToReport(room({ phase: 'countdown', round: 3 }), 2, true)).toBeUndefined();
  });
});
