# Offline race fixtures (U0.3)

Recorded Solo Race, Time Trial and tournament races, and the championship rule cases, for the Unity port
([U0/U1 plan](../../../docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline)). Every race is replayed
tick by tick against `stateHash` 1 ([format](../../../docs/NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1)).
27 races, about 0.6 MB gzipped (rules v22, compiler v21, contact v3, computer v4).

- `<race-id>.json.gz`: one race, gzipped JSON (`ReferenceRace` in `tools/reference-races.ts`).
- `tournament.json`: the four tournament rounds committed through `finalizeRound` (v1) and `finalizeSeriesRound` (v2), with the
  standings after each round, and the championship rule cases with their outcomes. Plain JSON, small.
- `index.json`: versions, coverage counts, and one row per race (circuit, difficulty, seed, laps, grid rotation, ticks, counts).

Regenerate after any rules, compiler, contact, checkpoint, computer or track version change, then update the manifest:

```
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/record-reference-races.mjs
node tools/reference-manifest.mjs
```

Add `--estimate` to the first command to run every race and print the gzipped size without writing; it exits 2 above the
1.1 MB stop line (owner Q60 A). `tests/unit/reference-races.test.ts` replays every race on the registered track and on the
track loaded from the U0.5 contract (`fixtures/reference/tracks/`); both must match bit for bit. Running the recorder twice gives
byte-identical files.

## What a race is

| Field | Meaning |
| --- | --- |
| `kind` | `solo-race`: seat 0 human, seats 1–3 CPU drivers. `time-trial`: one physical car, no starting contact ghosting. |
| `circuit`, `laps`, `gridRotation` | The registered circuit id, lap count and `LocalRace` grid rotation (tournament round `r` uses `r % 4`). |
| `difficulty`, `seed` | CPU plans are `computerRoute(track, difficulty, i, seed)` for `i` = 0, 1, 2 (`src/core/computer.ts`). In the tournament `seed` is the tournament seed plus the round index, as `src/main.ts` does. |
| `lane` | A Hop lane id for the human line, or null. The human line is `createPracticeSamples(track, 7, lane ?? false)`; for a null lane it is exactly the seat-0 line of `fixtures/net/corpus/<circuit>-1p-1l`. |
| `routes` | Per seat: controller and a 64-bit FNV digest of the compiled route points. The CPU routes are **not** stored, to keep the budget; regenerate them from the inputs above, and compare the digest. |
| `presses` | Every Thrust/Hop command, in issue order: the human schedule (Thrust when `tick % 300 == 0` and `tick > 0`, Hop when `tick % 480 == 240`) and the CPU commands the controller issued (`source: computer`). |
| `hashes` | 16 hex characters per tick: the hash before the first step, then after every step (`ticks + 1` hashes). |
| `summary` | Finish times and lap times per seat, final standings (rank by displayed hundredths), and event counts: contacts, recoveries, hazard crashes, Hops, Thrusts, takeoffs, landings, splashes. |
| `positions` | Only on `solo-normal-coastal-launch-1l` and `solo-normal-snowy-tahoe-1l`: x and z in centimetres, heading in milliradians, elevation in centimetres, every 2nd tick plus the final tick, delta coded after the first value. For rendering replays (U1.4 Newport, U1.4.1 Tahoe). |

Per tick, a replay does what `src/main.ts` does: human presses, then `stepComputers(race)` for Solo Race, then `race.step()`.
The CPU controller's pace limits are **not** logged. They are internal controller state, so a port must reproduce
`computerPaceLimit` and `computerRoute` (or take the compiled routes from the TypeScript side) to match the hashes; the press log
and the hashes are the check. Starting contact ghosting (three seconds, fixed clock) is active in every Solo Race here, since all
four cars are physical; Time Trial has none.

## Coverage

| Circuit | Solo Race difficulties | Notes |
| --- | --- | --- |
| coastal-launch (Newport Island) | normal | positions trace; tournament round 1; Time Trial 3 laps |
| orbital-launchyard (Launchsite) | normal | |
| golden-gate | normal | tournament round 2 |
| santa-monica | easy, normal, hard | automatic ramp; water splashes and recoveries; tournament round 3 |
| canyon-south-rim | easy, normal, hard | crest; Time Trial 2 laps through the first Hop lane, with a hazard crash |
| la-nights | normal | |
| snowy-tahoe | easy, normal, hard | snow crests; normal positions trace; Time Trial 2 laps |
| capitan-yosemite | easy, normal, hard | creek crests |
| san-diego-fleet | easy, normal, hard | ramps and decks; tournament round 4 |
| lax | normal | |

Easy and hard run on the five circuits with a ramp, crest, deck or Hop lane; the other five circuits run `normal` (the full
10 × 3 matrix is estimated at about 0.8 MB, not recorded). **Local multiplayer is not recorded again**: the NET corpus (`fixtures/net/corpus`)
already holds all ten circuits at 1, 2, 4 and 6 seats, three and five seats on two circuits, grid rotations and a deliberate
hazard line, all with contact ghosting. Every Solo Race here uses four physical cars with ghosting and contacts as well.

## Championship rule cases

`tournament.json` holds twelve cases (`ruleCases`). Their expectations are written by hand in `RULE_CASES`
(`tools/reference-races.ts`), derived from the 10/6/4/0 table and the displayed-hundredths tie rule, and the recorder and the
test both check the live code against them: ties for first and second (rank skipping), a three-way tie, equal championship totals
sharing the title, a round committed once and in schedule order, the wrong circuit, wrong places, a missing driver, an
incompatible rules version, and the local and online series tables.

## Negative controls

`tests/unit/reference-races.test.ts` checks that a changed seed, a changed difficulty, one flipped hash digit and a wrong hand
expectation are each reported.

**Grid rotation has no effect on these races.** `gridRotation` is recorded as an input (tournament round `r` uses `r % 4`), but the
three CPU lanes are spread, so no two gate anchors tie and rotation never reorders the row; the test confirms that every
tournament round replays identically at the next rotation. Rotation is therefore not verified here. A port needs the NET corpus
for it (4-seat races at rotations 1 and 2 on identical lines: `fixtures/net/corpus`), and `startingGrid` for the rule itself.
