import { beforeEach, describe, expect, it } from 'vitest';

/** B18a follow-up 2: a stale attempt forgets a credential only if it is still the one it tried. */
const store = new Map<string, string>();
Object.assign(globalThis, { localStorage: { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v), removeItem: (k: string) => void store.delete(k) } });
const seat = await import('../../src/duels/seat');
describe('held seat and token storage', () => {
  beforeEach(() => store.clear());
  it('keeps a key or token another tab rotated, and forgets the one that was tried', () => {
    seat.storeHeld('ABCD12', { id: 's1', key: 'new', created: 1 });
    seat.forgetHeld('ABCD12', 'old'); expect(seat.heldSeat('ABCD12')?.key).toBe('new');
    seat.forgetHeld('ABCD12', 'new'); expect(seat.heldSeat('ABCD12')).toBeUndefined();
    seat.storeSeat('ABCD12:t2'); seat.forgetSeat('ABCD12:t1'); expect(seat.savedSeat('ABCD12')).toBe('ABCD12:t2');
    seat.forgetSeat('ABCD12:t2'); expect(seat.savedSeat('ABCD12')).toBeUndefined();
  });
  it('keeps a mic preference only for the same room instance and seat', () => {
    seat.storeHeld('ABCD12', { id: 's1', key: 'old', created: 1 });
    expect(seat.heldSeat('ABCD12')?.micOn).toBeUndefined();
    seat.storeHeldMic('ABCD12', 's1', true);
    seat.storeHeld('ABCD12', { id: 's1', key: 'new', created: 1 });
    expect(seat.heldSeat('ABCD12')).toMatchObject({ key: 'new', micOn: true });
    seat.storeHeldMic('ABCD12', 's1', false);
    expect(seat.heldSeat('ABCD12')?.micOn).toBeUndefined();
    seat.storeHeldMic('ABCD12', 's1', true);
    seat.storeHeld('ABCD12', { id: 's1', key: 'newer', created: 2 });
    expect(seat.heldSeat('ABCD12')?.micOn).toBeUndefined();
    seat.storeHeldMic('ABCD12', 's1', true);
    seat.storeHeld('ABCD12', { id: 's2', key: 'other', created: 2 });
    seat.storeHeldMic('ABCD12', 's1', true);
    expect(seat.heldSeat('ABCD12')?.micOn).toBeUndefined();
  });
});
