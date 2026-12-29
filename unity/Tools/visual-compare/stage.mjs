// The recorded moment of a drawing or racing view (U3.2.4). Both games are given the same numbers: the cars' poses come
// from the circuit's recorded race and the line from its recorded drawing. Drift and sand are staged where a view asks for
// them, because a recording holds poses and presses only.
import { readFileSync } from 'node:fs';
import { registerHooks, stripTypeScriptTypes } from 'node:module';
import { groundBelow, read, tracedRace } from './races.mjs';

const turn = (a, b) => Math.atan2(Math.sin(b - a), Math.cos(b - a));
/** Seconds of race before the picture: long enough for vapour, dust and tire marks to build up. */
export const leadIn = 1.6;

/** One car per seat, one value per tick from `tick - leadIn` to `tick`. Metres, radians and seconds. `below` is the height of the road there. */
export function moments(race, tick, staged = [], below = null, thrustSeconds = .7) {
  const { every, cars } = race.positions, last = Math.min(tick, race.ticks), first = Math.max(0, last - Math.round(leadIn * 60));
  return cars.map((columns, seat) => {
    const total = Object.fromEntries(Object.entries(columns).map(([key, steps]) => { let sum = 0; return [key, steps.map(v => sum += v)]; }));
    const at = (key, t, scale) => {
      const i = Math.min(Math.floor(t / every), total[key].length - 2), a = total[key][i], b = total[key][i + 1];
      return (a + (b - a) * (t / every - i)) / scale;
    };
    const speed = t => { const a = Math.max(0, t - 6), b = Math.min(race.ticks, t + 6); return Math.hypot(at('x', b, 100) - at('x', a, 100), at('z', b, 100) - at('z', a, 100)) * 60 / (b - a); };
    const presses = race.presses.filter(p => p.seat === seat), extra = staged.find(s => s.car === seat) ?? {};
    const out = { x: [], y: [], z: [], heading: [], speed: [], distance: [], steering: [], acceleration: [], hopAge: [], sand: [], thrust: [], drift: [], ground: [], airborne: [], pitch: [] };
    let distance = 0;
    for (let t = first; t <= last; t++) {
      const a = Math.max(0, t - 6), b = Math.min(race.ticks, t + 6), v = speed(t);
      const hop = presses.filter(p => p.ability === 'hop' && p.tick <= t).at(-1), y = at('y', t, 100), ground = below ? below(at('x', t, 100), at('z', t, 100), y + .05) : 0, airborne = y > ground + (below ? .05 : .01);
      out.x.push(at('x', t, 100)); out.y.push(y); out.z.push(at('z', t, 100)); out.heading.push(at('yaw', t, 1000));
      out.speed.push(v); out.distance.push(distance += v / 60);
      out.steering.push(turn(at('yaw', a, 1000), at('yaw', b, 1000)) * 60 / (b - a));
      out.acceleration.push((speed(b) - speed(a)) * 60 / (b - a));
      out.hopAge.push(hop && airborne ? Math.max(.001, (t - hop.tick) / 60) : 0);
      out.thrust.push(extra.thrust || presses.some(p => p.ability === 'thrust' && p.tick <= t && t < p.tick + thrustSeconds * 60) ? 1 : 0);
      out.sand.push(extra.sand ?? 0); out.drift.push(extra.drift ? 1 : 0);
      out.ground.push(ground); out.airborne.push(airborne ? 1 : 0);
      // On raised roads the nose follows the path, in both games alike.
      const c = Math.max(0, t - 3), d = Math.min(race.ticks, t + 3), climb = Math.atan2((at('y', d, 100) - at('y', c, 100)) * 60 / (d - c), Math.max(12, v));
      out.pitch.push(below ? Math.max(-.25, Math.min(.25, climb)) : 0);
    }
    return out;
  });
}

const sources = new Map();
async function recorded(circuit) {
  if (sources.has(circuit)) return sources.get(circuit);
  // The same loader as unity/Tools/newport.mjs, so that the web game's own compiler makes the line.
  if (!sources.size) registerHooks({
    resolve(id, context, next) {
      try { return next(id, context); } catch (error) { if (id.startsWith('.')) return next(id + '.ts', context); throw error; }
    },
    load(url, context, next) {
      if (!url.endsWith('.ts')) return next(url, context);
      return { format: 'module', shortCircuit: true, source: stripTypeScriptTypes(readFileSync(new URL(url), 'utf8').replaceAll('import.meta.env.BASE_URL', "'/'"), { mode: 'transform', sourceUrl: url }) };
    },
  });
  const race = await tracedRace(circuit), drawing = read(`drawing/${circuit}.json.gz`), below = await groundBelow(circuit);
  const { decodeEvents } = await import('../../../tools/drawing-traces.ts');
  const { compileRoute } = await import('../../../src/core/route.ts');
  const { findCircuit } = await import('../../../src/content/circuits.ts');
  const strokes = decodeEvents(drawing.cases.find(c => c.id === 'clean').events).map(({ x, z, time }) => ({ x, z, time }));
  const compiled = compileRoute(strokes, findCircuit(circuit).track);
  if (!compiled.ok) throw Error('The recorded line does not compile: ' + compiled.message);
  const source = { race, strokes, below, route: compiled.route.points.map(p => ({ x: p.x, z: p.z, speed: p.desiredSpeed, ...(below ? { y: p.y ?? 0 } : {}) })) };
  sources.set(circuit, source);
  return source;
}

/** What a view shows besides the scenery, or null for a scenery view. */
export async function stage(view) {
  if (view.phase === 'scenery') return null;
  const { race, strokes, route, below } = await recorded(view.circuit);
  if (view.phase === 'drawing') return { cars: [], stroke: strokes.slice(0, Math.round(strokes.length * (view.drawn ?? 1))), route: [], start: 0 };
  const cars = moments(race, view.tick, view.staged, below).slice(0, view.cars ?? 4);
  // The ghost stands where a recorded car was `ticks` later or earlier.
  const last = key => moments(race, view.tick + view.ghost.ticks, [], below)[view.ghost.car][key].at(-1);
  const ghost = view.ghost ? { x: last('x'), y: last('y'), z: last('z'), heading: last('heading') } : null;
  return { cars, ghost, stroke: [], route, start: Math.max(0, view.tick / 60 - leadIn) };
}

/** The same moment for Unity's JsonUtility, which reads plain arrays only: `car_x` holds every tick of car 1, then car 2, … */
export function flat(moment) {
  if (!moment) return { cars: 0, ticks: 0 };
  const out = { cars: moment.cars.length, ticks: moment.cars[0]?.x.length ?? 0, start: moment.start };
  if (moment.ghost) out.ghost = ['x', 'y', 'z', 'heading'].map(key => moment.ghost[key]);
  for (const key of Object.keys(moment.cars[0] ?? {})) out['car_' + key] = moment.cars.flatMap(c => c[key]);
  for (const [name, keys] of [['stroke', ['x', 'z', 'time']], ['route', ['x', 'z', 'speed', ...(moment.route[0]?.y === undefined ? [] : ['y'])]]]) for (const key of keys) out[`${name}_${key}`] = moment[name].map(p => p[key]);
  return out;
}
