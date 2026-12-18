// NET-02.2a.5: compiler v21 stage B vectors. Run from the repository root with Node 24,
// --experimental-transform-types and --import ./tools/duel-audit/register-source.mjs.
// Append --write only for intentional regeneration. CI only needs the resulting gzip.
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { canonical, decodeEvents, isFullCase, registeredTracks, replay } from '../../tools/drawing-traces.ts';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';
import { DrawingSession } from '../../src/drawing/session.ts';
import { compileRoute } from '../../src/core/route.ts';

const KEYS = new Set(['x', 'z', 'time', 'inputTime', 'y', 'courseProgress', 'sectionId']);
const value = v => v ?? null;

// Plain arrays in output order. Optional members are null when TypeScript omits them.
export function summary(result) {
  if (!result.ok) return { ok: false, message: result.message, point: result.point ? [result.point.x, result.point.z] : null };
  const r = result.route, d = result.drawing, xzt = p => [p.x, p.z, p.time];
  return {
    ok: true, leadIn: d.leadIn.map(xzt), tail: d.tail.map(xzt), joined: d.joined,
    version: r.version, trackId: r.trackId, trackVersion: r.trackVersion, length: r.length, duration: r.drawingDuration,
    removed: value(r.cleanup?.removedPoints), seconds: value(r.cleanup?.removedSeconds),
    rows: r.points.map(p => [p.x, p.z, value(p.y), value(p.courseProgress), value(p.sectionId), p.distance, p.desiredSpeed, p.curvature]),
    jumps: value(r.jumps), crossings: value(r.crossings?.map(c => [c.id, c.entryDistance, c.exitDistance, c.activation])),
    hops: value(r.hopShortcuts?.map(h => [h.id, h.entryDistance, h.exitDistance])),
    hazards: value(r.hazards?.map(h => [h.from, h.to, h.course, h.kind])),
  };
}

const decode = row => Object.fromEntries([['x', row[0]], ['z', row[1]], ['time', row[2]], ['inputTime', row[3]],
  ['y', row[4]], ['courseProgress', row[5]], ['sectionId', row[6]]].filter(([, v]) => v !== null));

// The isolated worker has already verified the native geometry and installed Q146.
export default function twin({ circuits }, cases) {
  return cases.map(({ id, input }) => summary(compileRoute(input.map(decode), circuits.find(c => c.id === id).track)));
}

// Replay every U0.4 trace with native Math and capture each compile request.
function collect() {
  const cases = [];
  let traces = 0;
  const end = DrawingSession.prototype.end;
  const requests = [];
  DrawingSession.prototype.end = function (...args) {
    const result = end.apply(this, args);
    if (result?.kind === 'compile') requests.push(structuredClone(result.request.samples));
    return result;
  };
  try {
    for (const track of registeredTracks()) {
      const file = new URL('../../fixtures/reference/drawing/' + track.id + '.json.gz', import.meta.url);
      const data = JSON.parse(gunzipSync(readFileSync(file)));
      assert.equal(data.compilerVersion, 21);
      assert.equal(data.trackVersion, track.version);
      for (const item of data.cases) {
        traces++;
        const result = replay(track, data.settings, { ...item, events: decodeEvents(item.events) }, isFullCase(item.id));
        assert.ok(canonical(result) === canonical(item.expected), track.id + '/' + item.id);
        result.filter(s => s.kind === 'compile').forEach((step, k) => {
          const samples = requests.shift();
          samples.forEach(p => Object.keys(p).forEach(key => assert.ok(KEYS.has(key), 'unexpected sample key ' + key)));
          const native = summary(compileRoute(samples, track));
          assert.equal(native.ok, step.result.ok, track.id + '/' + item.id);
          const input = samples.map(p => [p.x, p.z, p.time, value(p.inputTime), value(p.y), value(p.courseProgress), value(p.sectionId)]);
          cases.push({ id: track.id, name: item.id, step: k, input, native });
        });
        assert.equal(requests.length, 0);
      }
    }
  } finally {
    DrawingSession.prototype.end = end;
  }
  assert.equal(traces, 163);
  return cases;
}

// IEEE doubles in order, null as canonical quiet NaN; strings are length-prefixed UTF-8;
// absent lists are -1. RouteCompilerTests.Fingerprint writes the same stream.
export function fingerprint(s) {
  const hash = createHash('sha256'), bytes = Buffer.alloc(8);
  const number = n => { bytes.writeDoubleLE(n ?? NaN); hash.update(bytes); };
  const text = t => { const b = Buffer.from(t ?? ''); number(b.length); hash.update(b); };
  const list = (items, write) => { number(items ? items.length : -1); items?.forEach(write); };
  number(s.ok ? 1 : 0);
  if (!s.ok) { text(s.message); number(s.point?.[0]); number(s.point?.[1]); return hash.digest('hex'); }
  list(s.leadIn, r => r.forEach(number));
  list(s.tail, r => r.forEach(number));
  number(s.joined ? 1 : 0);
  number(s.version); text(s.trackId); number(s.trackVersion);
  [s.length, s.duration, s.removed, s.seconds].forEach(number);
  list(s.rows, r => r.forEach((v, i) => i === 4 ? text(v) : number(v)));
  list(s.jumps, text);
  list(s.crossings, c => { text(c[0]); number(c[1]); number(c[2]); text(c[3]); });
  list(s.hops, h => { text(h[0]); number(h[1]); number(h[2]); });
  list(s.hazards, h => { number(h[0]); number(h[1]); number(h[2]); text(h[3]); });
  return hash.digest('hex');
}

const counts = s => s.ok ? [s.rows.length, s.hazards?.length ?? 0, s.jumps?.length ?? 0, s.hops?.length ?? 0] : null;

if (isMainThread) {
  const cases = collect();
  const { result } = await runDeterministicTask(new URL(import.meta.url), cases.map(({ id, input }) => ({ id, input })));
  const fields = ['x', 'z', 'y', 'progress', 'section', 'distance', 'speed', 'curvature'];
  const maxDelta = Object.fromEntries([...fields, 'length', 'hazard', 'traversal'].map(key => [key, 0]));
  const differences = [];
  let accepted = 0, hazardRoutes = 0, points = 0;
  const delta = (key, a, b) => { maxDelta[key] = Math.max(maxDelta[key], Math.abs(a - b)); };
  const vectors = cases.map(({ id, name, step, input, native }, i) => {
    const actual = result[i], label = id + '/' + name + '#' + step;
    // Outcomes, messages and hazard, jump and Hop counts must agree with native V8.
    assert.equal(actual.ok, native.ok, label);
    if (!actual.ok) assert.equal(actual.message, native.message, label);
    else {
      accepted++;
      assert.deepEqual(counts(actual), counts(native), label);
      assert.deepEqual(actual.jumps, native.jumps, label);
      assert.deepEqual(actual.hops?.map(h => h[0]) ?? null, native.hops?.map(h => h[0]) ?? null, label);
      assert.deepEqual(actual.hazards?.map(h => h[3]) ?? null, native.hazards?.map(h => h[3]) ?? null, label);
      assert.deepEqual(actual.crossings?.map(c => c[0]) ?? null, native.crossings?.map(c => c[0]) ?? null, label);
      actual.rows.forEach((row, j) => row.forEach((v, k) => {
        if (typeof v === 'number' && typeof native.rows[j][k] === 'number') delta(fields[k], v, native.rows[j][k]);
        else assert.equal(v, native.rows[j][k], label);
      }));
      delta('length', actual.length, native.length);
      actual.hazards?.forEach((h, j) => [0, 1, 2].forEach(k => delta('hazard', h[k], native.hazards[j][k])));
      actual.hops?.forEach((h, j) => [1, 2].forEach(k => delta('traversal', h[k], native.hops[j][k])));
      if (actual.hazards) hazardRoutes++;
      points += actual.rows.length;
    }
    const hash = fingerprint(actual);
    if (hash !== fingerprint(native)) differences.push(label);
    return { id, name, step, input, ok: actual.ok, counts: counts(actual), hash };
  });
  const path = new URL('./drawing-route.json.gz', import.meta.url);
  const json = JSON.stringify(vectors, (_, v) => Object.is(v, -0) ? JSON.rawJSON('-0') : v);
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale stage B vectors');
  console.log({ traces: 163, compiles: cases.length, accepted, hazardRoutes, points, nativeDigestDifferences: differences.length, maxDelta });
}
