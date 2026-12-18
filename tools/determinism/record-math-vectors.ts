// node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/determinism/record-math-vectors.ts
import { readFileSync, writeFileSync } from 'node:fs';
import { gunzipSync, gzipSync } from 'node:zlib';
import { replayRace, type CorpusRace } from '../duel-audit/net-corpus.ts';
import { evaluate, magic, operations, vectorFile, type Vector } from './math-vectors.ts';

const cases = ['coastal-launch-2p-1l-hazard', 'golden-gate-4p-1l', 'snowy-tahoe-1p-1l', 'capitan-yosemite-1p-1l'];
const storage = Buffer.alloc(8);

function fromBits(bits: bigint) {
  storage.writeBigUInt64LE(bits);
  return storage.readDoubleLE();
}

function near(value: number, offset: number) {
  storage.writeDoubleLE(value);
  return fromBits(storage.readBigUInt64LE() + BigInt(offset));
}

function* edges(): Generator<Vector> {
  const tiny = Number.MIN_VALUE;
  const huge = Number.MAX_VALUE;
  const signedNaN = fromBits(0xfff8000000000146n);
  const special = [0, -0, tiny, -tiny, 2 ** -1022, -(2 ** -1022), huge, -huge, Infinity, -Infinity, NaN, signedNaN];
  for (const operation of ['sin', 'cos', 'exp', 'round'] as const) {
    for (const x of special) yield [operation, [x]];
  }
  for (const operation of ['atan2', 'hypot', 'min', 'max'] as const) {
    for (const x of [...special, 1, -1]) for (const y of [...special, 1, -1]) yield [operation, [x, y]];
  }
  for (const [x, y] of [[3, 4], [3 * tiny, 4 * tiny], [3e299, 4e299], [3e-299, 4e-299], [1e-135, 1e-135], [1e150, 1e150]]) {
    yield ['hypot', [x, y]];
    yield ['hypot', [-y, x]];
  }
  for (const x of [Math.PI / 4, Math.PI / 2, 222, 1647099, -1647099, 6381956970095103 * 2 ** 797]) {
    for (const delta of [-2, -1, 0, 1, 2]) {
      yield ['sin', [near(x, delta)]];
      yield ['cos', [near(x, delta)]];
    }
  }
  for (const x of [-745.1332191019411, -708.3964185322641, -49.5, 709.782712893384]) {
    for (const delta of [-2, -1, 0, 1, 2]) yield ['exp', [near(x, delta)]];
  }
  for (const x of [-4503599627370495.5, -2.5, -1.5, -0.5, 0.5, 1.5, 2.5, 4503599627370495.5]) {
    for (const delta of [-1, 0, 1]) yield ['round', [near(x, delta)]];
  }
  for (const x of [-0.499, -0.25, -0.001]) yield ['round', [x]];
  for (const operation of ['min', 'max'] as const) {
    yield [operation, []];
    yield [operation, [0, -0, 0]];
    yield [operation, [-0, 0, -0, 0, -0]];
    for (const arity of [1, 2, 3, 5, 6, 625, 626]) {
      const args = Array.from({ length: arity }, (_, i) => i % 2 ? -0 : 0);
      yield [operation, args];
      yield [operation, [NaN, ...args.slice(1)]];
      yield [operation, [...args.slice(1), signedNaN]];
    }
  }
}

function capture(): Vector[] {
  const rows: Vector[] = [];
  for (const id of cases) {
    const file = new URL(`../../fixtures/net/corpus/${id}.json.gz`, import.meta.url);
    const race = JSON.parse(gunzipSync(readFileSync(file)).toString('utf8')) as CorpusRace;
    const descriptors = operations.map(operation => Object.getOwnPropertyDescriptor(Math, operation)!);
    const before = rows.length;
    try {
      for (const [index, operation] of operations.entries()) {
        const native = descriptors[index].value as (...args: number[]) => number;
        let calls = 0;
        Object.defineProperty(Math, operation, { ...descriptors[index], value: (...args: number[]) => {
          calls++;
          if (calls <= 16 || calls % 8191 === 0) rows.push([operation, args]);
          return native(...args);
        } });
      }
      const divergence = replayRace(race);
      if (divergence) throw new Error(`${id} diverged at tick ${divergence.tick}`);
    } finally {
      operations.forEach((op, index) => Object.defineProperty(Math, op, descriptors[index]));
    }
    console.log(`${id}: ${race.ticks} ticks verified, ${rows.length - before} captured calls`);
  }
  return rows;
}

function* sweep(): Generator<Vector> {
  let seed = 0x1462026;
  const unit = () => {
    seed ^= seed << 13;
    seed ^= seed >>> 17;
    seed ^= seed << 5;
    return (seed >>> 0) / 0x100000000;
  };
  const signed = () => 2 * unit() - 1;
  const wide = () => signed() * 2 ** (Math.floor(unit() * 2098) - 1074);
  const adjacent = (x: number) => near(x, Math.floor(unit() * 7) - 3);

  for (let i = 0; i < 131_072; i++) {
    yield ['sin', [i % 3 === 0 ? signed() * 222 : i % 3 === 1 ? wide() : adjacent((i + 1) * (Math.PI / 2))]];
    yield ['cos', [i % 3 === 0 ? signed() * 11.3 : i % 3 === 1 ? wide() : adjacent(-(i + 1) * (Math.PI / 2))]];
    yield ['exp', [i % 3 === 0 ? -unit() * 49.5 : i % 3 === 1 ? signed() * 746 : adjacent(((i % 2098) - 1074.5) * Math.LN2)]];
    const x = signed() * 43, y = signed() * 43;
    yield ['atan2', i % 2 ? [x, y] : [wide(), wide()]];
    const scale = 2 ** ((i % 2046) - 1022);
    yield ['hypot', i % 2 ? [signed() * 413, signed() * 413] : [signed() * scale, signed() * scale]];
    yield ['round', [i % 4 === 0 ? adjacent(i - 65536.5) : signed() * (i % 4 === 1 ? 1 : 2 ** 52)]];
    const args = [x, y, wide(), wide(), wide()].slice(0, [2, 3, 5][i % 3]);
    yield ['min', args];
    yield ['max', args];
  }
}

const batches = [[...edges()], capture(), sweep()] as const;
const counts = [batches[0].length, batches[1].length, 8 * 131_072];
// Compute size without retaining the million generated argument arrays.
const measuredSize = batches.slice(0, 2).flatMap(batch => [...batch]).reduce((size, [, args]) => size + 11 + 8 * args.length, 0);
const data = Buffer.alloc(magic.length + 4 * counts.length + measuredSize + 131_072 * (8 * 11 + 8 * 18));
let offset = data.write(magic);
for (const [index, rows] of batches.entries()) {
  offset = data.writeUInt32LE(counts[index], offset);
  let written = 0;
  for (const [op, args] of rows) {
    offset = data.writeUInt8(operations.indexOf(op), offset);
    offset = data.writeUInt16LE(args.length, offset);
    for (const value of args) offset = data.writeDoubleLE(value, offset);
    offset = data.writeDoubleLE(evaluate(op, args), offset);
    written++;
  }
  if (written !== counts[index]) throw new Error(`Unexpected vector count in section ${index}`);
}
writeFileSync(vectorFile, gzipSync(data.subarray(0, offset), { level: 9 }));
console.log(`Edges, corpus, sweep: ${counts.join(', ')}`);
