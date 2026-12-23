// The rules of visual-compare.mjs, without a browser or an Editor, so that they can be tested.
export const phases = ['scenery', 'drawing', 'racing'];

export function direction({ eye, target }) {
  const d = eye.map((v, i) => target[i] - v), length = Math.hypot(...d);
  return d.map(v => v / length);
}

export function readViews(text) {
  const manifest = JSON.parse(text), names = new Set();
  if (!['Low', 'Medium', 'High'].includes(manifest.tier)) throw Error('Unknown tier: ' + manifest.tier);
  for (const v of manifest.views) {
    if (!/^[a-z0-9-]+$/.test(v.name ?? '') || names.has(v.name)) throw Error(`Bad or repeated view name: ${v.name}`);
    names.add(v.name);
    const numbers = [v.width, v.height, v.fov, ...(v.eye ?? []), ...(v.target ?? [])];
    if (!v.circuit || numbers.length !== 9 || !numbers.every(Number.isFinite)) throw Error(`${v.name}: circuit, size, fov, eye and target are needed`);
    if (v.width % 6 || v.height % 6) throw Error(`${v.name}: the size must divide by 6, so that both renderers use whole pixels`);
    if (!phases.includes(v.phase)) throw Error(`${v.name}: unknown phase ${v.phase}`);
    // Unity has no drawing or race screen before U3.2. Do not pair a picture that cannot show the phase.
    if (v.phase !== 'scenery') throw Error(`${v.name}: Unity has no ${v.phase} screen yet (U3.2)`);
  }
  return manifest;
}

const far = (a, b, limit) => !Array.isArray(a) || a.length !== b.length || a.some((v, i) => !(Math.abs(v - b[i]) <= limit));

/** What is wrong with one picture, compared with the view that was asked for. */
export function checkPicture(view, tier, seen) {
  const problems = [];
  if (seen.circuit !== view.circuit) problems.push(`circuit is ${seen.circuit}, not ${view.circuit}`);
  if (seen.tier !== tier) problems.push(`tier is ${seen.tier}, not ${tier}`);
  if (seen.width !== view.width || seen.height !== view.height) problems.push(`size is ${seen.width}x${seen.height}, not ${view.width}x${view.height}`);
  if (far(seen.eye, view.eye, .01)) problems.push(`camera is at ${seen.eye}, not ${view.eye}`);
  if (far(seen.forward, direction(view), .0005)) problems.push(`camera looks along ${seen.forward}, not ${direction(view)}`);
  if (!(Math.abs(seen.fov - view.fov) <= .0005)) problems.push(`field of view is ${seen.fov}, not ${view.fov}`);
  if (seen.advanced !== true) problems.push('no new frame was drawn: the picture is frozen');
  if (seen.carsHidden !== true) problems.push('a car is in the picture');
  return problems;
}

/** What is wrong with a web and Unity pair. Each side is checked again: the files may be from different runs. */
export function checkPair(view, tier, web, unity) {
  const problems = [];
  if (web.source !== 'web' || unity.source !== 'unity') problems.push('the pair needs one web and one Unity picture');
  for (const side of [web, unity]) {
    if (side.view !== view.name) problems.push(`${side.source}: view is ${side.view}`);
    if (side.phase !== view.phase) problems.push(`${side.source}: phase is ${side.phase}, not ${view.phase}`);
    if (side.still !== true) problems.push(`${side.source}: the scenery is moving`);
    problems.push(...checkPicture(view, tier, side).map(p => `${side.source}: ${p}`));
  }
  // The baked scenery must be the web game's own list, counted here in the running game and not by the baker.
  if (unity.scenery?.length) {
    const left = [...web.scenery ?? []];
    for (const part of unity.scenery) { const at = left.indexOf(part); if (at < 0) problems.push(`only in Unity: ${part}`); else left.splice(at, 1); }
    problems.push(...left.map(part => `only on the web: ${part}`));
  }
  return problems;
}
