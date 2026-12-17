import { describe, expect, it } from 'vitest';
import { runDeterministicTask } from '../../tools/determinism/harness';
import { sharedMath } from '../../tools/determinism/shared-math';
import trackIndex from '../../fixtures/reference/tracks/index.json';

const task = new URL('./determinism-task.ts', import.meta.url);

describe('isolated Q146 harness', () => {
  it('uses the native-realized registry throughout route, race and CPU work', async () => {
    const native = Object.fromEntries(Object.keys(sharedMath).map(name => [name, Reflect.get(Math, name)]));
    const run = runDeterministicTask<Record<string, string>>(task, false);
    for (const [name, value] of Object.entries(native)) expect(Reflect.get(Math, name)).toBe(value);
    const { result, trackChecksums } = await run;
    expect(Object.keys(trackChecksums)).toEqual(trackIndex.circuits.map(circuit => circuit.id));
    expect(Object.keys(trackChecksums)).toHaveLength(10);
    expect(Object.values(trackChecksums)).toEqual(Array(10).fill(expect.stringMatching(/^[0-9a-f]{64}$/)));
    expect(result).toEqual({ 'snowy-tahoe': expect.stringMatching(/^[0-9a-f]{16}$/),
      'capitan-yosemite': expect.stringMatching(/^[0-9a-f]{16}$/) });
    for (const [name, value] of Object.entries(native)) expect(Reflect.get(Math, name)).toBe(value);
  }, 60_000);

  it('rejects a geometry drift even if the task returns successfully', async () => {
    await expect(runDeterministicTask(task, true)).rejects.toThrow(
      'Canonical track checksum mismatch for snowy-tahoe after injection',
    );
  }, 60_000);
});
