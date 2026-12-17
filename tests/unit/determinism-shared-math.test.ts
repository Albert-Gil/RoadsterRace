import { describe, expect, it } from 'vitest';
import { sharedMath } from '../../tools/determinism/shared-math';

describe('Q146 JavaScript math', () => {
  it('preserves signed zero for sine and handles large angle reduction', () => {
    expect(sharedMath.sin(-0)).toBe(-0);
    expect(sharedMath.sin(-Number.MIN_VALUE)).toBe(-Number.MIN_VALUE);
    expect(sharedMath.cos(-0)).toBe(1);
    expect(sharedMath.sin(Infinity)).toBeNaN();
    expect(sharedMath.cos(NaN)).toBeNaN();
    for (const x of [Math.PI / 4, Math.PI, 222, 1647098.9999999998, 1647099, -1e110, Number.MAX_VALUE]) {
      expect(sharedMath.sin(x)).toBeCloseTo(Math.sin(x), 15);
      expect(sharedMath.cos(x)).toBeCloseTo(Math.cos(x), 15);
    }
  });

  it('keeps the branch of atan2 for all signs of zero and infinity', () => {
    for (const y of [0, -0, Infinity, -Infinity, NaN]) {
      for (const x of [0, -0, -1, 1, Infinity, -Infinity, NaN]) {
        expect(sharedMath.atan2(y, x)).toBe(Math.atan2(y, x));
      }
    }
  });

  it('scales exponential and hypot at binary64 limits', () => {
    expect(sharedMath.exp(-0)).toBe(1);
    expect(sharedMath.exp(-Infinity)).toBe(0);
    expect(sharedMath.exp(Infinity)).toBe(Infinity);
    expect(sharedMath.exp(NaN)).toBeNaN();
    expect(sharedMath.exp(-745)).toBe(Number.MIN_VALUE);
    expect(sharedMath.exp(-746)).toBe(0);
    expect(sharedMath.exp(710)).toBe(Infinity);
    expect(sharedMath.exp(-49.5) / Math.exp(-49.5)).toBeCloseTo(1, 15);
    expect(sharedMath.hypot(-0, -0)).toBe(0);
    expect(sharedMath.hypot(3, 4)).toBe(5);
    expect(sharedMath.hypot(-Infinity, NaN)).toBe(Infinity);
    expect(sharedMath.hypot(NaN, -Infinity)).toBe(Infinity);
    expect(sharedMath.hypot(NaN, 0)).toBeNaN();
    expect(sharedMath.hypot(Number.MIN_VALUE, Number.MIN_VALUE)).toBe(Number.MIN_VALUE);
    expect(sharedMath.hypot(3e299, 4e299) / 5e299).toBeCloseTo(1, 15);
    expect(sharedMath.hypot(Number.MAX_VALUE, Number.MAX_VALUE)).toBe(Infinity);
  });

  it('rounds ties toward positive infinity while keeping a negative zero', () => {
    for (const x of [-Infinity, -Number.MAX_VALUE, -4503599627370495.5, -1.5, -0.5000000000000001, -0.5,
      -0.49999999999999994, -Number.MIN_VALUE, -0, 0, 0.49999999999999994, 0.5, 1.5, Infinity, NaN]) {
      expect(sharedMath.round(x)).toBe(Math.round(x));
    }
    expect(sharedMath.round(-0.5)).toBe(-0);
  });

  it('folds min and max across the live argument shapes', () => {
    const large = Array<number>(626).fill(-0);
    large[625] = 0;
    for (const values of [[], [0, -0], [-0, 0], [0, 0], [-0, -0], [-0, -0, 0], [4, -1, 0, 2, NaN],
      [Infinity, -Infinity, 4, 6, 8], large, [...large.slice(1), NaN]]) {
      expect(sharedMath.min(...values)).toBe(Math.min(...values));
      expect(sharedMath.max(...values)).toBe(Math.max(...values));
    }
  });
});
