import { afterEach, describe, expect, it, vi } from 'vitest';
import { MAX_RACING_SAMPLES, RaceSampler, percentile } from '../../src/presentation/race-sampler';

const end = { sessionStartLevel: 'medium' as const, level: 'medium' as const, changesDuring: [], stepDownPending: false, scale: 1.5, renderWidth: 585, renderHeight: 270, cssWidth: 390, cssHeight: 180, devicePixelRatio: 3 };

describe('race rendering sample (B28b)', () => {
  it('keeps slow foreground frames in the race percentiles', () => {
    // The review's case: 80 frames at 16 ms and 20 at 300 ms. Filtering out > 250 ms reported 16 ms; the real p95 is 300 ms.
    const s = new RaceSampler('medium', [], false, '390x180');
    for (let i = 0; i < 80; i++) s.interval(16, 'racing');
    for (let i = 0; i < 20; i++) s.interval(300, 'racing');
    const r = s.summary(end);
    expect(r).toMatchObject({ frames: 100, frameP50Ms: 16, frameP95Ms: 300, slowFrames: 20, truncated: false });
    expect(percentile([1, 2, 3, 4], 0.5)).toBe(2); expect(percentile([], 0.95)).toBeNull();
  });
  it('counts countdown, pauses, background, loading and covered frames separately, outside the percentiles', () => {
    const s = new RaceSampler('low', [{ from: 'medium', to: 'low', phase: 'drawing' }], true, '390x180');
    s.interval(20, 'racing'); s.interval(5000, 'hidden'); s.interval(900, 'loading'); s.interval(33, 'countdown'); s.interval(16, 'other'); s.covered(); s.covered();
    s.interval(0, 'racing'); s.interval(-3, 'racing');
    s.viewport('844x390');
    const r = s.summary(end);
    expect(r).toMatchObject({ frames: 1, frameP95Ms: 20, slowFrames: 0, hiddenIntervals: 1, loadingIntervals: 1, countdownFrames: 1, otherFrames: 1, coveredFrames: 2,
      lateStart: true, resized: true, levelAtStart: 'low', changesBefore: [{ from: 'medium', to: 'low', phase: 'drawing' }] });
  });
  it('marks a sample that stopped retaining frames', () => {
    const s = new RaceSampler('medium', [], false, 'a');
    for (let i = 0; i < MAX_RACING_SAMPLES + 5; i++) s.interval(16, 'racing');
    expect(s.summary(end)).toMatchObject({ frames: MAX_RACING_SAMPLES, truncated: true });
  });
});

describe('Auto tier history (B28b)', () => {
  afterEach(() => { vi.unstubAllGlobals(); vi.resetModules(); });
  it('records the first tier and each applied step down with its phase, and nothing below Low', async () => {
    vi.resetModules();
    // A phone (short side under 600 CSS px) starts on Medium.
    vi.stubGlobal('navigator', { webdriver: false, hardwareConcurrency: 6, userAgent: 'iPhone', maxTouchPoints: 5 });
    vi.stubGlobal('window', { devicePixelRatio: 3 });
    vi.stubGlobal('matchMedia', () => ({ matches: true }));
    vi.stubGlobal('screen', { width: 390, height: 844 });
    const g = await import('../../src/presentation/graphics');
    expect(g.automaticStartLevel()).toBeNull();
    expect(g.automaticGraphicsLevel('Apple GPU')).toBe('medium');
    expect(g.lowerAutomaticLevel('drawing')).toBe('low');
    expect(g.lowerAutomaticLevel('results')).toBe('low');
    expect(g.automaticStartLevel()).toBe('medium');
    expect(g.automaticTierChanges()).toEqual([{ from: 'medium', to: 'low', phase: 'drawing' }]);
    expect(g.canLowerAutomatic('low')).toBe(false); expect(g.canLowerAutomatic('medium')).toBe(true);
  });
});
