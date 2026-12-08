import { describe, expect, it } from 'vitest';
import { DRAWING_SECONDS, INTERMISSION_SECONDS, STAGING_MIN_MS, LINE_UPLOAD_INTERVAL_MS, RoomMachine, type RoomCommand, type Venue } from '../../src/online/room-machine';
import type { CompiledRoute } from '../../src/core/types';
import type { DuelPhase } from '../../src/duels/protocol';

/**
 * B08 (plan docs/plans/pending/private-multiplayer-2.md §5.1, §6.1): the room's rules without sockets or timers.
 * Socket-level behaviour stays covered by tests/unit/private-duels.test.ts and tests/duels/*.spec.ts.
 */
const switches: string[] = [];
const venues: Record<string, Venue> = { a: { id: 'a', version: 1 }, b: { id: 'b', version: 2 } };
function machine(options: { switchable?: boolean; maxSeats?: number | Record<string, number>; finalDrawingWindow?: boolean; asyncValidation?: boolean } = {}) {
  const m = new RoomMachine<Venue>({ created: 100, venue: venues.a, laps: 2, physics: 7, compiler: 9, capacity: 4, finalDrawingWindow: options.finalDrawingWindow }, {
    venue: id => venues[id as string],
    canSwitchTo: (id, seats) => { switches.push(`${id}:${seats}`); return options.switchable ?? true; },
    maxSeats: id => (typeof options.maxSeats === 'number' ? options.maxSeats : options.maxSeats?.[id]) ?? 6,
    complete: samples => samples === 'part' ? { ok: true, route: { id: 'done' } as unknown as CompiledRoute, samples: [{ x: 0, z: 0, time: 0 }] } : { ok: false },
    reference: () => ({ id: 'reference' }) as unknown as CompiledRoute,
    compile: options.asyncValidation ? undefined : samples => samples === 'unreadable' ? { ok: false, reason: 'line-unreadable' } : samples === 'invalid' ? { ok: false, reason: 'line-invalid', detail: 'crosses' }
      : { ok: true, route: { id: String(samples) } as unknown as CompiledRoute, samples: [{ x: 0, z: 0, time: 0 }] },
  });
  // Most transitions are tested without the B34.5 minimum waiting screens; dedicated tests below cover them.
  m.stagingMinMs = 0; m.preparationMinMs = 0;
  return m;
}
const versions = { a: 1, b: 2 };
const types = (o: { effects: { type: string }[] }) => o.effects.map(e => e.type);
/** A room with seats h (host), g and optionally more, in the lobby. */
function lobby(ids = ['h', 'g'], options?: Parameters<typeof machine>[0]) {
  const m = machine(options);
  for (const id of ids) m.apply({ type: 'join', id, name: id, paint: 'glacier', versions }, 0);
  return m;
}
it('validates retained Grand Prix rounds on capacity changes and on admission', () => {
  const m = lobby(['h'], { maxSeats: { a: 6, b: 4 } });
  m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 1, grandPrix: ['a', 'b'] }, 0);
  expect(m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 1, capacity: 6 }, 0).effects[0]).toMatchObject({ reason: 'settings-invalid' });
  expect(m.view(0)).toMatchObject({ capacity: 4, grandPrix: { schedule: ['a', 'b'] } });
  expect(m.apply({ type: 'join', id: 'old', name: 'Old', paint: 'glacier', versions: { a: 1, b: 1 } }, 0).refused).toBe('circuit-version');
  expect(m.seats.map(s => s.id)).toEqual(['h']);
});
/** Through drawing to the countdown (every line locked). */
function racing(ids = ['h', 'g']) {
  const m = lobby(ids); m.apply({ type: 'start', by: 'h' }, 1000);
  ids.forEach((id, i) => m.apply({ type: 'line', by: id, round: 1, samples: 'r' + i }, 2000));
  ids.forEach(id => m.apply({ type: 'loaded', by: id, round: 1 }, 2500));
  m.apply({ type: 'countdownEnded' }, 5000);
  return m;
}
function results(ids = ['h', 'g']) { const m = racing(ids); m.apply({ type: 'raceFinished' }, 9000); return m; }

describe('RoomMachine (B08)', () => {
  it('joins: first seat hosts, names and paints are trimmed, and only the lobby admits seats', () => {
    const m = machine();
    expect(types(m.apply({ type: 'join', id: 'h', name: '  ' + 'x'.repeat(30), paint: 7, versions }, 0))).toEqual(['publish']);
    m.apply({ type: 'join', id: 'g', name: '   ', paint: undefined }, 0);
    expect(m.host).toBe('h');
    expect(m.view().drivers.map(d => [d.name, d.paint])).toEqual([['x'.repeat(24), '7'], ['Driver', 'glacier']]);
    expect(m.view()).toMatchObject({ created: 100, phase: 'lobby', circuit: 'a', laps: 2, round: 0, physics: 7, compiler: 9, trackVersion: 1 });
    for (const build of [() => racing(), () => results()]) {
      const r = build(), outcome = r.apply({ type: 'join', id: 'late', name: 'L', paint: 'p', versions }, 0);
      expect(outcome.refused).toBe('room-started'); expect(r.seats).toHaveLength(2);
    }
    const drawing = lobby(); drawing.apply({ type: 'start', by: 'h' }, 0);
    expect(drawing.apply({ type: 'join', id: 'late', name: 'L', paint: 'p' }, 0).refused).toBe('room-started');
  });

  it('host-only commands do nothing for a guest, and nothing outside their phase', () => {
    const guestCommands: RoomCommand[] = [
      { type: 'start', by: 'g' }, { type: 'settings', by: 'g', circuit: 'b', laps: 3 }, { type: 'remove', by: 'g', id: 'h' }, { type: 'lobby', by: 'g', round: 1 }];
    const phases: [DuelPhase, () => RoomMachine<Venue>][] = [['lobby', () => lobby()], ['drawing', () => { const m = lobby(); m.apply({ type: 'start', by: 'h' }, 0); return m; }],
      ['countdown', () => { const m = lobby(); m.apply({ type: 'start', by: 'h' }, 0); m.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 0); m.apply({ type: 'line', by: 'g', round: 1, samples: 'r' }, 0); m.apply({ type: 'loaded', by: 'h', round: 1 }, 0); m.apply({ type: 'loaded', by: 'g', round: 1 }, 0); return m; }],
      ['racing', () => racing()], ['results', () => results()]];
    for (const [phase, build] of phases) for (const command of guestCommands) {
      const m = build(), before = JSON.stringify(m.view());
      expect(m.apply(command, 1e9).effects, `${command.type} by guest in ${phase}`).toEqual([]);
      expect(JSON.stringify(m.view())).toBe(before);
    }
    // The host's commands outside their phase are ignored too.
    const outside: [RoomCommand, DuelPhase[]][] = [[{ type: 'start', by: 'h' }, ['drawing', 'countdown', 'racing', 'results']], [{ type: 'settings', by: 'h', circuit: 'b', laps: 3 }, ['drawing', 'countdown', 'racing', 'results']],
      [{ type: 'lobby', by: 'h', round: 1 }, ['lobby', 'drawing', 'countdown', 'racing']]];
    for (const [command, where] of outside) for (const [phase, build] of phases) if (where.includes(phase)) { const m = build(); expect(m.phase).toBe(phase); expect(m.apply(command, 1e9).effects, `${command.type} in ${phase}`).toEqual([]); }
  });

  it('start needs two connected seats, then opens round 1 drawing, locks the room and resets sequences', () => {
    const alone = lobby(['h']); expect(alone.apply({ type: 'start', by: 'h' }, 0).effects).toEqual([]);
    const m = lobby(); m.apply({ type: 'drop', id: 'g' }, 0);
    expect(m.apply({ type: 'start', by: 'h' }, 0).effects).toEqual([]);
    m.apply({ type: 'reconnect', id: 'g' }, 0); m.seats[1].lastSequence = 9;
    expect(types(m.apply({ type: 'start', by: 'h' }, 1234))).toEqual(['lock', 'clearAbilities', 'publish']);
    expect([m.phase, m.round, m.drawingSince, m.seats[1].lastSequence]).toEqual(['drawing', 1, 1234, 0]);
  });

  it('settings validate circuit, laps, every seat\'s version and capacity before changing anything', () => {
    const m = lobby();
    for (const [circuit, laps] of [['zz', 2], ['b', 0], ['b', 7], ['b', 2.5], ['b', undefined]] as const)
      expect(m.apply({ type: 'settings', by: 'h', circuit, laps }, 0).effects).toEqual([{ type: 'fail', to: 'h', reason: 'settings-invalid' }]);
    m.seats[1].versions = { a: 1, b: 1 };
    expect(m.apply({ type: 'settings', by: 'h', circuit: 'b', laps: 3 }, 0).effects).toEqual([{ type: 'fail', to: 'h', reason: 'circuit-version' }]);
    m.seats[1].versions = versions;
    const busy = lobby(undefined, { switchable: false });
    expect(busy.apply({ type: 'settings', by: 'h', circuit: 'b', laps: 3 }, 0).effects).toEqual([{ type: 'fail', to: 'h', reason: 'circuit-busy' }]);
    expect(types(busy.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 5 }, 0))).toEqual(['publish']); // same circuit: no capacity check
    expect(busy.view()).toMatchObject({ circuit: 'a', laps: 5 });
    expect(m.apply({ type: 'settings', by: 'h', circuit: 'b', laps: 3 }, 0).effects).toEqual([{ type: 'circuit', venue: venues.b }, { type: 'publish' }]);
    expect(m.view()).toMatchObject({ circuit: 'b', laps: 3, trackVersion: 2 });
  });

  it('capacity (protocol 6, B10): host sets 2 to the server limit in the lobby, never below the seated drivers', () => {
    const m = lobby(['h', 'g', 'x'], { maxSeats: 6 } as never);
    expect(m.view().capacity).toBe(4);
    for (const capacity of [1, 2, 7, 4.5, '5'])
      expect(m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 2, capacity }, 0).effects, String(capacity)).toEqual([{ type: 'fail', to: 'h', reason: 'settings-invalid' }]);
    expect(m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 2, capacity: 6 }, 0).effects).toEqual([{ type: 'capacity', capacity: 6 }, { type: 'publish' }]);
    expect(m.view().capacity).toBe(6);
    expect(m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 3 }, 0).effects).toEqual([{ type: 'publish' }]); // omitted: unchanged
    expect(m.apply({ type: 'settings', by: 'g', circuit: 'a', laps: 2, capacity: 3 }, 0).effects).toEqual([]);
    expect(lobby(['h', 'g'], { maxSeats: 4 } as never).apply({ type: 'settings', by: 'h', circuit: 'a', laps: 2, capacity: 5 }, 0).effects).toEqual([{ type: 'fail', to: 'h', reason: 'settings-invalid' }]);
    // B11: a seats-only change is checked against server load; a refused one changes nothing.
    switches.length = 0; const busy = lobby(['h', 'g'], { switchable: false });
    expect(busy.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 2, capacity: 5 }, 0).effects).toEqual([{ type: 'fail', to: 'h', reason: 'circuit-busy' }]);
    expect([switches, busy.capacity]).toEqual([['a:5'], 4]);
    // A join beyond capacity (seats held for reconnection count) is refused.
    const full = lobby(['h', 'g'], { maxSeats: 6 }); full.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 2, capacity: 2 }, 0);
    full.apply({ type: 'drop', id: 'g' }, 0);
    expect(full.apply({ type: 'join', id: 'z', name: 'Z', paint: 'p', versions }, 0).refused).toBe('room-full');
  });

  it('lines: rate limit, unreadable and invalid strokes, then the last line starts the countdown', () => {
    const m = lobby(['h', 'g', 'x']); m.apply({ type: 'start', by: 'h' }, 0);
    expect(m.apply({ type: 'line', by: 'g', round: 0, samples: 'r' }, 0).effects).toEqual([]); // stale round
    expect(m.apply({ type: 'line', by: 'g', round: 1, samples: 'unreadable' }, 10_000).effects).toEqual([{ type: 'fail', to: 'g', reason: 'line-unreadable' }]);
    expect(m.apply({ type: 'line', by: 'g', round: 1, samples: 'r' }, 10_000 + LINE_UPLOAD_INTERVAL_MS - 1).effects).toEqual([{ type: 'fail', to: 'g', reason: 'line-too-soon' }]);
    expect(m.apply({ type: 'line', by: 'g', round: 1, samples: 'invalid' }, 11_000).effects).toEqual([{ type: 'fail', to: 'g', reason: 'line-invalid', detail: 'crosses' }]);
    expect(types(m.apply({ type: 'line', by: 'g', round: 1, samples: 'r' }, 12_000))).toEqual(['publish']);
    expect(m.apply({ type: 'line', by: 'g', round: 1, samples: 'again' }, 20_000).effects).toEqual([]); // already locked
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 12_000);
    expect(types(m.apply({ type: 'line', by: 'x', round: 1, samples: 'r' }, 12_000))).toEqual(['startRace']);
    expect(m.phase).toBe('staging');
  });

  it('presses: stale round ignored, sequences only increase, and only racing seats press', () => {
    const m = lobby(); m.apply({ type: 'start', by: 'h' }, 0);
    expect(m.apply({ type: 'press', by: 'h', round: 0, sequence: 1 }, 0).press).toBe('ignore');
    expect(m.apply({ type: 'press', by: 'h', round: 1, sequence: 1.5 }, 0).press).toBe('ignore');
    expect(m.apply({ type: 'press', by: 'nobody', round: 1, sequence: 1 }, 0).press).toBe('ignore');
    expect(m.apply({ type: 'press', by: 'h', round: 1, sequence: 1 }, 0).press).toBe('unavailable'); // drawing: counted, refused
    expect(m.apply({ type: 'press', by: 'h', round: 1, sequence: 1 }, 0).press).toBe('duplicate');
    const r = racing();
    expect(r.apply({ type: 'press', by: 'g', round: 1, sequence: 1 }, 0).press).toBe('racing');
    expect(r.apply({ type: 'press', by: 'g', round: 1, sequence: 1 }, 0).press).toBe('duplicate');
    r.apply({ type: 'withdraw', id: 'g' }, 0);
    expect(r.apply({ type: 'press', by: 'g', round: 1, sequence: 2 }, 0).press).toBe('unavailable');
  });

  it('remove: the host kicks any other seat immediately, never themselves; that drop gets no reconnect', () => {
    const m = lobby(['h', 'g', 'x']); m.apply({ type: 'start', by: 'h' }, 0);
    expect(m.apply({ type: 'remove', by: 'h', id: 'h' }, 0).effects).toEqual([]);
    m.apply({ type: 'line', by: 'x', round: 1, samples: 'r' }, 1);
    expect(types(m.apply({ type: 'remove', by: 'h', id: 'x' }, 1))).toEqual(['kick', 'publish']);
    expect(m.seats.map(s => s.id)).toEqual(['h', 'g']);
    expect(types(m.apply({ type: 'remove', by: 'h', id: 'g' }, 1))).toEqual(['kick', 'unlock', 'publish']);
    expect(m.phase).toBe('lobby');
    expect(m.seats.map(s => s.id)).toEqual(['h']);
    expect(m.apply({ type: 'drop', id: 'g' }, 2)).toEqual({ effects: [], reconnect: false });
    expect(m.apply({ type: 'leave', id: 'g', carRunning: false }, 2).effects).toEqual([]);
    const lobbyKick = lobby();
    expect(types(lobbyKick.apply({ type: 'remove', by: 'h', id: 'g' }, 0))).toEqual(['kick', 'publish']);
    expect(lobbyKick.seat('g')).toBeUndefined();
    const dropped = lobby(['h', 'g']); dropped.apply({ type: 'drop', id: 'g' }, 0);
    expect(dropped.apply({ type: 'remove', by: 'h', id: 'g' }, 1).effects[0]).toEqual({ type: 'kick', id: 'g' });
    expect(dropped.seats.map(s => s.id)).toEqual(['h']);
    expect(dropped.reserved.has('g')).toBe(false);
    const inRace = racing();
    expect(types(inRace.apply({ type: 'remove', by: 'h', id: 'g', carRunning: true }, 0))).toEqual(['kick', 'withdrawCar', 'publish']);
    expect(inRace.view().drivers.find(d => d.id === 'g')).toMatchObject({ connected: false, reconnecting: false, withdrawn: true });
  });

  it('leaving while drawing returns to the lobby below two seats; otherwise the rest may start racing', () => {
    const two = lobby(); two.apply({ type: 'start', by: 'h' }, 0); two.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 0);
    expect(types(two.apply({ type: 'leave', id: 'g', carRunning: false }, 0))).toEqual(['unlock', 'publish']);
    expect([two.phase, two.seats[0].ready, two.seats[0].route]).toEqual(['lobby', false, undefined]);
    const three = lobby(['h', 'g', 'x']); three.apply({ type: 'start', by: 'h' }, 0);
    three.apply({ type: 'line', by: 'g', round: 1, samples: 'r' }, 0); three.apply({ type: 'line', by: 'x', round: 1, samples: 'r' }, 0);
    expect(types(three.apply({ type: 'leave', id: 'h', carRunning: false }, 0))).toEqual(['startRace']);
    expect([three.phase, three.host]).toEqual(['staging', 'g']);
  });

  it('leaving a race withdraws a running car and hands the host role to a connected seat', () => {
    const m = racing(['h', 'g', 'x']); m.apply({ type: 'drop', id: 'g' }, 0);
    expect(m.apply({ type: 'leave', id: 'h', carRunning: true }, 0).effects).toEqual([{ type: 'withdrawCar', id: 'h' }, { type: 'publish' }]);
    expect([m.host, m.seats.length, m.seats[0].withdrawn]).toEqual(['x', 3, true]);
    const finished = racing(); expect(types(finished.apply({ type: 'leave', id: 'g', carRunning: false }, 0))).toEqual(['publish']);
    expect(finished.seats[1].withdrawn).toBe(false);
  });

  it('votes: everyone connected decides, a reservation holds the vote open, and either rematch kind follows', () => {
    const same = results(); same.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 0);
    expect(same.apply({ type: 'rematch', by: 'g', round: 0, vote: 'same' }, 0).effects).toEqual([]);
    expect(same.apply({ type: 'rematch', by: 'g', round: 1, vote: 'maybe' }, 0).effects).toEqual([]);
    expect(types(same.apply({ type: 'rematch', by: 'g', round: 1, vote: 'same' }, 0))).toEqual(['resetRace', 'startRace']);
    expect([same.phase, same.round, same.seats.every(s => s.ready && s.route && s.vote === null)]).toEqual(['staging', 2, true]);
    const redraw = results(['h', 'g', 'x']); redraw.apply({ type: 'drop', id: 'x' }, 0);
    redraw.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 0);
    expect(types(redraw.apply({ type: 'rematch', by: 'g', round: 1, vote: 'redraw' }, 50))).toEqual(['publish']); // x's reservation holds it
    expect(redraw.phase).toBe('results');
    expect(types(redraw.apply({ type: 'leave', id: 'x', carRunning: false }, 60))).toEqual(['resetRace', 'publish']);
    expect([redraw.phase, redraw.round, redraw.drawingSince, redraw.seats.map(s => s.id), redraw.seats.some(s => s.ready || s.route)]).toEqual(['drawing', 2, 60, ['h', 'g'], false]);
  });

  it('Change circuit from Results: host and round only, keeps reserved seats, clears lines, votes and sequences', () => {
    const m = results(['h', 'g', 'x']);
    m.apply({ type: 'rematch', by: 'g', round: 1, vote: 'redraw' }, 0); m.seats[1].lastSequence = 4;
    m.apply({ type: 'drop', id: 'x' }, 0);
    expect(m.apply({ type: 'lobby', by: 'h', round: 0 }, 0).effects).toEqual([]);
    expect(types(m.apply({ type: 'lobby', by: 'h', round: 1 }, 0))).toEqual(['resetRace', 'unlock', 'publish']);
    expect(m.phase).toBe('lobby'); expect(m.round).toBe(1);
    expect(m.view().drivers.map(d => [d.id, d.connected, d.ready, d.vote, d.withdrawn])).toEqual([['h', true, false, null, false], ['g', true, false, null, false], ['x', false, false, null, false]]);
    expect(m.seats.every(s => !s.route && !s.samples && s.lastSequence === 0)).toBe(true);
    // A late vote, line or press after the change is ignored.
    expect(m.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 0).effects).toEqual([]);
    expect(m.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 0).effects).toEqual([]);
    expect(m.apply({ type: 'press', by: 'h', round: 1, sequence: 1 }, 0).press).toBe('unavailable');
    // A seat that left for good during Results is not carried into the lobby.
    const gone = results(['h', 'g', 'x']); gone.apply({ type: 'leave', id: 'x', carRunning: false }, 0);
    gone.apply({ type: 'lobby', by: 'h', round: 1 }, 0); expect(gone.seats.map(s => s.id)).toEqual(['h', 'g']);
  });

  it('a reservation that expires in the reopened lobby frees the seat, hands over the host role and unblocks Start', () => {
    const m = results(['h', 'g', 'x']);
    m.apply({ type: 'drop', id: 'h' }, 0); // the host drops on Results
    m.apply({ type: 'rematch', by: 'g', round: 1, vote: 'same' }, 0); m.apply({ type: 'rematch', by: 'x', round: 1, vote: 'same' }, 0);
    expect(m.phase).toBe('results'); // still reserved: the vote waits
    m.apply({ type: 'reconnect', id: 'h' }, 0); m.apply({ type: 'lobby', by: 'h', round: 1 }, 0);
    expect(m.phase).toBe('lobby');
    // In the reopened lobby the host drops again and does not come back in time.
    m.apply({ type: 'drop', id: 'h' }, 10);
    expect(m.apply({ type: 'start', by: 'h' }, 10).effects).toEqual([]);
    expect(m.reserved.has('h')).toBe(true);
    expect(types(m.apply({ type: 'leave', id: 'h', carRunning: false }, 30_010))).toEqual(['publish']);
    expect([m.phase, m.host, m.seats.map(s => s.id), m.reserved.size]).toEqual(['lobby', 'g', ['g', 'x'], 0]);
    // The lobby still takes new drivers and the new host can start round 2.
    expect(m.apply({ type: 'join', id: 'y', name: 'Y', paint: 'p', versions }, 30_020).refused).toBeUndefined();
    expect(types(m.apply({ type: 'start', by: 'g' }, 30_030))).toEqual(['lock', 'clearAbilities', 'publish']);
    expect([m.phase, m.round, m.seats.map(s => s.id)]).toEqual(['drawing', 2, ['g', 'x', 'y']]);
  });

  it('a reconnect inside the window keeps the same seat, and the last seat leaving clears the host', () => {
    const m = lobby(); m.apply({ type: 'drop', id: 'g' }, 0); m.apply({ type: 'reconnect', id: 'g' }, 1);
    expect([m.seats.map(s => [s.id, s.connected]), m.reserved.size]).toEqual([[['h', true], ['g', true]], 0]);
    m.apply({ type: 'leave', id: 'g', carRunning: false }, 2); m.apply({ type: 'leave', id: 'h', carRunning: false }, 3);
    expect([m.seats.length, m.host]).toEqual([0, '']);
    expect(m.apply({ type: 'leave', id: 'h', carRunning: false }, 4).effects).toEqual([]); // unknown seat
  });

  it('B16 staging: the deadline starts the countdown; disconnected or departing seats never block it', () => {
    const staged = () => { const m = lobby(['h', 'g', 'x']); m.apply({ type: 'start', by: 'h' }, 0); for (const id of ['h', 'g', 'x']) m.apply({ type: 'line', by: id, round: 1, samples: 'r' }, 100); return m; };
    const late = staged(); late.apply({ type: 'loaded', by: 'h', round: 1 }, 200);
    expect(late.apply({ type: 'tick' }, 100 + 10_000 - 1).effects).toEqual([]);
    expect(types(late.apply({ type: 'tick' }, 100 + 10_000))).toEqual(['beginCountdown', 'publish']);
    const dropped = staged(); dropped.apply({ type: 'drop', id: 'x' }, 200); dropped.apply({ type: 'loaded', by: 'h', round: 1 }, 200);
    expect(types(dropped.apply({ type: 'loaded', by: 'g', round: 1 }, 200))).toEqual(['beginCountdown', 'publish']);
    const leaving = staged(); leaving.apply({ type: 'loaded', by: 'h', round: 1 }, 200); leaving.apply({ type: 'loaded', by: 'g', round: 1 }, 200);
    expect(types(leaving.apply({ type: 'leave', id: 'x', carRunning: true }, 300))).toEqual(['withdrawCar', 'beginCountdown', 'publish']);
    // B16 review 1: the last pending seat drops after everyone else loaded: the countdown starts at once.
    const lastDrop = staged(); lastDrop.apply({ type: 'loaded', by: 'h', round: 1 }, 200); lastDrop.apply({ type: 'loaded', by: 'g', round: 1 }, 200);
    expect(types(lastDrop.apply({ type: 'drop', id: 'x' }, 300))).toEqual(['beginCountdown', 'publish']);
    // A withdrawal that leaves only loaded seats is caught by the next tick.
    const out = staged(); out.apply({ type: 'loaded', by: 'h', round: 1 }, 200); out.apply({ type: 'loaded', by: 'g', round: 1 }, 200); out.seats[2].withdrawn = true;
    expect(types(out.apply({ type: 'tick' }, 300))).toEqual(['beginCountdown', 'publish']);
  });

  it('B15 30 s drawing deadline: lines kept, a cut-off stroke completed, no drawing sits out with its car withdrawn', () => {
    const m = lobby(['h', 'g', 'x']); m.apply({ type: 'start', by: 'h' }, 0);
    expect(DRAWING_SECONDS).toBe(30); // owner decision 2026-11-30 (was 45)
    expect(m.view(5_000).deadline).toEqual({ phase: 'drawing', remainingMs: 25_000 });
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 1_000);
    expect(m.apply({ type: 'line', by: 'g', round: 1, samples: 'part', partial: true }, 30_500).effects).toEqual([]); // inside the grace
    expect(m.apply({ type: 'tick' }, 31_499).effects).toEqual([]);
    expect(m.apply({ type: 'tick' }, 31_500).effects).toEqual([{ type: 'startRace' }, { type: 'withdrawCar', id: 'x' }]);
    expect(m.phase).toBe('staging');
    expect(m.seats.map(s => [s.id, (s.route as unknown as { id: string }).id, !!s.sittingOut, s.withdrawn])).toEqual([['h', 'r', false, false], ['g', 'done', false, false], ['x', 'reference', true, true]]);
    expect(m.view().drivers.map(d => d.sittingOut)).toEqual([false, false, true]);
    // Same lines again: the seat with no line of its own sits out again; new lines: everyone draws.
    ['h', 'g', 'x'].forEach(id => m.apply({ type: 'loaded', by: id, round: 1 }, 47_000)); m.apply({ type: 'countdownEnded' }, 50_000); m.apply({ type: 'raceFinished' }, 60_000);
    m.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 61_000); m.apply({ type: 'rematch', by: 'g', round: 1, vote: 'same' }, 61_000);
    expect(types(m.apply({ type: 'rematch', by: 'x', round: 1, vote: 'same' }, 61_000))).toEqual(['resetRace', 'startRace', 'withdrawCar']);
    expect(m.seats.map(s => s.withdrawn)).toEqual([false, false, true]);
  });

  it('opens the final window on acceptance and honors lines queued before the cutoff', () => {
    const m = lobby(['h', 'g', 'x', 'y'], { finalDrawingWindow: true, asyncValidation: true });
    m.apply({ type: 'start', by: 'h' }, 0);
    const result = { ok: true as const, route: { id: 'compiled' } as unknown as CompiledRoute, samples: [{ x: 0, z: 0, time: 0 }] };
    const submit = (by: string, at: number) => m.apply({ type: 'line', by, round: 1, samples: by }, at);
    const compiled = (by: string, at: number, round = 1) => m.apply({ type: 'line-compiled', by, round, result }, at);

    expect(types(submit('h', 1_000))).toEqual(['compileLine']);
    expect(types(submit('h', 1_300))).toEqual([]);
    expect(types(submit('g', 2_000))).toEqual(['compileLine']);
    expect(m.view(5_000)).not.toHaveProperty('finalDrawing');
    compiled('h', 6_000);
    expect(m.view(6_000)).toMatchObject({ finalDrawing: true, deadline: { remainingMs: 5_000 } });
    expect(types(submit('x', 10_999))).toEqual(['compileLine']);
    expect(types(submit('y', 11_000))).toEqual([]);
    m.apply({ type: 'line', by: 'y', round: 1, samples: 'part', partial: true }, 11_300);
    expect(types(m.apply({ type: 'tick' }, 12_500))).toEqual([]);
    expect(types(compiled('g', 13_000, 0))).toEqual([]);
    compiled('g', 13_000);
    expect(m.view(13_000)).toMatchObject({ finalDrawing: true, deadline: { remainingMs: 0 } });
    expect(types(m.apply({ type: 'tick' }, 13_000))).toEqual([]);
    compiled('x', 14_000);
    expect(types(m.apply({ type: 'tick' }, 14_000))).toContain('startRace');
    expect(m.view(14_000).drivers.map(seat => seat.sittingOut)).toEqual([false, false, false, false]);
  });

  it('clears a failed pending line and caps a delayed acceptance at the original deadline', () => {
    const m = lobby(['h', 'g'], { finalDrawingWindow: true, asyncValidation: true });
    m.apply({ type: 'start', by: 'h' }, 0);
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'invalid' }, 23_000);
    expect(types(m.apply({ type: 'line-compiled', by: 'h', round: 1, result: { ok: false, reason: 'line-invalid' } }, 25_000))).toEqual(['fail']);
    expect(m.view(25_000)).not.toHaveProperty('finalDrawing');
    expect(types(m.apply({ type: 'line', by: 'h', round: 1, samples: 'valid' }, 26_000))).toEqual(['compileLine']);
    const result = { ok: true as const, route: {} as CompiledRoute, samples: [] };
    m.apply({ type: 'line-compiled', by: 'h', round: 1, result }, 28_000);
    expect(m.view(28_000)).toMatchObject({ finalDrawing: true, deadline: { remainingMs: 2_000 } });
  });

  it('B35.3 starts the final drawing window once and salvages an unfinished stroke at the cutoff', () => {
    const m = lobby(['h', 'g', 'x', 'y'], { finalDrawingWindow: true });
    m.apply({ type: 'start', by: 'h' }, 0);
    expect(m.apply({ type: 'line', by: 'h', round: 1, samples: 'invalid' }, 8_000).effects[0]).toMatchObject({ reason: 'line-invalid' });
    m.apply({ type: 'line', by: 'g', round: 1, samples: 'part', partial: true }, 9_000);
    expect(m.view(9_000)).not.toHaveProperty('finalDrawing');
    expect(m.view(9_000).deadline?.remainingMs).toBe(21_000);

    m.apply({ type: 'line', by: 'h', round: 1, samples: 'host' }, 10_000);
    expect(m.view(10_000)).toMatchObject({ finalDrawing: true, deadline: { phase: 'drawing', remainingMs: 5_000 } });
    expect(m.apply({ type: 'line', by: 'h', round: 1, samples: 'duplicate' }, 10_001).effects).toEqual([]);
    m.apply({ type: 'line', by: 'g', round: 1, samples: 'guest' }, 10_002);
    m.apply({ type: 'drop', id: 'x' }, 11_000);
    m.apply({ type: 'reconnect', id: 'x' }, 12_000);
    expect(m.view(12_000).deadline?.remainingMs).toBe(3_000);
    expect(m.apply({ type: 'line', by: 'x', round: 0, samples: 'stale' }, 14_000).effects).toEqual([]);
    expect(m.apply({ type: 'line', by: 'x', round: 1, samples: 'late lock' }, 15_000).effects).toEqual([]);
    m.apply({ type: 'line', by: 'x', round: 1, samples: 'part', partial: true }, 15_400);
    expect(m.apply({ type: 'tick' }, 16_499).effects).toEqual([]);
    m.apply({ type: 'line', by: 'y', round: 1, samples: 'part', partial: true }, 16_501);
    expect(m.apply({ type: 'tick' }, 16_501).effects).toEqual([{ type: 'startRace' }, { type: 'withdrawCar', id: 'y' }]);
    expect(m.seats.map(s => [(s.route as unknown as { id: string }).id, !!s.sittingOut])).toEqual([
      ['host', false], ['guest', false], ['done', false], ['reference', true],
    ]);
    expect(m.view(16_500)).not.toHaveProperty('finalDrawing');
  });

  it('B35.3 preserves a three-second deadline and opens a fresh window after a redraw', () => {
    const m = lobby(['h', 'g'], { finalDrawingWindow: true });
    m.apply({ type: 'start', by: 'h' }, 0);
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'host' }, 27_000);
    expect(m.view(27_000)).toMatchObject({ finalDrawing: true, deadline: { remainingMs: 3_000 } });
    expect(types(m.apply({ type: 'line', by: 'g', round: 1, samples: 'guest' }, 27_001))).toEqual(['startRace']);
    for (const by of ['h', 'g']) m.apply({ type: 'loaded', by, round: 1 }, 28_000);
    m.apply({ type: 'countdownEnded' }, 31_000);
    m.apply({ type: 'raceFinished' }, 45_000);
    for (const by of ['h', 'g']) m.apply({ type: 'rematch', by, round: 1, vote: 'redraw' }, 46_000);
    expect(m.view(46_000)).toMatchObject({ round: 2, phase: 'drawing', deadline: { remainingMs: 30_000 } });
    expect(m.view(46_000)).not.toHaveProperty('finalDrawing');
  });

  it('B15: a late or unusable stroke sits out, and fewer than two racers return to the lobby', () => {
    const m = lobby(['h', 'g']); m.apply({ type: 'start', by: 'h' }, 0);
    m.apply({ type: 'line', by: 'g', round: 1, samples: 'part', partial: true }, 31_600); // after the grace: ignored
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'nope', partial: true }, 10_000);  // not usable
    expect(m.apply({ type: 'tick' }, 31_600).effects).toEqual([{ type: 'unlock' }, { type: 'publish' }]);
    expect([m.phase, m.seats.map(s => s.ready || !!s.sittingOut || !!s.route)]).toEqual(['lobby', [false, false]]);
    expect(types(m.apply({ type: 'start', by: 'h' }, 50_000))).toEqual(['lock', 'clearAbilities', 'publish']); // the room carries on
  });

  it('B15 review: no line after the grace on either path; same lines need two own lines; new lines reset sit-outs', () => {
    const late = lobby(['h', 'g']); late.apply({ type: 'start', by: 'h' }, 0);
    expect(types(late.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 31_000))).toEqual(['publish']); // within the grace
    expect(late.apply({ type: 'line', by: 'g', round: 1, samples: 'r' }, 31_501).effects).toEqual([]);           // after it, even before a tick
    expect(late.seats[1].ready).toBe(false);
    // Two racers and a sit-out; one racer leaves on Results: same lines would leave one real car, so everyone draws.
    const m = lobby(['h', 'g', 'x']); m.apply({ type: 'start', by: 'h' }, 0);
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 1); m.apply({ type: 'line', by: 'g', round: 1, samples: 'r' }, 1);
    m.apply({ type: 'tick' }, 31_500); ['h', 'g', 'x'].forEach(id => m.apply({ type: 'loaded', by: id, round: 1 }, 31_600));
    m.apply({ type: 'countdownEnded' }, 35_000); m.apply({ type: 'raceFinished' }, 40_000); m.apply({ type: 'leave', id: 'g', carRunning: false }, 40_100);
    m.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 41_000);
    expect(types(m.apply({ type: 'rematch', by: 'x', round: 1, vote: 'same' }, 41_000))).toEqual(['resetRace', 'publish']);
    expect([m.phase, m.seats.map(s => [s.id, !!s.sittingOut, s.ready])]).toEqual(['drawing', [['h', false, false], ['x', false, false]]]);
  });

  it('B17: a dropped host hands the role over after 10 s and gets it back on reconnect; deadlines keep running', () => {
    const m = lobby(['h', 'g', 'x']); m.apply({ type: 'start', by: 'h' }, 0);
    m.apply({ type: 'drop', id: 'h' }, 1_000);
    expect(m.apply({ type: 'tick' }, 10_999).effects).toEqual([]);
    expect(types(m.apply({ type: 'tick' }, 11_000))).toEqual(['publish']);
    expect([m.host, m.homeHost, m.drawingSince, m.view(11_000).deadline?.remainingMs]).toEqual(['g', 'h', 0, 19_000]);
    expect(m.apply({ type: 'remove', by: 'h', id: 'x' }, 100_000).effects).toEqual([]); // the old host has no authority meanwhile
    m.apply({ type: 'reconnect', id: 'h' }, 12_000);
    expect([m.host, m.homeHost, m.phase]).toEqual(['h', undefined, 'drawing']);
    // Staging: migration never restarts the staging clock; a host who leaves for good is replaced at once.
    const s2 = lobby(['h', 'g', 'x']); s2.apply({ type: 'start', by: 'h' }, 0); for (const id of ['h', 'g', 'x']) s2.apply({ type: 'line', by: id, round: 1, samples: 'r' }, 100);
    s2.apply({ type: 'loaded', by: 'g', round: 1 }, 200); s2.apply({ type: 'drop', id: 'h' }, 300);
    s2.apply({ type: 'tick' }, 5_000); expect([s2.phase, s2.host, s2.stagingSince]).toEqual(['staging', 'h', 100]);
    s2.apply({ type: 'leave', id: 'h', carRunning: true }, 6_000); expect([s2.host, s2.homeHost]).toEqual(['g', undefined]);
    // B17 review 1: the host leaves while both guests are away; whoever reconnects first gets authority after 10 s.
    const away = lobby(['h', 'g', 'x']); away.apply({ type: 'drop', id: 'g' }, 0); away.apply({ type: 'drop', id: 'x' }, 0);
    away.apply({ type: 'leave', id: 'h', carRunning: false }, 1_000); away.apply({ type: 'reconnect', id: 'x' }, 2_000);
    expect(away.host).toBe('g'); away.apply({ type: 'tick' }, 11_000); expect(away.host).toBe('x');
    // B21 review 3: the offline placeholder never held the role while connected, so it cannot reclaim it.
    expect(away.homeHost).toBeUndefined(); away.apply({ type: 'reconnect', id: 'g' }, 12_000); expect(away.host).toBe('x');
    // Other order: the placeholder reconnects first and holds the role; once it has held it connected, it may reclaim it.
    const first = lobby(['h', 'g', 'x']); first.apply({ type: 'drop', id: 'g' }, 0); first.apply({ type: 'drop', id: 'x' }, 0);
    first.apply({ type: 'leave', id: 'h', carRunning: false }, 1_000); first.apply({ type: 'reconnect', id: 'g' }, 2_000); first.apply({ type: 'reconnect', id: 'x' }, 3_000);
    first.apply({ type: 'tick' }, 20_000); expect([first.host, first.homeHost]).toEqual(['g', undefined]);
    first.apply({ type: 'drop', id: 'g' }, 21_000); first.apply({ type: 'tick' }, 31_000); expect([first.host, first.homeHost]).toEqual(['x', 'g']);
    first.apply({ type: 'reconnect', id: 'g' }, 32_000); expect(first.host).toBe('g');
  });

  it('countdown, racing, results and the 15-minute withdrawal', () => {
    const m = lobby(); m.apply({ type: 'start', by: 'h' }, 0);
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 0); m.apply({ type: 'line', by: 'g', round: 1, samples: 'r' }, 0);
    expect(m.phase).toBe('staging');
    // B16: staging waits for every connected device, or the deadline; stale or repeated reports change nothing.
    expect(m.view(1000).deadline).toEqual({ phase: 'staging', remainingMs: 9000 });
    expect(m.apply({ type: 'loaded', by: 'h', round: 0 }, 0).effects).toEqual([]);
    expect(types(m.apply({ type: 'loaded', by: 'h', round: 1 }, 0))).toEqual(['publish']);
    expect(m.view().drivers.map(d => d.loaded)).toEqual([true, false]);
    expect(m.apply({ type: 'loaded', by: 'h', round: 1 }, 0).effects).toEqual([]);
    expect(m.apply({ type: 'tick' }, 9_999).effects).toEqual([]);
    expect(types(m.apply({ type: 'loaded', by: 'g', round: 1 }, 0))).toEqual(['beginCountdown', 'publish']);
    expect(m.phase).toBe('countdown');
    expect(types(m.apply({ type: 'countdownEnded' }, 0))).toEqual(['publish']); expect(m.phase).toBe('racing');
    expect(m.apply({ type: 'withdraw', id: 'g' }, 0).effects).toEqual([{ type: 'withdrawCar', id: 'g' }]);
    expect(m.view().drivers[1].withdrawn).toBe(true);
    expect(types(m.apply({ type: 'raceFinished' }, 0))).toEqual(['publish']); expect(m.phase).toBe('results');
  });

  it('B18a: an expired reconnect leaves an Away seat that counts, blocks the start, is freed by the host and rejoins', () => {
    const m = lobby(['h', 'g', 'x'], { maxSeats: 3 }); m.capacity = 3;
    m.apply({ type: 'drop', id: 'x' }, 0); m.apply({ type: 'away', id: 'x', carRunning: false }, 30_000);
    expect(m.view(30_000).drivers.map(d => [d.id, d.connected, d.away ?? false])).toEqual([['h', true, false], ['g', true, false], ['x', false, true]]);
    expect(m.apply({ type: 'join', id: 'y', name: 'y', paint: 'glacier', versions }, 31_000).refused).toBe('room-full');
    expect(m.apply({ type: 'start', by: 'h' }, 31_000).effects).toEqual([]);
    m.apply({ type: 'reconnect', id: 'x' }, 32_000); expect(m.seat('x')).toMatchObject({ connected: true, away: false });
    m.apply({ type: 'drop', id: 'x' }, 33_000); m.apply({ type: 'away', id: 'x', carRunning: false }, 63_000);
    expect(m.apply({ type: 'remove', by: 'g', id: 'x' }, 64_000).effects).toEqual([]); // only the host frees a seat
    m.apply({ type: 'remove', by: 'h', id: 'x' }, 64_000); expect(m.seats.map(s => s.id)).toEqual(['h', 'g']);
    expect(m.apply({ type: 'start', by: 'h' }, 65_000).effects.length).toBeGreaterThan(0);
  });
  it('B18a: Away seats survive the rematch and Change circuit; an explicit leave or a removed seat goes for good', () => {
    const m = results(['h', 'g', 'x']); m.apply({ type: 'drop', id: 'x' }, 9_100); m.apply({ type: 'away', id: 'x', carRunning: false }, 40_000);
    m.apply({ type: 'rematch', by: 'h', round: 1, vote: 'redraw' }, 41_000); m.apply({ type: 'rematch', by: 'g', round: 1, vote: 'redraw' }, 41_000);
    expect([m.phase, m.seats.map(s => s.id)]).toEqual(['drawing', ['h', 'g', 'x']]);
    const back = results(['h', 'g', 'x']); back.apply({ type: 'drop', id: 'x' }, 9_100); back.apply({ type: 'away', id: 'x', carRunning: false }, 40_000);
    back.apply({ type: 'lobby', by: 'h', round: 1 }, 41_000); expect(back.seats.map(s => s.id)).toEqual(['h', 'g', 'x']);
    back.apply({ type: 'leave', id: 'x', carRunning: false }, 42_000); expect(back.seats.map(s => s.id)).toEqual(['h', 'g']);
    // A seat the host removed while drawing never becomes Away.
    const kick = lobby(['h', 'g', 'x']); kick.apply({ type: 'start', by: 'h' }, 0); kick.apply({ type: 'line', by: 'h', round: 1, samples: 'r' }, 100);
    kick.apply({ type: 'remove', by: 'h', id: 'x' }, 90_000);
    expect(kick.apply({ type: 'drop', id: 'x' }, 90_100).reconnect).toBe(false);
    kick.apply({ type: 'away', id: 'x', carRunning: false }, 90_200); expect(kick.seats.map(s => s.id)).toEqual(['h', 'g']);
  });
  it('B18a review 1: an Away seat sits out the next round on either choice (reference route, car withdrawn at the start)', () => {
    const away = () => { const m = results(['h', 'g', 'x']); m.apply({ type: 'drop', id: 'x' }, 9_100); m.apply({ type: 'away', id: 'x', carRunning: false }, 40_000); return m; };
    const same = away(); same.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 41_000);
    const started = same.apply({ type: 'rematch', by: 'g', round: 1, vote: 'same' }, 41_000).effects;
    expect(same.phase).toBe('staging'); expect(started).toContainEqual({ type: 'withdrawCar', id: 'x' });
    expect(same.seat('x')).toMatchObject({ sittingOut: true, ready: true, route: { id: 'reference' } });
    const redraw = away(); redraw.apply({ type: 'rematch', by: 'h', round: 1, vote: 'redraw' }, 41_000); redraw.apply({ type: 'rematch', by: 'g', round: 1, vote: 'same' }, 41_000);
    expect([redraw.phase, redraw.seat('x')?.sittingOut, redraw.seat('x')?.ready]).toEqual(['drawing', true, true]);
    redraw.apply({ type: 'line', by: 'h', round: 2, samples: 'a' }, 42_000);
    const next = redraw.apply({ type: 'line', by: 'g', round: 2, samples: 'b' }, 42_000).effects;
    expect(redraw.phase).toBe('staging'); expect(next).toContainEqual({ type: 'withdrawCar', id: 'x' });
    // Going Away while drawing sits out at once; one racer left returns the room to the lobby, not a one-car race.
    const solo = lobby(['h', 'g']); solo.apply({ type: 'start', by: 'h' }, 0); solo.apply({ type: 'line', by: 'h', round: 1, samples: 'a' }, 100);
    solo.apply({ type: 'drop', id: 'g' }, 200); solo.apply({ type: 'away', id: 'g', carRunning: false }, 30_200); expect(solo.phase).toBe('lobby');
  });
  it('B22: a Grand Prix freezes its roster by seat id, scores each race once (one row per roster seat) and moves on by deadline or Next', () => {
    const m = lobby(['h', 'g', 'x']); m.intermissionSeconds = 20; // the timings below predate the 30 s intermission (B34.5)
    expect(m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 1, grandPrix: ['b'] }, 0).effects[0]).toMatchObject({ type: 'fail', reason: 'settings-invalid' });
    m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 1, grandPrix: ['b', 'a'] }, 0);
    expect(m.view(0).grandPrix).toMatchObject({ schedule: ['b', 'a'], scored: 0, roster: [] });
    expect(types(m.apply({ type: 'start', by: 'h' }, 0))).toContain('circuit'); expect(m.venue.id).toBe('b');
    ['h', 'g', 'x'].forEach((id, i) => m.apply({ type: 'line', by: id, round: 1, samples: 'r' + i }, 100));
    ['h', 'g', 'x'].forEach(id => m.apply({ type: 'loaded', by: id, round: 1 }, 200)); m.apply({ type: 'countdownEnded' }, 300);
    // x leaves mid-race (withdrawn); g and h tie at displayed hundredths; a stray seat id is ignored.
    m.apply({ type: 'leave', id: 'x', carRunning: true }, 400);
    m.apply({ type: 'raceFinished', finishes: [{ seat: 'h', finishTime: 40.001 }, { seat: 'g', finishTime: 40.004 }, { seat: 'x', finishTime: 39 }, { seat: 'zz', finishTime: 1 }] }, 1_000);
    expect(m.series!.results[0].finishes).toEqual([{ seat: 'h', rank: 1, finishTime: 40.001 }, { seat: 'g', rank: 1, finishTime: 40.004 }, { seat: 'x', rank: null, finishTime: null }]);
    expect(m.view(1_000).grandPrix).toMatchObject({ scored: 1, roster: ['h', 'g', 'x'], last: { h: 10, g: 10, x: 0 } });
    expect(m.view(1_000).deadline).toEqual({ phase: 'results', remainingMs: 20_000 });
    m.apply({ type: 'raceFinished', finishes: [] }, 1_100); expect(m.series!.results).toHaveLength(1); // scored once
    expect(m.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 1_200).effects).toEqual([]);
    expect(m.apply({ type: 'next', by: 'g', round: 1 }, 2_000).effects).toEqual([]); // host only
    expect(types(m.apply({ type: 'tick' }, 21_000))).toEqual(['resetRace', 'circuit', 'clearAbilities', 'publish']);
    expect([m.phase, m.round, m.venue.id]).toEqual(['drawing', 2, 'a']);
    ['h', 'g'].forEach((id, i) => m.apply({ type: 'line', by: id, round: 2, samples: 's' + i }, 21_100));
    ['h', 'g'].forEach(id => m.apply({ type: 'loaded', by: id, round: 2 }, 21_200)); m.apply({ type: 'countdownEnded' }, 21_300);
    m.apply({ type: 'raceFinished', finishes: [{ seat: 'g', finishTime: 30 }, { seat: 'h', finishTime: null }] }, 22_000);
    expect(m.series!.results[1].finishes.map(f => [f.seat, f.rank])).toEqual([['h', null], ['g', 1], ['x', null]]);
    expect(m.view(22_000).grandPrix!.standings.map(r => [r.seat, r.points, r.movement])).toEqual([['g', 20, 0], ['h', 10, -1], ['x', 0, 0]]);
    expect(m.view(22_000).grandPrix?.drivers).toMatchObject({ x: { name: 'x', paint: 'glacier' } });
    expect(m.view(22_000).deadline).toBeNull(); m.apply({ type: 'tick' }, 60_000); expect(m.phase).toBe('results'); // final: stays
    m.apply({ type: 'lobby', by: 'h', round: 2 }, 61_000); expect([m.phase, m.series]).toEqual(['lobby', undefined]);
  });
  it('B22: an Away seat keeps its roster place, scores no rank, and the host may move on early', () => {
    const m = lobby(['h', 'g', 'x']); m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 1, grandPrix: ['a', 'b'] }, 0); m.apply({ type: 'start', by: 'h' }, 0);
    ['h', 'g', 'x'].forEach((id, i) => m.apply({ type: 'line', by: id, round: 1, samples: 'r' + i }, 100));
    ['h', 'g', 'x'].forEach(id => m.apply({ type: 'loaded', by: id, round: 1 }, 200)); m.apply({ type: 'countdownEnded' }, 300);
    m.apply({ type: 'raceFinished', finishes: [{ seat: 'h', finishTime: 30 }, { seat: 'g', finishTime: 31 }, { seat: 'x', finishTime: 32 }] }, 1_000);
    m.apply({ type: 'drop', id: 'x' }, 1_100); m.apply({ type: 'next', by: 'h', round: 1 }, 2_000); expect([m.phase, m.round]).toEqual(['drawing', 2]);
    m.apply({ type: 'away', id: 'x', carRunning: false }, 31_100); expect(m.seat('x')).toMatchObject({ away: true, sittingOut: true });
    ['h', 'g'].forEach((id, i) => m.apply({ type: 'line', by: id, round: 2, samples: 's' + i }, 31_200));
    ['h', 'g'].forEach(id => m.apply({ type: 'loaded', by: id, round: 2 }, 31_300)); m.apply({ type: 'countdownEnded' }, 31_400);
    m.apply({ type: 'raceFinished', finishes: [{ seat: 'h', finishTime: 30 }, { seat: 'g', finishTime: 31 }, { seat: 'x', finishTime: 29 }] }, 32_000);
    expect(m.series!.results[1].finishes.find(f => f.seat === 'x')).toEqual({ seat: 'x', rank: null, finishTime: null });
    expect(m.view(32_000).grandPrix!.standings.map(r => [r.seat, r.points])).toEqual([['h', 20], ['g', 12], ['x', 4]]);
  });
  it('B18a follow-up 5: a complete ballot that waited on a reservation resolves when that driver reconnects', () => {
    const m = results(['h', 'g', 'x']); m.apply({ type: 'rematch', by: 'g', round: 1, vote: 'same' }, 9_100);
    m.apply({ type: 'drop', id: 'g' }, 9_200); m.apply({ type: 'rematch', by: 'h', round: 1, vote: 'same' }, 9_300); m.apply({ type: 'rematch', by: 'x', round: 1, vote: 'same' }, 9_300);
    expect(m.phase).toBe('results');
    m.apply({ type: 'reconnect', id: 'g' }, 9_400); expect([m.phase, m.round]).toEqual(['staging', 2]);
  });
});

it('updates only the connected sender profile in the private lobby', () => {
  const room = machine();
  for (const id of ['host', 'guest']) room.apply({ type: 'join', id, name: id, paint: 'glacier' }, 0);
  expect(room.apply({ type: 'driver-profile', by: 'guest', name: '  Guest 1  ', paint: 'crimson' }, 1).effects).toContainEqual({ type: 'publish' });
  expect(room.seat('host')).toMatchObject({ name: 'host', paint: 'glacier' });
  expect(room.seat('guest')).toMatchObject({ name: 'Guest 1', paint: 'crimson' });
  expect(room.apply({ type: 'driver-profile', by: 'guest', name: {}, paint: 'bad/url' }, 2).effects).toEqual([]);
  room.apply({ type: 'start', by: 'host' }, 3);
  expect(room.apply({ type: 'driver-profile', by: 'host', name: 'Changed', paint: 'crimson' }, 4).effects).toEqual([]);
});

describe('B34.2 drawing preparation', () => {
  function prepRoom(ids = ['h', 'g']) {
    const m = machine();
    for (const id of ids) m.apply({ type: 'join', id, name: id, paint: 'glacier', versions, preparesDrawing: true }, 0);
    return m;
  }
  const ready = (m: ReturnType<typeof prepRoom>, by: string, now: number, attempt = m.view(now).preparation!.attempt) =>
    m.apply({ type: 'drawing-ready', by, round: m.round, attempt }, now);

  it('starts a fresh deadline exactly once after all seats are ready', () => {
    const m = prepRoom();
    m.apply({ type: 'start', by: 'h' }, 100);
    expect(m.view(100)).toMatchObject({ phase: 'preparing', round: 0, deadline: { remainingMs: 10_000 } });
    const attempt = m.view(100).preparation!.attempt;
    ready(m, 'h', 500);
    expect(types(ready(m, 'h', 501))).toEqual([]);
    ready(m, 'g', 800);
    expect(m.view(800)).toMatchObject({ phase: 'drawing', round: 1, preparedDrawing: true, deadline: { remainingMs: 30_000 } });
    expect(types(ready(m, 'g', 900, attempt))).toEqual([]);
    expect(m.drawingSince).toBe(800);
  });

  it('keeps late seats but rejects readiness received at the cutoff', () => {
    const m = prepRoom(['h', 'g', 'late']);
    m.apply({ type: 'start', by: 'h' }, 0);
    ready(m, 'h', 200); ready(m, 'g', 300);
    ready(m, 'late', 10_000);
    expect(m.view(10_000)).toMatchObject({ phase: 'drawing', deadline: { remainingMs: 30_000 } });
    expect(m.seat('late')).toMatchObject({ ready: true, sittingOut: true });
    expect(types(m.apply({ type: 'line', by: 'late', round: 1, samples: 'r' }, 11_000))).toEqual([]);
  });

  it('retries from the lobby and requires new readiness after reconnect', () => {
    const m = prepRoom();
    m.apply({ type: 'start', by: 'h' }, 0);
    const expired = m.view(0).preparation!.attempt;
    ready(m, 'h', 200);
    m.apply({ type: 'drop', id: 'h' }, 300);
    m.apply({ type: 'reconnect', id: 'h' }, 400);
    ready(m, 'g', 500);
    m.apply({ type: 'tick' }, 10_000);
    expect(m.view(10_000)).toMatchObject({ phase: 'lobby', round: 0, preparationFailed: true });
    m.apply({ type: 'start', by: 'h' }, 11_000);
    expect(types(ready(m, 'h', 11_200, expired))).toEqual([]);
    ready(m, 'g', 11_400);
    expect(m.view(11_400).phase).toBe('preparing');
    ready(m, 'h', 11_500);
    expect(m.view(11_500).phase).toBe('drawing');
  });

  it('pauses a failed Grand Prix advance on the previous results and preserves the score and circuit', () => {
    const m = prepRoom();
    m.apply({ type: 'settings', by: 'h', circuit: 'a', laps: 1, grandPrix: ['a', 'b'] }, 0);
    m.apply({ type: 'start', by: 'h' }, 0);
    ready(m, 'h', 100); ready(m, 'g', 200);
    for (const id of ['h', 'g']) m.apply({ type: 'line', by: id, round: 1, samples: id }, 1000);
    for (const id of ['h', 'g']) m.apply({ type: 'loaded', by: id, round: 1 }, 1500);
    m.apply({ type: 'countdownEnded' }, 5000);
    m.apply({ type: 'raceFinished', finishes: [{ seat: 'h', finishTime: 8 }] }, 13_000);
    const previous = m.view(13_000).grandPrix;
    m.apply({ type: 'next', by: 'h', round: 1 }, 15_000);
    expect(m.view(15_000)).toMatchObject({ phase: 'preparing', circuit: 'a', preparation: { circuit: 'b' } });
    ready(m, 'h', 16_000);
    m.apply({ type: 'tick' }, 25_000);
    expect(m.view(25_000)).toMatchObject({ phase: 'results', circuit: 'a', round: 1, grandPrix: previous, deadline: null });
    m.apply({ type: 'tick' }, 40_000);
    expect(m.view(40_000).phase).toBe('results');
    m.apply({ type: 'next', by: 'h', round: 1 }, 41_000);
    ready(m, 'h', 41_200); ready(m, 'g', 41_300);
    expect(m.view(41_300)).toMatchObject({ phase: 'drawing', circuit: 'b', round: 2, grandPrix: previous });
  });
});

describe('B34.5 longer waiting screens', () => {
  it('staging waits at least STAGING_MIN_MS even when every device has loaded, then the tick starts the countdown', () => {
    const m = lobby(); m.stagingMinMs = STAGING_MIN_MS;
    m.apply({ type: 'start', by: 'h' }, 0);
    m.apply({ type: 'line', by: 'h', round: 1, samples: 'a' }, 100);
    m.apply({ type: 'line', by: 'g', round: 1, samples: 'b' }, 200);
    expect(m.phase).toBe('staging');
    const since = 200;
    m.apply({ type: 'loaded', by: 'h', round: 1 }, since + 50); m.apply({ type: 'loaded', by: 'g', round: 1 }, since + 60);
    expect(m.phase).toBe('staging');
    m.apply({ type: 'tick' }, since + STAGING_MIN_MS - 1); expect(m.phase).toBe('staging');
    m.apply({ type: 'tick' }, since + STAGING_MIN_MS); expect(m.phase).toBe('countdown');
  });
  it('a Grand Prix intermission lasts INTERMISSION_SECONDS (30 s)', () => {
    expect(INTERMISSION_SECONDS).toBe(30);
    expect(STAGING_MIN_MS).toBeGreaterThanOrEqual(4_000);
  });
});
