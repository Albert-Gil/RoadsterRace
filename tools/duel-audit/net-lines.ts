/**
 * NET-03.1.1: the drawn-line form of protocol version 2 (docs/NET_PROTOCOL_V1.md section 5.1): every sample as three
 * little-endian float64 numbers (x, z, ms) in one base64 text. It is exact, needs no decimal parsing on the device and
 * has a fixed size: 24 bytes, so 32 characters, per sample and never any padding.
 */
import type { DrawSample } from '../../src/core/types.ts';

/** The live room's limit on stroke points (server/duel-room.ts, readStroke). */
export const MAX_LINE_SAMPLES = 16_384;
export const SAMPLE_BYTES = 24, SAMPLE_CHARS = 32;
export type WireSample = readonly [x: number, z: number, ms: number];

/** The three values a `line` message carries; height, section and course position stay on the drawing device. */
export const wireSamples = (line: readonly DrawSample[]): WireSample[] => line.map(p => [p.x, p.z, p.time]);
export const drawSamples = (samples: readonly WireSample[]): DrawSample[] => samples.map(([x, z, time]) => ({ x, z, time }));

export function encodeLine(samples: readonly WireSample[]): string {
  const bytes = Buffer.alloc(samples.length * SAMPLE_BYTES);
  samples.forEach((sample, i) => sample.forEach((value, k) => bytes.writeDoubleLE(value, i * SAMPLE_BYTES + k * 8)));
  return bytes.toString('base64');
}

/** Why a text is not a line, or null. The size is checked before anything is decoded, so it bounds the decoded bytes. */
export function lineProblem(text: unknown): string | null {
  if (typeof text !== 'string') return 'line: not text';
  if (text.length > MAX_LINE_SAMPLES * SAMPLE_CHARS) return 'line: too many samples';
  if (!text.length || text.length % SAMPLE_CHARS) return 'line: length';
  if (!/^[A-Za-z0-9+/]+$/.test(text)) return 'line: not base64';
  const bytes = Buffer.from(text, 'base64');
  for (let at = 0; at < bytes.length; at += 8) if (!Number.isFinite(bytes.readDoubleLE(at))) return 'line: not a finite number';
  return null;
}

export function decodeLine(text: unknown): WireSample[] {
  const problem = lineProblem(text);
  if (problem) throw new Error(problem);
  const bytes = Buffer.from(text as string, 'base64');
  return Array.from({ length: bytes.length / SAMPLE_BYTES }, (_, i) =>
    [bytes.readDoubleLE(i * SAMPLE_BYTES), bytes.readDoubleLE(i * SAMPLE_BYTES + 8), bytes.readDoubleLE(i * SAMPLE_BYTES + 16)] as const);
}
