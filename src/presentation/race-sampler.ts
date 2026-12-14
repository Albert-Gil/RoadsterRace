import type { GraphicsLevel } from './themes';

/**
 * One race's rendering, for comparing online and local play on a device (plan §6.2, B28b; reviews
 * `docs/reviews/2026-11-29-codex-b27-follow-up-b28b.md`, `docs/reviews/2026-11-29-codex-b28b-diagnostics-fixes.md`).
 * Pure: the scene reports each drawn frame (with the app phase it was drawn in) and each skipped, covered callback.
 *
 * An interval runs from one drawn frame to the next and belongs to the phase of the frame that **started** it, so a
 * stall that makes the app pause itself still counts as racing, and the last countdown frame's wait stays countdown.
 * Interval kinds:
 * - `racing`: drawn while the race runs. Every one counts, however slow (no 250 ms filter).
 * - `countdown` and `other` (paused, coaching, results): counted, never in the percentiles.
 * - `hidden`: spans a visibility change (app or tab in the background, phone locked).
 * - `loading`: the scene still had data loading when the interval began, or rebuilt after a tier change during it
 *   (the state is kept from the interval's start, review `2026-11-29-codex-b28b-boundaries-b05-profile.md` finding 4).
 * - covered callbacks (a full-screen panel hides the race, nothing is drawn) are counted with the time from the last
 *   callback before the first skip (drawn or skipped) to the next drawn frame: an estimate bounded by adjacent render
 *   callbacks, not panel events. The interval clock restarts at that frame. If the app was also backgrounded during the covered
 *   stretch (B28c), panel time stops at the last skipped callback and one `hidden` interval is counted; neither ever
 *   enters the race percentiles.
 */
export type IntervalKind = 'racing' | 'countdown' | 'other' | 'hidden' | 'loading';
export type FrameKind = 'racing' | 'countdown' | 'other';
export const SLOW_FRAME_MS = 250;
export const MAX_RACING_SAMPLES = 36000;
/** Jank thresholds for the U0.10 benchmark export: a racing interval over 20 ms missed a 60 Hz refresh; over 34 ms it ran below 30 Hz. */
export const JANK_60_MS = 20;
export const JANK_30_MS = 34;

/** The sampling class of an app phase: only `racing` is foreground racing (coaching is a frozen race). */
export const frameKindFor = (phase: string): FrameKind => phase === 'racing' ? 'racing' : phase === 'countdown' ? 'countdown' : 'other';

export interface TierChange { from: GraphicsLevel; to: GraphicsLevel; phase: string }
export interface RaceFrameSample {
  /** Racing intervals kept for the percentiles (the first MAX_RACING_SAMPLES), all racing intervals, and whether retention stopped. */
  frames: number; totalFrames: number; truncated: boolean;
  frameP50Ms: number | null; frameP95Ms: number | null;
  /** U0.10: p99 of the kept racing intervals, total racing time (every racing interval, ms) and intervals over JANK_60_MS / JANK_30_MS. */
  frameP99Ms: number | null; racingMs: number; over20Frames: number; over34Frames: number;
  /** Racing intervals over SLOW_FRAME_MS among all `totalFrames` (the share uses that same population). */
  slowFrames: number;
  countdownFrames: number; otherFrames: number; hiddenIntervals: number; loadingIntervals: number;
  /** Render callbacks skipped behind a full-screen panel, and the time they covered. */
  coveredFrames: number; coveredMs: number;
  /** The sample began after the race had started (joined or reloaded mid-race). */
  lateStart: boolean;
  /** The first frame drawn for this race was already racing (the countdown was hidden, e.g. by Loading circuit). */
  lateVisible: boolean;
  /** The canvas CSS size changed during the race (rotation, window resize). */
  resized: boolean;
  /** Auto's tier when this page session started, at race entry and at Results, and every applied change. */
  sessionStartLevel: GraphicsLevel | null; levelAtStart: GraphicsLevel; level: GraphicsLevel;
  changesBefore: TierChange[]; changesDuring: TierChange[];
  /** A slow window asked Auto for a lower tier that exists; still waiting to be applied at the finish. */
  stepDownPending: boolean;
  scale: number; renderWidth: number; renderHeight: number; cssWidth: number; cssHeight: number; devicePixelRatio: number;
}
type Measured = 'frames' | 'totalFrames' | 'truncated' | 'frameP50Ms' | 'frameP95Ms' | 'frameP99Ms' | 'racingMs' | 'over20Frames' | 'over34Frames' | 'slowFrames' | 'countdownFrames' | 'otherFrames' | 'hiddenIntervals'
  | 'loadingIntervals' | 'coveredFrames' | 'coveredMs' | 'lateStart' | 'lateVisible' | 'resized' | 'levelAtStart' | 'changesBefore';
export type SampleEnd = Omit<RaceFrameSample, Measured>;

/** Nearest-rank percentile of sorted values (null when empty). */
export function percentile(sorted: readonly number[], q: number) {
  return sorted.length ? sorted[Math.min(sorted.length - 1, Math.max(0, Math.ceil(sorted.length * q) - 1))] : null;
}

export class RaceSampler {
  private racing: number[] = [];
  private total = 0;
  private slow = 0;
  private racingMs = 0;
  private over20 = 0;
  private over34 = 0;
  private counts = { countdown: 0, other: 0, hidden: 0, loading: 0, covered: 0 };
  private coveredMs = 0;
  private resized = false;
  private drawn = false;
  private lateVisible = false;
  /** Start of the open interval (the last drawn frame) and its kind; undefined after a covered callback. */
  private lastTime?: number;
  private lastKind: FrameKind = 'other';
  private lastCallback?: number;
  /** The open interval began with data loading, or a rebuild happened during it. */
  private openLoading = false;
  private afterCover = false;
  constructor(readonly levelAtStart: GraphicsLevel, readonly changesBefore: readonly TierChange[], readonly lateStart: boolean, private cssSize: string) {}
  /**
   * A frame drawn at `now` (ms) in a phase of `kind`. `hidden`: the interval this frame closes spans a visibility
   * change. `loading`: data is loading as this frame is drawn, which marks the interval it opens.
   */
  frame(now: number, kind: FrameKind, { loading = false, hidden = false } = {}) {
    if (!this.drawn) { this.drawn = true; if (kind === 'racing') this.lateVisible = true; }
    if (this.afterCover) {
      // B28c: a background stretch inside the covered gap counts as one hidden interval; panel time then stops at the
      // last skipped callback (render callbacks pause in the background), so the background gap is not panel time.
      if (hidden) this.counts.hidden++;
      else if (this.lastCallback !== undefined && now > this.lastCallback) this.coveredMs += now - this.lastCallback;
      this.afterCover = false;
    }
    else if (this.lastTime !== undefined) this.record(now - this.lastTime, hidden ? 'hidden' : this.openLoading ? 'loading' : this.lastKind);
    this.lastTime = now; this.lastKind = kind; this.lastCallback = now; this.openLoading = loading;
  }
  /** The scene rebuilt (tier change) during the open interval. */
  markLoading() { this.openLoading = true; }
  /** A render callback skipped because a full-screen panel covers the race. The interval clock restarts. */
  covered(now: number) {
    this.counts.covered++;
    if (this.lastCallback !== undefined && now > this.lastCallback) this.coveredMs += now - this.lastCallback;
    this.lastCallback = now; this.lastTime = undefined; this.afterCover = true;
  }
  viewport(cssSize: string) { if (cssSize !== this.cssSize) this.resized = true; }
  /** Racing time recorded so far (ms, unrounded): the same total `summary().racingMs` reports, readable while the race runs (U0.10.1 F1). */
  get racingElapsedMs() { return this.racingMs; }
  /** Records one interval directly (also used by tests). */
  record(ms: number, kind: IntervalKind) {
    if (!(ms > 0)) return;
    if (kind !== 'racing') { this.counts[kind]++; return; }
    this.total++;
    this.racingMs += ms;
    if (ms > SLOW_FRAME_MS) this.slow++;
    if (ms > JANK_60_MS) this.over20++;
    if (ms > JANK_30_MS) this.over34++;
    if (this.racing.length < MAX_RACING_SAMPLES) this.racing.push(ms);
  }
  summary(end: SampleEnd): RaceFrameSample {
    const sorted = [...this.racing].sort((a, b) => a - b);
    return { ...end, frames: sorted.length, totalFrames: this.total, truncated: this.total > sorted.length, frameP50Ms: percentile(sorted, 0.5), frameP95Ms: percentile(sorted, 0.95),
      frameP99Ms: percentile(sorted, 0.99), racingMs: Math.round(this.racingMs), over20Frames: this.over20, over34Frames: this.over34,
      slowFrames: this.slow, countdownFrames: this.counts.countdown, otherFrames: this.counts.other, hiddenIntervals: this.counts.hidden, loadingIntervals: this.counts.loading,
      coveredFrames: this.counts.covered, coveredMs: Math.round(this.coveredMs), lateStart: this.lateStart, lateVisible: this.lateVisible, resized: this.resized,
      levelAtStart: this.levelAtStart, changesBefore: [...this.changesBefore] };
  }
}
