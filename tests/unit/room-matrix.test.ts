import { describe, expect, it } from 'vitest';
// @ts-expect-error -- plain ESM tool module without type declarations
import { parseRoomMatrix, runLabel } from '../../tools/duel-audit/room-matrix.mjs';

describe('audit room matrix (DUEL_AUDIT_MATRIX)', () => {
  it('keeps each room\'s own circuit in a concurrent run (Gate B 2026-12-06 ran Golden Gate twice)', () => {
    const runs = parseRoomMatrix('coastal-launch:6+coastal-launch:4,golden-gate:6+coastal-launch:4');
    expect(runs).toEqual([
      [{ circuit: 'coastal-launch', seats: 6 }, { circuit: 'coastal-launch', seats: 4 }],
      [{ circuit: 'golden-gate', seats: 6 }, { circuit: 'coastal-launch', seats: 4 }],
    ]);
    expect(runLabel(runs[1])).toBe('golden-gate:6+coastal-launch:4');
  });
  it('reads single rooms and ignores spaces and empty runs', () => {
    expect(parseRoomMatrix(' santa-monica:4 ,, coastal-launch:2 ')).toEqual([[{ circuit: 'santa-monica', seats: 4 }], [{ circuit: 'coastal-launch', seats: 2 }]]);
  });
  it('rejects a room without a whole seat count', () => {
    for (const bad of ['coastal-launch', 'coastal-launch:x', 'coastal-launch:0', ':4', 'coastal-launch:4:1']) expect(() => parseRoomMatrix(bad)).toThrow(/circuit:seats/);
  });
});
