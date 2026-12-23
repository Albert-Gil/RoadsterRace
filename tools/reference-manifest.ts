// U0.2 reference manifest (docs/plans/pending/unity-u0-u1-delivery.md): every version, circuit, save key and protocol
// the Unity port must reproduce, plus content hashes of the fixture sets. `node tools/reference-manifest.mjs` writes
// fixtures/reference/manifest.json; tests/unit/reference-manifest.test.ts fails when code and manifest disagree.
// Reads source text for values that exist only as inline literals, so no browser-only module is imported.
import { createHash } from 'node:crypto';
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { RULES } from '../src/core/rules';
import { COMPILER_VERSION } from '../src/core/route';
import { COMPUTER_VERSION } from '../src/core/computer';
import { CONTACT_RULES } from '../src/core/vehicle-contact';
import { CHECKPOINT_VERSION } from '../src/core/simulation';
import { circuits } from '../src/content/circuits';
import { DUEL_PROTOCOL } from '../src/duels/protocol';
import { CUP_PROTOCOL } from '../src/cup/protocol';
import { STATE_HASH_VERSION } from './duel-audit/net-corpus';

const root = new URL('../', import.meta.url);
const MANIFEST_PATH = 'fixtures/reference/manifest.json';
/** Directories whose immediate subdirectories are fixture sets (later U0 rows add sets under fixtures/reference). */
const FIXTURE_ROOTS = ['fixtures/net', 'fixtures/reference'];

const text = (path: string) => readFileSync(new URL(path, root), 'utf8').replace(/\r\n/g, '\n');

/** The one number a pattern captures in a source file; throws when the code no longer has that shape. */
function sourceNumber(file: string, pattern: RegExp): number {
  const match = pattern.exec(text(file));
  if (!match) throw new Error(`${file}: ${pattern} not found; update tools/reference-manifest.ts`);
  return Number(match[1]);
}

export type SaveCategory = 'preferences' | 'progress' | 'records' | 'online-identity' | 'device';
export interface StorageKey { key: string; file: string; category: SaveCategory; payloadVersion: number | null; note: string }

/** Every web-storage key the client writes. payloadVersion is the `version` stored inside the value, if any. */
const LOCAL_STORAGE: readonly StorageKey[] = [
  { key: 'roadster-race.preferences.v1', file: 'src/presentation/race-settings.ts', category: 'preferences', payloadVersion: sourceNumber('src/presentation/race-settings.ts', /interface RacePreferences \{ version: (\d+);/), note: 'Driver names, paints, laps, circuit, ghost, drawing view' },
  { key: 'roadster-race.graphics.v1', file: 'src/presentation/graphics.ts', category: 'preferences', payloadVersion: null, note: 'Graphics tier and renderer choice' },
  { key: 'roadster.raceCamera', file: 'src/main.ts', category: 'preferences', payloadVersion: null, note: 'Race camera: Follow or Whole course' },
  { key: 'roadster.raceZoomFactor', file: 'src/main.ts', category: 'preferences', payloadVersion: null, note: 'Follow zoom as a factor of the circuit default span' },
  { key: 'roadster-duel-coach-v1', file: 'src/duels/coach.ts', category: 'preferences', payloadVersion: null, note: 'Private Race coach cards already seen' },
  { key: 'roadster-race.tournament.v1', file: 'src/presentation/tournament-storage.ts', category: 'progress', payloadVersion: sourceNumber('src/core/series.ts', /return \{ version: (\d+), rulesVersion: RULES\.version/), note: 'Saved championship (series schema; legacy tournament v1 accepted)' },
  { key: 'roadster-race.progression.v1', file: 'src/presentation/progression-storage.ts', category: 'progress', payloadVersion: sourceNumber('src/core/progression.ts', /interface Progression \{version:(\d+);/), note: 'Collection: medals and cups' },
  { key: 'roadster-race.challenges.v1', file: 'src/presentation/challenge-storage.ts', category: 'progress', payloadVersion: sourceNumber('src/core/challenges.ts', /interface ChallengeProgress \{ version: (\d+);/), note: 'Curated challenge stamps' },
  { key: 'roadster-duel-seat-v1', file: 'src/duels/seat.ts', category: 'online-identity', payloadVersion: null, note: 'Private Race seat reconnection token' },
  { key: 'roadster-duel-held-v1', file: 'src/duels/seat.ts', category: 'online-identity', payloadVersion: null, note: 'Up to three held Private Race seats' },
  { key: 'roadster-cup-tokens-v1', file: 'src/cup/client.ts', category: 'online-identity', payloadVersion: null, note: 'Speed Cup player tokens per cup' },
  { key: 'roadster-race-graphics-v3', file: 'src/main.ts', category: 'device', payloadVersion: null, note: 'Last online and local race rendering readings' },
  { key: 'roadster.ownPredict', file: 'src/main.ts', category: 'device', payloadVersion: null, note: 'SYNC-01 owner prediction opt-out (?ownPredict=0)' },
  { key: 'roadster.ownContactTrial', file: 'src/main.ts', category: 'device', payloadVersion: null, note: 'SYNC-01.7 predicted contact opt-in (?ownContact=1)' },
];
const SESSION_STORAGE: readonly StorageKey[] = [
  { key: 'roadster-stale-build-reload', file: 'src/app/stale-build.ts', category: 'device', payloadVersion: null, note: 'Time of the last stale-build reload (sessionStorage via main.ts)' },
];
/** `roadster` literals in storage files that are not storage keys. */
const NOT_KEYS: Record<string, string> = {
  'roadster.raceZoom': 'Older absolute zoom key, mentioned only as ignored',
  'roadster-motion.json': 'Asset file name',
};

function indexedDatabases() {
  const file = 'src/presentation/lap-storage.ts';
  const open = /indexedDB\.open\('([^']+)',\s*(\d+)\)/.exec(text(file));
  const store = /createObjectStore\('([^']+)',\s*\{\s*keyPath:\s*'([^']+)'/.exec(text(file));
  if (!open || !store) throw new Error(`${file}: IndexedDB open/store not found; update tools/reference-manifest.ts`);
  return [{
    database: open[1], version: Number(open[2]), stores: [{ name: store[1], keyPath: store[2] }], file, category: 'records' as SaveCategory,
    recordVersion: sourceNumber('src/core/lap-replay.ts', /interface LapRecord \{ ?version: ?(\d+);/),
    note: 'Time Trial fastest-lap records and ghost replays; key is trackId:trackVersion:rules:compiler',
  }];
}

/** Files that touch web storage (directly or through an injected `storage`), relative to the repository. */
function storageFiles(dir = 'src'): string[] {
  return readdirSync(new URL(`${dir}/`, root), { withFileTypes: true }).flatMap(entry => {
    const path = `${dir}/${entry.name}`;
    if (entry.isDirectory()) return storageFiles(path);
    return /\.ts$/.test(entry.name) && /localStorage|sessionStorage|indexedDB|storage\??:/.test(text(path)) ? [path] : [];
  });
}

/** Problems with the save inventory: a listed key missing from its file, or a storage literal nobody listed. */
export function saveInventoryProblems(): string[] {
  const problems: string[] = [];
  const listed = [...LOCAL_STORAGE, ...SESSION_STORAGE];
  for (const save of listed) if (!text(save.file).includes(`'${save.key}'`)) problems.push(`${save.key} is no longer a literal in ${save.file}`);
  const known = new Set([...listed.map(s => s.key), ...indexedDatabases().map(d => d.database), ...Object.keys(NOT_KEYS)]);
  for (const file of storageFiles()) {
    for (const match of text(file).matchAll(/['"`](roadster[-.][\w.-]*)['"`]/g)) {
      if (!known.has(match[1])) problems.push(`${file}: storage literal ${match[1]} is not in the reference manifest`);
    }
  }
  return problems;
}

/** Every valid native protocol fixture carries the same `v`; returns it. */
function netProtocolVersion(): number {
  const dir = 'fixtures/net/protocol/valid';
  const versions = new Set(readdirSync(new URL(`${dir}/`, root)).filter(f => f.endsWith('.json'))
    .map(f => (JSON.parse(text(`${dir}/${f}`)) as { v?: unknown }).v));
  if (versions.size !== 1) throw new Error(`${dir}: expected one protocol version, found ${[...versions].join(', ')}`);
  return Number([...versions][0]);
}

const sha256 = (data: string | Buffer) => createHash('sha256').update(data).digest('hex');
/** Text files hash with LF endings so Windows (autocrlf) and CI checkouts agree; other files hash as bytes. */
function fileHash(file: URL) {
  const bytes = readFileSync(file);
  return /\.(json|md|txt|csv)$/.test(file.pathname) ? sha256(bytes.toString('utf8').replace(/\r\n/g, '\n')) : sha256(bytes);
}

function listFiles(dir: URL, prefix = ''): string[] {
  return readdirSync(dir, { withFileTypes: true }).flatMap(entry => entry.isDirectory()
    ? listFiles(new URL(`${entry.name}/`, dir), `${prefix}${entry.name}/`) : [`${prefix}${entry.name}`]);
}

/** SHA-256 over sorted `relativePath<TAB>fileHash` lines of every file below `dir` (a directory URL ending in `/`). */
export function hashFixtureSet(dir: URL, exclude: (relative: string) => boolean = () => false) {
  const files = listFiles(dir).filter(f => !exclude(f)).sort();
  return { files: files.length, sha256: sha256(files.map(f => `${f}\t${fileHash(new URL(f, dir))}\n`).join('')) };
}

/** One hash per fixture set (each subdirectory of FIXTURE_ROOTS). The manifest itself is excluded. */
export function fixtureHashes(): Record<string, { files: number; sha256: string }> {
  const sets: Record<string, { files: number; sha256: string }> = {};
  for (const base of FIXTURE_ROOTS) {
    if (!existsSync(new URL(`${base}/`, root))) continue;
    for (const name of readdirSync(new URL(`${base}/`, root)).sort()) {
      const dir = `${base}/${name}`;
      // U2 fixtures have their own parity checks and do not belong to the historical U0.2 manifest.
      if (dir === 'fixtures/net/math-vectors' || dir === 'fixtures/net/corpus-u2' ||
          dir === 'fixtures/net/hash-vectors' || dir === 'fixtures/net/query-vectors' || dir === 'fixtures/net/cpu' ||
          dir === 'fixtures/net/solo-u2' || dir === 'fixtures/net/rules-u2' || dir === 'fixtures/net/server') continue;
      if (!statSync(new URL(dir, root)).isDirectory()) continue;
      sets[dir] = hashFixtureSet(new URL(`${dir}/`, root), f => `${dir}/${f}` === MANIFEST_PATH);
    }
  }
  return sets;
}

/** Circuit URL aliases, read from circuits.ts (they are not exported). */
function circuitAliases(): Record<string, string> {
  const block = /const circuitAliases: Record<string, string> = \{([^}]*)\}/.exec(text('src/content/circuits.ts'));
  if (!block) throw new Error('src/content/circuits.ts: circuitAliases not found; update tools/reference-manifest.ts');
  const entries = [...block[1].matchAll(/'?([\w-]+)'?\s*:\s*'([\w-]+)'/g)].map(m => [m[1], m[2]] as const);
  return Object.fromEntries([...entries].sort(([a], [b]) => a.localeCompare(b)));
}

export function referenceManifest() {
  return {
    manifestVersion: 1,
    about: 'U0.2 reference manifest. Regenerate with `node tools/reference-manifest.mjs`; tests/unit/reference-manifest.test.ts checks it.',
    versions: {
      rules: RULES.version, compiler: COMPILER_VERSION, computer: COMPUTER_VERSION, contactRules: CONTACT_RULES.version,
      checkpoint: CHECKPOINT_VERSION,
    },
    circuits: circuits.map(c => ({ id: c.id, version: c.track.version })),
    circuitAliases: circuitAliases(),
    protocols: {
      duel: DUEL_PROTOCOL,
      cup: CUP_PROTOCOL,
      net: { v: netProtocolVersion(), stateHash: STATE_HASH_VERSION, spec: 'docs/NET_PROTOCOL_V1.md' },
    },
    schemas: {
      series: sourceNumber('src/core/series.ts', /return \{ version: (\d+), rulesVersion: RULES\.version/),
      tournament: sourceNumber('src/core/tournament.ts', /return \{ version: (\d+), rulesVersion: RULES\.version/),
      lapRecord: sourceNumber('src/core/lap-replay.ts', /interface LapRecord \{ ?version: ?(\d+);/),
      progression: sourceNumber('src/core/progression.ts', /interface Progression \{version:(\d+);/),
      challenges: sourceNumber('src/core/challenges.ts', /interface ChallengeProgress \{ version: (\d+);/),
      preferences: sourceNumber('src/presentation/race-settings.ts', /interface RacePreferences \{ version: (\d+);/),
      cup: sourceNumber('src/presentation/tournament-storage.ts', /cupId:cup\.id,cupVersion:(\d+)\}/),
    },
    saves: { localStorage: LOCAL_STORAGE, sessionStorage: SESSION_STORAGE, indexedDB: indexedDatabases() },
    fixtures: fixtureHashes(),
  };
}

export type ReferenceManifest = ReturnType<typeof referenceManifest>;
export const manifestJson = (manifest: unknown = referenceManifest()) => `${JSON.stringify(manifest, null, 2)}\n`;

/** Dotted paths where two manifests differ, for readable test failures. */
export function manifestDifferences(expected: unknown, actual: unknown, path = ''): string[] {
  if (expected === actual) return [];
  if (typeof expected !== 'object' || typeof actual !== 'object' || expected === null || actual === null || Array.isArray(expected) !== Array.isArray(actual)) {
    return [`${path || '(root)'}: manifest ${JSON.stringify(expected)}, code ${JSON.stringify(actual)}`];
  }
  const keys = new Set([...Object.keys(expected), ...Object.keys(actual)]);
  return [...keys].flatMap(key => manifestDifferences((expected as Record<string, unknown>)[key], (actual as Record<string, unknown>)[key], path ? `${path}.${key}` : key));
}
