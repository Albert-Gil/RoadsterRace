// node --test unity/Tools/visual-compare/checks.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { checkPair, checkPicture, direction, readViews } from './checks.mjs';

const text = readFileSync(new URL('./views.json', import.meta.url), 'utf8');
const { tier, views: [view] } = readViews(text);
const good = (source, more) => ({ source, view: view.name, phase: view.phase, circuit: view.circuit, tier, width: view.width, height: view.height,
  eye: view.eye, forward: direction(view), fov: view.fov, advanced: true, carsHidden: true, still: true, scenery: ['sand / sand: 12', 'boat / paint: 40'], ...more });

test('the committed views are valid and a matching pair passes', () => {
  assert.deepEqual(checkPicture(view, tier, good('web')), []);
  assert.deepEqual(checkPair(view, tier, good('web'), good('unity')), []);
});

for (const [what, change, says] of [
  ['another circuit', { circuit: 'snowy-tahoe' }, /circuit/],
  ['another tier', { tier: 'High' }, /tier/],
  ['another size', { width: 100 }, /size/],
  ['a moved camera', { eye: [0, 0, 0] }, /camera is at/],
  ['a turned camera', { forward: [0, -1, 0] }, /looks along/],
  ['another field of view', { fov: .6 }, /field of view/],
  ['a missing value', { eye: undefined }, /camera is at/],
  ['a frozen picture', { advanced: false }, /frozen/],
  ['a car in view', { carsHidden: false }, /car/],
  ['moving scenery', { still: false }, /moving/],
  ['another phase', { phase: 'racing' }, /phase/],
  ['another view', { view: 'other' }, /view is/],
  ['the wrong side', { source: 'web' }, /one web and one Unity/],
  ['a missing part', { scenery: ['sand / sand: 12'] }, /only on the web: boat/],
  ['an extra part', { scenery: ['sand / sand: 12', 'boat / paint: 40', 'boat / paint: 40'] }, /only in Unity: boat/],
  ['a part with fewer triangles', { scenery: ['sand / sand: 12', 'boat / paint: 39'] }, /only in Unity: boat \/ paint: 39/],
]) test(`${what} is refused`, () => assert.match(checkPair(view, tier, good('web'), good('unity', change)).join('; '), says));

test('scenery that is not baked yet is not compared', () => {
  assert.deepEqual(checkPair(view, tier, good('web'), good('unity', { scenery: [] })), []);
});

test('bad views are refused', () => {
  const change = edit => { const m = JSON.parse(text); edit(m); return () => readViews(JSON.stringify(m)); };
  assert.throws(change(m => { m.tier = 'Ultra'; }), /tier/);
  assert.throws(change(m => { m.views[1].name = m.views[0].name; }), /repeated/);
  assert.throws(change(m => { m.views[0].name = '../out'; }), /name/);
  assert.throws(change(m => { m.views[0].eye.pop(); }), /needed/);
  assert.throws(change(m => { m.views[0].width = 1285; }), /divide by 6/);
  assert.throws(change(m => { m.views[0].phase = 'racing'; }), /U3\.2/);
});
