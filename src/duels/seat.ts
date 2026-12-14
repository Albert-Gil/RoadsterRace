import type { Room } from '@colyseus/sdk';

const seatStorageKey = 'roadster-duel-seat-v1';
/** Development and test builds only: `?duelServer=` points a client at another room server (the latency proxy in tests/duels). */
const testEndpoint = import.meta.env.DEV && typeof location !== 'undefined' ? new URLSearchParams(location.search).get('duelServer') : null;
export const duelEndpoint = testEndpoint || import.meta.env.VITE_DUEL_SERVER ||
  (import.meta.env.DEV && typeof location !== 'undefined' ? location.protocol + '//' + location.hostname + ':2567' : '');

let lastWake = -Infinity;
/**
 * Opening the Multiplayer menu starts waking a sleeping room server (Render Free sleeps after 15 min idle), so
 * it is closer to ready when Private Race is chosen. Fire-and-forget, at most once a minute; no credentials.
 */
export function wakeDuelServer(now = Date.now()) {
  if (!duelEndpoint || now - lastWake < 60_000) return;
  lastWake = now;
  void fetch(new URL('/health', duelEndpoint), { cache: 'no-store', credentials: 'omit' }).catch(() => {});
}

/** The 30 s reconnection token, kept on the device (B18a: survives closing the app, not only a reload). */
export function storeSeat(token: string | null) {
  try {
    if (token) localStorage.setItem(seatStorageKey, token);
    else localStorage.removeItem(seatStorageKey);
  } catch { /* Play still works without device storage. */ }
}

/** Forgets the reconnection token only if it is still `token` (another tab may have stored a newer one; review 2). */
export function forgetSeat(token: string) {
  try { if (localStorage.getItem(seatStorageKey) === token) localStorage.removeItem(seatStorageKey); } catch { /* no device storage */ }
}

export function savedSeat(code: string) {
  try {
    const token = localStorage.getItem(seatStorageKey);
    return token?.startsWith(code + ':') ? token : undefined;
  } catch { return undefined; }
}

const heldKey = 'roadster-duel-held-v1', HELD_MS = 24 * 3600_000;
/** B18a (plan §7.1): a seat this device holds in a room — its seat id and key, issued by the server only to this device. */
export interface HeldSeat { code: string; id: string; key: string; created: number; at: number; micOn?: true }
function heldSeats(now = Date.now()): HeldSeat[] {
  try {
    const list = JSON.parse(localStorage.getItem(heldKey) ?? '[]') as HeldSeat[];
    return Array.isArray(list) ? list.filter(h => h && typeof h.key === 'string' && typeof h.code === 'string' && now - h.at < HELD_MS) : [];
  } catch { return []; }
}
/** Stores (or, with null, forgets) the seat held in room `code`; keeps the three most recent rooms. */
export function storeHeld(code: string, seat: Omit<HeldSeat, 'code' | 'at' | 'micOn'> | null, now = Date.now()) {
  const seats = heldSeats(now);
  const previous = seat && seats.find(h => h.code === code && h.id === seat.id && h.created === seat.created);
  const rest = seats.filter(h => h.code !== code);
  const micOn = previous?.micOn === true ? true : undefined;
  try { localStorage.setItem(heldKey, JSON.stringify(seat ? [{ ...seat, code, at: now, micOn }, ...rest].slice(0, 3) : rest)); } catch { /* no device storage */ }
}

/** Retain the mic choice only for the current verified seat, across a rotated reconnect key. */
export function storeHeldMic(code: string, id: string, enabled: boolean) {
  const seats = heldSeats();
  const seat = seats.find(h => h.code === code && h.id === id);
  if (!seat) return;
  seat.micOn = enabled ? true : undefined;
  try { localStorage.setItem(heldKey, JSON.stringify(seats)); } catch { /* no device storage */ }
}
/** Forgets the held seat of `code` only if its key is still `key` (a winning tab's rotated key survives; review 2). */
export function forgetHeld(code: string, key: string, now = Date.now()) {
  if (heldSeats(now).find(h => h.code === code)?.key === key) storeHeld(code, null, now);
}
export const heldSeat = (code: string, now = Date.now()) => heldSeats(now).find(h => h.code === code);
/** The most recent held seat, for the Rejoin your race card. */
export const latestHeldSeat = (now = Date.now()) => heldSeats(now)[0];

/** An invited tab has 30 seconds to reclaim its seat, including cold GPU startup. */
export async function reclaimBeforeGraphics(code: string): Promise<Room | undefined> {
  const token = savedSeat(code);
  if (!token || !duelEndpoint) return;
  try {
    const { Client } = await import('@colyseus/sdk');
    const room = await new Client(duelEndpoint).reconnect(token);
    storeSeat(room.reconnectionToken);
    return room;
  } catch {
    // The normal connection screen can retry and report a network or expiry error.
    return undefined;
  }
}
