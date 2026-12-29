// node --test unity/Tools/visual-compare/checks.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { checkPair, checkPicture, direction, readViews } from './checks.mjs';

const text = readFileSync(new URL('./views.json', import.meta.url), 'utf8');
const { views } = readViews(text), [view] = views, racing = views.find(v => v.phase === 'racing');
const good = (source, more) => ({ source, view: view.name, phase: view.phase, circuit: view.circuit, tier: view.tier, width: view.width, height: view.height,
  eye: view.eye, forward: direction(view), fov: view.fov, advanced: true, cars: 0, line: false, still: true, scenery: ['sand / sand: 12', 'boat / paint: 40'], ...more });

test('the committed views are valid and a matching pair passes', () => {
  assert.deepEqual(checkPicture(view, good('web')), []);
  assert.deepEqual(checkPair(view, good('web'), good('unity')), []);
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
  ['a car in view', { cars: 1 }, /1 cars/],
  ['a line in view', { line: true }, /a line/],
  ['a missing count of cars', { cars: undefined }, /cars/],
  ['moving scenery', { still: false }, /moving/],
  ['another phase', { phase: 'racing' }, /phase/],
  ['another view', { view: 'other' }, /view is/],
  ['the wrong side', { source: 'web' }, /one web and one Unity/],
  ['a missing part', { scenery: ['sand / sand: 12'] }, /only on the web: boat/],
  ['an extra part', { scenery: ['sand / sand: 12', 'boat / paint: 40', 'boat / paint: 40'] }, /only in Unity: boat/],
  ['a part with fewer triangles', { scenery: ['sand / sand: 12', 'boat / paint: 39'] }, /only in Unity: boat \/ paint: 39/],
]) test(`${what} is refused`, () => assert.match(checkPair(view, good('web'), good('unity', change)).join('; '), says));

test('scenery that is not baked yet is not compared', () => {
  assert.deepEqual(checkPair(view, good('web'), good('unity', { scenery: [] })), []);
});

test('bad views are refused', () => {
  const change = edit => { const m = JSON.parse(text); edit(m); return () => readViews(JSON.stringify(m)); };
  assert.throws(change(m => { m.tier = 'Ultra'; }), /tier/);
  assert.throws(change(m => { m.views[1].name = m.views[0].name; }), /repeated/);
  assert.throws(change(m => { m.views[0].name = '../out'; }), /name/);
  assert.throws(change(m => { m.views[0].eye.pop(); }), /needed/);
  assert.throws(change(m => { m.views[0].width = 1285; }), /divide by 6/);
  assert.throws(change(m => { m.views[0].phase = 'racing'; }), /tick/);
  assert.throws(change(m => { m.views[0].tier = 'Ultra'; }), /tier/);
  assert.throws(change(m => { m.views.at(-1).phase = 'drawing'; }), /no recorded drawing/);
});

test('a racing view needs its four cars and its line', () => {
  const seen = { ...good('unity'), tier: racing.tier, width: racing.width, height: racing.height, eye: racing.eye, forward: direction(racing), fov: racing.fov };
  assert.deepEqual(checkPicture(racing, { ...seen, cars: 4, line: true }), []);
  assert.match(checkPicture(racing, { ...seen, cars: 3, line: true }).join(), /3 cars/);
  assert.match(checkPicture(racing, { ...seen, cars: 4, line: false }).join(), /line is missing/);
});

test('a staged moment has every car at every tick, and the recorded presses', async () => {
  const { stage } = await import('./stage.mjs');
  const { cars, route } = await stage({ circuit: 'coastal-launch', phase: 'racing', tick: 102, staged: [{ car: 0, drift: true }] });
  assert.equal(cars.length, 4);
  for (const car of cars) for (const [key, values] of Object.entries(car)) assert(values.length === 97 && values.every(Number.isFinite), key);
  assert.deepEqual(cars.map(c => c.thrust.at(-1)), [0, 1, 1, 1]);
  assert.deepEqual(cars.map(c => c.drift.at(-1)), [1, 0, 0, 0]);
  assert(route.length > 100);
  assert.equal(await stage({ phase: 'scenery' }), null);
});

test('on stacked decks every car knows the road below it, and only a jump is in the air', async () => {
  const { stage } = await import('./stage.mjs');
  const { cars, route } = await stage({ circuit: 'san-diego-fleet', phase: 'racing', tick: 60 });
  for (const car of cars) assert(car.ground.at(-1) === 24 && Math.abs(car.y.at(-1) - 24) < .02 && !car.airborne.at(-1));
  assert(Math.max(...route.map(p => p.y)) > 24 && Math.min(...route.map(p => p.y)) >= 0);
});
