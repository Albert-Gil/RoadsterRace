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
    // Bends: SYNC-01.1b leads at the car's progress along its line (0.076 -> 0.048 m, 2026-12-10 record). The owner
    // accepted 0.048 m (Q16 A, 2026-12-12; SYNC-01.1d). The harness rounds metrics to 3 decimals.
    expect(r.travelErrorP95M.bend).toBeLessThanOrEqual(0.048);
    expect(r.travelErrorM.p95).toBeLessThanOrEqual(0.04);
  });
  it('four cars, aligned: contacts push the car about 10 m off its line without drawing it backwards (SYNC-01.1c)', () => {
    const [scenario, options] = SCENARIOS[1];
    const r = runParity(scenario, options);
    expect(r.offLine.frames).toBeGreaterThan(100);
    // Before SYNC-01.1c: 20 reversals along the line, 19 against the local car's motion, all off the line.
    // After: one of each, a room correction after contact, accepted by the owner (Q16 A, 2026-12-12; SYNC-01.1d).
    expect(r.reversals).toBeLessThanOrEqual(1);
    expect(r.reversalsWorld).toBeLessThanOrEqual(1);
    expect(r.holds).toBeLessThanOrEqual(43);
  });
  it('runs the four-car Hop/Thrust scenarios with every press answered on both clocks', () => {
    for (const [scenario, options] of SCENARIOS.slice(1)) {
      const r = runParity(scenario, options);
      for (const press of r.responsesMs) expect([press.local, press.private]).not.toContain(null);
    }
  });
});
