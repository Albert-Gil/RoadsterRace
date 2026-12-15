import { describe, expect, it, vi } from 'vitest';

// GAME-06.1: the same replay with car-to-car contact off, so a later change to the contact rules cannot hide a loss of
// smoothness behind a different set of collisions.
vi.mock('../../src/core/vehicle-contact', async original => {
  const actual = await original<typeof import('../../src/core/vehicle-contact')>();
  return { ...actual, CONTACT_RULES: Object.freeze({ ...actual.CONTACT_RULES, ghostStartSeconds: 1e6 }) };
});
const { runParity, SCENARIOS } = await import('../../tools/duel-audit/own-car-parity.ts');
const { CONTACT_RULES } = await import('../../src/core/vehicle-contact');

describe('own car against the local game without contacts', () => {
  it('predicted: no reversals, travel p95 within 5 cm at 0–250 ms', () => {
    expect(CONTACT_RULES.ghostStartSeconds).toBe(1e6);
    for (const [scenario, options] of SCENARIOS.filter(([s]) => s.name.startsWith('predict-'))) {
      const r = runParity(scenario, options);
      expect([r.reversals, r.reversalsWorld], scenario.name).toEqual([0, 0]);
      expect(r.travelErrorM.p95, scenario.name).toBeLessThanOrEqual(0.05);
    }
  });
  it('fallback, four cars aligned: at most one reversal', () => {
    const r = runParity(...SCENARIOS[1]);
    expect(Math.max(r.reversals, r.reversalsWorld)).toBeLessThanOrEqual(1);
    expect(r.holds).toBeLessThanOrEqual(43);
  });
});
