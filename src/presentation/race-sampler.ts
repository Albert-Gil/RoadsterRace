import type { GraphicsLevel } from './themes';

/**
 * One race's rendering, for comparing online and local play on a device (plan §6.2, B28b; review
 * `docs/reviews/2026-11-29-codex-b27-follow-up-b28b.md`). Pure: the scene feeds it classified frame intervals.
 *
 * Interval kinds:
 * - `racing`: a foreground frame while the race runs. Every one counts, however slow, so p95 is the real
 *   foreground figure (no 250 ms filter).
 * - `countdown` and `other` (paused, coaching, results): counted, never in the percentiles.
 * - `hidden`: an interval that spans a visibility change (app or tab in the background, phone locked).
 * - `loading`: an interval while the scene is still loading data or rebuilding after a tier change.
 * - covered frames (a full-screen panel over the race) are not drawn at all; they are counted separately.
 */
export type IntervalKind = 'racing' | 'countdown' | 'other' | 'hidden' | 'loading';
export const SLOW_FRAME_MS = 250;
export const MAX_RACING_SAMPLES = 36000;

export interface TierChange { from: GraphicsLevel; to: GraphicsLevel; phase: string }
export interface RaceFrameSample {
  /** Foreground racing intervals kept for percentiles, and whether retention stopped at MAX_RACING_SAMPLES. */
  frames: number; truncated: boolean;
  frameP50Ms: number | null; frameP95Ms: number | null;
  /** Foreground racing intervals over SLOW_FRAME_MS (included in the percentiles above). */
  slowFrames: number;
  countdownFrames: number; otherFrames: number; hiddenIntervals: number; loadingIntervals: number; coveredFrames: number;
  /** The sample began after the race had started (joined or reloaded mid-race). */
  lateStart: boolean;
  /** The canvas CSS size changed during the race (rotation, window resize). */
  resized: boolean;
  /** Auto's tier when this page session started, at race entry and at Results, and every applied change. */
  sessionStartLevel: GraphicsLevel | null; levelAtStart: GraphicsLevel; level: GraphicsLevel;
  changesBefore: TierChange[]; changesDuring: TierChange[];
  /** A slow window asked for a lower tier, a lower tier exists, and it is applied after the race. */
  stepDownPending: boolean;
  scale: number; renderWidth: number; renderHeight: number; cssWidth: number; cssHeight: number; devicePixelRatio: number;
}

/** Nearest-rank percentile of sorted values (null when empty). */
export function percentile(sorted: readonly number[], q: number) {
  return sorted.length ? sorted[Math.min(sorted.length - 1, Math.max(0, Math.ceil(sorted.length * q) - 1))] : null;
}

export class RaceSampler {
  private racing: number[] = [];
  private truncated = false;
  private slow = 0;
  private counts = { countdown: 0, other: 0, hidden: 0, loading: 0, covered: 0 };
  private resized = false;
  constructor(readonly levelAtStart: GraphicsLevel, readonly changesBefore: readonly TierChange[], readonly lateStart: boolean, private cssSize: string) {}
  interval(ms: number, kind: IntervalKind) {
    if (!(ms > 0)) return;
    if (kind !== 'racing') { this.counts[kind]++; return; }
    if (ms > SLOW_FRAME_MS) this.slow++;
    if (this.racing.length < MAX_RACING_SAMPLES) this.racing.push(ms); else this.truncated = true;
  }
  covered() { this.counts.covered++; }
  viewport(cssSize: string) { if (cssSize !== this.cssSize) this.resized = true; }
  summary(end: Omit<RaceFrameSample, 'frames' | 'truncated' | 'frameP50Ms' | 'frameP95Ms' | 'slowFrames' | 'countdownFrames' | 'otherFrames' | 'hiddenIntervals' | 'loadingIntervals' | 'coveredFrames' | 'lateStart' | 'resized' | 'levelAtStart' | 'changesBefore'>): RaceFrameSample {
    const sorted = [...this.racing].sort((a, b) => a - b);
    return { ...end, frames: sorted.length, truncated: this.truncated, frameP50Ms: percentile(sorted, 0.5), frameP95Ms: percentile(sorted, 0.95), slowFrames: this.slow,
      countdownFrames: this.counts.countdown, otherFrames: this.counts.other, hiddenIntervals: this.counts.hidden, loadingIntervals: this.counts.loading,
      coveredFrames: this.counts.covered, lateStart: this.lateStart, resized: this.resized, levelAtStart: this.levelAtStart, changesBefore: [...this.changesBefore] };
  }
}
