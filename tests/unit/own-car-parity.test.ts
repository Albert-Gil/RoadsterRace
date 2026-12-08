import { describe, expect, it } from 'vitest';
import { runParity, SCENARIOS } from '../../tools/duel-audit/own-car-parity.ts';

// SYNC-04.3 baseline harness and the SYNC-01.1 gate replay (docs/plans/pending/online-prediction-refresh.md).
describe('own car against the local game on the same inputs', () => {
  const [gate, gateOptions] = SCENARIOS[0];
  it('aligned arrivals, one grounded car: no lead/buffer switches, holds or reversals; straights within 0.02 m', () => {
    const r = runParity(gate, gateOptions);
    expect(r.frames).toBeGreaterThan(800);
    expect(r.modeSwitches).toBe(0);
    expect(r.modeShare).toEqual({ lead: 1 });
    expect([r.holds, r.reversals]).toEqual([0, 0]);
    expect(r.travelErrorP95M.straight).toBeLessThanOrEqual(0.02);
    // Bends: the lead extrapolates at car speed, not route progress (recorded follow-up); keep the baseline from growing.
    expect(r.travelErrorM.p95).toBeLessThanOrEqual(0.07);
  });
  it('runs the four-car Hop/Thrust scenarios with every press answered on both clocks', () => {
    for (const [scenario, options] of SCENARIOS.slice(1)) {
      const r = runParity(scenario, options);
      for (const press of r.responsesMs) expect([press.local, press.private]).not.toContain(null);
    }
  });
});
