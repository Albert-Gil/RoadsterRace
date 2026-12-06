import { describe, expect, it } from 'vitest';
import { readFileSync } from 'node:fs';
import { circuits } from '../../src/content/circuits';

/** B33.4: the worker loads one track module per circuit, and every offered circuit has a loader under its own id. */
describe('line compiler worker loaders', () => {
  it('covers every circuit id and never imports the whole registry', () => {
    const source = readFileSync(new URL('../../server/line-compiler-worker.ts', import.meta.url), 'utf8');
    for (const circuit of circuits) expect(source).toContain(`${/^[a-z]+$/.test(circuit.id) ? circuit.id : `'${circuit.id}'`}: () => import(`);
    expect(source).not.toMatch(/content\/circuits/);
  });
});
