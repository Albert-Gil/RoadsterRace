import { execFileSync } from 'node:child_process';
import { expect, it } from 'vitest';

it('reproduces all ten geometry vector files under the isolated Q146 twin', () => {
  const report = execFileSync(process.execPath, [
    '--experimental-transform-types', 'tools/determinism/record-query-vectors.mjs',
  ], { encoding: 'utf8' });
  expect(report.trim().split(/\r?\n/)).toHaveLength(10);
}, 60_000);
