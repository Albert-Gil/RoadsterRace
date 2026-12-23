# Native reference vectors (U3.1.1)

What the web game's own TypeScript answers for the offline logic that the Unity `Game` assembly ports
([U3 plan](../../docs/plans/pending/unity-u3-delivery.md#u31--foundations)). Recorded by
[`tools/native-vectors.ts`](../../tools/native-vectors.ts), checked by `tests/unit/native-vectors.test.ts`.

```
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/native-vectors.ts --write
```

Without `--write` it regenerates and compares. Record again after any change to rules, compiler, contact, computer or
track versions, saves, the tutorial or the race camera. `index.json` holds those versions, the track checksums, and the
functions and case counts per file; its `sha256` is over the uncompressed JSON text.

## Files

| File | Web source | Used by |
| --- | --- | --- |
| `drawing-session` | `src/drawing/session.ts`, `continueStroke` in `src/main.ts` | U3.2.1 |
| `sectors` | `src/core/drawing-sectors.ts`, `src/app/drawing-mode.ts`, `beginDrawing` in `src/main.ts` | U3.2.1 |
| `partial-line` | `src/core/partial-line.ts` | U3.2.1 |
| `ramp-warnings` | `src/core/ramp-warnings.ts` | U3.2.1, U3.2.6 |
| `race-camera` | `src/presentation/race-camera.ts`, zoom and velocity rules in `src/main.ts` | U3.2.2 |
| `saves` | preferences, graphics, race camera, progression and challenge readers | U3.2.3, U3.3.2 |
| `lap-recorder` | `src/core/lap-replay.ts`, `src/presentation/lap-storage.ts` | U3.3.1 |
| `tournament-resume` | `src/presentation/tournament-storage.ts`, `src/core/series.ts` | U3.3.2 |
| `progression`, `challenges` | `src/core/progression.ts`, `src/core/challenges.ts` and their stores | U3.3.2 |
| `tutorial` | `src/app/tutorial.ts` | U3.3.3 |

## Format

Each `.json.gz` file is `{ version, module, shared?, cases }`. A case is `{ id, kind, fn, input, expected, difference? }`:

- `fn` names the web function, or a rule copied from the page (listed under [porting](#things-to-know-when-porting)).
- `kind` is `normal`, `edge` or `rejected`. `rejected` means that the web refuses the input, falls back or awards nothing.
- `shared` holds data that several cases use: routes, camera frames, constants and column names.
- `expected` is `null` when the function returns nothing. Members that are undefined in the web are left out.

**Numbers** are the shortest text that reads back to the same double. `-0` is written as `-0`. `Infinity` and `NaN` are
strings, because JSON has no form for them: a whole-lap `end` has progress `"Infinity"`.

**Rows.** Lists of points, states and frames are rows; `shared` names their columns:

| File | Rows | Columns in `shared` |
| --- | --- | --- |
| `drawing-session`, `sectors`, `partial-line` | drawing samples and points | `sampleFields` |
| `drawing-session` | `pickContinueSample` candidates | `candidateFields` |
| `sectors` | `drawnProgress` visits (`point` is an index into the input) | `visitFields` |
| `ramp-warnings`, `tutorial` | route points | `pointFields` |
| `lap-recorder` | race states; record frames; `laps` (`duration` is a lap time first seen at that `state` index) | `stateFields`; `frameFields`; `lapFields` |
| `tutorial` | race state after each tick | `tickFields` |
| `race-camera` | `followSequence` input and result | `followInputFields`; `followResultFields` |

In sample rows, missing values are `null` and trailing ones are left out. Long lists are a `{ count, fields, sha256 }` digest, defined in `digest` of `tools/drawing-traces.ts` and in the
[drawing README](../reference/drawing/README.md).

**Stored texts** (`stored`, `text`) are exact. When comparing what a port writes, compare the parsed value: member order
does not matter, except that medals keep the order in which circuits were first added (`newAwards` lists them that way).

## Drawing session cases

**`replayDrawing`** plays a stored U0.4 drawing. `expected.steps` has one entry per outcome, as in the drawing README; its
`samples` is the digest of what the compiler received. For phone sectors, `expected.samples` also holds those samples in
full, one list per compile.

**`DrawingSession`** scripts create a session with `sectors` sectors and make the calls in `input.steps`.
`expected.steps` has the result and state after each call, so the first step that differs shows where a port goes wrong.
`expected.samples` is the line at the end.

| `op` | Call |
| --- | --- |
| `begin`, `continueFrom`, `continueCandidates`, `restartSector`, `chooseWhole`, `undo`, `cancel`, `restore` | The method of that name |
| `moves` | `add(point, time)` for each row; `time` is the input event time. The page drops them unless `pointer` owns the stroke, so a script may contain moves that must change nothing |
| `end` | `end(pointer, point, time)`. If the result is `compile`, the samples are compiled at that moment and the reply is kept |
| `accept` | Delivers the kept reply. `change` replaces members of the request first, to imitate a reply for another turn, revision or circuit. `compiled` is the reply |

`state.view` is `sectorView(true)`.

## Precision

Everything runs under the [Q146 math twin](../net/math-vectors/README.md), so results that feed the compiler can be
compared bit for bit. **Exception:** compare `race-camera` within 1e-9 (absolute). Its zoom smoothing uses
`Math.log`, which the twin does not cover, and nothing in it reaches the simulation.

## Things to know when porting

- **PAR-071, 22 cases marked `difference`.** Unity corrects the message for laps drawn backwards (Q58 A); these cases
  record what the web says today. In phone sectors a full lap drawn backwards (`sectors-wrong-way`) gives no reason: the
  session answers `sector`, and the page shows its usual "Touch the glowing end to continue."
- **The live zoom is not `pinchSpan`.** Those helpers (`pinchSpan`, `clampSpan`) are called only by tests. The game uses
  its own rule in `src/main.ts`, recorded as `raceZoom`. Where the whole course is narrower than 73 m, the view is the
  same but the stored zoom factor is not.
- **Rules copied from `src/main.ts` and `scene.ts`** (`pickContinueSample`, `sectorCount`, `raceZoom`, `followSequence`,
  `raceCameraChoice`, `raceZoomFactor`, the tour steps and the tutorial loop) exist only inline there. The recorder pins
  their source text and stops when it changes.
- **`replayDrawing` cases read their input** from `fixtures/reference/drawing`. Those files hold native-math routes;
  use the digests here for the port. Outcomes and messages are the same in both.
- **`tutorialLap`** checks for a prompt after every tick; the web checks once per drawn frame. The step taken right after
  an answer is listed without a check.
- **Text rules follow JavaScript.** Names count code points, and a byte order mark counts as white space. Saves parse
  strictly: no trailing commas, no `NaN`, no byte order mark, and the last of two equal members wins.
