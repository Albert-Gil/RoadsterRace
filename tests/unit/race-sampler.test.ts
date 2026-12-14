import { afterEach, describe, expect, it, vi } from 'vitest';
import { MAX_RACING_SAMPLES, RaceSampler, frameKindFor, percentile, type SampleEnd } from '../../src/presentation/race-sampler';

const end: SampleEnd = { sessionStartLevel: 'medium', level: 'medium', changesDuring: [], stepDownPending: false, scale: 1.5, renderWidth: 585, renderHeight: 270, cssWidth: 390, cssHeight: 180, devicePixelRatio: 3 };
const sampler = (lateStart = false) => new RaceSampler('medium', [], lateStart, '390x180');
/** Draws frames at the given times (ms), each in the given app phase. */
function draw(s: RaceSampler, frames: [number, string][]) { for (const [t, phase] of frames) s.frame(t, frameKindFor(phase)); }

describe('race rendering sample (B28b)', () => {
  it('keeps slow foreground frames in the race percentiles', () => {
    // 80 frames at 16 ms and 20 at 300 ms: filtering out > 250 ms used to report 16 ms; the real p95 is 300 ms.
    const s = sampler();
    for (let i = 0; i < 80; i++) s.record(16, 'racing');
    for (let i = 0; i < 20; i++) s.record(300, 'racing');
    expect(s.summary(end)).toMatchObject({ frames: 100, totalFrames: 100, frameP50Ms: 16, frameP95Ms: 300, slowFrames: 20, truncated: false });
    expect(percentile([1, 2, 3, 4], 0.5)).toBe(2); expect(percentile([], 0.95)).toBeNull();
  });
  it('charges each interval to the phase of the frame that began it', () => {
    // A 900 ms racing stall that makes the app pause itself stays a racing frame; the wait after the last countdown
    // frame stays countdown; frozen coaching frames are not racing.
    const s = sampler();
    draw(s, [[0, 'countdown'], [16, 'countdown'], [50, 'racing'], [66, 'racing'], [966, 'paused'], [982, 'paused'], [1000, 'racing'], [1016, 'coaching'], [1516, 'coaching'], [1532, 'racing'], [1548, 'racing']]);
    const r = s.summary(end);
    expect(r).toMatchObject({ countdownFrames: 2, totalFrames: 4, slowFrames: 1, otherFrames: 4, frameP95Ms: 900, lateVisible: false });
    expect(frameKindFor('coaching')).toBe('other'); expect(frameKindFor('racing')).toBe('racing');
  });
  it('counts time behind a full-screen panel, restarts the clock after it, and flags a first frame shown after the start', () => {
    // An online guest whose circuit is still loading: the countdown and the first seconds of racing are covered.
    const s = sampler();
    s.covered(0); s.covered(1000); s.covered(7000);
    draw(s, [[7016, 'racing'], [7032, 'racing'], [7048, 'racing']]);
    const r = s.summary(end);
    expect(r).toMatchObject({ coveredFrames: 3, coveredMs: 7016, lateVisible: true, lateStart: false, totalFrames: 2, frameP95Ms: 16 });
    // A panel in the middle of a race: the gap across it is covered time, not a frame.
    const m = sampler(); draw(m, [[0, 'racing'], [16, 'racing']]); m.covered(30); m.covered(2030); draw(m, [[2046, 'racing'], [2062, 'racing']]);
    expect(m.summary(end)).toMatchObject({ totalFrames: 2, frameP95Ms: 16, coveredMs: 2030 });
    // B28c: backgrounded during the covered stretch: panel time stops at the last skipped callback, one hidden interval.
    const b = sampler(); draw(b, [[0, 'racing'], [16, 'racing']]); b.covered(30); b.covered(500);
    b.frame(60_500, 'racing', { hidden: true }); b.frame(60_516, 'racing');
    expect(b.summary(end)).toMatchObject({ totalFrames: 2, frameP95Ms: 16, coveredMs: 484, hiddenIntervals: 1 }); // 16 → 500 ms of panel time
    // The review's case: skipped callbacks at 100 and 116 ms, then a frame at 1,116 ms: 1,016 ms covered, no frame.
    const c = sampler(); c.covered(100); c.covered(116); draw(c, [[1116, 'racing']]);
    expect(c.summary(end)).toMatchObject({ coveredMs: 1016, totalFrames: 0 });
  });
  it('loading follows the state when an interval began, or a rebuild during it', () => {
    // Data loading at 16 ms marks 16→40 as loading; loading that starts at 56 ms leaves 40→56 a racing frame.
    const s = sampler();
    s.frame(0, 'racing'); s.frame(16, 'racing', { loading: true }); s.frame(40, 'racing'); s.frame(56, 'racing', { loading: true }); s.frame(72, 'racing');
    // A rebuild during 72→900 marks it loading.
    s.markLoading(); s.frame(900, 'racing'); s.frame(916, 'racing');
    expect(s.summary(end)).toMatchObject({ loadingIntervals: 3, totalFrames: 3, frameP95Ms: 16, slowFrames: 0 });
  });
  it('counts background and loading intervals separately, outside the percentiles', () => {
    const s = new RaceSampler('low', [{ from: 'medium', to: 'low', phase: 'drawing' }], true, '390x180');
    s.frame(0, 'racing'); s.frame(20, 'racing'); s.frame(5020, 'racing', { hidden: true, loading: true }); s.frame(5920, 'racing');
    s.record(0, 'racing'); s.record(-3, 'racing');
    s.viewport('844x390');
    expect(s.summary(end)).toMatchObject({ totalFrames: 1, frameP95Ms: 20, hiddenIntervals: 1, loadingIntervals: 1, lateStart: true, resized: true,
      levelAtStart: 'low', changesBefore: [{ from: 'medium', to: 'low', phase: 'drawing' }] });
  });
  it('a truncated sample keeps the slow count and its denominator over the same frames', () => {
    // A fast prefix and a slow tail: percentiles describe the kept prefix; the slow share covers every frame.
    const s = sampler();
    for (let i = 0; i < MAX_RACING_SAMPLES; i++) s.record(8, 'racing');
    for (let i = 0; i < 2000; i++) s.record(300, 'racing');
    expect(s.summary(end)).toMatchObject({ frames: MAX_RACING_SAMPLES, totalFrames: MAX_RACING_SAMPLES + 2000, slowFrames: 2000, truncated: true, frameP95Ms: 8 });
  });
});

describe('Auto tier history and pending step (B28b)', () => {
  afterEach(() => { vi.unstubAllGlobals(); vi.resetModules(); });
  async function phoneGraphics() {
    vi.resetModules();
    // A phone (short side under 600 CSS px) starts on Medium.
    vi.stubGlobal('navigator', { webdriver: false, hardwareConcurrency: 6, userAgent: 'iPhone', maxTouchPoints: 5 });
    vi.stubGlobal('window', { devicePixelRatio: 3 });
    vi.stubGlobal('matchMedia', () => ({ matches: true }));
    vi.stubGlobal('screen', { width: 390, height: 844 });
    return import('../../src/presentation/graphics');
  }
  it('records the first tier and each applied step down with its phase, and nothing below Low', async () => {
    const g = await phoneGraphics();
    expect(g.automaticStartLevel()).toBeNull();
    expect(g.automaticGraphicsLevel('Apple GPU')).toBe('medium');
    expect(g.lowerAutomaticLevel('drawing')).toBe('low');
    expect(g.lowerAutomaticLevel('results')).toBe('low');
    expect(g.automaticStartLevel()).toBe('medium');
    expect(g.automaticTierChanges()).toEqual([{ from: 'medium', to: 'low', phase: 'drawing' }]);
    expect(g.canLowerAutomatic('low')).toBe(false); expect(g.canLowerAutomatic('medium')).toBe(true);
    // At Low a slow window raises no request.
    g.requestAutomaticStepDown(); expect(g.automaticStepDownPending()).toBe(false);
  });
  it('a step queued under Auto never lowers a fixed Medium chosen before it was applied', async () => {
    // The review's sequence: Auto Medium asks to step down; Results/Home are covered, so nothing applies; the player
    // picks fixed Medium; the next drawn frame (drawing) must stay Medium.
    const g = await phoneGraphics();
    expect(g.automaticGraphicsLevel('Apple GPU')).toBe('medium');
    g.requestAutomaticStepDown(); expect(g.automaticStepDownPending()).toBe(true);
    g.selectGraphicsChoice('medium');
    expect(g.automaticStepDownPending()).toBe(false);
    expect(g.applyAutomaticStepDown('medium', 'drawing')).toBeNull();
    expect(g.automaticTierChanges()).toEqual([]);
    // Even a request raised while fixed is never applied to a fixed scene.
    g.requestAutomaticStepDown(); expect(g.applyAutomaticStepDown('medium', 'drawing')).toBeNull();
    // Back on Auto, a pending step applies once and is recorded.
    g.selectGraphicsChoice('auto'); g.requestAutomaticStepDown();
    expect(g.applyAutomaticStepDown('auto', 'drawing')).toBe('low');
    expect(g.applyAutomaticStepDown('auto', 'drawing')).toBeNull();
    expect(g.automaticTierChanges()).toEqual([{ from: 'medium', to: 'low', phase: 'drawing' }]);
  });
});
