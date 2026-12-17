// Q146 JavaScript twin of unity/Assets/RoadsterRace/Core/Determinism/SharedMath.cs.
// The order of the binary64 operations is part of the shared contract.
// Sine, cosine, arctangent and exponential are adapted from fdlibm:
// Copyright (C) 1993 by Sun Microsystems, Inc. All rights reserved. Developed at SunPro, a Sun Microsystems, Inc.
// business. Permission to use, copy, modify, and distribute this software is freely granted, provided that this
// notice is preserved.

const piHigh = 3.14159265358979311600e+00, piLow = 1.22464679914735320717e-16;
const piOver2 = 1.57079632679489655800e+00, piOver2Tail = 6.12323399573676603587e-17;
const piOver4 = 7.85398163397448278999e-01, threePiOver4 = 2.35619449019234483700e+00;
const twoOverPi = 6.36619772367581382433e-01;

const part1 = 1.57079632673412561417e+00, part2 = 6.07710050630396597660e-11;
const part3 = 2.02226624871116645580e-21, part3Tail = 8.47842766036889956997e-32;
const mediumLimit = 1647099.0;

const S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03, S3 = -1.98412698298579493134e-04;
const S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08, S6 = 1.58969099521155010221e-10;
const C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03, C3 = 2.48015872894767294178e-05;
const C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09, C6 = -1.13596475577881948265e-11;

const A0 = 3.33333333333329318027e-01, A1 = -1.99999999998764832476e-01, A2 = 1.42857142725034663711e-01;
const A3 = -1.11111104054623557880e-01, A4 = 9.09088713343650656196e-02, A5 = -7.69187620504482999495e-02;
const A6 = 6.66107313738753120669e-02, A7 = -5.83357013379057348645e-02, A8 = 4.97687799461593236017e-02;
const A9 = -3.65315727442169155270e-02, A10 = 1.62858201153657823623e-02;
const atanHalf = 4.63647609000806093515e-01, atanHalfTail = 2.26987774529616870924e-17;
const atanOneTail = 3.06161699786838301793e-17;
const atanThreeHalves = 9.82793723247329054082e-01, atanThreeHalvesTail = 1.39033110312309984516e-17;

const E1 = 1.66666666666666019037e-01, E2 = -2.77777777770155933842e-03, E3 = 6.61375632143793436117e-05;
const E4 = -1.65339022054652515390e-06, E5 = 4.13813679705723846039e-08;
const ln2High = 6.93147180369123816490e-01, ln2Low = 1.90821492927058770002e-10;
const oneOverLn2 = 1.44269504088896338700e+00;
const expOverflow = 7.09782712893383973096e+02, expUnderflow = -7.45133219101941108420e+02;

const digitBase = 0x1000000; // 2^24
const twoPowMinus24 = 1 / digitBase;
const twoPowMinus27 = 1 / 134217728;
const twoPow60 = 1152921504606846976;
const splitFactor = 134217729;
const twoOverPiDigits = [
  0xA2F983, 0x6E4E44, 0x1529FC, 0x2757D1, 0xF534DD, 0xC0DB62, 0x95993C, 0x439041, 0xFE5163, 0xABDEBB,
  0xC561B7, 0x246E3A, 0x424DD2, 0xE00649, 0x2EEA09, 0xD1921C, 0xFE1DEB, 0x1CB129, 0xA73EE8, 0x8235F5,
  0x2EBB44, 0x84E99C, 0x7026B4, 0x5F7E41, 0x3991D6, 0x398353, 0x39F49C, 0x845F8B, 0xBDF928, 0x3B1FF8,
  0x97FFDE, 0x05980F, 0xEF2F11, 0x8B5A0A, 0x6D1F6D, 0x367ECF, 0x27CB09, 0xB74F46, 0x3F669E, 0x5FEA2D,
  0x7527BA, 0xC7EBE5, 0xF17B3D, 0x0739F7, 0x8A5292, 0xEA6BFB, 0x5FB11F, 0x8D5D08, 0x560330, 0x46FC7B,
  0x6BABF0, 0xCFBC20,
];

const bits = new DataView(new Uint8Array(8).buffer);

function powerOfTwo(exponent: number) {
  bits.setUint32(0, (exponent + 1023) << 20);
  bits.setUint32(4, 0);
  return bits.getFloat64(0);
}

function twoSum(a: number, b: number): [sum: number, error: number] {
  const sum = a + b;
  const other = sum - a;
  return [sum, (a - (sum - other)) + (b - other)];
}

function sinKernel(high: number, low: number) {
  const z = high * high;
  const w = z * z;
  const r = S2 + z * (S3 + z * S4) + z * w * (S5 + z * S6);
  const v = z * high;
  return high - ((z * (0.5 * low - v * r) - low) - v * S1);
}

function cosKernel(high: number, low: number) {
  const z = high * high;
  const w = z * z;
  const r = z * (C1 + z * (C2 + z * C3)) + w * w * (C4 + z * (C5 + z * C6));
  const half = 0.5 * z;
  const top = 1 - half;
  return top + (((1 - top) - half) + (z * r - high * low));
}

type ReducedAngle = [quadrant: number, high: number, low: number];

function reduce(a: number): ReducedAngle {
  if (a >= mediumLimit) return reduceLarge(a);
  const n = Math.floor(a * twoOverPi + 0.5);
  const first = a - n * part1;
  const [second, error2] = twoSum(first, -(n * part2));
  const [third, error3] = twoSum(second, -(n * part3));
  const tail = (error2 + error3) - n * part3Tail;
  const high = third + tail;
  return [n & 3, high, (third - high) + tail];
}

function digit(index: number) {
  return index < 0 ? 0 : twoOverPiDigits[index];
}

// Payne-Hanek reduction. The mantissa, shifted digits and products stay below 2^53.
function reduceLarge(a: number): ReducedAngle {
  bits.setFloat64(0, a);
  const hi = bits.getUint32(0);
  const mantissa = ((hi & 0xFFFFF) | 0x100000) * 0x100000000 + bits.getUint32(4);
  const exponent = (hi >>> 20) - 1075;
  const block = Math.floor(exponent / 24);
  const shift = powerOfTwo(exponent - 24 * block);

  let part = (mantissa % digitBase) * shift;
  const m0 = part % digitBase;
  part = (Math.floor(mantissa / digitBase) % digitBase) * shift + Math.floor(part / digitBase);
  const m1 = part % digitBase;
  part = Math.floor(mantissa / 0x1000000000000) * shift + Math.floor(part / digitBase);
  const m2 = part % digitBase;
  const m3 = Math.floor(part / digitBase);

  const digits = new Int32Array(9);
  let carry = 0;
  for (let k = 8; k >= 0; k--) {
    const i = block - 1 + k;
    const sum = carry + m0 * digit(i) + m1 * digit(i + 1) + m2 * digit(i + 2) + m3 * digit(i + 3);
    digits[k] = sum % digitBase;
    carry = Math.floor(sum / digitBase);
  }
  let quadrant = digits[0] & 3;
  if (digits[1] >= 0x800000) {
    digits[1] -= digitBase;
    quadrant = (quadrant + 1) & 3;
  }

  let z = 0, zError = 0, scale = 1;
  for (let k = 1; k <= 8; k++) {
    scale *= twoPowMinus24;
    const [sum, error] = twoSum(z, digits[k] * scale);
    z = sum;
    zError += error;
  }
  const product = z * piOver2;
  let split = splitFactor * z;
  const zTop = split - (split - z), zRest = z - zTop;
  split = splitFactor * piOver2;
  const pTop = split - (split - piOver2), pRest = piOver2 - pTop;
  const productError = ((zTop * pTop - product) + zTop * pRest + zRest * pTop) + zRest * pRest;
  const tail = productError + (z * piOver2Tail + zError * piOver2);
  const high = product + tail;
  return [quadrant, high, (product - high) + tail];
}

function sin(x: number) {
  const a = Math.abs(x);
  if (a <= piOver4) return a < twoPowMinus27 ? x : sinKernel(x, 0);
  if (!Number.isFinite(a)) return NaN;
  const [quadrant, high, low] = reduce(a);
  let value = (quadrant & 1) === 0 ? sinKernel(high, low) : cosKernel(high, low);
  if ((quadrant & 2) !== 0) value = -value;
  return x < 0 ? -value : value;
}

function cos(x: number) {
  const a = Math.abs(x);
  if (a <= piOver4) return cosKernel(a, 0);
  if (!Number.isFinite(a)) return NaN;
  const [quadrant, high, low] = reduce(a);
  const value = (quadrant & 1) === 0 ? cosKernel(high, low) : sinKernel(high, low);
  return quadrant === 1 || quadrant === 2 ? -value : value;
}

function atanSeries(t: number) {
  const z = t * t;
  const w = z * z;
  const even = z * (A0 + w * (A2 + w * (A4 + w * (A6 + w * (A8 + w * A10)))));
  const odd = w * (A1 + w * (A3 + w * (A5 + w * (A7 + w * A9))));
  return even + odd;
}

function atanPositive(q: number) {
  if (q < 0.4375) return q - q * atanSeries(q);
  let high: number, low: number, t: number;
  if (q < 0.6875) {
    high = atanHalf;
    low = atanHalfTail;
    t = (2 * q - 1) / (2 + q);
  } else if (q < 1.1875) {
    high = piOver4;
    low = atanOneTail;
    t = (q - 1) / (q + 1);
  } else if (q < 2.4375) {
    high = atanThreeHalves;
    low = atanThreeHalvesTail;
    t = (q - 1.5) / (1 + 1.5 * q);
  } else {
    high = piOver2;
    low = piOver2Tail;
    t = -1 / q;
  }
  return high - ((t * atanSeries(t) - low) - t);
}

const isInfinity = (value: number) => value === Infinity || value === -Infinity;

function atan2(y: number, x: number) {
  if (Number.isNaN(x) || Number.isNaN(y)) return NaN;
  const left = x < 0 || (x === 0 && 1 / x < 0);
  if (y === 0) {
    if (!left) return y;
    return 1 / y < 0 ? -piHigh : piHigh;
  }
  const ratio = Math.abs(y / x);
  let magnitude: number;
  if (isInfinity(y) && isInfinity(x)) {
    magnitude = left ? threePiOver4 : piOver4;
  } else if (ratio > twoPow60) {
    magnitude = piOver2;
  } else {
    magnitude = atanPositive(ratio);
    if (left) magnitude = piHigh - (magnitude - piLow);
  }
  return y < 0 ? -magnitude : magnitude;
}

function exp(x: number) {
  if (Number.isNaN(x)) return NaN;
  if (x > expOverflow) return Infinity;
  if (x < expUnderflow) return 0;
  const n = Math.floor(x * oneOverLn2 + 0.5);
  const high = x - n * ln2High;
  const low = n * ln2Low;
  const r = high - low;
  const t = r * r;
  const c = r - t * (E1 + t * (E2 + t * (E3 + t * (E4 + t * E5))));
  const y = 1 - ((low - (r * c) / (2 - c)) - high);
  if (n > 1023) return y * 2 * powerOfTwo(n - 1);
  if (n >= -1021) return y * powerOfTwo(n);
  return y * powerOfTwo(n + 1000) * powerOfTwo(-1000);
}

function hypot(x: number, z: number) {
  // The Q146 contract has two operands. Fail on any new call shape in the harness.
  if (arguments.length !== 2) throw new RangeError('Q146 hypot requires two arguments');
  const sum = x * x + z * z;
  if (sum >= 1e-270 && sum <= 1e300) return Math.sqrt(sum);
  if (isInfinity(x) || isInfinity(z)) return Infinity;
  if (Number.isNaN(sum)) return NaN;
  const up = powerOfTwo(600), down = powerOfTwo(-600);
  if (sum > 1) {
    x *= down;
    z *= down;
    return Math.sqrt(x * x + z * z) * up;
  }
  x *= up;
  z *= up;
  return Math.sqrt(x * x + z * z) * down;
}

function round(x: number) {
  if (!(Math.abs(x) < 4503599627370496)) return x;
  const floor = Math.floor(x);
  const value = x - floor >= 0.5 ? floor + 1 : floor;
  return value === 0 ? x * 0 : value;
}

function minPair(a: number, b: number) {
  if (a < b) return a;
  if (b < a) return b;
  if (a === b) return 1 / a < 0 ? a : b;
  return NaN;
}

function maxPair(a: number, b: number) {
  if (a > b) return a;
  if (b > a) return b;
  if (a === b) return 1 / a < 0 ? b : a;
  return NaN;
}

function min(...values: number[]) {
  let result = Infinity;
  for (const value of values) result = minPair(result, value);
  return result;
}

function max(...values: number[]) {
  let result = -Infinity;
  for (const value of values) result = maxPair(result, value);
  return result;
}

export const sharedMath = Object.freeze({ sin, cos, atan2, exp, hypot, round, min, max });
