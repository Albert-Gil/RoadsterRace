import type { RaceFrame } from './protocol';

const TICK_MS = 1000 / 60;
export const OTHER_EXTRAPOLATE_MS = 50;
const SHORT_BUFFER_ADVANCE_MS = 20;
const STABLE_GAP_LIMIT_MS = 70;
const STABLE_SNAPSHOTS = 8;
export interface PlaybackSample { from: RaceFrame; to: RaceFrame; alpha: number }

/** One continuous render clock per room, with a bounded coast while awaiting a snapshot. */
export class FramePlayback {
  private frames: RaceFrame[] = [];
  private latestAt = 0;
  private arrivalOffset = 0;
  private offsets: number[] = [];
  private variation = 0;
  private gapMs = 0;
  private clockAt = 0;
  private tick = 0;
  private starved = false;
  private stableSnapshots = 0;
  private rivalAdvanceMs = 0;
  private rivalTargetMs = 0;
  constructor(readonly delayMs = 100, readonly extrapolateMs = OTHER_EXTRAPOLATE_MS, private readonly keep = 40, private readonly shortRivalBuffer = false) {}

  static withShortRivalBuffer() {
    return new FramePlayback(undefined, undefined, undefined, true);
  }

  push(frame: RaceFrame, receivedAt: number) {
    let last = this.latest;
    if (last && frame.round !== last.round) {
      this.reset();
      last = undefined;
    }
    if (last && frame.tick < last.tick) return;
    if (!frame.countdown && (!last || last.countdown)) {
      this.tick = frame.tick - this.delayMs / TICK_MS;
      this.clockAt = receivedAt;
    }
    if (!frame.countdown && (!last || last.countdown || frame.tick > last.tick)) {
      const offset = receivedAt - frame.tick * TICK_MS;
      if (!last || last.countdown) {
        this.arrivalOffset = offset;
      } else {
        const interval = (frame.tick - last.tick) * TICK_MS;
        this.gapMs = receivedAt - this.latestAt;
        if (this.gapMs - interval > 150) {
          this.arrivalOffset = offset;
          this.offsets.length = 0;
        }
        const deviation = Math.min(100, Math.abs(this.gapMs - interval));
        if (this.shortRivalBuffer) {
          this.stableSnapshots = this.gapMs <= STABLE_GAP_LIMIT_MS && deviation <= 20
            ? Math.min(STABLE_SNAPSHOTS, this.stableSnapshots + 1) : 0;
        }
        this.variation += (deviation - this.variation) * (deviation > this.variation ? 0.15 : 0.04);
      }
      // The least delayed recent packet gives a stable reference through bunching.
      this.offsets.push(offset);
      if (this.offsets.length > 12) this.offsets.shift();
      const adjustment = Math.min(...this.offsets) - this.arrivalOffset;
      // A received tick is already confirmed, even after a long browser stall drains queued packets.
      this.arrivalOffset = Math.min(offset, this.arrivalOffset + Math.max(-2, Math.min(2, adjustment)));
    }
    if (!last || frame.tick !== last.tick || last.countdown) this.latestAt = receivedAt;
    if (last && frame.tick === last.tick) {
      this.frames[this.frames.length - 1] = frame;
    } else {
      this.frames.push(frame);
      if (this.frames.length > this.keep) this.frames.shift();
    }
  }

  reset() {
    this.frames = [];
    this.starved = false;
    this.offsets = [];
    this.variation = this.gapMs = 0;
    this.stableSnapshots = this.rivalAdvanceMs = this.rivalTargetMs = 0;
  }

  get bufferTargetMs() { return this.delayMs + Math.min(60, Math.max(0, 2 * this.variation - 8)); }
  timing(now: number) {
    return { playbackTick: this.tick, gapMs: this.gapMs, ageMs: now - this.latestAt, bufferMs: ((this.latest?.tick ?? 0) - this.tick) * TICK_MS, targetMs: this.bufferTargetMs };
  }

  rivalTiming() {
    const tick = this.rivalTick;
    return {
      tick,
      bufferMs: ((this.latest?.tick ?? 0) - tick) * TICK_MS,
      targetMs: this.bufferTargetMs - this.rivalTargetMs,
    };
  }

  private get rivalTick() {
    return Math.min((this.latest?.tick ?? 0) + this.extrapolateMs / TICK_MS, this.tick + this.rivalAdvanceMs / TICK_MS);
  }

  get latest() { return this.frames.at(-1); }

  /** Leave 100 ms for packet spacing and jitter inside the 200 ms prediction horizon. */
  aheadOf(frame: RaceFrame, now: number, oneWayMs = 0) {
    return frame.countdown ? 0 : Math.max(0, now - frame.tick * TICK_MS - this.arrivalOffset + Math.min(100, 2 * oneWayMs));
  }
  /**
   * Owner prediction's lead (ms past `frame`): the room's tick where a press sent now lands, with the full measured
   * round trip. The drawn lead (`aheadOf`) caps the extra at 100 ms because it only extrapolates along the line; the
   * prediction runs the real rules, so it may go further (capped at 400 ms for a stalled measurement).
   */
  predictionLead(frame: RaceFrame, now: number, oneWayMs = 0) {
    return frame.countdown ? 0 : Math.max(0, now - frame.tick * TICK_MS - this.arrivalOffset + Math.min(400, 2 * oneWayMs));
  }

  sample(now: number): PlaybackSample | undefined {
    const latest = this.latest;
    if (!latest) return undefined;
    if (latest.countdown) return { from: latest, to: latest, alpha: 1 };

    const previousTick = this.tick;
    const elapsed = Math.max(0, now - this.clockAt);
    const age = Math.max(0, now - this.latestAt);
    const depth = (latest.tick - this.tick) * TICK_MS;
    const cap = latest.tick + this.extrapolateMs / TICK_MS;
    this.clockAt = now;
    if (elapsed > 500 && age < this.delayMs) {
      // A suspended render loop can begin again at a fresh buffered pose.
      this.tick = Math.max(this.tick, latest.tick - this.delayMs / TICK_MS);
      this.starved = false;
    } else if (this.starved) {
      if (depth >= Math.min(50, this.delayMs)) this.starved = false;
    } else {
      // Correct a growing or shrinking buffer gradually. Ignore the normal inter-packet sawtooth.
      const error = depth + Math.min(age, 50) - this.bufferTargetMs - elapsed;
      const correction = Math.sign(error) * Math.max(0, Math.abs(error) - (this.variation > 18 ? 12 : 50));
      const rate = age > 50 ? 1 : 1 + Math.max(-0.1, Math.min(0.1, correction / 500));
      this.tick = Math.min(cap, this.tick + elapsed * rate / TICK_MS);
      this.starved = this.tick >= cap && age >= this.delayMs + this.extrapolateMs + 50;
    }
    if (this.shortRivalBuffer) {
      if (age > STABLE_GAP_LIMIT_MS || this.starved) this.stableSnapshots = 0;
      const stable = this.stableSnapshots >= STABLE_SNAPSHOTS && this.variation <= 10;
      this.rivalTargetMs = stable ? SHORT_BUFFER_ADVANCE_MS : 0;
      // Change the rival clock's offset by at most 10% on entry and 50% on fallback.
      // Limit the fallback by actual control-clock travel so an outage cannot reverse a pose.
      const travelMs = Math.max(0, (this.tick - previousTick) * TICK_MS);
      const change = this.rivalTargetMs - this.rivalAdvanceMs;
      this.rivalAdvanceMs += Math.max(-Math.min(elapsed, travelMs) * 0.5, Math.min(elapsed * 0.1, change));
    }
    return this.at(this.tick, this.extrapolateMs);
  }

  /** Sample after advancing the control clock. Both timelines share the confirmed frames. */
  sampleRivals(control: PlaybackSample): PlaybackSample {
    return this.rivalAdvanceMs > 0 ? this.at(this.rivalTick, this.extrapolateMs) : control;
  }

  /** Confirmed flight plays near the head of the same timeline, between server poses. */
  sampleFlight(seat: number): PlaybackSample | undefined {
    const latest = this.latest;
    const car = latest?.cars[seat];
    if (!latest || car?.movement !== 'airborne') return undefined;
    const tick = Math.min(latest.tick, this.tick + Math.max(0, this.bufferTargetMs - 50) / TICK_MS);
    const sample = this.at(tick, 0);
    const at = sample.to.cars[seat];
    if (at?.movement === 'airborne' && at.flightStartedAt === car.flightStartedAt && at.recoveryCount === car.recoveryCount) return sample;

    // Confirmation can arrive before playback reaches takeoff. Anchor at its first airborne snapshot.
    let first = latest;
    for (let i = this.frames.length - 2; i >= 0; i--) {
      const frame = this.frames[i], previous = frame.cars[seat];
      if (previous?.movement !== 'airborne' || previous.flightStartedAt !== car.flightStartedAt ||
        previous.recoveryCount !== car.recoveryCount) break;
      first = frame;
    }
    return { from: first, to: first, alpha: 1 };
  }

  private at(tick: number, coastMs: number): PlaybackSample {
    const frames = this.frames;
    const last = frames[frames.length - 1];
    if (frames.length === 1 || tick <= frames[0].tick) return { from: frames[0], to: frames[0], alpha: 1 };
    // Typical render samples lie near the newest frame.
    for (let i = frames.length - 1; i > 0; i--) {
      const from = frames[i - 1], to = frames[i];
      if (tick > from.tick) {
        const end = Math.min(tick, to.tick + coastMs / TICK_MS);
        return { from, to, alpha: (end - from.tick) / (to.tick - from.tick) };
      }
    }
    return { from: last, to: last, alpha: 1 };
  }
}
