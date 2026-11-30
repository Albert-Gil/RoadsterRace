import { describe, expect, it } from 'vitest';
import { DEFAULT_CAPACITY, MEASURED_WEIGHTS, admits, capacitySettings, circuitWeight, maxSeatsFor, roomWeight } from '../../server/capacity';
import { defaultDuelVenues } from '../../src/duels/protocol';

/** Circuits rooms offered before the weighted limit: the defaults and San Diego Fleet. */
const earlier = [...defaultDuelVenues, 'san-diego-fleet'];

describe('weighted room capacity', () => {
  const defaults = capacitySettings({});

  it('still admits two rooms of every circuit offered before weights existed', () => {
    expect(defaults).toMatchObject({ maxRooms: 2, capacity: DEFAULT_CAPACITY });
    for (const a of earlier) for (const b of earlier) expect(admits([a], b, defaults), `${a}+${b}`).toBe(true);
    expect(admits(['coastal-launch', 'coastal-launch'], 'coastal-launch', defaults)).toBe(false);
  });

  it('limits the heavy circuits but never refuses an idle server', () => {
    for (const heavy of ['lax', 'capitan-yosemite', 'snowy-tahoe']) {
      expect(admits([], heavy, defaults)).toBe(true);
      expect(admits([heavy], heavy, defaults), heavy).toBe(false);
      expect(admits(['san-diego-fleet'], heavy, defaults), heavy).toBe(false);
    }
    expect(admits(['coastal-launch'], 'canyon-south-rim', defaults)).toBe(true);
    expect(circuitWeight('not-a-circuit', defaults)).toBe(Math.max(...Object.values(MEASURED_WEIGHTS)));
  });

  it('reads the budget, room count and weight overrides from the environment', () => {
    const tuned = capacitySettings({ DUEL_CAPACITY: '30', DUEL_MAX_ROOMS: '4', DUEL_WEIGHTS: 'lax=5, capitan-yosemite = 6,bad=,x=abc' });
    expect(tuned.capacity).toBe(30);
    expect(tuned.maxRooms).toBe(4);
    expect(circuitWeight('lax', tuned)).toBe(5);
    expect(circuitWeight('capitan-yosemite', tuned)).toBe(6);
    expect(admits(['lax', 'lax', 'capitan-yosemite'], 'lax', tuned)).toBe(true);
    expect(admits(['lax', 'lax', 'lax', 'lax'], 'coastal-launch', tuned)).toBe(false);
    expect(capacitySettings({ DUEL_CAPACITY: '-1', DUEL_MAX_ROOMS: '0' })).toMatchObject({ capacity: DEFAULT_CAPACITY, maxRooms: 2 });
  });

  it('lets an open room switch circuit when the new weight fits without its old one', () => {
    const budget = capacitySettings({ DUEL_CAPACITY: '2' });
    expect(admits(['coastal-launch', 'coastal-launch'], 'golden-gate', budget, 'coastal-launch')).toBe(false);
    expect(admits(['coastal-launch'], 'golden-gate', budget, 'coastal-launch')).toBe(true);
  });
});

describe('seat-weighted capacity (B11)', () => {
  const s = capacitySettings({});
  it('defaults: six seats on Newport and Golden Gate, four on LA Nights; four-seat rooms cost as before', () => {
    expect([s.seatBudget, s.largeRooms]).toEqual([2.6, 1]);
    expect(['coastal-launch', 'golden-gate', 'la-nights', 'lax'].map(c => maxSeatsFor(c, s, 6))).toEqual([6, 6, 4, 4]);
    expect(['coastal-launch', 'golden-gate'].map(c => maxSeatsFor(c, s, 4))).toEqual([4, 4]); // flag unset
    expect(roomWeight({ circuit: 'golden-gate', seats: 2 }, s)).toBe(roomWeight('golden-gate', s));
    expect(roomWeight({ circuit: 'golden-gate', seats: 6 }, s)).toBeCloseTo(2.55);
  });
  it('one large room at a time, within the budget, and the room total still applies', () => {
    const six = { circuit: 'coastal-launch', seats: 6 };
    expect(admits([], { circuit: 'la-nights', seats: 6 }, s)).toBe(false);
    expect(admits([], six, s)).toBe(true);
    expect(admits([six], { circuit: 'golden-gate', seats: 5 }, s)).toBe(false);
    expect(admits([six], { circuit: 'golden-gate', seats: 4 }, s)).toBe(true);
    expect(admits([six], { circuit: 'coastal-launch', seats: 6 }, s, six)).toBe(true); // the large room itself, resized
    expect(admits([six], six, capacitySettings({ DUEL_LARGE_ROOMS: '2' }))).toBe(true);
    expect(admits([], six, capacitySettings({ DUEL_LARGE_ROOMS: '0' }))).toBe(false);
  });
});
