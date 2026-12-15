import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { WAKE_LOCK_LOG_SIZE, WAKE_LOCK_STABLE_MS, WAKE_LOCK_TAP_LIMIT, installScreenWakeLock, wakeLockLines, type WakeLockSentinelLike } from '../../src/app/screen-wake-lock';

class FakeSentinel extends EventTarget implements WakeLockSentinelLike {
  released = 0;
  async release() { this.released++; this.dispatchEvent(new Event('release')); }
  revoke() { this.dispatchEvent(new Event('release')); }
}
class FakeDocument extends EventTarget {
  visibilityState: 'visible' | 'hidden' = 'visible';
  setVisibility(state: 'visible' | 'hidden') { this.visibilityState = state; this.dispatchEvent(new Event('visibilitychange')); }
  press() { this.dispatchEvent(new Event('pointerdown')); }
  /** A finger lifting: the browser fires all three. */
  touch() { for (const type of ['pointerup', 'touchend', 'click']) this.dispatchEvent(new Event(type)); }
}
type Outcome = { lock: FakeSentinel } | { error: unknown };

function setup(initial: 'visible' | 'hidden' = 'visible', auto = true) {
  const doc = new FakeDocument(), view = new EventTarget(), calls: Array<(o: Outcome) => void> = [], locks: FakeSentinel[] = [];
  doc.visibilityState = initial;
  const nav = { wakeLock: { request: (type: 'screen') => {
    expect(type).toBe('screen');
    return new Promise<FakeSentinel>((resolve, reject) => {
      const settle = (o: Outcome) => { if ('lock' in o) { locks.push(o.lock); resolve(o.lock); } else reject(o.error); };
      if (auto) settle({ lock: new FakeSentinel() }); else calls.push(settle);
    });
  } } };
  const handle = installScreenWakeLock({ doc, nav, view });
  return { doc, view, nav, handle, calls, locks };
}
const flush = () => new Promise<void>(resolve => setTimeout(resolve, 0));

describe('screen wake lock', () => {
  it('requests a lock at start while visible and holds exactly one', async () => {
    const { handle, locks, doc } = setup();
    await flush();
    expect(handle.held).toBe(true);
    expect(locks).toHaveLength(1);
    doc.touch(); doc.touch(); doc.setVisibility('visible');
    await flush();
    expect(locks).toHaveLength(1);
  });

  it('does not request while hidden, then acquires when the page becomes visible', async () => {
    const { handle, locks, doc } = setup('hidden');
    await flush();
    expect(locks).toHaveLength(0);
    doc.setVisibility('visible');
    await flush();
    expect(handle.held).toBe(true);
    expect(locks).toHaveLength(1);
  });

  it('releases on hide and reacquires a fresh lock on return', async () => {
    const { handle, locks, doc } = setup();
    await flush();
    const first = locks[0]!;
    doc.setVisibility('hidden');
    await flush();
    expect(first.released).toBe(1);
    expect(handle.held).toBe(false);
    doc.setVisibility('visible');
    await flush();
    expect(locks).toHaveLength(2);
    expect(locks[1]).not.toBe(first);
    expect(handle.held).toBe(true);
  });

  it('releases on pagehide and reacquires on pageshow', async () => {
    const { handle, locks, view } = setup();
    await flush();
    view.dispatchEvent(new Event('pagehide'));
    expect(handle.held).toBe(false);
    expect(locks[0]!.released).toBe(1);
    view.dispatchEvent(new Event('pageshow'));
    await flush();
    expect(handle.held).toBe(true);
    expect(locks).toHaveLength(2);
  });

  it('hands back a lock that resolves after the page was hidden', async () => {
    const { handle, calls, doc } = setup('visible', false);
    expect(calls).toHaveLength(1);
    doc.setVisibility('hidden');
    const late = new FakeSentinel();
    calls[0]!({ lock: late });
    await flush();
    expect(late.released).toBe(1);
    expect(handle.held).toBe(false);
  });

  it('keeps one request in flight across hide and show and keeps its lock', async () => {
    const { handle, calls, doc } = setup('visible', false);
    doc.setVisibility('hidden');
    doc.setVisibility('visible');
    expect(calls).toHaveLength(1);
    const lock = new FakeSentinel();
    calls[0]!({ lock });
    await flush();
    expect(lock.released).toBe(0);
    expect(handle.held).toBe(true);
  });

  it('hands back a lock that resolves after dispose', async () => {
    const { handle, calls } = setup('visible', false);
    handle.dispose();
    const late = new FakeSentinel();
    calls[0]!({ lock: late });
    await flush();
    expect(late.released).toBe(1);
    expect(handle.held).toBe(false);
  });

  it('dispose releases the lock, removes listeners and is idempotent', async () => {
    const { handle, locks, doc, view } = setup();
    await flush();
    handle.dispose(); handle.dispose();
    await flush();
    expect(locks[0]!.released).toBe(1);
    doc.setVisibility('hidden'); doc.setVisibility('visible'); doc.touch(); view.dispatchEvent(new Event('pageshow'));
    await flush();
    expect(locks).toHaveLength(1);
    expect(handle.held).toBe(false);
  });

  it('does nothing when the Screen Wake Lock API is missing', () => {
    const doc = new FakeDocument(), view = new EventTarget();
    for (const nav of [{}, { wakeLock: undefined }, { wakeLock: {} as never }]) {
      const handle = installScreenWakeLock({ doc, nav, view });
      expect(handle.held).toBe(false);
      doc.setVisibility('hidden'); doc.setVisibility('visible');
      expect(() => handle.dispose()).not.toThrow();
    }
  });

  it('treats a synchronous throw from request as a denial', async () => {
    const doc = new FakeDocument(), view = new EventTarget();
    let attempts = 0;
    const handle = installScreenWakeLock({ doc, view, nav: { wakeLock: { request: () => { attempts++; throw new TypeError('blocked'); } } } });
    await flush();
    expect(attempts).toBe(1);
    expect(handle.held).toBe(false);
    expect(handle.report().reason).toBe('TypeError: blocked');
    expect(() => handle.dispose()).not.toThrow();
  });

  it('does not release a stale handle twice after the browser revoked it on hide', async () => {
    const { handle, locks, doc } = setup();
    await flush();
    locks[0]!.revoke(); // the browser releases the lock when the page hides
    doc.setVisibility('hidden');
    await flush();
    expect(locks[0]!.released).toBe(0);
    expect(handle.held).toBe(false);
  });

  it('swallows a rejected release', async () => {
    const doc = new FakeDocument(), view = new EventTarget(), unhandled: unknown[] = [];
    const record = (reason: unknown) => unhandled.push(reason);
    process.on('unhandledRejection', record);
    const sentinel = Object.assign(new EventTarget(), { release: () => Promise.reject(new Error('already released')) });
    const handle = installScreenWakeLock({ doc, view, nav: { wakeLock: { request: async () => sentinel } } });
    await flush();
    doc.setVisibility('hidden');
    handle.dispose();
    await flush(); await flush();
    process.off('unhandledRejection', record);
    expect(unhandled).toEqual([]);
  });
});

/** Safari: refused unless activated within 5 s, then remembered for the page. Only lifting a finger activates. */
function safari() {
  const doc = new FakeDocument(), view = new EventTarget(), locks: FakeSentinel[] = [];
  let activatedAt = -Infinity, authorized = false, requests = 0, inFlight = 0, mostInFlight = 0;
  for (const type of ['touchend', 'click']) doc.addEventListener(type, () => { activatedAt = Date.now(); }, true);
  const userActivation = { get isActive() { return Date.now() - activatedAt < 5000; } };
  const nav = { userActivation, wakeLock: { request: async () => {
    requests++; mostInFlight = Math.max(mostInFlight, ++inFlight);
    const active = userActivation.isActive;
    await new Promise(resolve => setTimeout(resolve, 20));
    inFlight--;
    if (!active && !authorized) throw new DOMException('Permission was denied', 'NotAllowedError');
    authorized = true;
    const lock = new FakeSentinel(); locks.push(lock); return lock;
  } } };
  const handle = installScreenWakeLock({ doc, view, nav });
  return { doc, view, handle, locks, requests: () => requests, mostInFlight: () => mostInFlight };
}

describe('screen wake lock activation and retry (IOS-03.2)', () => {
  beforeEach(() => { vi.useFakeTimers(); });
  afterEach(() => { vi.useRealTimers(); });
  const wait = (ms: number) => vi.advanceTimersByTimeAsync(ms);

  it('acquires on the first tap, even within 5 s of the refused request at load', async () => {
    const { handle, doc, locks, mostInFlight } = safari();
    await wait(500);
    expect(handle.held).toBe(false);
    expect(handle.report().reason).toBe('NotAllowedError: Permission was denied');
    doc.press(); doc.touch();
    await wait(100);
    expect(handle.held).toBe(true);
    expect(locks).toHaveLength(1);
    expect(mostInFlight()).toBe(1);
    expect(handle.report().reason).toBe('');
  });

  it('a tap during a request that is then refused is not lost', async () => {
    const { handle, doc, requests } = safari(); // the load request is still in flight
    doc.touch();
    await wait(100);
    expect(requests()).toBe(2);
    expect(handle.held).toBe(true);
  });

  it('pressing a finger alone sends no request', async () => {
    const { doc, requests } = safari();
    await wait(500);
    doc.press();
    expect(requests()).toBe(1);
  });

  it('reacquires on return without another tap once authorized', async () => {
    const { handle, doc, locks } = safari();
    doc.touch(); await wait(100);
    doc.setVisibility('hidden'); await wait(60000);
    expect(handle.held).toBe(false);
    doc.setVisibility('visible'); await wait(100);
    expect(handle.held).toBe(true);
    expect(locks).toHaveLength(2);
  });

  it('retries a refusal three times, then waits for a tap', async () => {
    const { handle, doc, requests } = safari();
    await wait(10 * 60000);
    expect(requests()).toBe(4);
    doc.touch(); await wait(100);
    expect(handle.held).toBe(true);
  });

  it('sends no request while hidden', async () => {
    const { doc, requests } = safari();
    await wait(100); // refused, a retry is waiting
    doc.setVisibility('hidden'); doc.touch();
    await wait(10 * 60000);
    expect(requests()).toBe(1);
  });

  it('limits tap requests while the browser keeps refusing', async () => {
    const { doc, calls } = setup('visible', false);
    const refuse = async () => { calls.at(-1)!({ error: new DOMException('', 'NotAllowedError') }); await wait(0); };
    await refuse();
    for (let i = 0; i < 10; i++) { doc.dispatchEvent(new Event('click')); await refuse(); }
    expect(calls).toHaveLength(1 + WAKE_LOCK_TAP_LIMIT.attempts);
  });

  it('reacquires a revoked lock after a wait, without looping when it is revoked every time', async () => {
    const { handle, locks } = setup();
    await wait(0);
    locks[0]!.revoke();
    expect(handle.held).toBe(false);
    expect(handle.report().reason).toBe('released by the browser');
    await wait(999); expect(locks).toHaveLength(1);
    await wait(1); expect(handle.held).toBe(true);
    for (let i = 0; i < 10; i++) { if (handle.held) locks.at(-1)!.revoke(); await wait(20000); }
    expect(locks).toHaveLength(4);
  });

  it('a lock held for a minute starts the retries afresh when it is revoked', async () => {
    const { handle, locks } = setup();
    await wait(0);
    for (let i = 0; i < 6; i++) { await wait(WAKE_LOCK_STABLE_MS); locks.at(-1)!.revoke(); await wait(1000); expect(handle.held).toBe(true); }
  });

  it('hands back a lock that arrives after pagehide, and dispose cancels a waiting retry', async () => {
    const late = setup('visible', false), lock = new FakeSentinel();
    late.view.dispatchEvent(new Event('pagehide'));
    late.calls[0]!({ lock }); await wait(0);
    expect(lock.released).toBe(1);
    const { handle, requests } = safari();
    await wait(100); handle.dispose(); await wait(60000);
    expect(requests()).toBe(1);
  });

  it('reports a bounded log and why the API is missing', async () => {
    const { handle, doc } = safari();
    let changes = 0; handle.onChange = () => { changes++; };
    for (let i = 0; i < 30; i++) { doc.touch(); await wait(50); doc.setVisibility('hidden'); doc.setVisibility('visible'); await wait(50); }
    expect(changes).toBeGreaterThan(WAKE_LOCK_LOG_SIZE);
    expect(handle.report().events).toHaveLength(WAKE_LOCK_LOG_SIZE);
    const lines = wakeLockLines(handle.report(), 'abc1234', 4);
    expect(lines).toHaveLength(6);
    expect(lines[0]).toBe('Screen awake: held');
    expect(lines[1]).toBe('Build abc1234, page visible, activation yes');
    expect(lines[5]).toMatch(/^\d\d:\d\d:\d\d granted$/);
    const missing = (secure: boolean) => installScreenWakeLock({ doc, view: new EventTarget(), nav: {}, secure }).report();
    expect(missing(true)).toMatchObject({ state: 'unsupported', reason: 'no Screen Wake Lock in this browser' });
    expect(missing(false).reason).toContain('secure');
  });
});
