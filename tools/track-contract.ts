// U0.5 track contract (docs/plans/pending/unity-u0-u1-delivery.md): every registered TrackDefinition as engine-neutral,
// versioned JSON for the Unity port. `node tools/export-tracks.mjs` writes fixtures/reference/tracks/;
// tests/unit/reference-tracks.test.ts checks that the files are current, load back into tracks equal to the registered
// ones (and race identically), and validate against fixtures/reference/tracks/track.schema.json (hand-written).
import { Buffer } from 'node:buffer';
import { circuits, phoneDrawingSectors } from '../src/content/circuits';
import { roadEdges } from '../src/core/road-geometry';
import { GATE_RULES } from '../src/core/start-finish';
import type { Point, TerrainSurface, TrackDefinition } from '../src/core/types';

/** Bump when the JSON layout changes (not when a track changes: each file carries its own track version). */
export const TRACK_CONTRACT_VERSION = 1;
export const TRACKS_DIR = 'fixtures/reference/tracks/';
export const SCHEMA_FILE = 'track.schema.json';
export const HEIGHTS_ENCODING = 'float32le-base64';
/** Circuits missing from phoneDrawingSectors draw in one stroke (src/content/circuits.ts). */
export const DEFAULT_PHONE_DRAWING_SECTORS = 1;

export interface EncodedHeights { encoding: typeof HEIGHTS_ENCODING; count: number; data: string }
type ContractTerrain = Omit<TerrainSurface, 'heights'> & { heights: EncodedHeights };
export type ContractTrack = Omit<TrackDefinition, 'terrain'> & { terrain?: ContractTerrain };
type Edges = [Point[], Point[]];
export interface TrackContract {
  $schema: string;
  contract: number;
  id: string;
  version: number;
  phoneDrawingSectors: number;
  track: ContractTrack;
  derived: { roadEdges: Edges; branchEdges: Record<string, Edges> };
}
export interface TrackContractIndex {
  $schema: string;
  contract: number;
  units: string;
  gateRules: typeof GATE_RULES;
  defaultPhoneDrawingSectors: number;
  circuits: { id: string; version: number; name: string; file: string }[];
}

/** Exact little-endian float32 bytes as base64 (the C# side: Convert.FromBase64String + BitConverter/MemoryMarshal). */
export function encodeHeights(heights: Float32Array): EncodedHeights {
  const view = new DataView(new ArrayBuffer(heights.length * 4));
  heights.forEach((value, i) => {
    if (!Number.isFinite(value)) throw new Error(`terrain.heights[${i}] is ${value}`);
    view.setFloat32(i * 4, value, true);
  });
  return { encoding: HEIGHTS_ENCODING, count: heights.length, data: Buffer.from(view.buffer).toString('base64') };
}

export function decodeHeights(encoded: EncodedHeights): Float32Array {
  if (encoded.encoding !== HEIGHTS_ENCODING) throw new Error(`unknown heights encoding ${encoded.encoding}`);
  const bytes = Buffer.from(encoded.data, 'base64');
  if (bytes.length !== encoded.count * 4) throw new Error(`heights: ${bytes.length} bytes for ${encoded.count} values`);
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  return Float32Array.from({ length: encoded.count }, (_, i) => view.getFloat32(i * 4, true));
}

/**
 * Plain-data copy for JSON. Object keys whose value is undefined are left out (JSON has no undefined); shared objects
 * become separate copies (core only keys caches on identity). Anything else that JSON cannot carry exactly throws.
 */
function plain(value: unknown, path: string): unknown {
  if (value === null || typeof value === 'string' || typeof value === 'boolean') return value;
  if (typeof value === 'number') {
    if (!Number.isFinite(value)) throw new Error(`${path} is ${value}`);
    return value;
  }
  if (Array.isArray(value)) return value.map((item, i) => {
    if (item === undefined) throw new Error(`${path}[${i}] is undefined`);
    return plain(item, `${path}[${i}]`);
  });
  if (typeof value === 'object' && Object.getPrototypeOf(value) === Object.prototype) {
    const out: Record<string, unknown> = {};
    for (const [key, item] of Object.entries(value)) if (item !== undefined) out[key] = plain(item, `${path}.${key}`);
    return out;
  }
  throw new Error(`${path} is not plain data (${Object.prototype.toString.call(value)})`);
}

export function trackToContract(track: TrackDefinition): TrackContract {
  const { terrain, ...rest } = track;
  const data = plain(rest, 'track') as ContractTrack;
  if (terrain) {
    const { heights, ...grid } = terrain;
    if (!(heights instanceof Float32Array) || heights.length !== grid.cols * grid.rows) throw new Error(`${track.id}: terrain.heights is not a ${grid.cols}x${grid.rows} Float32Array`);
    data.terrain = { ...(plain(grid, 'track.terrain') as Omit<TerrainSurface, 'heights'>), heights: encodeHeights(heights) };
  }
  const branchEdges: Record<string, Edges> = {};
  for (const lane of track.hopShortcuts ?? []) branchEdges[lane.id] = roadEdges(lane.branch, lane.width, false);
  for (const jump of track.jumps ?? []) if (jump.branch.length > 1) branchEdges[jump.id] = roadEdges(jump.branch, jump.width, false);
  return {
    $schema: SCHEMA_FILE,
    contract: TRACK_CONTRACT_VERSION,
    id: track.id,
    version: track.version,
    phoneDrawingSectors: phoneDrawingSectors[track.id] ?? DEFAULT_PHONE_DRAWING_SECTORS,
    track: data,
    derived: plain({ roadEdges: roadEdges(track.centerline, track.roadWidth), branchEdges }, 'derived') as TrackContract['derived'],
  };
}

/** Loads a contract back into a TrackDefinition (the registered tracks also publish frozen barrier arrays). */
export function contractToTrack(contract: TrackContract): TrackDefinition {
  if (contract.contract !== TRACK_CONTRACT_VERSION) throw new Error(`track contract ${contract.contract}, expected ${TRACK_CONTRACT_VERSION}`);
  const { terrain, ...rest } = structuredClone(contract.track);
  const track: TrackDefinition = { ...rest, barriers: Object.freeze(rest.barriers) };
  if (terrain) track.terrain = { ...terrain, heights: decodeHeights(terrain.heights) };
  return track;
}

export function trackContractIndex(): TrackContractIndex {
  return {
    $schema: `${SCHEMA_FILE}#/$defs/index`,
    contract: TRACK_CONTRACT_VERSION,
    units: 'Metres and seconds. Ground plane x/z, height y (up). Heightfield cell (col, row) is at (minX + col*cell, minZ + row*cell), stored row-major.',
    gateRules: { ...GATE_RULES },
    defaultPhoneDrawingSectors: DEFAULT_PHONE_DRAWING_SECTORS,
    circuits: circuits.map(c => ({ id: c.id, version: c.track.version, name: c.track.name, file: `${c.id}.json` })),
  };
}

const number = (value: number) => Object.is(value, -0) ? '-0' : JSON.stringify(value);
const leaf = (value: unknown) => value === null || typeof value !== 'object';
const scalar = (value: unknown) => typeof value === 'number' ? number(value) : JSON.stringify(value);

/**
 * Stable, diffable JSON: containers that hold only scalars (points, number pairs, number lists) stay on one line,
 * everything else gets one entry per line. -0 is written as -0 (JSON.parse and .NET both read it back as -0).
 */
export function formatJson(value: unknown, indent = ''): string {
  if (leaf(value)) return scalar(value);
  const entries: [string | null, unknown][] = Array.isArray(value) ? value.map(v => [null, v]) : Object.entries(value as object);
  const open = Array.isArray(value) ? '[' : '{', close = Array.isArray(value) ? ']' : '}';
  if (!entries.length) return open + close;
  const item = ([key, v]: [string | null, unknown], inner: string) => (key === null ? '' : `${JSON.stringify(key)}: `) + formatJson(v, inner);
  if (entries.every(([, v]) => leaf(v))) return open + entries.map(e => item(e, '')).join(', ') + close;
  const inner = `${indent}  `;
  return `${open}\n${entries.map(e => inner + item(e, inner)).join(',\n')}\n${indent}${close}`;
}

/** Every generated file under TRACKS_DIR (relative name → text). The schema and README are hand-written. */
export function trackContractFiles(): Record<string, string> {
  const files: Record<string, string> = { 'index.json': `${formatJson(trackContractIndex())}\n` };
  for (const circuit of circuits) files[`${circuit.id}.json`] = `${formatJson(trackToContract(circuit.track))}\n`;
  return files;
}
