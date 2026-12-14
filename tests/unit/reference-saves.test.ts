import { readdirSync, readFileSync } from 'node:fs';
import { afterEach, describe, expect, test, vi } from 'vitest';
import { parsePreferences } from '../../src/presentation/race-settings';
import { loadGraphicsPreference } from '../../src/presentation/graphics';
import { CoachCards } from '../../src/duels/coach';
import { heldSeat, latestHeldSeat, savedSeat } from '../../src/duels/seat';
import { parseTournament } from '../../src/presentation/tournament-storage';
import { parseProgression } from '../../src/presentation/progression-storage';
import { parseChallenges } from '../../src/presentation/challenge-storage';
import { readRaceGraphics } from '../../src/ui/panels/settings';
import { loadRecord } from '../../src/app/benchmark';
import { staleBuildRecovery } from '../../src/app/stale-build';
import { validRecord } from '../../src/presentation/lap-storage';
import { lapRecordKey } from '../../src/core/lap-replay';
import { circuits } from '../../src/content/circuits';
import { RULES } from '../../src/core/simulation';
import { COMPILER_VERSION } from '../../src/core/route';
import { COMPUTER_VERSION } from '../../src/core/computer';
import { CONTACT_RULES } from '../../src/core/vehicle-contact';
import type { ReferenceManifest } from '../../tools/reference-manifest.ts';

// U0.7: every web save in the manifest has an example in fixtures/reference/saves/, and each example loads through the
// reader the web client uses today (docs/unity/SAVE_SCHEMAS.md). Readers that cannot be imported (inline in src/main.ts,
// private in src/cup/client.ts) are document-only (owner Q-A A): their source line is pinned instead, so a change there
// fails here and the fixture and doc get updated with it.
const root = new URL('../../fixtures/reference/saves/', import.meta.url);
const manifest = JSON.parse(readFileSync(new URL('../../fixtures/reference/manifest.json', import.meta.url), 'utf8')) as ReferenceManifest;
interface Example { name: string; raw: string | null; expected: unknown; now?: number }
interface Fixture { reader: string; examples: Example[] }
const fixture = (storage: string, key: string) => JSON.parse(readFileSync(new URL(`${storage}/${key}.json`, root), 'utf8')) as Fixture;
const source = (file: string) => readFileSync(new URL(`../../${file}`, import.meta.url), 'utf8');
const stubStorage = (raw: string | null) => vi.stubGlobal('localStorage', { getItem: () => raw, setItem() {}, removeItem() {} });
const coachNext = (raw: string | null) => {
  const cards = new CoachCards({ getItem: () => raw, setItem() {}, removeItem() {} });
  return { 'room-host': cards.next('room', true) ?? null, 'room-guest': cards.next('room', false) ?? null, waiting: cards.next('waiting', false) ?? null, results: cards.next('results', false) ?? null };
};

/** Loads one stored string the way the web client does. */
const readers: Record<string, (raw: string | null, example: Example) => unknown> = {
  'roadster-race.preferences.v1': raw => parsePreferences(raw),
  'roadster-race.graphics.v1': raw => { stubStorage(raw); return loadGraphicsPreference(''); },
  'roadster-duel-coach-v1': raw => coachNext(raw),
  'roadster-race.tournament.v1': raw => parseTournament(raw),
  'roadster-race.progression.v1': raw => parseProgression(raw),
  'roadster-race.challenges.v1': raw => parseChallenges(raw),
  'roadster-duel-seat-v1': raw => { stubStorage(raw); return { ABCD: savedSeat('ABCD') ?? null, WXYZ: savedSeat('WXYZ') ?? null }; },
  'roadster-duel-held-v1': (raw, e) => { stubStorage(raw); return { ABCD: heldSeat('ABCD', e.now) ?? null, EFGH: heldSeat('EFGH', e.now) ?? null, latest: latestHeldSeat(e.now) ?? null }; },
  'roadster-race-graphics-v3': raw => { const saved = JSON.parse(raw ?? '{}'); return { online: readRaceGraphics(saved?.online, true) ?? null, local: readRaceGraphics(saved?.local, false) ?? null }; },
  'roadster-u010-benchmark': raw => {
    const storage = { getItem: (key: string) => key === 'roadster-u010-benchmark' ? raw : null };
    const { schema, buildId, startedAt, racingMs } = loadRecord(storage, 'ios-fixture', new Date('2026-12-13T10:01:00Z'));
    return { schema, buildId, startedAt, racingMs };
  },
};

/** Document-only readers: the pinned source text and a transcription of it. */
const documented: Record<string, { file: string; pinned: string[]; read: (raw: string | null) => unknown }> = {
  'roadster.raceCamera': { file: 'src/main.ts', pinned: ["saved==='course'||saved==='follow'?saved:navigator.webdriver?'course':'follow'"],
    read: raw => raw === 'course' || raw === 'follow' ? raw : 'follow' },
  'roadster.raceZoomFactor': { file: 'src/main.ts', pinned: ['const v=Number(localStorage.getItem(RACE_ZOOM_KEY));return Number.isFinite(v)&&v>0?v:1;'],
    read: raw => { const v = Number(raw); return Number.isFinite(v) && v > 0 ? v : 1; } },
  'roadster.ownPredict': { file: 'src/main.ts', pinned: ["return localStorage.getItem('roadster.ownPredict')!=='0';"], read: raw => raw !== '0' },
  'roadster.ownContactTrial': { file: 'src/main.ts', pinned: ["const ownContact=predictOwn&&", "return localStorage.getItem('roadster.ownContactTrial')==='1';"], read: raw => raw === '1' },
  'roadster-cup-tokens-v1': { file: 'src/cup/client.ts', pinned: ['type Tokens = Record<string, { player: string; token: string }>;', "const v = JSON.parse(localStorage.getItem(TOKENS_KEY) ?? '{}'); return v && typeof v === 'object' ? v : {};"],
    read: raw => { try { const v = JSON.parse(raw ?? '{}'); return v && typeof v === 'object' ? v : {}; } catch { return {}; } } },
};

afterEach(() => { vi.unstubAllGlobals(); });

describe('reference saves (U0.7)', () => {
  test('one fixture per manifest save, and no others', () => {
    const files = (dir: string) => readdirSync(new URL(`${dir}/`, root)).sort();
    expect(files('localStorage')).toEqual(manifest.saves.localStorage.map(s => `${s.key}.json`).sort());
    expect(files('sessionStorage')).toEqual(manifest.saves.sessionStorage.map(s => `${s.key}.json`).sort());
    expect(files('indexedDB')).toEqual(manifest.saves.indexedDB.flatMap(d => d.stores.map(s => `${d.database}.${s.name}.json`)).sort());
    expect(Object.keys({ ...readers, ...documented }).sort()).toEqual(manifest.saves.localStorage.map(s => s.key).sort());
    // The graphics-v3 wrapper in main.ts is inline too; pin it so the imported reader stays the one main.ts uses.
    expect(source('src/main.ts')).toContain('readRaceGraphics(saved?.online, true), local: readRaceGraphics(saved?.local, false)');
  });

  for (const { key } of manifest.saves.localStorage) {
    test(`localStorage ${key}`, () => {
      const { examples } = fixture('localStorage', key);
      expect(examples.length).toBeGreaterThan(0);
      const doc = documented[key];
      if (doc) for (const text of doc.pinned) expect(source(doc.file), `${doc.file} no longer reads ${key} as documented`).toContain(text);
      for (const e of examples) expect(doc ? doc.read(e.raw) : readers[key](e.raw, e), e.name).toEqual(e.expected);
    });
  }

  test('sessionStorage roadster-stale-build-reload', () => {
    for (const e of fixture('sessionStorage', 'roadster-stale-build-reload').examples) {
      const { quietUntil } = e.expected as { quietUntil: number };
      const reloads = (at: number) => { let reloaded = false; staleBuildRecovery({ phase: () => 'welcome', reload: () => { reloaded = true; }, storage: { getItem: () => e.raw, setItem() {} }, now: () => at }).failed(); return reloaded; };
      expect(reloads(quietUntil - 1), e.name).toBe(false);
      expect(reloads(quietUntil), e.name).toBe(true);
    }
  });

  test('IndexedDB roadster-race-laps / laps', () => {
    const file = JSON.parse(readFileSync(new URL('indexedDB/roadster-race-laps.laps.json', root), 'utf8')) as { database: string; databaseVersion: number; store: string; keyPath: string; examples: { name: string; key: string; value: unknown; expected: boolean }[] };
    const [db] = manifest.saves.indexedDB;
    expect([file.database, file.databaseVersion, file.store, file.keyPath]).toEqual([db.database, db.version, db.stores[0].name, db.stores[0].keyPath]);
    expect(file.examples[0].key).toBe(lapRecordKey(circuits.find(c => c.id === 'coastal-launch')!.track));
    for (const e of file.examples) expect(validRecord(e.value, e.key), e.name).toBe(e.expected);
  });

  test('the loadable examples carry the current versions', () => {
    const [current] = fixture('localStorage', 'roadster-race.tournament.v1').examples;
    const saved = JSON.parse(current.raw!);
    expect([saved.state.rulesVersion, saved.state.compilerVersion, saved.state.contactRules, saved.computerVersion]).toEqual([RULES.version, COMPILER_VERSION, CONTACT_RULES.version, COMPUTER_VERSION]);
    for (const round of saved.state.rounds) expect(round.trackVersion).toBe(circuits.find(c => c.id === round.circuitId)!.track.version);
    expect(manifest.versions).toMatchObject({ rules: RULES.version, compiler: COMPILER_VERSION, computer: COMPUTER_VERSION, contactRules: CONTACT_RULES.version });
  });
});
