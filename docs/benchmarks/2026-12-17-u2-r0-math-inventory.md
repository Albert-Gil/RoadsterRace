# U2.R.0 · `Math.*` inventory for the shared deterministic math (Q146 A)

**Status: complete 2026-12-17.** Inventory only; nothing was implemented. No `src/**`, `fixtures/**`, `server/**` or tag changed.
[Plan row](../plans/pending/unity-u2-delivery.md#u2r--shared-deterministic-math-q146-a) ·
[U1.6 report](2026-12-15-u1-6-float-determinism.md) · [ADR-0011 §6](../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) ·
[`dotnet/README.md`](../../dotnet/README.md#rules-for-net-022-onward)

U2.R.1 writes the shared C# functions, and U2.R.2 the JavaScript twin that records the corpus. Both need to know which
`Math` functions the simulation really calls, where, how often and with what arguments. This record answers that.

## Findings

1. **Q146's six functions are not enough. Two more must be shared: `hypot` and `round`.** `Math.hypot` is 16.1% of all
   dynamic calls (260,663,962, every one with two arguments, 142,442,087 of them while stepping a race) and appears in neither the
   U2 plan, ADR-0011, `dotnet/README.md` nor `docs/NET_PROTOCOL_V1.md`. [U1.6 finding 5](2026-12-15-u1-6-float-determinism.md#findings) measured V8's `Math.hypot`
   differing from `sqrt(x*x + z*z)` by up to 2 ulp (727 of 2,048 sampled outputs), so a .NET port cannot reproduce a V8 race
   that calls it. `Math.round` (5.1% of calls, 46,184,297 while stepping) differs by meaning, not by ulp: JavaScript
   rounds ties toward +∞ and returns `-0` for arguments in [-0.5, -0]; .NET's `Math.Round` rounds ties to even. Owner
   notice below.
2. **The six functions cover 64.3% of the calls** (1,043,087,828 of 1,623,288,017), 360 of the 583 call sites in
   `src/core`. `max` and `min` alone are 62.7%. `sin`, `cos`, `atan2` and `exp` are 1.6% together, but are where the
   platforms differ by ulps.
3. **Signed zeros reach the shared `Min`/`Max` for real.** 103,571 `Math.max` calls and 137 `Math.min` calls in the
   corpus received `+0` and `-0` together; U1.6 found the iPhone returns different zeros there. `atan2(+0, x<0)` (the ±π
   branch cut) is hit 166,559 times, always with `+0`; `exp(-0)` is every zero argument `exp` receives (484,323).
4. **The race path is smaller than the whole of `src/core`.** Track construction (`src/core/tracks/**`,
   `road-geometry.ts`, the lazy fields) runs once per process: 90,248,598 calls. `tan`, `sign` and five of nine `sqrt`
   sites run only there (corpus calls: 168, 169, 46, none at race time). If the port imports the canonical track
   contract (NET-02.2a.2) instead of rebuilding tracks, they need no shared version.
5. **The twin must not change how the tracks are built.** The track contract in `fixtures/reference/tracks/` was
   exported by native V8 math. A twin installed before `src/core` loads would change track geometry by ulps at
   construction (28,952,569 `hypot`, 31,526,053 `min` and 29,180,861 `max` calls, plus `sin`, `cos`, `exp`, `tan`),
   so the corpus-2 races would run on different doubles from the ones C# imports. Install the twin after every
   circuit and lazy field is realized (the census harness forces every lazy field right after loading, so that is
   feasible) or regenerate the contract: a U2.R.2 /
   NET-02.2a.2 decision, see [Effects on later rows](#effects-on-later-rows).
6. **Everything else is exact or absent.** `abs`, `floor`, `ceil` and `sqrt` are IEEE operations that matched on every
   U1.6 platform. `**` appears on 7 lines (10 occurrences), always with exponent 2: nearest-segment integer arithmetic
   and track construction; on V8 `x**2` equalled `x*x` for all 40,000,000 samples. No `Math.random`, no `Math.fround`, no
   clock in `src/core`; no NaN reaches any `Math` call in the corpus.
7. **The generator adds no math of its own.** `tools/duel-audit/net-corpus.ts` calls no `Math.*`; `record-net-corpus.mjs`
   has one `Math.round` for a timing log. `src/content/circuits.ts` adds 15 call sites (thumbnail path, `round`, `min`,
   `max`) that run at import and never affect a race.

## Scope and method

| | |
| --- | --- |
| Measured at | `1a901b9`, `src/core` unchanged by this turn. `ref-u0` (`a5ec9a2`), the historical corpus and the live web math are untouched. |
| Machine | Windows 11 x64, Intel i7-11800H (8 cores), Node 24.20.0, V8 13.6.233.17 |
| Static set A | the 64 files of `src/core/**` (41 plus `tracks/` 23) and the JSON they import (`src/content/ramp-clearing.json`); no external imports |
| Static set B | the import closure of `tools/duel-audit/net-corpus.ts` and `record-net-corpus.mjs`: 47 `src/core` files, `src/content/circuits.ts` and the two tool files; `node:fs`, `node:zlib` only |
| Static scan | comment- and string-aware tokenizer; matches `Math.<name>`, `Math[...]`, a bare `Math`, `**`, `toFixed`, `parseFloat`, typed arrays, clocks, `.sort`. Cross-check: `rg -o "\bMath\s*\.\s*\w+" src/core` gives the same per-function counts (137, 96, 90, 50, 43, 42, 39, 34, 30, 22, 20, 9, 5, 3, 3, 1, 1). No aliased or computed `Math` use exists. |
| Dynamic census | counting wrappers on `Math.*` installed before `src/core` loads; all 46 corpus scenarios recorded in memory with `recordRace` (the recorder CLI was **not** run, it would overwrite the historical corpus). Every race matched `fixtures/net/corpus/index.json` (ticks and summary), so the wrappers change nothing. 119,437 ticks, 427 s. |
| Phases | **build**: loading every circuit and forcing all lazy track fields, once per process. **setup**: route compile (including the hazard scenario's candidate search), grid and scenario lines, outside `LocalRace`. **sim**: inside `LocalRace` methods (`step`, `pressThrust`, `pressHop`, `clearCommands`, `drainEvents`, `standings`, `courseProgress`). A sampled stack run (every 4,001st call, 4 scenarios; `census2.mjs`) puts most setup calls in `route-cleanup.ts`. |
| Harness noise | the harness's own ~50 `Math.round` calls (timing output) are in the `round` row; they change no count that matters. |

Evidence: [`results/u2-r0/`](results/u2-r0/): `math-sites.tsv` (all 641 sites with file, line, function, argument count and
generator reachability), `census-corpus.json` (the raw census), and the four scripts. They are evidence tooling, not
maintained; U2.R.2 owns the maintained harness.

## Inventory by function

Static sites are in `src/core`; constants (`PI`, `SQRT1_2`) are uses, not calls. Dynamic calls are over the 46-race corpus.
"U1.6" is the finding for that operation on the iPhone, .NET (Linux, Windows) and V8.

| Function | Sites | Arguments (dynamic) | Build | Setup | Sim | Share | U1.6 | Shared version needed |
| --- | ---: | --- | ---: | ---: | ---: | ---: | --- | --- |
| `max` | 137 | 2: 519.9M, 3: 97.4M, 5: 60.7M, spread up to 626 | 29,180,861 | 313,579,655 | 335,193,562 | 41.8% | differs on iPhone (signed zero) | **Q146** (2, 3, 5 and array forms) |
| `min` | 96 | 2: 338.8M, 3: 161, spread up to 626 | 31,526,053 | 84,241,378 | 223,056,228 | 20.9% | same | **Q146** (2 and array forms) |
| `hypot` | 43 | 2: 260,663,962 (the one 3-argument site never runs) | 28,952,569 | 89,269,306 | 142,442,087 | 16.1% | V8 differs up to 2 ulp | **Beyond Q146: add** |
| `abs` | 90 | 1 | 85,795 | 102,711,302 | 54,900,258 | 9.7% | exact | no (`Math.Abs`) |
| `round` | 20 (+11) | 1 | 73,921 | 35,778,457 | 46,184,297 | 5.1% | exact only as the probe's `RoundHalfUp` | **Beyond Q146: add** |
| `floor` | 34 | 1 | 105,278 | 13,484,814 | 27,150,593 | 2.5% | exact | no (`Math.Floor`) |
| `ceil` | 22 | 1 | 2,333 | 5,202 | 39,053,594 | 2.4% | exact | no (`Math.Ceiling`) |
| `sin` | 50 | 1, range -219 to 222 rad | 134,944 | 1,471,732 | 7,903,526 | 0.6% | differs, ≤ 1 ulp | **Q146** |
| `cos` | 42 | 1, range -11.3 to 8.94 rad | 9,500 | 1,463,460 | 8,002,093 | 0.6% | differs, ≤ 1 ulp | **Q146** |
| `atan2` | 30 | 2; never `(0,0)`; `y` never `-0` | 587 | 692,765 | 4,581,571 | 0.3% | differs, ≤ 1 ulp | **Q146** |
| `exp` | 5 | 1, range -49.5 to `-0`; 3 sites in `simulation.ts` | 176,374 | 0 | 1,873,539 | 0.1% | differs, ≤ 1 ulp | **Q146** |
| `sqrt` | 9 | 1 | 46 | 0 | 0 | ~0% | exact | no (`Math.Sqrt`) |
| `sign` | 3 | 1 | 169 | 0 | 0 | ~0% | not probed | build only; only if tracks are rebuilt in C# |
| `tan` | 1 | 1, range 0 to 1.05 | 168 | 0 | 0 | ~0% | not probed | build only; only if tracks are rebuilt in C# |
| `imul` | 1 | 2 integers | 0 | 0 | 0 | 0% | not probed | no; integer; CPU only (`computer.ts:47`, NET-02.5) |
| `PI` | 39 | constant | | | | | exact | no (`Math.PI`) |
| `SQRT1_2` | 3 | constant `0.7071067811865476` | | | | | exact | no: C# has no `Math.SQRT1_2`; write the literal |
| **Total calls** | **583** | | **90,248,598** | **642,698,071** | **890,341,348** | | | **1,623,288,017** |

Notes:

- *Sites* counts `src/core`; `round` has 11 more in `circuits.ts` and the recorder (shown as `+11`).
- `min`/`max` arities in the dynamic data go up to 626 (spreads of footprint, height or crest arrays); 18 sites of each
  spread an array (including `circuits.ts`). No call received zero arguments (`Math.min()` is `+Infinity`) and none received NaN.
- U1.6 probed `min` and `max` with two arguments only, `hypot` with two, and `round` as the C# probe's `RoundHalfUp`
  (not `Math.Round`). Neither the array forms nor `tan`, `sign` or `imul` were probed.
- Infinite arguments occur: `min` 5,495,379 (sentinels), `max` 474, `abs` 70. Every `exp` zero argument is `-0`.

### Source locations

`Gen` is Y when the corpus generator reaches the file. Counts per function; `·` is zero. The full list with line numbers is
[`math-sites.tsv`](results/u2-r0/math-sites.tsv).

| File | Gen | Σ | sin | cos | atan2 | exp | min | max | hypot | abs | floor | ceil | round | sqrt | sign | tan | imul | PI | SQRT1_2 |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `src/content/circuits.ts` | Y | 15 | · | · | · | · | 3 | 2 | · | · | · | · | 10 | · | · | · | · | · | · |
| `core/barriers.ts` | Y | 33 | 1 | 1 | 2 | · | 10 | 10 | 2 | 5 | · | 2 | · | · | · | · | · | · | · |
| `core/bridge.ts` | – | 2 | · | · | · | · | · | · | 1 | 1 | · | · | · | · | · | · | · | · | · |
| `core/computer.ts` | – | 49 | 2 | 1 | 2 | · | 12 | 10 | · | 13 | 1 | 1 | · | 4 | · | · | 1 | 2 | · |
| `core/decks.ts` | Y | 16 | 2 | 2 | 1 | · | 2 | 4 | · | 5 | · | · | · | · | · | · | · | · | · |
| `core/drawing-pace.ts` | Y | 8 | · | · | · | · | 1 | 6 | · | · | · | 1 | · | · | · | · | · | · | · |
| `core/drawing-sectors.ts` | – | 17 | 1 | 1 | 3 | · | 3 | 3 | · | 5 | · | · | 1 | · | · | · | · | · | · |
| `core/elevation.ts` | Y | 39 | · | · | · | · | 9 | 11 | 4 | 5 | 6 | · | 4 | · | · | · | · | · | · |
| `core/geometry.ts` | Y | 8 | · | · | · | · | 1 | 2 | 2 | · | · | · | · | · | · | · | · | 3 | · |
| `core/hazards.ts` | Y | 4 | · | · | · | · | · | 1 | · | · | 1 | 2 | · | · | · | · | · | · | · |
| `core/hop-shortcuts.ts` | Y | 28 | 1 | 2 | 5 | · | 4 | 9 | 1 | 3 | · | 3 | · | · | · | · | · | · | · |
| `core/lap-replay.ts` | – | 2 | · | · | · | · | · | 2 | · | · | · | · | · | · | · | · | · | · | · |
| `core/local-race.ts` | Y | 25 | 2 | 2 | 1 | · | 3 | 6 | · | 4 | 5 | 1 | 1 | · | · | · | · | · | · |
| `core/nearest.ts` | Y | 29 | · | · | · | · | 7 | 10 | 2 | · | 10 | · | · | · | · | · | · | · | · |
| `core/partial-line.ts` | – | 1 | · | · | · | · | · | 1 | · | · | · | · | · | · | · | · | · | · | · |
| `core/ramp-clearing.ts` | – | 4 | · | · | 1 | · | 1 | · | · | 1 | · | · | 1 | · | · | · | · | · | · |
| `core/ramp-warnings.ts` | – | 1 | · | · | · | · | 1 | · | · | · | · | · | · | · | · | · | · | · | · |
| `core/road-geometry.ts` | Y | 21 | 1 | 1 | 2 | · | 3 | 4 | 1 | 5 | · | 2 | · | · | 1 | 1 | · | · | · |
| `core/route-cleanup.ts` | Y | 29 | · | · | · | · | 4 | 15 | 1 | 5 | 1 | · | 3 | · | · | · | · | · | · |
| `core/route.ts` | Y | 17 | · | · | 2 | · | 2 | 7 | 1 | 2 | 1 | 1 | 1 | · | · | · | · | · | · |
| `core/rules.ts` | Y | 2 | · | · | · | · | · | · | · | · | · | · | · | · | · | · | · | 2 | · |
| `core/seat-limits.ts` | Y | 2 | · | · | · | · | 1 | 1 | · | · | · | · | · | · | · | · | · | · | · |
| `core/series.ts` | – | 5 | · | · | · | · | · | · | · | · | · | · | 5 | · | · | · | · | · | · |
| `core/simulation.ts` | Y | 66 | 4 | 5 | 7 | 3 | 5 | 15 | 7 | 13 | 4 | 3 | · | · | · | · | · | · | · |
| `core/start-finish.ts` | Y | 9 | · | · | · | · | 2 | 2 | · | 5 | · | · | · | · | · | · | · | · | · |
| `core/stepping.ts` | Y | 9 | · | · | · | · | 3 | 2 | 4 | · | · | · | · | · | · | · | · | · | · |
| `core/support.ts` | Y | 38 | 6 | 6 | 1 | · | 5 | 7 | 1 | 12 | · | · | · | · | · | · | · | · | · |
| `core/terrain.ts` | Y | 2 | · | · | · | · | · | · | · | · | 2 | · | · | · | · | · | · | · | · |
| `core/tournament.ts` | – | 4 | · | · | · | · | · | · | · | · | · | · | 4 | · | · | · | · | · | · |
| `core/tracks/canyon-south-rim.ts` | Y | 1 | 1 | · | · | · | · | · | · | · | · | · | · | · | · | · | · | · | · |
| `core/tracks/fleet-rail-geometry.ts` | – | 4 | · | · | · | · | · | · | 3 | · | · | 1 | · | · | · | · | · | · | · |
| `core/tracks/golden-gate.ts` | Y | 2 | · | · | · | · | 1 | 1 | · | · | · | · | · | · | · | · | · | · | · |
| `core/tracks/grand-canyon.ts` | – | 9 | 1 | 1 | · | · | · | · | 1 | · | · | 2 | · | · | · | · | · | 2 | 2 |
| `core/tracks/la-nights.ts` | Y | 6 | 1 | 1 | · | · | · | · | · | · | · | · | · | · | · | · | · | 4 | · |
| `core/tracks/lax.ts` | Y | 16 | 2 | 2 | · | · | 3 | · | 1 | · | · | · | · | 1 | 2 | · | · | 5 | · |
| `core/tracks/orbital.ts` | Y | 20 | 5 | 5 | · | · | · | · | · | · | · | · | · | · | · | · | · | 10 | · |
| `core/tracks/outcrop.ts` | Y | 12 | 7 | 4 | · | · | · | · | · | · | · | · | · | · | · | · | · | 1 | · |
| `core/tracks/san-diego-fleet.ts` | Y | 10 | 1 | 1 | · | · | · | · | 3 | · | · | · | · | 4 | · | · | · | · | 1 |
| `core/tracks/santa-monica.ts` | Y | 3 | 1 | · | · | · | 1 | 1 | · | · | · | · | · | · | · | · | · | · | · |
| `core/tracks/snowy-tahoe.ts` | Y | 2 | · | · | · | · | 1 | 1 | · | · | · | · | · | · | · | · | · | · | · |
| `core/tracks/tahoe-terrain.ts` | Y | 9 | 2 | · | · | 1 | 3 | · | 1 | · | 1 | 1 | · | · | · | · | · | · | · |
| `core/tracks/yosemite-terrain.ts` | Y | 16 | · | · | · | 1 | 7 | 5 | 1 | · | 1 | 1 | · | · | · | · | · | · | · |
| `core/tracks/yosemite-water.ts` | Y | 30 | 7 | 5 | 3 | · | 1 | · | 2 | 1 | 1 | · | · | · | · | · | · | 10 | · |
| `core/vehicle-contact.ts` | Y | 15 | 2 | 2 | · | · | · | 1 | 4 | 5 | · | 1 | · | · | · | · | · | · | · |
| `tools/duel-audit/record-net-corpus.mjs` | Y | 1 | · | · | · | · | · | · | · | · | · | · | 1 | · | · | · | · | · | · |

Totals: 625 sites in `src/core` (527 in the 32 files the generator reaches, 98 in the other 11 files with sites:
`computer.ts` 49, `drawing-sectors.ts` 17, `series.ts` 5, `tournament.ts` 4, `ramp-clearing.ts` 4 and others), 140 in `tracks/**`
and 641 with `circuits.ts` and the recorder.

Locations beyond Q146's six (`file`: lines):

- **hypot** (43): `core/barriers.ts`: 85, 105; `core/bridge.ts`: 4; `core/elevation.ts`: 152, 170, 185, 189; `core/geometry.ts`: 4, 31; `core/hop-shortcuts.ts`: 154; `core/nearest.ts`: 41, 70; `core/road-geometry.ts`: 39; `core/route-cleanup.ts`: 40; `core/route.ts`: 66; `core/simulation.ts`: 195, 272, 278, 329, 339, 374, 398; `core/stepping.ts`: 82, 111, 136, 138; `core/support.ts`: 139; `core/tracks/fleet-rail-geometry.ts`: 8; `core/tracks/grand-canyon.ts`: 27; `core/tracks/lax.ts`: 100; `core/tracks/san-diego-fleet.ts`: 10, 17; `core/tracks/tahoe-terrain.ts`: 43; `core/tracks/yosemite-terrain.ts`: 14; `core/tracks/yosemite-water.ts`: 65, 74; `core/vehicle-contact.ts`: 29, 38, 44
- **round** (31): `src/content/circuits.ts`: 28, 31, 34, 37, 40, 43, 45, 47, 48, 49; `core/drawing-sectors.ts`: 33; `core/elevation.ts`: 95, 98, 184, 190; `core/local-race.ts`: 153; `core/ramp-clearing.ts`: 96; `core/route-cleanup.ts`: 42, 70, 152; `core/route.ts`: 125; `core/series.ts`: 37, 39, 49; `core/tournament.ts`: 27, 29; `tools/duel-audit/record-net-corpus.mjs`: 20
- **sqrt** (9): `core/computer.ts`: 60, 71, 130, 132; `core/tracks/lax.ts`: 93; `core/tracks/san-diego-fleet.ts`: 20, 22, 47
- **sign** (3): `core/road-geometry.ts`: 14; `core/tracks/lax.ts`: 63, 93
- **tan** (1): `core/road-geometry.ts`: 12
- **imul** (1): `core/computer.ts`: 47
- **Exponent operator** (7 lines, exponent 2 each): `core/nearest.ts`: 47, 117 (integer); `core/tracks/yosemite-terrain.ts`: 10, 12; `core/tracks/tahoe-terrain.ts`: 23, 35; `core/tracks/lax.ts`: 93. All but `nearest.ts` run at track construction.
- **Spread and multi-argument `min`/`max`:** `min`: `road-geometry.ts` 14 (3 arguments); `max`: `nearest.ts` 99 (two sites, 3), `support.ts` 138 (two sites, 3), `route-cleanup.ts` 28 (5). Spreads: `barriers.ts` 13, `decks.ts` 9, `elevation.ts` 79, `hop-shortcuts.ts` 35–38, `support.ts` 14, `tracks/yosemite-terrain.ts` 10, 17, 18, `tracks/snowy-tahoe.ts` 52–53, `tracks/lax.ts` 94, `content/circuits.ts` 67.

## Numerical risks

| # | Risk | Evidence | What it requires |
| --- | --- | --- | --- |
| R1 | Library functions differ by ulps between platforms and even between CPUs (FMA) | U1.6 findings 2, 3, 5 | `sin`, `cos`, `atan2`, `exp`, `hypot` built from IEEE basic operations (`+ - * /`, `sqrt`, floor), no library call, no FMA |
| R2 | `hypot` is outside Q146 and is hot | 260.7M calls; V8 `Math.hypot` ≠ `sqrt(x*x+z*z)` | One shared `Hypot(x, z)`; the twin must override `Math.hypot`. Overflow is irrelevant (arguments ≤ 413 m) but infinity and NaN differ: `Math.hypot(Infinity, NaN)` is `Infinity`, the sqrt form gives NaN. None occurs in the corpus |
| R3 | `Math.round` meaning differs | JS ties go toward +∞, `-0` for [-0.5, -0]; .NET ties to even. 0 exact ties among 82M corpus calls, so the corpus would not catch the difference | Shared `Round` with JavaScript semantics (U1.6's `RoundHalfUp` is the starting point). Users (by file purpose, not traced call by call): lap wrapping in `elevation.ts` (4 sites), `route-cleanup.ts`, `route.ts`, `local-race.ts:153` (hundredths of a second) |
| R4 | Signed zeros | `max`: 103,571 mixed-zero calls, `min`: 137; `stateHash` keeps the sign of zero; `atan2` turns it into ±π | Shared `Min`/`Max` returning `-0` for `min(+0,-0)` and `+0` for `max(+0,-0)`, NaN-propagating; `atan2` with `y = ±0` and `x < 0` gives `±π`; `exp(±0) = 1` |
| R5 | `Min`/`Max` shapes | 2, 3 and 5 arguments, spreads up to 626, first-argument identity `±Infinity` for empty input | Overloads for 2, 3, 5 and array/span; left fold, same result as the spec for any order of non-NaN values |
| R6 | Argument domains the accuracy work should cover | `sin` ±222 rad, `cos` ±11.3, `exp` [-49.5, -0], no `atan2(0,0)`, no NaN | U2.R.1 states error over at least these ranges and also the edge cases (±0, subnormal, huge, NaN) the plan lists |
| R7 | Twin versus track build | 90.2M build-phase calls with the six plus `hypot`, `tan` and `sqrt`; the contract was exported on native math | Install the twin after all circuits and lazy fields are realized, or regenerate the contract; assert corpus-2 track checksums equal the contract |
| R8 | `Float32Array` heights | `tracks/yosemite-terrain.ts:8`, `tracks/tahoe-terrain.ts:30`, `types.ts:33` store `float32` and widen on read | C# must keep `float[]` and widen on read; the contract export must preserve the float32 values (check at NET-02.2a.2) |
| R9 | `-0`, NaN and Infinity in recorded data | `encodeSnapshot` writes them as strings; `JSON.stringify(-0)` is `"0"` | The C# reader must apply the same decode; route `lines` are plain JSON |
| R10 | Out of Math scope, reported only | 13 `.sort` sites (9 in files the port will contain: `vehicle-contact.ts:28`, `nearest.ts:49`, `barriers.ts:40`, `decks.ts:43`, `hazards.ts:38`, `ramp-clearing.ts:93`, `local-race.ts:57, 76, 154`); JavaScript's sort is stable, .NET's `Array.Sort` is not | Stable sort or a tie-break in the port rows (not analysed here) |

FMA: U1.6 found no fused multiply-add on .NET or IL2CPP, so `x*x + z*z` is portable today. NET-02.3.2 owns the iPhone leg.

## Q146 additions (owner notice)

Under U2.R.0's exit gate, functions beyond Q146's six are reported and added under Q146 with notice to the owner. Reported:

| Function | Action | Why |
| --- | --- | --- |
| `hypot` | **Add** to Q146 | Hot path, platforms differ (R2); without it no corpus-2 tick can match |
| `round` | **Add** to Q146 | Semantics differ from .NET (R3); the race path uses it per tick |
| `sign`, `tan` | **Defer** (no addition now) | Build only; needed only if track construction is ever ported instead of imported. `Math.Sign` throws on NaN in .NET and returns `int`; a `double` version would be needed then |
| `imul`, `sqrt`, `abs`, `floor`, `ceil`, constants | **No shared version** | Integer or exact IEEE operations; use the .NET equivalents (`SQRT1_2` as a literal) |

The PM updates the Q146 wording and the U2.R.1–U2.R.3 scopes; this record does not edit the plan.

## Effects on later rows

- **U2.R.1** (Opus-H): `Sin`, `Cos`, `Atan2`, `Exp`, `Hypot`, `Round`, and `Min`/`Max` with the R4/R5 shapes, in `Determinism/**`, with the
  R6 domains stated. Detailed in the [recommendation](#recommendation-u2r1-next).
- **U2.R.2** (Sol-H): the twin must also override `Math.hypot` and `Math.round`, and be installed after track realization
  (R7); the harness can reuse `census.mjs`'s loader hooks. `tools/duel-audit/math-probe.mjs` gains `hypot` (3 arguments are
  not needed on the race path), array `min`/`max` and a real `Math.round` row.
- **U2.R.3** (Son-H): the 10^6 vectors should include the arguments the census saw (ranges in R6), the mixed-zero `min`/`max`
  pairs, `atan2` with `y = ±0` and `x < 0`, `hypot` with zeros, `round` at exact ties and at [-0.5, 0).
- **U2.R.4** (Son-H): the 1p corpus is 22,793 of 119,437 ticks, so the re-record needs about a fifth of this census's
  call volume (not measured separately). The generator is `tools/duel-audit/record-net-corpus.mjs` writing to
  `fixtures/net/corpus/`; it must be given a different output directory for corpus-2 (its `out` is fixed in the file), which
  is a small `tools/duel-audit/` change for that turn.
- **NET-02.2a.2** and **NET-02.5.1**: build-phase math stays in TypeScript (R7, R8). The CPU controller adds `sqrt` (4
  sites), `imul` (1) and `PI` (2), none exercised by the corpus (0 `sqrt` or `imul` calls at race time), so its fixtures
  come from NET-02.5.1.

## Not covered

`server/**`, `src/online/**` and `src/duels/**` also call `Math.*` (not counted) but are not in `src/core` or the generator's
closure; the .NET room server (NET-03) will not run them. Multi-car dynamic call counts are included in the totals but the
1p-only subset was not measured. `computer.ts` is not exercised by any corpus entry (confirmed by the zero race-time
`sqrt` and `imul` counts). The accuracy of any shared function is U2.R.1's gate, not measured here.

## Reproduce

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
node docs\benchmarks\results\u2-r0\scan-math.mjs . scan.json          # static closure and sites
node docs\benchmarks\results\u2-r0\arity.mjs . scan.json arity.json   # argument counts
node docs\benchmarks\results\u2-r0\census.mjs . census.json           # all 46 races, about 7 minutes, writes only census.json
node docs\benchmarks\results\u2-r0\census.mjs . census.json coastal-launch-1p   # one race, about 20 s
rg -o "\bMath\s*\.\s*\w+" src/core -g "*.ts" --no-filename | Group-Object | Sort-Object Count -Descending | Select-Object Count, Name   # raw cross-check
```

Run from the repository root; the scripts read the repository only and write the named output. Do not run
`record-net-corpus.mjs` for this: it rewrites `fixtures/net/corpus/`.

## Recommendation: U2.R.1 next

Take **U2.R.1** next (Netcode, Claude Opus High, `dotnet/**`, `unity/Assets/RoadsterRace/Core/Determinism/**`), after the PM
has recorded the Q146 additions (`hypot`, `round`) and told the owner. Scope for the turn: shared C# `Sin`, `Cos`, `Atan2`,
`Exp`, `Hypot` (two arguments), `Round` (JavaScript semantics), and `Min`/`Max` (2, 3, 5 and array forms), built from IEEE
basic operations; the algorithm specification in `dotnet/README.md`; error against a high-precision reference over the R6
domains; the ±0, subnormal, huge and NaN edge cases; .NET tests green on Linux CI. `Tan` and `Sign` stay out unless the PM
decides to port track construction.
