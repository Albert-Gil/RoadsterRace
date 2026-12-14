import { readdirSync, readFileSync, statSync } from 'node:fs';
import { Buffer } from 'node:buffer';
import { describe, expect, test } from 'vitest';
import { circuits, phoneDrawingSectors } from '../../src/content/circuits';
import { LocalRace } from '../../src/core/local-race';
import { compileRoute, createPracticeSamples } from '../../src/core/route';
import { GATE_RULES } from '../../src/core/start-finish';
import type { CompiledRoute, TrackDefinition } from '../../src/core/types';
import { stateHash } from '../../tools/duel-audit/net-corpus';
import {
  contractToTrack, decodeHeights, encodeHeights, SCHEMA_FILE, TRACK_CONTRACT_VERSION, trackContractFiles, trackToContract,
  type TrackContract, type TrackContractIndex,
} from '../../tools/track-contract';

// U0.5: the track contract in fixtures/reference/tracks/ is current, loads back into tracks equal to the registered
// ones, races identically, and validates against its hand-written JSON Schema. After a track change, run
// `node tools/export-tracks.mjs` and then `node tools/reference-manifest.mjs`.
const dir = new URL('../../fixtures/reference/tracks/', import.meta.url);
const text = (name: string) => readFileSync(new URL(name, dir), 'utf8').replace(/\r\n/g, '\n');
const contractOf = (id: string) => JSON.parse(text(`${id}.json`)) as TrackContract;
const index = JSON.parse(text('index.json')) as TrackContractIndex;
const schema = JSON.parse(text(SCHEMA_FILE)) as Schema;

/** Exact data comparison: numbers by Object.is (so -0 and NaN count), keys whose value is undefined count as absent. */
function dataDifferences(expected: unknown, actual: unknown, path = 'track', out: string[] = []): string[] {
  if (out.length >= 10) return out;
  if (expected instanceof Float32Array || actual instanceof Float32Array) {
    if (!(expected instanceof Float32Array && actual instanceof Float32Array) || expected.length !== actual.length) out.push(`${path}: Float32Array shape`);
    else for (let i = 0; i < expected.length && out.length < 10; i++) if (!Object.is(expected[i], actual[i])) out.push(`${path}[${i}]: ${expected[i]} vs ${actual[i]}`);
  } else if (Array.isArray(expected) || Array.isArray(actual)) {
    if (!Array.isArray(expected) || !Array.isArray(actual) || expected.length !== actual.length) out.push(`${path}: array length`);
    else expected.forEach((item, i) => dataDifferences(item, actual[i], `${path}[${i}]`, out));
  } else if (expected && actual && typeof expected === 'object' && typeof actual === 'object') {
    const keys = (o: object) => Object.entries(o).filter(([, v]) => v !== undefined).map(([k]) => k).sort();
    const a = keys(expected), b = keys(actual);
    if (a.join() !== b.join()) out.push(`${path}: keys [${a}] vs [${b}]`);
    else for (const key of a) dataDifferences((expected as Record<string, unknown>)[key], (actual as Record<string, unknown>)[key], `${path}.${key}`, out);
  } else if (!Object.is(expected, actual)) out.push(`${path}: ${String(expected)} vs ${String(actual)}`);
  return out;
}

// --- Minimal JSON Schema (2020-12) validator for the keywords track.schema.json uses; unknown keywords throw. ---------
type Schema = Record<string, unknown>;
const ANNOTATIONS = new Set(['$schema', '$id', 'title', 'description', '$comment', '$defs']);
const KEYWORDS = new Set(['$ref', 'type', 'properties', 'required', 'additionalProperties', 'items', 'minItems', 'maxItems', 'enum', 'const', 'minimum', 'maximum', 'exclusiveMinimum', 'pattern']);
const jsonType = (v: unknown) => v === null ? 'null' : Array.isArray(v) ? 'array' : typeof v === 'number' && Number.isInteger(v) ? 'integer' : typeof v;
function resolve(ref: string): Schema {
  if (!ref.startsWith('#/')) throw new Error(`only local $ref is supported: ${ref}`);
  const target = ref.slice(2).split('/').reduce<unknown>((node, key) => (node as Schema | undefined)?.[key], schema);
  if (!target || typeof target !== 'object') throw new Error(`unresolved $ref ${ref}`);
  return target as Schema;
}
function validate(rule: Schema, value: unknown, path = '$', errors: string[] = []): string[] {
  const type = jsonType(value), object = type === 'object' ? value as Record<string, unknown> : null;
  for (const [keyword, arg] of Object.entries(rule)) {
    if (ANNOTATIONS.has(keyword)) continue;
    if (!KEYWORDS.has(keyword)) throw new Error(`unsupported schema keyword ${keyword}`);
    const properties = (rule.properties ?? {}) as Record<string, Schema>;
    if (keyword === '$ref') validate(resolve(arg as string), value, path, errors);
    else if (keyword === 'type' && !(arg === type || (arg === 'number' && type === 'integer'))) errors.push(`${path}: type ${type}, expected ${arg}`);
    else if (keyword === 'properties' && object) for (const [key, sub] of Object.entries(properties)) { if (key in object) validate(sub, object[key], `${path}.${key}`, errors); }
    else if (keyword === 'required' && object) for (const key of arg as string[]) { if (!(key in object)) errors.push(`${path}: required ${key}`); }
    else if (keyword === 'additionalProperties' && object) for (const key of Object.keys(object)) {
      if (key in properties) continue;
      if (arg === false) errors.push(`${path}: additional property ${key}`);
      else validate(arg as Schema, object[key], `${path}.${key}`, errors);
    }
    else if (keyword === 'items' && Array.isArray(value)) value.forEach((item, i) => validate(arg as Schema, item, `${path}[${i}]`, errors));
    else if (keyword === 'minItems' && Array.isArray(value) && value.length < (arg as number)) errors.push(`${path}: fewer than ${arg} items`);
    else if (keyword === 'maxItems' && Array.isArray(value) && value.length > (arg as number)) errors.push(`${path}: more than ${arg} items`);
    else if (keyword === 'enum' && !(arg as unknown[]).includes(value)) errors.push(`${path}: ${JSON.stringify(value)} not in enum`);
    else if (keyword === 'const' && value !== arg) errors.push(`${path}: ${JSON.stringify(value)}, expected ${JSON.stringify(arg)}`);
    else if (keyword === 'minimum' && typeof value === 'number' && value < (arg as number)) errors.push(`${path}: below ${arg}`);
    else if (keyword === 'maximum' && typeof value === 'number' && value > (arg as number)) errors.push(`${path}: above ${arg}`);
    else if (keyword === 'exclusiveMinimum' && typeof value === 'number' && value <= (arg as number)) errors.push(`${path}: not above ${arg}`);
    else if (keyword === 'pattern' && typeof value === 'string' && !new RegExp(arg as string, 'u').test(value)) errors.push(`${path}: does not match ${arg}`);
  }
  return errors;
}
/** Every schema node, so unsupported keywords and dangling $refs fail even where no fixture reaches them. */
function schemaNodes(node: Schema, out: Schema[] = []): Schema[] {
  out.push(node);
  for (const key of ['properties', '$defs']) for (const sub of Object.values((node[key] ?? {}) as Record<string, Schema>)) schemaNodes(sub, out);
  for (const key of ['items', 'additionalProperties']) if (node[key] && typeof node[key] === 'object') schemaNodes(node[key] as Schema, out);
  return out;
}

/** Two practice lines (seat 1 takes the first Hop lane when there is one), as in the NET corpus. */
const practiceLines = (track: TrackDefinition) =>
  [0, 1].map(seat => createPracticeSamples(track, 7 + seat * 0.15, seat === 1 ? track.hopShortcuts?.[0]?.id ?? false : false));
const practiceRoutes = (track: TrackDefinition) => practiceLines(track).map(samples => {
  const result = compileRoute(samples, track);
  if (!result.ok) throw new Error(`${track.id}: ${result.message}`);
  return result.route;
});
/** State hash v1 before the first step and after each of 900 steps (15 s: grid, ghost period, Thrust and Hop presses). */
function raceHashes(track: TrackDefinition, routes: CompiledRoute[]) {
  const race = new LocalRace(routes, track, 1, 0), out = [stateHash(race)];
  while (race.tick < 900 && !race.finished) {
    if (race.tick === 330) race.pressHop(1);
    if (race.tick === 360) race.pressThrust(0);
    if (race.tick === 600) race.pressHop(0);
    race.step(); race.drainEvents(); out.push(stateHash(race));
  }
  return out;
}

describe('track contract (U0.5)', () => {
  test('the committed files are current (run node tools/export-tracks.mjs)', () => {
    const files = trackContractFiles();
    expect(readdirSync(dir).sort()).toEqual([...Object.keys(files), SCHEMA_FILE, 'README.md'].sort());
    for (const [name, expected] of Object.entries(files)) expect(text(name), name).toBe(expected);
  });

  test('the index lists every registered circuit and the global gate rules', () => {
    expect(index.contract).toBe(TRACK_CONTRACT_VERSION);
    expect(index.circuits).toEqual(circuits.map(c => ({ id: c.id, version: c.track.version, name: c.track.name, file: `${c.id}.json` })));
    expect(index.gateRules).toEqual({ ...GATE_RULES });
  });

  test.each(circuits.map(c => [c.id, c.track] as const))('%s loads back into the registered track', (id, track) => {
    const contract = contractOf(id);
    expect([contract.id, contract.version, contract.contract]).toEqual([track.id, track.version, TRACK_CONTRACT_VERSION]);
    expect(contract.phoneDrawingSectors).toBe(phoneDrawingSectors[id] ?? 1);
    const loaded = contractToTrack(contract);
    expect(dataDifferences(track, loaded)).toEqual([]);
    expect(Object.isFrozen(loaded.barriers)).toBe(true);
    if (track.terrain) expect(Buffer.from(loaded.terrain!.heights.buffer).equals(Buffer.from(track.terrain.heights.buffer))).toBe(true);
  });

  test.each(circuits.map(c => [c.id, c.track] as const))('%s compiles and races identically from the contract', (id, track) => {
    const loaded = contractToTrack(contractOf(id));
    expect(dataDifferences(practiceLines(track), practiceLines(loaded), 'samples')).toEqual([]);
    const original = practiceRoutes(track), fromContract = practiceRoutes(loaded);
    expect(dataDifferences(original, fromContract, 'routes')).toEqual([]);
    expect(raceHashes(loaded, fromContract)).toEqual(raceHashes(track, original));
  }, 120_000);

  test('the schema uses only supported keywords and every $ref resolves', () => {
    for (const node of schemaNodes(schema)) {
      for (const keyword of Object.keys(node)) if (!ANNOTATIONS.has(keyword)) expect(KEYWORDS, keyword).toContain(keyword);
      if (typeof node.$ref === 'string') expect(() => resolve(node.$ref as string)).not.toThrow();
    }
  });

  test.each(circuits.map(c => [c.id] as const))('%s validates against the schema', id => {
    expect(validate(schema, contractOf(id))).toEqual([]);
  });

  test('the index validates against the schema', () => {
    expect(validate(resolve('#/$defs/index'), index)).toEqual([]);
  });

  describe('negative controls', () => {
    const base = () => structuredClone(contractOf('santa-monica')) as unknown as { track: Record<string, unknown> & { barriers: Record<string, unknown>[] } } & Record<string, unknown>;
    test('the schema rejects a missing field, a wrong type, an extra property and an unknown barrier kind', () => {
      const missing = base(); delete missing.track.length;
      const wrongType = base(); wrongType.track.roadWidth = '16';
      const extra = base(); extra.track.drawingHint = true;
      const kind = base(); kind.track.barriers[0].kind = 'lava';
      expect(validate(schema, missing)).toEqual(['$.track: required length']);
      expect(validate(schema, wrongType)).toEqual(['$.track.roadWidth: type string, expected number']);
      expect(validate(schema, extra)).toEqual(['$.track: additional property drawingHint']);
      expect(validate(schema, kind)).toEqual(['$.track.barriers[0].kind: "lava" not in enum']);
    });
    test('the comparison notices -0, a changed point and a changed height', () => {
      const track = circuits.find(c => c.id === 'snowy-tahoe')!.track;
      const loaded = contractToTrack(contractOf('snowy-tahoe'));
      loaded.centerline[5] = { ...loaded.centerline[5], x: loaded.centerline[5].x + 1e-12 };
      loaded.terrain!.heights[100] += 0.001;
      expect(dataDifferences(track, loaded)).toEqual([expect.stringMatching(/^track\.centerline\[5\]\.x: /), expect.stringMatching(/^track\.terrain\.heights\[100\]: /)]);
      expect(dataDifferences({ z: 0 }, { z: -0 })).toEqual(['track.z: 0 vs 0']);
    });
    test('the race comparison notices a changed track (car width)', () => {
      const track = circuits[0].track, loaded = contractToTrack(contractOf(track.id));
      loaded.carWidth += 0.05;
      const original = raceHashes(track, practiceRoutes(track)), changed = raceHashes(loaded, practiceRoutes(loaded));
      expect(changed.length).toBeGreaterThan(1);
      expect(changed).not.toEqual(original);
    });
    test('the exporter refuses data JSON cannot carry exactly', () => {
      const track = circuits[0].track;
      expect(() => trackToContract({ ...track, length: Number.NaN })).toThrow('track.length is NaN');
      expect(() => trackToContract({ ...track, roadWidth: Infinity })).toThrow('track.roadWidth is Infinity');
      expect(() => trackToContract({ ...track, start: new Map() as never })).toThrow('track.start is not plain data');
      expect(() => trackToContract({ ...track, distances: [0, undefined as never] })).toThrow('track.distances[1] is undefined');
    });
    test('heights decode exactly and reject a wrong length', () => {
      const values = Float32Array.from([0, -0, 1.5, -12.25, 3.4028234663852886e38, 1e-45]);
      expect(dataDifferences(values, decodeHeights(encodeHeights(values)))).toEqual([]);
      expect(() => decodeHeights({ ...encodeHeights(values), count: 7 })).toThrow('24 bytes for 7 values');
    });
  });

  test('all reference fixtures stay within the 5 MB budget (text counted with LF line ends)', () => {
    const size = (url: URL): number => statSync(url).isDirectory()
      ? readdirSync(url).reduce((sum, name) => sum + size(new URL(statSync(new URL(name, url)).isDirectory() ? `${name}/` : name, url)), 0)
      : /\.(json|md)$/.test(url.pathname) ? Buffer.byteLength(readFileSync(url, 'utf8').replace(/\r\n/g, '\n')) : statSync(url).size;
    expect(size(new URL('../../fixtures/reference/', import.meta.url))).toBeLessThanOrEqual(5 * 1024 * 1024);
  });
});
