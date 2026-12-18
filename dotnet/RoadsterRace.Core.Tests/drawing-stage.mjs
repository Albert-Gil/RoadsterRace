// Run from the repository root with Node 24, --experimental-transform-types and
// --import ./tools/duel-audit/register-source.mjs. CI only needs the resulting gzip.
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { isMainThread } from 'node:worker_threads';
import { gunzipSync, gzipSync } from 'node:zlib';
import { canonical, decodeEvents, isFullCase, registeredTracks, replay } from '../../tools/drawing-traces.ts';
import { runDeterministicTask } from '../../tools/determinism/harness.ts';
import { DrawingSession } from '../../src/drawing/session.ts';
import { trimDrawing } from '../../src/core/start-finish.ts';
import { distance } from '../../src/core/geometry.ts';
import { annotateRoad } from '../../src/core/elevation.ts';
import { cleanDrawnRoute, DRAWING_RULES } from '../../src/core/route-cleanup.ts';
import { compressDrawingPauses, gestureSpeeds, prepareDrawingSamples } from '../../src/core/drawing-pace.ts';

function stage(track, input) {
  const timed = annotateRoad(compressDrawingPauses(input), track);
  const cleaned = cleanDrawnRoute(timed, track, true);
  const samples = prepareDrawingSamples(cleaned.samples);
  const speeds = gestureSpeeds(samples, track.length);
  return {
    duration: timed.at(-1).time / 1000, removed: cleaned.removedPoints, seconds: cleaned.removedSeconds,
    rows: samples.map((p, i) => [p.x, p.z, p.time, speeds[i], p.y, p.courseProgress, p.sectionId, p.inputTime]),
  };
}

// The isolated worker has already verified the native geometry and installed Q146.
export default function twin({ circuits }, cases) {
  return cases.map(({ id, input }) => stage(circuits.find(c => c.id === id).track, input));
}

// Capture only the boundary between the existing session and compiler. Replay and
// check the whole historical result with native Math before deriving any vectors.
function collect() {
  const cases = [];
  let traces = 0, accepted = 0;
  const end = DrawingSession.prototype.end;
  const requests = [];
  DrawingSession.prototype.end = function (...args) {
    const value = end.apply(this, args);
    if (value?.kind === 'compile') requests.push(value.request.samples);
    return value;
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
        for (const step of result.filter(s => s.kind === 'compile')) {
          const trimmed = trimDrawing(requests.shift(), track);
          if (!trimmed.ok || trimmed.samples.some((p, i, a) => i &&
            distance(p, a[i - 1]) > track.roadWidth * DRAWING_RULES.longestStepRoadWidths)) {
            assert.equal(step.result.ok, false);
            continue;
          }
          const input = trimmed.samples;
          const native = stage(track, input);
          if (step.result.ok) {
            accepted++;
            const route = step.result.route;
            assert.equal(native.duration, route.drawingDuration);
            assert.equal(native.removed, route.cleanup?.removedPoints ?? 0);
            assert.equal(native.seconds, route.cleanup?.removedSeconds ?? 0);
          }
          cases.push({ id: track.id, name: item.id, input, native });
        }
        assert.equal(requests.length, 0);
      }
    }
  } finally {
    DrawingSession.prototype.end = end;
  }
  assert.equal(traces, 163);
  assert.equal(accepted, 103);
  assert.equal(cases.length, 123);
  return cases;
}

// IEEE doubles in row order, null as canonical quiet NaN. Section IDs are
// length-prefixed UTF-8. Include both clocks, cleanup and every gesture speed.
function fingerprint({ duration, removed, seconds, rows }) {
  const hash = createHash('sha256');
  const bytes = Buffer.alloc(8);
  function number(n) {
    bytes.writeDoubleLE(n ?? NaN);
    hash.update(bytes);
  }
  [duration, removed, seconds].forEach(number);
  for (const row of rows) {
    row.forEach((value, i) => {
      if (i !== 6) return number(value);
      const id = Buffer.from(value ?? '');
      number(id.length);
      hash.update(id);
    });
  }
  return hash.digest('hex');
}

if (isMainThread) {
  const cases = collect();
  const { result } = await runDeterministicTask(new URL(import.meta.url), cases.map(({ id, input }) => ({ id, input })));
  const fields = ['x', 'z', 'timeMs', 'speed', 'y', 'progress', 'section', 'inputTimeMs'];
  const maxDelta = Object.fromEntries(fields.map(key => [key, 0]));
  let count = 0, repairs = 0, maxSeconds = 0;
  const vectors = cases.map(({ id, name, input, native }, i) => {
    const actual = result[i];
    assert.equal(actual.duration, native.duration);
    assert.equal(actual.removed, native.removed);
    maxSeconds = Math.max(maxSeconds, Math.abs(actual.seconds - native.seconds));
    assert.equal(actual.rows.length, native.rows.length);
    actual.rows.forEach((row, j) => row.forEach((v, k) => {
      const ref = native.rows[j][k];
      if (typeof v !== 'number' || typeof ref !== 'number') assert.equal(v, ref);
      else {
        assert.ok(Number.isFinite(v) && Number.isFinite(ref));
        maxDelta[fields[k]] = Math.max(maxDelta[fields[k]], Math.abs(v - ref));
      }
    }));
    count += actual.rows.length;
    if (actual.removed) repairs++;
    return { id, name, input: input.map(p => [p.x, p.z, p.time, p.y, p.courseProgress, p.sectionId, p.inputTime]),
      count: actual.rows.length, hash: fingerprint(actual) };
  });
  const path = new URL('./drawing-stage.json.gz', import.meta.url);
  const json = JSON.stringify(vectors, (_, v) => Object.is(v, -0) ? JSON.rawJSON('-0') : v);
  if (process.argv.includes('--write')) writeFileSync(path, gzipSync(json, { level: 9 }));
  else assert.ok(gunzipSync(readFileSync(path)).toString() === json, 'Stale stage A vectors');
  console.log({ traces: 163, prepared: cases.length, count, repairs, maxDelta, maxSeconds });
}
