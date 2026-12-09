import { describe, expect, it } from 'vitest';
import { RACE_CAMERA, clampSpan, defaultSpanFor, distanceForSpan, followPose, pinchSpan, poseOf, sharedPose, smoothPose, spanForDistance, type CourseFrame } from '../../src/presentation/race-camera';

// A course camera looking down at 50 degrees from the south, with a usable rectangle like a phone in landscape.
const angle = 50 * Math.PI / 180;
const away = { x: 0, y: Math.sin(angle), z: -Math.cos(angle) }, right = { x: 1, y: 0, z: 0 };
const up = { x: away.y * right.z - away.z * right.y, y: away.z * right.x - away.x * right.z, z: away.x * right.y - away.y * right.x };
const frame = (aspect: number, rx = 0.9, ry = 0.75): CourseFrame => ({ away, right, up, cx: 0.02, cy: -0.05, rx, ry, tangent: Math.tan(0.4), aspect, distance: 520, center: { x: 10, y: 0, z: -20 } });
const landscape = frame(2.1), portrait = frame(0.47, 0.92, 0.7);

describe('dynamic race camera (CAM-04.1)', () => {
  it('the whole-course pose reproduces the fixed course fit', () => {
    const f = landscape, d = f.distance, { position, target } = poseOf(f, { center: f.center, distance: d });
    const sx = -f.cx * f.tangent * f.aspect * d, sy = -f.cy * f.tangent * d;
    expect(target.x).toBeCloseTo(right.x * sx + up.x * sy + f.center.x, 9);
    expect(position.y - target.y).toBeCloseTo(away.y * d, 9);
  });
  it('follows one car at the default span (86 m across), looking ahead along its velocity, in both orientations', () => {
    for (const f of [landscape, portrait]) {
      const pose = followPose(f, { x: 100, y: 0, z: 50 }, { x: 30, z: 0 }, RACE_CAMERA.defaultSpanM);
      expect(spanForDistance(f, pose.distance)).toBeCloseTo(RACE_CAMERA.defaultSpanM, 6);
      expect(pose.center.x).toBeCloseTo(100 + RACE_CAMERA.lookAheadS * 30, 6);
      const fast = followPose(f, { x: 0, y: 0, z: 0 }, { x: 0, z: 200 }, 70);
      expect(fast.center.z).toBeCloseTo(RACE_CAMERA.maxLookAheadM, 6);
    }
  });
  it('the widest follow zoom is exactly the course view (no drift off-centre at the limit)', () => {
    const pose = followPose(landscape, { x: 200, y: 0, z: 200 }, { x: 0, z: 0 }, 1e6);
    expect(pose).toEqual({ distance: landscape.distance, center: landscape.center });
  });
  it('the shared view zooms in on a pack and out to the course for a spread field', () => {
    const pack = sharedPose(landscape, [{ x: 0, y: 0, z: 0 }, { x: 4, y: 0, z: 3 }, { x: -3, y: 0, z: 5 }]);
    expect(spanForDistance(landscape, pack.distance)).toBeCloseTo(RACE_CAMERA.sharedMinSpanM, 6);
    const spread = sharedPose(landscape, [{ x: -400, y: 0, z: 0 }, { x: 400, y: 0, z: 300 }]);
    expect(spread).toEqual({ distance: landscape.distance, center: landscape.center });
    const pair = sharedPose(landscape, [{ x: -60, y: 0, z: 0 }, { x: 60, y: 0, z: 0 }]);
    expect(pair.distance).toBeGreaterThan(pack.distance);
    expect(pair.distance).toBeLessThan(landscape.distance);
  });
  it('smoothing is frame-rate independent, and the shared view ignores small zoom-in requests (no pumping)', () => {
    const start = { center: { x: 0, y: 0, z: 0 }, distance: 300 }, goal = { center: { x: 100, y: 0, z: 0 }, distance: 100 };
    let a = start; for (let i = 0; i < 60; i++) a = smoothPose(a, goal, 1000 / 60);
    let b = start; for (let i = 0; i < 30; i++) b = smoothPose(b, goal, 1000 / 30);
    expect(a.center.x).toBeCloseTo(b.center.x, 6); expect(a.distance).toBeCloseTo(b.distance, 6);
    expect(smoothPose(start, { ...start, distance: 290 }, 16, true).distance).toBeCloseTo(300, 9);
    expect(smoothPose(start, { ...start, distance: 200 }, 16, true).distance).toBeLessThan(300);
  });
  it('pinch zooms by the finger ratio within 73 m and the whole course', () => {
    expect(pinchSpan(landscape, 180, 100, 200)).toBeCloseTo(90, 6);
    expect(pinchSpan(landscape, 70, 100, 1000)).toBe(RACE_CAMERA.minSpanM);
    expect(pinchSpan(landscape, 70, 100, 1)).toBeCloseTo(spanForDistance(landscape, landscape.distance), 6);
    expect(clampSpan(landscape, distanceForSpan(landscape, 1))).toBe(RACE_CAMERA.minSpanM);
  });
  it('opens half as much area again by default, and wider still on longer circuits (owner 2026-12-09)', () => {
    expect((RACE_CAMERA.defaultSpanM / 70) ** 2).toBeGreaterThanOrEqual(1.5);
    expect((RACE_CAMERA.minSpanM / 60) ** 2).toBeGreaterThanOrEqual(1.48);
    expect(defaultSpanFor(351)).toBe(RACE_CAMERA.defaultSpanM); // Newport Island
    expect(defaultSpanFor(717)).toBeCloseTo(86 * Math.sqrt(717 / 500), 6); // Capitan Yosemite, about 103 m
    expect(defaultSpanFor(1313)).toBeCloseTo(86 * 1.25, 6); // LAX, capped
  });
});
