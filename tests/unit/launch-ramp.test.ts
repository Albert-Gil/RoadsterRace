import { describe, expect, it } from 'vitest';
import { findCircuit } from '../../src/content/circuits';
import { groundHeight, jumpCoordinates, supported } from '../../src/core/support';
import { LAUNCH_RAMP, LAUNCH_RAMP_STYLES, launchLip, launchRampGeometry } from '../../src/presentation/launch-ramp';

// Owner 2026-12-09: built launch ramps mark the automatic crests (Capitan Yosemite rivers, Grand Canyon gap).
describe('launch ramps on automatic crests', () => {
  for (const id of ['capitan-yosemite', 'canyon-south-rim']) {
    const track = findCircuit(id)!.track;
    for (const jump of (track.jumps ?? []).filter(j => j.kind === 'crest')) {
      it(`${id} ${jump.id}: ends at the real lip, stays flush and inside the road`, () => {
        const lip = launchLip(jump, track);
        expect(supported({ x: jump.from.x + jump.forward.x * lip, z: jump.from.z + jump.forward.z * lip }, track)).toBe(true);
        expect(supported({ x: jump.from.x + jump.forward.x * (lip + 0.1), z: jump.from.z + jump.forward.z * (lip + 0.1) }, track)).toBe(false);
        const g = launchRampGeometry(jump, track, LAUNCH_RAMP_STYLES.timber);
        expect(g.vertexCount).toBeGreaterThan(0);
        for (let i = 0; i < g.positions.length; i += 3) {
          const p = { x: g.positions[i], z: g.positions[i + 2] }, y = g.positions[i + 1], c = jumpCoordinates(p, jump);
          expect(Math.abs(c.across)).toBeLessThanOrEqual(jump.width / 2 + 1e-6);
          expect(c.along).toBeGreaterThanOrEqual(lip - LAUNCH_RAMP.length - 2);
          expect(c.along).toBeLessThanOrEqual(lip + 1e-6);
          // Nothing rises more than the lift and paint above the authoritative surface the car drives on.
          expect(y - groundHeight(p, track)).toBeLessThanOrEqual(LAUNCH_RAMP.lift + 0.02);
        }
      });
    }
  }
});
