import { angleDelta, lerp } from '../core/geometry';
import type { OwnPose } from './own-car';
import type { PlaybackSample } from './playback';
import type { CarView } from './protocol';

function poseOf(car: CarView): OwnPose {
  return { x: car.position.x, z: car.position.z, y: car.elevation, heading: car.heading };
}

function blend(a: OwnPose, b: OwnPose, alpha: number): OwnPose {
  return {
    x: lerp(a.x, b.x, alpha), z: lerp(a.z, b.z, alpha), y: lerp(a.y, b.y, alpha),
    heading: a.heading + angleDelta(a.heading, b.heading) * alpha,
  };
}

/** The first pose on a recovery is authoritative. Never extrapolate across a movement transition. */
export function sampleCarPose(sample: PlaybackSample, seat: number): OwnPose {
  const car = sample.to.cars[seat], prior = sample.from.cars[seat];
  const end = poseOf(car);
  if (!prior || car.finished || prior.recoveryCount !== car.recoveryCount || prior.recoveryWaiting !== car.recoveryWaiting) return end;
  const transition = prior.movement !== car.movement || prior.flightStartedAt !== car.flightStartedAt;
  const alpha = transition ? Math.min(1, sample.alpha) : sample.alpha;
  const pose = blend(poseOf(prior), end, alpha);
  if (!transition && car.movement === 'airborne' && sample.from !== sample.to && alpha <= 1) {
    // Interpolate elevation with endpoint vertical velocities, including near the flight apex.
    const seconds = (sample.to.tick - sample.from.tick) / 60;
    const mix = alpha * alpha * (3 - 2 * alpha);
    pose.y = lerp(prior.elevation, car.elevation, mix) + alpha * (1 - alpha) * seconds *
      ((1 - alpha) * prior.verticalVelocity - alpha * car.verticalVelocity);
  }
  return pose;
}

/** Reconcile a revised prediction as a render-only offset which decays independently of the frame rate. */
export class PoseCorrection {
  private pose?: OwnPose;
  private offset?: OwnPose;
  private at = 0;

  sample(target: OwnPose, now: number, revise: boolean, reset: boolean, expected?: OwnPose): OwnPose {
    if (reset || now - this.at > 250) this.offset = undefined;
    else if (revise && this.pose) {
      const previous = expected ?? this.pose;
      const carry = expected ? this.offset : undefined;
      this.offset = {
        x: previous.x + (carry?.x ?? 0) - target.x,
        z: previous.z + (carry?.z ?? 0) - target.z,
        y: previous.y + (carry?.y ?? 0) - target.y,
        heading: angleDelta(target.heading, previous.heading + (carry?.heading ?? 0)),
      };
    }
    const offset = this.offset;
    if (offset) {
      const retain = Math.exp(-Math.max(0, now - this.at) / 55);
      offset.x *= retain; offset.y *= retain; offset.z *= retain; offset.heading *= retain;
      if (Math.hypot(offset.x, offset.y, offset.z, offset.heading) < 0.002) this.offset = undefined;
    }
    this.at = now;
    this.pose = this.offset ? {
      x: target.x + this.offset.x, y: target.y + this.offset.y, z: target.z + this.offset.z,
      heading: target.heading + this.offset.heading,
    } : target;
    return this.pose;
  }
}

export class RemoteCarDisplay {
  private correction = new PoseCorrection();
  private previous?: PlaybackSample;

  update(now: number, sample: PlaybackSample, seat: number) {
    const previous = this.previous;
    this.previous = sample;
    const car = sample.to.cars[seat], before = previous?.to.cars[seat];
    const reset = !before || before.finished !== car.finished || before.recoveryCount !== car.recoveryCount ||
      before.recoveryWaiting !== car.recoveryWaiting || sample.to.round !== previous?.to.round;
    const revised = !!previous && previous.alpha > 1 && previous.to !== sample.to;
    return this.correction.sample(sampleCarPose(sample, seat), now, revised, reset);
  }
}
