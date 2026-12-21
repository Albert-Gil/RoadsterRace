# Drawing traces and compiler fixtures (U0.4)

Recorded drawing input on all ten registered circuits, with the exact result compiler v21 (rules v22) makes of it,
for the Unity port ([U0/U1 plan](../../../docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline)).
193 cases, about 1.3 MB gzipped.

- `<circuit-id>.json.gz`: one circuit, gzipped JSON (`DrawingFile` in `tools/drawing-traces.ts`): versions, the
  sector settings, and the cases.
- `index.json`: versions, sector settings, and a coverage table: every case with its outcome (accepted, rejected,
  begin-rejected), rejection message, hazard count, and the jumps and Hop lanes the route took.

Regenerate after any compiler, rules, track, drawing-session or sector-setting change, then update the manifest:

```
node tools/record-drawing-traces.mjs
node tools/reference-manifest.mjs
```

`tests/unit/reference-drawing.test.ts` replays every case on the registered track and on the track loaded from the
U0.5 contract (`fixtures/reference/tracks/`). Both must match the stored result bit for bit. Running the recorder twice
gives byte-identical files.

## What a trace is

A trace is what the page passes to `DrawingSession` (`src/drawing/session.ts`), in order, as `src/main.ts` does:

| op | Letter | Session call | Fields |
| --- | --- | --- | --- |
| start-sector | `s` | `restartSector(0)` (leave the phone overview) | — |
| whole | `w` | `chooseWhole()` | — |
| begin | `b` | `begin(pointer, point, time)`; a refused touch is a `begin-rejected` step | pointer, time, point |
| move | `m` | `add(point, time)`, only while `pointer` owns the stroke | pointer, time, point |
| continue | `c` | `continueFrom(sample, pointer, time, point)` | pointer, time, sample, point (optional) |
| end | `e` | `end(pointer, point, time)`; a `compile` end runs `compileRoute(samples, track)`, then `accept()` | pointer, time, point (optional) |

- `time` is the pointer event timestamp in milliseconds (page clock, coalesced events included).
- `point` is the world position the page's projection returned: `x`, `z` and, on sectioned and terrain tracks,
  `y`, `sectionId` and `courseProgress`. Turning the screen position into a world point belongs to the host camera and
  is not part of the trace. The recorder uses a top-down ray through `drawingRay` (as `groundPoint` does with its
  camera ray on those tracks) and drops events the projection rejects, as the page does.
- `sample` (continue only) is the session sample the host chose from `continueCandidates()` (the page picks the one
  nearest the touch on screen).
- The game compiles in a worker running the same `compileRoute`; replay compiles synchronously.

Stored events are columns aligned with `op`, `null` where an event has no value; columns that would be all null are
left out. `time`, `x`, `z`, `y` and `courseProgress` hold whole numbers, delta-coded over the column's non-null
entries starting from 0: time in hundredths of a millisecond, the rest in millimetres. Decode with a running sum, then
divide by 100 or 1000 in double precision; that gives exactly the values the session received. `pointer`, `sample` and
`sectionId` are stored as they are.

## Expected results

`expected` lists one step per session outcome: `begin-rejected`, `sector` (a phone stroke lifted short of the lap,
with its `progress`), or `compile` with:

- `progress`: course progress at the lift, or `null` in single-stroke mode (the session does not measure it there);
- `input`: a digest of the samples `compileRoute` received;
- `result`: `{ ok: false, message, point?, section? }`, or `{ ok: true, drawing, route }` where `drawing` is the
  trim (raw lead-in, tail, joined) and `route` is the `CompiledRoute`;
- `outcome`: what `accept()` returned (`preview`, `error`, `sector`).

Route points are stored in full for the `clean` case on every circuit. Every other route stores
`{ count, fields, sha256, every, sampled }`: a digest of all points, plus every 36th point and the last one (about one
per 25 m) for debugging.

Digest (`digest()` in `tools/drawing-traces.ts`): SHA-256 over the points column by column. The numeric columns are
taken in this order: `x`, `z`, `y`, `courseProgress`, `time`, `inputTime`, `distance`, `desiredSpeed`, `curvature`. For each
column any point has: the field name, a NUL byte, then one little-endian float64 per point (NaN, 0x7FF8000000000000,
where a point lacks it). Then, if any point has `sectionId`: `sectionId`, NUL, the values joined by LF (empty where
absent), NUL. `fields` lists the columns hashed.

Comparison is exact: the test writes both sides as canonical JSON (sorted keys, shortest round-trip numbers, `-0`
kept, undefined members dropped), and `-0` in the files is written as `-0`.

## Cases (per circuit)

| Case | Exercises | v21 result |
| --- | --- | --- |
| `clean` | Centerline lap from the gate centre at 60 Hz, lifting 6 m past the line | accepted |
| `lead-in-overshoot` | Start 22 m behind the line and 5 m beyond the gate end; 20 m overshoot, then sideways movement | accepted; raw lead-in and tail kept |
| `lift-before-line` | Lift 30 m before the line | accepted; closed onto the gate |
| `pauses-resting-finger` | Holds of 0.3, 1.5 and 3 s with sub-0.35 m jitter; irregular 30–120 Hz; sub-ms coalesced pairs | accepted |
| `loose-human` | Wandering line cutting inside bends | accepted, hazards on some circuits |
| `off-road` | 60 m excursion 1.5 road widths outside the sharpest bend | accepted, hazards on some circuits |
| `inside-cut` | 2.5 road widths inside the sharpest bend, across any infield | accepted, hazards where blocked |
| `wrong-way` | Circuit drawn backwards from the gate | rejected |
| `reverse-u-turn` | Drawn backwards, then a U-turn forward across the line | rejected |
| `incomplete` | Lift at 60% of the lap | rejected |
| `lift-too-early` | Lift 60 m before the line (beyond the 40 m close) | rejected ("Complete one lap…") |
| `lift-road-35`, `lift-road-40`, `lift-road-41` | Lift on the centerline with 35, 40 or 41 m of road left (at most that, to the millimetre); the note gives the closing step to the gate | 35 and 40 accepted; 41 rejected ("Complete one lap…") except Golden Gate (see below) |
| `start-outside` | First touch 45 m behind the line | begin-rejected |
| `lost-contact` | 40 m straight-line gap between two events mid-lap | rejected ("Part of your line is missing") |
| `hop-<lane>` | Lap through each Hop lane branch | accepted; lane in `hopShortcuts` |
| `jump-<jump>` | Lap through each authored jump/crest branch | accepted; jump in `jumps` |
| `sectors-<n>` | Circuits in `phoneDrawingSectors`: lifts at each sector end and once mid-sector, continues, one 10 m retake | sector steps, then accepted |

The exact message of each rejection is in `index.json` and the case file.

## Findings recorded with these fixtures

- No case produces the "Draw the way the big arrows…" message. Backward laps are reported as "Continue around the
  circuit…" or "Start in the glowing box…", because the progress-hinted projection does not count them as backward
  travel. No existing unit test reaches that message either. This records v21 behaviour; it is not a fix.
- `lift-too-early` is rejected everywhere with "Complete one lap…". Until NET-02.2a.5.1 (OI-17, 2026-12-21) the
  three circuits whose course approaches the gate on a curve (Launchsite, Santa Monica, San Diego Fleet) reported
  "Part of your line is missing", because the synthetic closing step counted as lost contact (PAR-072, closed).
- `lift-road-*` (NET-02.2a.5.1, Q170 A): the 40 m early-lift close is measured as road left to drive, not along the
  gate axis, and the synthetic closing step is exempt from the 32 m lost-contact limit. Closing steps in metres
  (35 / 40 / 41 m of road left): Newport Island 31.94 / 34.18 / 34.69, Launchsite 34.61 / 38.09 / 38.60, Golden Gate
  28.31 / 29.46 / 29.79, Santa Monica 33.52 / 35.67 / 35.91, Grand Canyon 34.88 / 39.41 / 40.26, LA nights and LAX
  35 / 40 / 41, Snowy Tahoe 35 / 39.92 / 40.86, Capitan Yosemite 35 / 39.93 / 40.89, San Diego Fleet 32.67 / 34.76 /
  35.05. So the 35 m step exceeds 32 m everywhere except Newport Island and Golden Gate, and the 40 m step everywhere
  except Golden Gate. A closing step within 32 m is accepted whatever the road left, as before; the Golden Gate start
  sits on a bend, so its 41 m case (29.79 m step) is accepted. Where a 41 m step is over 40 m along the gate axis
  (Grand Canyon, LA nights, Snowy Tahoe, Capitan Yosemite, LAX), the unchanged gate-axis check rejects it first, with
  the same message.
- The start check in `compileRoute` said "up to 12 metres behind it", but `GATE_RULES.leadIn` allows 30 m. The session
  refuses such a touch before the compiler sees it, so the message was not reached through the session. Fixed in U0.3
  (OI-11 (c)): the message is now built from `GATE_RULES.leadIn`; no fixture recorded it.
