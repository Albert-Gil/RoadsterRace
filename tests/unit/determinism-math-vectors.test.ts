import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { expect, it } from 'vitest';
import { checkResult, magic, operations, vectorFile, verifyMathVectors } from '../../tools/determinism/math-vectors';

it('matches at least one million Q146 vector results bit for bit', () => {
  const { edges, corpus, sweep } = verifyMathVectors();
  for (const op of operations) {
    expect(edges[op], `${op} edge vectors`).toBeGreaterThan(0);
    expect(corpus[op], `${op} captured vectors`).toBeGreaterThan(0);
    expect(sweep[op], `${op} sweep vectors`).toBe(131_072);
  }
  const total = [...Object.values(edges), ...Object.values(corpus), ...Object.values(sweep)].reduce((a, b) => a + b, 0);
  console.log(`Q146: ${total} vectors, 0 bit mismatches (${process.platform} ${process.arch}, Node ${process.version})`);
}, 60_000);

it('rejects a one-bit mutation, a zero-sign flip and a non-NaN result for NaN', () => {
  const data = gunzipSync(readFileSync(vectorFile));
  // The first row is sin(+0). Flip only the low bit of its expected result.
  const resultOffset = magic.length + 4 + 3 + 8;
  data[resultOffset] ^= 1;
  expect(() => verifyMathVectors(data)).toThrow('edges/0 sin/1: expected 0000000000000001, got 0000000000000000');
  expect(() => checkResult(-0, 0, 'zero control')).toThrow('expected 8000000000000000, got 0000000000000000');
  expect(() => checkResult(NaN, Infinity, 'NaN control')).toThrow('got 7ff0000000000000');
  expect(() => checkResult(NaN, -NaN, 'NaN class')).not.toThrow();
});
