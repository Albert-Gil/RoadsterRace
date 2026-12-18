import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { sharedMath } from './shared-math.ts';

export const vectorFile = new URL('../../fixtures/net/math-vectors/q146-v1.bin.gz', import.meta.url);
export const magic = 'Q146VEC1';
export const operations = ['sin', 'cos', 'atan2', 'exp', 'hypot', 'round', 'min', 'max'] as const;
export const sections = ['edges', 'corpus', 'sweep'] as const;
export type Operation = typeof operations[number];
export type Vector = [operation: Operation, args: number[]];

export function evaluate(operation: Operation, args: number[]) {
  if (operation === 'min' || operation === 'max') return sharedMath[operation](...args);
  if (operation === 'atan2' || operation === 'hypot') return sharedMath[operation](args[0], args[1]);
  return sharedMath[operation](args[0]);
}

export function checkResult(expected: number, actual: number, context: string) {
  // Object.is equates NaNs by class and distinguishes the two zeros.
  if (Object.is(expected, actual)) return;
  const bits = (value: number) => {
    const bytes = Buffer.alloc(8);
    bytes.writeDoubleBE(value);
    return bytes.toString('hex');
  };
  throw new Error(`${context}: expected ${bits(expected)}, got ${bits(actual)}`);
}

export function verifyMathVectors(data = gunzipSync(readFileSync(vectorFile))) {
  if (data.toString('ascii', 0, magic.length) !== magic) throw new Error('Invalid Q146 vector header');
  let offset = magic.length;
  return Object.fromEntries(sections.map(section => {
    const count = data.readUInt32LE(offset);
    offset += 4;
    const counts = Object.fromEntries(operations.map(operation => [operation, 0])) as Record<Operation, number>;
    for (let row = 0; row < count; row++) {
      const operation = operations[data.readUInt8(offset)];
      const arity = data.readUInt16LE(offset + 1);
      offset += 3;
      const valid = operation === 'min' || operation === 'max' ? arity <= 626
        : operation === 'atan2' || operation === 'hypot' ? arity === 2 : arity === 1;
      if (!operation || !valid) throw new Error(`Invalid Q146 vector ${section}/${row}`);
      const args = new Array<number>(arity);
      for (let i = 0; i < arity; i++, offset += 8) args[i] = data.readDoubleLE(offset);
      const expected = data.readDoubleLE(offset);
      offset += 8;
      const actual = evaluate(operation, args);
      if (!Object.is(expected, actual)) checkResult(expected, actual, `${section}/${row} ${operation}/${arity}`);
      counts[operation]++;
    }
    if (section === 'sweep' && offset !== data.length) throw new Error('Trailing bytes in Q146 vector file');
    return [section, counts];
  }));
}
