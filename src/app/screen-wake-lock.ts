/**
 * Keeps the screen awake while RoadsterRace is visible (IOS-03), using the browser's Screen Wake Lock.
 * The lock is requested while the page is visible and released when it is hidden or torn down; the browser
 * releases it on its own when the page is hidden. Everything is best effort: an unsupported browser, a denied
 * or revoked lock changes nothing for play, and manual device locking and background idle behave as normal.
 *
 * Safari (IOS-03.2) grants the lock only within about 5 s of a user activation, then remembers the grant for the
 * life of the page. For touch, lifting the finger activates the page and pressing it does not, so requests follow
 * pointerup, touchend and click. The Settings > Touch test screen shows `report()`.
 */
export interface WakeLockSentinelLike {
  addEventListener(type: 'release', listener: () => void): void;
  removeEventListener(type: 'release', listener: () => void): void;
  release(): Promise<void>;
}
export interface WakeLockNavigator { wakeLock?: { request(type: 'screen'): Promise<WakeLockSentinelLike> }; userActivation?: { readonly isActive: boolean } }
type WakeLockDocument = Pick<Document, 'addEventListener' | 'removeEventListener' | 'visibilityState'>;
type WakeLockWindow = Pick<Window, 'addEventListener' | 'removeEventListener'>;
export type WakeLockState = 'unsupported' | 'idle' | 'requesting' | 'held';
export interface WakeLockEvent { at: number; text: string }
export interface WakeLockReport {
  state: WakeLockState;
  /** Why the last lock was refused, lost or unavailable; empty when nothing has gone wrong. */
  reason: string;
  visibility: string;
  /** Whether the page has a recent user activation; 'unknown' where the browser does not say. */
  activation: 'yes' | 'no' | 'unknown';
  events: readonly WakeLockEvent[];
}
export interface ScreenWakeLock {
  /** True while a lock is held. */
  readonly held: boolean;
  /** Called after each recorded event. */
  onChange: (() => void) | null;
  report(): WakeLockReport;
  dispose(): void;
}
export interface ScreenWakeLockOptions {
  doc?: WakeLockDocument; nav?: WakeLockNavigator; view?: WakeLockWindow; now?: () => number;
  /** Whether the page is a secure context; only explains a missing API. */
  secure?: boolean;
}

/** Waits before the automatic retries after a refused or revoked lock. Then a touch or a return to the page retries. */
export const WAKE_LOCK_RETRY_DELAYS_MS: readonly number[] = [1000, 5000, 15000];
/** At most this many touch-driven requests in one window. */
export const WAKE_LOCK_TAP_LIMIT = { attempts: 3, windowMs: 5000 } as const;
/** A lock held this long was healthy: losing it starts the automatic retries afresh. */
export const WAKE_LOCK_STABLE_MS = 60000;
export const WAKE_LOCK_LOG_SIZE = 20;

const noop = () => {};
const ACTIVATION_EVENTS = ['pointerup', 'touchend', 'click'] as const;
const describe = (error: unknown) => {
  const { name, message } = (error ?? {}) as { name?: unknown; message?: unknown };
  return [name, message].filter(part => typeof part === 'string' && part).join(': ') || 'unknown error';
};

export function installScreenWakeLock(options: ScreenWakeLockOptions = {}): ScreenWakeLock {
  const doc: WakeLockDocument | undefined = options.doc ?? (typeof document === 'undefined' ? undefined : document);
  const nav: WakeLockNavigator | undefined = options.nav ?? (typeof navigator === 'undefined' ? undefined : navigator as WakeLockNavigator);
  const view: WakeLockWindow | undefined = options.view ?? (typeof window === 'undefined' ? undefined : window);
  const now = options.now ?? (() => Date.now());
  const secure = options.secure ?? (typeof isSecureContext === 'undefined' ? true : isSecureContext);
  const api = nav?.wakeLock;
  const events: WakeLockEvent[] = [];
  const activation = () => { const active = nav?.userActivation?.isActive; return active === undefined ? 'unknown' : active ? 'yes' : 'no'; };
  const visibility = () => doc?.visibilityState ?? 'unknown';
  if (!doc || !view || !api || typeof api.request !== 'function') {
    const reason = secure ? 'no Screen Wake Lock in this browser' : 'the page is not on a secure (https) address';
    return { held: false, onChange: null, report: () => ({ state: 'unsupported', reason, visibility: visibility(), activation: activation(), events }), dispose: noop };
  }

  let sentinel: WakeLockSentinelLike | null = null;
  let pending = false;
  let disposed = false;
  let pageHidden = false;
  let reason = '';
  let retries = 0;
  let timer: ReturnType<typeof setTimeout> | undefined;
  let heldSince = 0;
  let tapWaiting = false;
  let taps: number[] = [];
  const abort = new AbortController();

  const record = (text: string) => {
    events.push({ at: now(), text });
    if (events.length > WAKE_LOCK_LOG_SIZE) events.shift();
    handle.onChange?.();
  };
  const wanted = () => !disposed && !pageHidden && doc.visibilityState === 'visible';
  const cancelRetry = () => { clearTimeout(timer); timer = undefined; };
  const scheduleRetry = () => {
    if (!wanted() || timer !== undefined || retries >= WAKE_LOCK_RETRY_DELAYS_MS.length) return;
    timer = setTimeout(() => { timer = undefined; acquire('retry'); }, WAKE_LOCK_RETRY_DELAYS_MS[retries++]);
  };
  const onRelease = () => { // revoked by the browser: on hide it is expected, otherwise retry after a wait
    sentinel = null;
    if (now() - heldSince >= WAKE_LOCK_STABLE_MS) retries = 0;
    reason = 'released by the browser';
    record(reason);
    scheduleRetry();
  };
  const handBack = (lock: WakeLockSentinelLike) => { try { void lock.release().catch(noop); } catch { /* ignore */ } };
  const drop = () => {
    cancelRetry(); tapWaiting = false;
    const current = sentinel;
    if (!current) return;
    sentinel = null;
    try { current.removeEventListener('release', onRelease); } catch { /* ignore */ }
    handBack(current);
    record('released: page hidden');
  };
  const refused = (error: unknown) => {
    pending = false;
    reason = describe(error);
    record(`refused: ${reason}`);
    // A touch that arrived during this request may have activated the page after the browser checked.
    const tapped = tapWaiting;
    tapWaiting = false;
    if (tapped) onTap();
    if (!pending) scheduleRetry();
  };
  function acquire(cause: string) {
    if (!wanted() || sentinel || pending) return;
    cancelRetry();
    pending = true;
    record(`request (${cause}), activation ${activation()}`);
    let request: Promise<WakeLockSentinelLike>;
    try { request = api!.request('screen'); } catch (error) { refused(error); return; }
    Promise.resolve(request).then(lock => {
      pending = false; tapWaiting = false;
      // Hidden or torn down while the request was in flight: hand it straight back.
      if (!wanted()) { handBack(lock); record('granted late, handed back'); return; }
      sentinel = lock; heldSince = now(); reason = '';
      try { lock.addEventListener('release', onRelease); } catch { /* ignore */ }
      record('granted');
    }, refused);
  }
  function onTap() {
    if (!wanted() || sentinel) return;
    if (pending) { tapWaiting = true; return; }
    const time = now();
    taps = taps.filter(at => time - at < WAKE_LOCK_TAP_LIMIT.windowMs);
    if (taps.length >= WAKE_LOCK_TAP_LIMIT.attempts) return;
    taps.push(time);
    acquire('touch');
  }
  const sync = (cause: string) => {
    if (doc.visibilityState !== 'visible') { drop(); return; }
    pageHidden = false; retries = 0;
    acquire(cause);
  };

  const handle: ScreenWakeLock = {
    get held() { return sentinel !== null; },
    onChange: null,
    report: () => ({ state: sentinel ? 'held' : pending ? 'requesting' : 'idle', reason, visibility: visibility(), activation: activation(), events }),
    dispose() { if (disposed) return; disposed = true; abort.abort(); drop(); },
  };
  const { signal } = abort;
  doc.addEventListener('visibilitychange', () => sync('visible'), { signal });
  view.addEventListener('pageshow', () => sync('page shown'), { signal });
  view.addEventListener('pagehide', () => { pageHidden = true; drop(); }, { signal });
  for (const type of ACTIVATION_EVENTS) doc.addEventListener(type, onTap, { signal, capture: true, passive: true });
  sync('start');
  return handle;
}

/** Plain-text lines for the Touch test screen: a summary, then the newest `limit` events, newest last. */
export function wakeLockLines({ state, reason, visibility, activation, events }: WakeLockReport, build: string, limit = WAKE_LOCK_LOG_SIZE): string[] {
  return [`Screen awake: ${state}${reason ? ` (${reason})` : ''}`, `Build ${build}, page ${visibility}, activation ${activation}`,
    ...events.slice(-limit).map(({ at, text }) => `${new Date(at).toTimeString().slice(0, 8)} ${text}`)];
}
