import { describe, expect, it } from 'vitest';
import { WAKE_LOCK_RETRY_MS, installScreenWakeLock, type WakeLockSentinelLike } from '../../src/app/screen-wake-lock';

class FakeSentinel extends EventTarget implements WakeLockSentinelLike {
  released = 0;
  async release() { this.released++; this.dispatchEvent(new Event('release')); }
  revoke() { this.dispatchEvent(new Event('release')); }
}
class FakeDocument extends EventTarget {
  visibilityState: 'visible' | 'hidden' = 'visible';
  setVisibility(state: 'visible' | 'hidden') { this.visibilityState = state; this.dispatchEvent(new Event('visibilitychange')); }
  touch() { this.dispatchEvent(new Event('pointerdown')); }
}
type Outcome = { lock: FakeSentinel } | { error: unknown };

function setup(initial: 'visible' | 'hidden' = 'visible', auto = true) {
  const doc = new FakeDocument(), view = new EventTarget(), calls: Array<(o: Outcome) => void> = [], locks: FakeSentinel[] = [];
  let clock = 0;
  doc.visibilityState = initial;
  const nav = { wakeLock: { request: (type: 'screen') => {
    expect(type).toBe('screen');
    return new Promise<FakeSentinel>((resolve, reject) => {
      const settle = (o: Outcome) => { if ('lock' in o) { locks.push(o.lock); resolve(o.lock); } else reject(o.error); };
      if (auto) settle({ lock: new FakeSentinel() }); else calls.push(settle);
    });
  } } };
  const handle = installScreenWakeLock({ doc, nav, view, now: () => clock });
  return { doc, view, nav, handle, calls, locks, advance: (ms: number) => { clock += ms; } };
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

  it('survives a denied request without retrying in a loop', async () => {
    const { handle, calls, doc, advance } = setup('visible', false);
    calls[0]!({ error: new DOMException('denied', 'NotAllowedError') });
    await flush();
    expect(handle.held).toBe(false);
    expect(calls).toHaveLength(1);
    doc.touch(); doc.touch(); // inside the retry window
    advance(WAKE_LOCK_RETRY_MS - 1);
    doc.touch();
    await flush();
    expect(calls).toHaveLength(1);
    advance(1);
    doc.touch(); doc.touch();
    expect(calls).toHaveLength(2); // one retry, the second touch sees it pending
    calls[1]!({ lock: new FakeSentinel() });
    await flush();
    expect(handle.held).toBe(true);
  });

  it('treats a synchronous throw from request as a denial', async () => {
    const doc = new FakeDocument(), view = new EventTarget();
    let attempts = 0;
    const handle = installScreenWakeLock({ doc, view, nav: { wakeLock: { request: () => { attempts++; throw new TypeError('blocked'); } } } });
    await flush();
    expect(attempts).toBe(1);
    expect(handle.held).toBe(false);
    expect(() => handle.dispose()).not.toThrow();
  });

  it('handles a revoked lock without an immediate retry, then reacquires on return or a later touch', async () => {
    const { handle, locks, doc, advance } = setup();
    await flush();
    locks[0]!.revoke();
    await flush();
    expect(handle.held).toBe(false);
    expect(locks).toHaveLength(1);
    doc.touch(); // revoke happened inside the retry window
    await flush();
    expect(locks).toHaveLength(1);
    advance(WAKE_LOCK_RETRY_MS);
    doc.touch();
    await flush();
    expect(locks).toHaveLength(2);
    expect(handle.held).toBe(true);
    locks[1]!.revoke();
    doc.setVisibility('hidden'); doc.setVisibility('visible'); // a visibility change always retries
    await flush();
    expect(locks).toHaveLength(3);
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
