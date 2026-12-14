import { mkdtempSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { afterAll, describe, expect, test } from 'vitest';
import { hashFixtureSet, manifestDifferences, referenceManifest, saveInventoryProblems, type ReferenceManifest } from '../../tools/reference-manifest.ts';

// U0.2: fixtures/reference/manifest.json is what the Unity port must reproduce. Regenerate it with
// `node tools/reference-manifest.mjs` after a deliberate version, circuit, save or fixture change.
const committed = JSON.parse(readFileSync(new URL('../../fixtures/reference/manifest.json', import.meta.url), 'utf8')) as ReferenceManifest;
const current = referenceManifest();
const copy = (): ReferenceManifest => JSON.parse(JSON.stringify(committed));

describe('reference manifest (U0.2)', () => {
  test('fixtures/reference/manifest.json matches the code (run node tools/reference-manifest.mjs)', () => {
    expect(manifestDifferences(committed, current)).toEqual([]);
  });

  test('every web-storage key in src is listed, and every listed key is still in its file', () => {
    expect(saveInventoryProblems()).toEqual([]);
  });

  test('records the expected contracts', () => {
    expect(current.circuits).toHaveLength(10);
    expect(new Set(current.circuits.map(c => c.id)).size).toBe(10);
    expect(Object.values(current.circuitAliases).every(id => current.circuits.some(c => c.id === id))).toBe(true);
    expect(current.saves.indexedDB.map(d => d.database)).toEqual(['roadster-race-laps']);
    expect(Object.keys(current.fixtures)).toEqual(expect.arrayContaining(['fixtures/net/corpus', 'fixtures/net/protocol', 'fixtures/reference/drawing', 'fixtures/reference/races', 'fixtures/reference/saves', 'fixtures/reference/tracks']));
  });
});

describe('negative controls: a disagreement is reported by field', () => {
  test('a bumped rules version', () => {
    const bumped = copy();
    bumped.versions.rules += 1;
    expect(manifestDifferences(bumped, current)).toEqual([`versions.rules: manifest ${committed.versions.rules + 1}, code ${current.versions.rules}`]);
  });

  test('a bumped track version', () => {
    const bumped = copy();
    bumped.circuits[3].version += 1;
    expect(manifestDifferences(bumped, current)).toEqual([expect.stringMatching(/^circuits\.3\.version: /)]);
  });

  test('a renamed save key and a removed circuit', () => {
    const changed = copy();
    changed.saves.localStorage[0].key = 'roadster-race.preferences.v2';
    changed.circuits.pop();
    const differences = manifestDifferences(changed, current);
    expect(differences).toContain(`saves.localStorage.0.key: manifest "roadster-race.preferences.v2", code "roadster-race.preferences.v1"`);
    expect(differences).toContainEqual(expect.stringMatching(/^circuits\.9: manifest undefined/));
  });

  describe('fixture set hashing', () => {
    const dir = mkdtempSync(join(tmpdir(), 'reference-manifest-'));
    const url = pathToFileURL(`${dir}/`);
    mkdirSync(join(dir, 'nested'));
    writeFileSync(join(dir, 'a.json'), '{\n  "v": 1\n}\n');
    writeFileSync(join(dir, 'nested', 'b.gz'), Buffer.from([1, 2, 3]));
    const original = hashFixtureSet(url);
    afterAll(() => rmSync(dir, { recursive: true, force: true }));

    test('ignores CRLF in text files', () => {
      writeFileSync(join(dir, 'a.json'), '{\r\n  "v": 1\r\n}\r\n');
      expect(hashFixtureSet(url)).toEqual(original);
    });

    test('changes when one byte of a binary file changes', () => {
      writeFileSync(join(dir, 'nested', 'b.gz'), Buffer.from([1, 2, 4]));
      expect(hashFixtureSet(url).sha256).not.toBe(original.sha256);
      writeFileSync(join(dir, 'nested', 'b.gz'), Buffer.from([1, 2, 3]));
    });

    test('changes when a file is added', () => {
      writeFileSync(join(dir, 'c.json'), '{}\n');
      expect(hashFixtureSet(url)).toMatchObject({ files: 3 });
      expect(hashFixtureSet(url).sha256).not.toBe(original.sha256);
      rmSync(join(dir, 'c.json'));
      expect(hashFixtureSet(url)).toEqual(original);
    });
  });
});
