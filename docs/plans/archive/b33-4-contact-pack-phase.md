# B33.4 · Proposal: a cheaper car-contact pack phase (2026-12-06)

**Status: decided 2026-12-06 (owner): 1 Canyon stays at four seats; 2 P1 and 3 P2 implemented as contact rules v2, with an online-only version bump (see Outcome).** Context: the
[matched replay](../../benchmarks/2026-12-06-b33-4-matched-linux-replay.md) shows six-seat Grand Canyon exceeding a
150 ms shared snapshot gap under the 0.15-CPU quota even after the boot contact warm-up. The remaining gaps come
from the seconds after the five-second ghost start, when the bunched pack resolves contacts every step.

## Where the time goes [V, offline, warm code, six cars, Canyon, replay strokes]

- 60 ticks just before the ghost start ends (240–300): median 17.3 ms. The 60 ticks after (300–360): median 36.5 ms.
  Contacts roughly double the step cost while the pack is bunched.
- In the pack window, inclusive shares of `stepRacersUsing`: road location 46 %, integration 35 %, pair visits 27 %,
  `vehicleContact` 21 %, swept contact 11 % (shares overlap; they are inclusive).
- Each contact pass separates every enabled car through a full barrier sweep (`separateBody` → `sweepVehicle`), even
  when its correction is zero: 2 substeps × 4 passes × 6 cars = 48 sweeps per tick once contacts are on.
- **Workload caveat.** The replay's six strokes are the same practice line at slightly different speeds
  (`createPracticeSamples(track, 7 + seat × 0.15)`), so the cars share one path and stay overlapped: 8 pairs still
  overlapped 7 s into the race. Real players draw different lines. This is a worst case for contacts.

## Options, measured as uncommitted prototypes

| Option | Rule change? | Pack window (60 ticks) | Whole race, six cars, all ten circuits |
| --- | --- | ---: | ---: |
| baseline | — | 36.5 ms | 12.5 s CPU |
| **P1** skip the barrier sweep for a car whose contact correction is exactly zero | none intended | 36.4 ms | 11.1 s (−11 %) |
| **P2** pairs still overlapping when the ghost start ends stay ghosted until they separate | yes | 30.6 ms (−16 %) | not measured |

- **P1** produced identical car states (position, velocity, heading, finished, every 30 ticks) on all ten circuits
  with six cars. It cannot be proven identical in every case: a zero-length sweep can still push a car that touches a
  barrier by 2 mm. It would need the legacy fixtures (`pnpm test:legacy`) and a recorded decision that it is an
  optimization, not a rule. It does not help the pack window, where corrections are non-zero.
- **P2** removes the five-second "pop" where overlapped cars are shoved apart. Overlapped cars would instead pass
  through each other until clear, like a recovering car today. With the replay's shared line, the 8 overlapped pairs
  never separated in the measured window, so contact would effectively stay off for them. It changes race outcomes,
  so it needs a `RULES.version` bump, new legacy baselines and a protocol/compatibility note.
- **Not recommended:** fewer contact passes (changes every collision), or a longer ghost start (changes every race).

## Recommendation

1. **Before any rule change, make the qualification workload realistic:** rerun the six-seat Canyon capped replay with
   varied lines (lateral offsets, as `bench-seats.mjs --start varied` already does offline). If six-seat Canyon passes
   with varied lines, the bunched same-line case is a harness artefact and no rule change is needed for capacity.
2. **Approve P1** as an optimization (no intended rule change), gated on the legacy fixtures and the ten-circuit state
   comparison. It saves about 11 % of race CPU everywhere.
3. **Decide on P2 only if (1) still fails.** It is a gameplay change (no five-second contact pop) and a compatibility
   break.

## Step 1 result: varied lines (2026-12-06, done)

Same capped protocol (six seats, 3,300 ticks, contact warm-up on), with two new stroke sets in
`profile-duel-rooms.mjs` (`DUEL_AUDIT_LINES`): **lateral** (the 0.15 s speeds plus ±2.5 m sideways offsets, all six
compile) and **spread** (7 + 0.75·seat s). All runs recorded `racers: 6`. [V]
[lateral](../../benchmarks/results/2026-12-06-b33-4-six-seat-lateral.jsonl) ·
[spread](../../benchmarks/results/2026-12-06-b33-4-six-seat-spread.jsonl)

| Lines | Capped largest shared gap (3 runs) | Uncapped (1 run) |
| --- | --- | ---: |
| same (earlier) | 200.9 / 195.5 / 199.3 ms | 67–69 ms |
| lateral | **295.2 / 189.9 / 196.2 ms** | 66.4 ms |
| spread | **189.4 / 203.5 / 108.0 ms** | 73.7 ms |

Every capped stall still falls at ticks 303–348, the first second after the ghost start ends, with step stalls of
87–95 ms wall at 0.9–3.7 ms CPU. Different lines do not separate a pack that starts together on the grid.
**The failure is not a harness artefact: 5 of 6 varied-line capped runs exceed 150 ms.** [V]

Owner decisions now: (b) approve P1 as an optimization (helps race CPU everywhere, not the pack window); (c) consider
P2 (the only measured option that cuts the pack window, a rule change); or keep Canyon at four seats on Free and
revisit capacity with a paid instance (Q10).

## Outcome (2026-12-06)

Owner decisions: (1) Grand Canyon stays at four seats on Free; (2) P1 and (3) P2 approved; versioning by the owner's
choice of an **online-only bump**: `CONTACT_RULES.version` 2 and `DUEL_PROTOCOL` 12, `RULES.version` unchanged, so solo
best laps, lap replays, ramp warnings and Speed Cup versions stay valid. Saved local series record `contactRules`;
saves from before v2 have none and continue under the current rules, keeping players' progress.

Implemented in `src/core/stepping.ts`:

- **P2:** when contacts first apply, pairs already overlapping (positions at the end of the ghost start) are recorded
  and skip resolution; each substep forgets any recorded pair that no longer overlaps, wherever the cars are.
- **P1:** in multi-car races, a car whose contact correction is exactly zero skips its barrier sweep. **Solo keeps the
  sweep:** with P1 applied to solo, the Yosemite solo fixture changed (finish 65.433 → 65.620 s) because a zero-length
  sweep can nudge a car touching a barrier. Limited to multi-car, all ten solo legacy fixtures match `edd676c`
  (`LEGACY_COUNTS=1`). [V] Multi-car fixtures differ by design.
- Test fixtures that start after the ghost start now begin with no ghosted pairs; the activation test asserts the new
  rule; the boot contact warm-up starts with no ghosted pairs so it still exercises resolution; the Santa Monica duel
  reference race was regenerated (the only reference whose outcome changed).

Measured [V]:

| | Pack window (offline, 60 ticks) | Six-seat Canyon, 0.15 CPU, largest shared gap (3 runs) |
| --- | ---: | --- |
| before (same lines) | 36.5 ms | 200.9 / 195.5 / 199.3 ms |
| contact v2, same lines | 28.9 ms (−21 %) | 110.0 / 150.8 / 137.3 ms |
| before (lateral lines) | — | 295.2 / 189.9 / 196.2 ms |
| contact v2, lateral lines | — | 189.2 / 538.7 / 127.1 ms |

The 538.7 ms run is one off-CPU step (423 ms wall, 0.46 ms CPU) at tick 2440, far from the pack phase. Contact v2
improves the capped runs (3 of 6 now within 150 ms; with the warm-up but before contact v2, 2 of 9: warm-up A/B 1/3, lateral 0/3, spread 1/3) but does not qualify six-seat Canyon, which
stays at four seats as decided. [Raw](../../benchmarks/results/2026-12-06-b33-4-six-seat-contact-v2-same.jsonl) ·
[raw lateral](../../benchmarks/results/2026-12-06-b33-4-six-seat-contact-v2-lateral.jsonl)

**Release:** the Pages workflow deployed the room server and then the site from `0a08cf2` (run 47678170237, success);
`/health` showed revision `0a08cf2`, protocol 12, Canyon at four seats. A client on protocol 11 is refused with the usual
update message.
