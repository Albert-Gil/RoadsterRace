// The rules of visual-compare.mjs, without a browser or an Editor, so that they can be tested.
export const phases = ['scenery', 'drawing', 'racing'];

export function direction({ eye, target }) {
  const d = eye.map((v, i) => target[i] - v), length = Math.hypot(...d);
  return d.map(v => v / length);
}

export function readViews(text) {
  const manifest = JSON.parse(text), names = new Set();
  for (const v of manifest.views) {
    v.tier ??= manifest.tier;
    if (!['Low', 'Medium', 'High'].includes(v.tier)) throw Error(`${v.name}: unknown tier ${v.tier}`);
    if (!/^[a-z0-9-]+$/.test(v.name ?? '') || names.has(v.name)) throw Error(`Bad or repeated view name: ${v.name}`);
    names.add(v.name);
    const numbers = [v.width, v.height, v.fov, ...(v.eye ?? []), ...(v.target ?? [])];
    if (!v.circuit || numbers.length !== 9 || !numbers.every(Number.isFinite)) throw Error(`${v.name}: circuit, size, fov, eye and target are needed`);
    if (v.width % 6 || v.height % 6) throw Error(`${v.name}: the size must divide by 6, so that both renderers use whole pixels`);
    if (!phases.includes(v.phase)) throw Error(`${v.name}: unknown phase ${v.phase}`);
    if (v.phase === 'racing' && !(Number.isInteger(v.tick) && v.tick >= 0)) throw Error(`${v.name}: a racing view needs a tick of the recorded race`);
    if (v.ghost && v.phase !== 'racing') throw Error(`${v.name}: a ghost needs a racing view`);
    // The circuits whose race Unity can show (Course.Load). A line that is still being drawn needs flat ground.
    const shown = v.phase === 'drawing' ? ['coastal-launch'] : ['coastal-launch', 'san-diego-fleet', 'lax'];
    if (v.phase !== 'scenery' && !shown.includes(v.circuit)) throw Error(`${v.name}: no recorded ${v.phase} moment for ${v.circuit}`);
  }
  return manifest;
}

const far = (a, b, limit) => !Array.isArray(a) || a.length !== b.length || a.some((v, i) => !(Math.abs(v - b[i]) <= limit));

/** Cars in the picture: the recorded race has four, a Time Trial one. */
export const carsIn = view => view.phase === 'racing' ? view.cars ?? 4 : 0;

/** What is wrong with one picture, compared with the view that was asked for. */
export function checkPicture(view, seen) {
  const problems = [];
  if (seen.circuit !== view.circuit) problems.push(`circuit is ${seen.circuit}, not ${view.circuit}`);
  if (seen.tier !== view.tier) problems.push(`tier is ${seen.tier}, not ${view.tier}`);
  if (seen.width !== view.width || seen.height !== view.height) problems.push(`size is ${seen.width}x${seen.height}, not ${view.width}x${view.height}`);
  if (!!seen.ghost !== !!view.ghost) problems.push(`the ghost is ${seen.ghost ? '' : 'not '}in the picture`);
  if (far(seen.eye, view.eye, .01)) problems.push(`camera is at ${seen.eye}, not ${view.eye}`);
  if (far(seen.forward, direction(view), .0005)) problems.push(`camera looks along ${seen.forward}, not ${direction(view)}`);
  if (!(Math.abs(seen.fov - view.fov) <= .0005)) problems.push(`field of view is ${seen.fov}, not ${view.fov}`);
  if (seen.advanced !== true) problems.push('no new frame was drawn: the picture is frozen');
  if (seen.cars !== carsIn(view)) problems.push(`${seen.cars} cars are in the picture, not ${carsIn(view)}`);
  if (seen.line !== (view.phase !== 'scenery')) problems.push(seen.line ? 'a line is in the picture' : 'the line is missing');
  return problems;
}

/** What is wrong with a web and Unity pair. Each side is checked again: the files may be from different runs. */
export function checkPair(view, web, unity) {
  const problems = [];
  if (web.source !== 'web' || unity.source !== 'unity') problems.push('the pair needs one web and one Unity picture');
  for (const side of [web, unity]) {
    if (side.view !== view.name) problems.push(`${side.source}: view is ${side.view}`);
    if (side.phase !== view.phase) problems.push(`${side.source}: phase is ${side.phase}, not ${view.phase}`);
    if (side.still !== true) problems.push(`${side.source}: the scenery is moving`);
    problems.push(...checkPicture(view, side).map(p => `${side.source}: ${p}`));
  }
  // The baked scenery must be the web game's own list, counted here in the running game and not by the baker.
  if (unity.scenery?.length) {
    const left = [...web.scenery ?? []];
    for (const part of unity.scenery) { const at = left.indexOf(part); if (at < 0) problems.push(`only in Unity: ${part}`); else left.splice(at, 1); }
    problems.push(...left.map(part => `only on the web: ${part}`));
  }
  return problems;
}
