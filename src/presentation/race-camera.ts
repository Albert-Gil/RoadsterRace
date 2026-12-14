/**
 * Dynamic race camera (docs/plans/pending/race-camera-zoom.md, CAM-04.1). Pure math, presentation only: given the
 * course camera's fixed orientation and safe rectangle (`CourseFrame`, from GameScene.resize), it answers where the
 * camera looks and how far away it is for a followed car or a pack. It never reads or changes race state.
 *
 * A pose is a ground `center` and a `distance` along the course camera's `away` axis; `poseOf` turns it into the
 * camera position and target exactly as the course fit and the drawing focus do, so `{center: course centre,
 * distance: course distance}` reproduces the fixed course view.
 */
export interface Vec3 { x: number; y: number; z: number }
export interface CourseFrame {
  away: Vec3; right: Vec3; up: Vec3;
  /** Safe-rectangle offset (fractions of the viewport) and usable size (fractions). */
  cx: number; cy: number; rx: number; ry: number;
  tangent: number; aspect: number;
  /** The whole-course fit: its distance and ground centre. */
  distance: number; center: Vec3;
}
export interface RacePose { center: Vec3; distance: number }

/**
 * Owner decisions Q-CAM-3 (2026-12-08): about 70 m across by default, pinch to the whole course; closest 60 m.
 * Owner 2026-12-09: half as much area again (spans × √1.5: 86 m default, 73 m closest), and more on longer circuits
 * (see defaultSpanFor).
 */
export const RACE_CAMERA = {
  defaultSpanM: 86,
  minSpanM: 73,
  /** Circuits longer than this widen the default view with the square root of their length, up to `maxLengthScale`. */
  referenceLengthM: 500, maxLengthScale: 1.25,
  /** Seconds of travel the follow view looks ahead along the car's velocity (capped). */
  lookAheadS: 0.45, maxLookAheadM: 18,
  /** Shared view: room around every car (m), and the tightest it zooms. */
  sharedMarginM: 9, sharedMinSpanM: 55,
  /** Smoothing time constants (ms): position, zoom. */
  centerTauMs: 160, zoomTauMs: 260,
  /** Shared view: zoom in only after the needed distance stays this far below the current one (hysteresis). */
  zoomInHysteresis: 0.88,
} as const;

/** The default follow span for a circuit of `lengthM` metres: 86 m up to 500 m, then up to 107.5 m (owner 2026-12-09). */
export function defaultSpanFor(lengthM: number) {
  const scale = Math.max(1, Math.min(RACE_CAMERA.maxLengthScale, Math.sqrt(Math.max(0, lengthM) / RACE_CAMERA.referenceLengthM)));
  return RACE_CAMERA.defaultSpanM * scale;
}

const dot = (a: Vec3, b: Vec3) => a.x * b.x + a.y * b.y + a.z * b.z;

/** The camera distance that shows `span` metres across the shorter side of the safe rectangle at its centre. */
export function distanceForSpan(f: CourseFrame, span: number) {
  return span / (2 * f.tangent * Math.min(f.aspect * f.rx, f.ry));
}
/** The span shown at `distance` (inverse of distanceForSpan). */
export function spanForDistance(f: CourseFrame, distance: number) {
  return distance * 2 * f.tangent * Math.min(f.aspect * f.rx, f.ry);
}
/** The tightest and widest distances: the minimum span, and the whole-course fit. */
export function distanceLimits(f: CourseFrame) {
  return { min: Math.min(f.distance, distanceForSpan(f, RACE_CAMERA.minSpanM)), max: f.distance };
}

/** Camera position and target for a pose (same construction as the course fit). */
export function poseOf(f: CourseFrame, pose: RacePose): { position: Vec3; target: Vec3 } {
  const d = pose.distance, sx = -f.cx * f.tangent * f.aspect * d, sy = -f.cy * f.tangent * d;
  const target = { x: f.right.x * sx + f.up.x * sy + pose.center.x, y: f.right.y * sx + f.up.y * sy + pose.center.y, z: f.right.z * sx + f.up.z * sy + pose.center.z };
  return { target, position: { x: f.away.x * d + target.x, y: f.away.y * d + target.y, z: f.away.z * d + target.z } };
}

/**
 * The course view blends in as the distance nears the whole-course fit, so the widest zoom is exactly the fixed view
 * (no drift off-centre at the limit).
 */
function towardCourse(f: CourseFrame, center: Vec3, distance: number): Vec3 {
  const t = Math.max(0, Math.min(1, (distance / f.distance - 0.7) / 0.3)), k = t * t * (3 - 2 * t);
  return { x: center.x + (f.center.x - center.x) * k, y: center.y + (f.center.y - center.y) * k, z: center.z + (f.center.z - center.z) * k };
}

/** CAM-03.1: follow one car with a short look-ahead along its velocity at the chosen span. */
export function followPose(f: CourseFrame, car: Vec3, velocity: { x: number; z: number }, span: number): RacePose {
  const { min, max } = distanceLimits(f), distance = Math.max(min, Math.min(max, distanceForSpan(f, span)));
  let ax = velocity.x * RACE_CAMERA.lookAheadS, az = velocity.z * RACE_CAMERA.lookAheadS;
  const ahead = Math.hypot(ax, az);
  if (ahead > RACE_CAMERA.maxLookAheadM) { ax *= RACE_CAMERA.maxLookAheadM / ahead; az *= RACE_CAMERA.maxLookAheadM / ahead; }
  // Half the car's height: a Hop or ramp flight stays in frame without the camera bobbing with it.
  return { distance, center: towardCourse(f, { x: car.x + ax, y: car.y * 0.5, z: car.z + az }, distance) };
}

/** CAM-02.1: the closest pose that keeps every point (with a margin) inside the safe rectangle; at most the course fit. */
export function sharedPose(f: CourseFrame, points: readonly Vec3[]): RacePose {
  if (!points.length) return { center: f.center, distance: f.distance };
  const m = RACE_CAMERA.sharedMarginM;
  let minX = Infinity, maxX = -Infinity, minZ = Infinity, maxZ = -Infinity, y = 0;
  for (const p of points) { minX = Math.min(minX, p.x); maxX = Math.max(maxX, p.x); minZ = Math.min(minZ, p.z); maxZ = Math.max(maxZ, p.z); y += p.y; }
  const center = { x: (minX + maxX) / 2, y: y / points.length * 0.5, z: (minZ + maxZ) / 2 };
  let distance = distanceForSpan(f, RACE_CAMERA.sharedMinSpanM);
  for (const p of points) for (const [ox, oz] of [[-m, -m], [m, -m], [-m, m], [m, m]]) {
    const q = { x: p.x + ox - center.x, y: p.y - center.y, z: p.z + oz - center.z }, depth = dot(q, f.away);
    distance = Math.max(distance, depth + Math.max(
      Math.abs(dot(q, f.right) + f.cx * f.tangent * f.aspect * depth) / (f.tangent * f.aspect * f.rx),
      Math.abs(dot(q, f.up) + f.cy * f.tangent * depth) / (f.tangent * f.ry)));
  }
  distance = Math.min(f.distance, distance);
  return { distance, center: towardCourse(f, center, distance) };
}

/**
 * CAM-04.2 / CAM-02.2: frame-rate-independent exponential smoothing toward `goal`. Zooming in waits until the goal is
 * clearly closer (hysteresis, shared view only), so a pack that splits and regroups does not make the view pump.
 */
export function smoothPose(current: RacePose, goal: RacePose, dtMs: number, hysteresis = false): RacePose {
  const c = 1 - Math.exp(-Math.max(0, dtMs) / RACE_CAMERA.centerTauMs), z = 1 - Math.exp(-Math.max(0, dtMs) / RACE_CAMERA.zoomTauMs);
  const target = hysteresis && goal.distance < current.distance && goal.distance > current.distance * RACE_CAMERA.zoomInHysteresis ? current.distance : goal.distance;
  // Zoom in log space so a change feels the same at every distance.
  const distance = Math.exp(Math.log(current.distance) + (Math.log(target) - Math.log(current.distance)) * z);
  return { distance, center: { x: current.center.x + (goal.center.x - current.center.x) * c, y: current.center.y + (goal.center.y - current.center.y) * c, z: current.center.z + (goal.center.z - current.center.z) * c } };
}

/** CAM-03.4: the span after a pinch from `startSpan` with fingers `startGap` → `gap` apart, kept within the limits. */
export function pinchSpan(f: CourseFrame, startSpan: number, startGap: number, gap: number) {
  if (!(startGap > 0) || !(gap > 0)) return startSpan;
  return clampSpan(f, startSpan * startGap / gap);
}
export function clampSpan(f: CourseFrame, span: number) {
  return Math.max(RACE_CAMERA.minSpanM, Math.min(spanForDistance(f, f.distance), span));
}
