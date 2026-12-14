/**
 * Keeps the screen awake while RoadsterRace is visible (IOS-03), using the browser's Screen Wake Lock.
 * The lock is requested while the page is visible and released when it is hidden or torn down; the browser
 * releases it on its own when the page is hidden. Everything is best effort: an unsupported browser, a denied
 * or revoked lock changes nothing for play, and manual device locking and background idle behave as normal.
 */
export interface WakeLockSentinelLike {
  addEventListener(type: 'release', listener: () => void): void;
  removeEventListener(type: 'release', listener: () => void): void;
  release(): Promise<void>;
}
export interface WakeLockNavigator { wakeLock?: { request(type: 'screen'): Promise<WakeLockSentinelLike> } }
type WakeLockDocument = Pick<Document, 'addEventListener' | 'removeEventListener' | 'visibilityState'>;
type WakeLockWindow = Pick<Window, 'addEventListener' | 'removeEventListener'>;
export interface ScreenWakeLock {
  /** True while a lock is held. */
  readonly held: boolean;
  dispose(): void;
}
export interface ScreenWakeLockOptions { doc?: WakeLockDocument; nav?: WakeLockNavigator; view?: WakeLockWindow; now?: () => number }

/** A request that failed, or a lock the browser revoked, is not retried sooner than this on a touch. */
export const WAKE_LOCK_RETRY_MS = 5000;

const noop = () => {};

export function installScreenWakeLock(options: ScreenWakeLockOptions = {}): ScreenWakeLock {
  const doc: WakeLockDocument | undefined = options.doc ?? (typeof document === 'undefined' ? undefined : document);
  const nav: WakeLockNavigator | undefined = options.nav ?? (typeof navigator === 'undefined' ? undefined : navigator as WakeLockNavigator);
  const view: WakeLockWindow | undefined = options.view ?? (typeof window === 'undefined' ? undefined : window);
  const now = options.now ?? (() => Date.now());
  const api = nav?.wakeLock;
  if (!doc || !view || !api || typeof api.request !== 'function') return { held: false, dispose: noop };

  let sentinel: WakeLockSentinelLike | null = null;
  let pending = false;
  let disposed = false;
  let lastAttempt = -Infinity;
  const abort = new AbortController();

  const wanted = () => !disposed && doc.visibilityState === 'visible';
  const onRelease = () => { sentinel = null; }; // revoked by the browser: wait for the next visibility change or touch
  const drop = () => {
    const current = sentinel;
    if (!current) return;
    sentinel = null;
    try { current.removeEventListener('release', onRelease); } catch { /* ignore */ }
    try { void current.release().catch(noop); } catch { /* ignore */ }
  };
  function acquire() {
    if (!wanted() || sentinel || pending) return;
    pending = true;
    lastAttempt = now();
    let request: Promise<WakeLockSentinelLike>;
    try { request = api!.request('screen'); } catch { pending = false; return; }
    Promise.resolve(request).then(lock => {
      pending = false;
      // Hidden or torn down while the request was in flight (or a second lock somehow arrived): hand it straight back.
      if (!lock) return;
      if (!wanted() || sentinel) { try { void lock.release().catch(noop); } catch { /* ignore */ } return; }
      sentinel = lock;
      try { lock.addEventListener('release', onRelease); } catch { /* ignore */ }
    }, () => { pending = false; }); // denied (low battery, policy, no gesture): no loop, the next event may try again
  }
  const sync = () => { if (wanted()) acquire(); else drop(); };
  const retryOnTouch = () => { if (!sentinel && !pending && now() - lastAttempt >= WAKE_LOCK_RETRY_MS) acquire(); };

  const { signal } = abort;
  doc.addEventListener('visibilitychange', sync, { signal });
  view.addEventListener('pageshow', sync, { signal });
  view.addEventListener('pagehide', drop, { signal });
  // Some browsers only grant the lock after user activation; a touch retries, at a bounded rate.
  doc.addEventListener('pointerdown', retryOnTouch, { signal, capture: true, passive: true });
  sync();

  return {
    get held() { return sentinel !== null; },
    dispose() { if (disposed) return; disposed = true; abort.abort(); drop(); },
  };
}
