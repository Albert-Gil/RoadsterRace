# Plans in progress

Current development status for every agent. Update a row when a phase lands, in the same commit. The live state of
work in progress (who holds the turn, what is half done) is in [`AI_HANDOFF.md`](../../AI_HANDOFF.md).

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0: 2–8 seat rooms, room lifecycle, Private Race UI, Private Grand Prix, Roadster Radio](pending/private-multiplayer-2.md) | Approved 2026-11-29; reviewed by ChatGPT/Codex 2026-11-29 (11 findings answered, plan §18); Phase 0 partly done (baseline `docs/benchmarks/2026-11-29-baseline.md`; B02b/B03b/B31 remain); B27 (Results → Change circuit, protocol 5) and its review follow-up done; B28b (race graphics snapshot in Settings) done and revised twice after review, owner iPhone reading pending; Phase 1: B05 profile, change 1 (branch search, LA Nights six seats −26 % mean), change 2 (barrier bounds first, Golden Gate six seats −22.5 % mean, LAX −48 %) and change 3 (seeded centre-line distance, Golden Gate six seats −49.4 % mean / −36.3 % p99) done; O6 done (car-pair box rejection, eight seats −64 to −73 % mean); B08 done (RoomMachine extracted, protocol unchanged); B06 done (seat limits, 8-car palettes and renderer); B07 done (two-row grid for 5–8, rotating); B09 done (instanced car parts, 15 → 5.9 draw calls per added car); B10–B13 done (capacity, seat budget, room size, six-seat spec; flag default 4); B31 done (/stats process CPU, lag, seats, frame time); B02b, B03b, B15 (30 s drawing deadline), B16 (staging), B17 (host migration), B18 (graceful drain), B19 (Private Race naming, track intro, waiting/staging time left, podium, transitions), B18a (seat keys, Away seats, Rejoin from Home and Private Race; protocol 9), B20 (points), B21 (series core v2), B22 (server Grand Prix, protocol 10, and local tournaments with in-place v1 save migration) and B28c done; B14 runbook ready for the owner; B23 done (schedule picker, standings and intermission); B24/B25 Roadster Radio server and client implemented and off by default; isolated B-voice provider and device checks pending; B26 local reconnect runner and partial evidence recorded, complete reconnect, soak and restart runs pending |
| [Online fixes, CI and load time, capacity, paddock, more online circuits, Weekend Cup](pending/paddock-circuits-cup.md) | Approved 2026-11-27; stages 1–5 released (release run #110, `00939c4`); online setup screens in the Race Setup layout and 2-lap default released (`a66e2e6`); seven online circuits enabled 2026-11-29; owner device checks remain ([owner steps](pending/paddock-circuits-cup-owner-steps.md)) |
| [Dynamic race camera zoom](pending/race-camera-zoom.md) | Future idea recorded 2026-11-29. Draft pending design and approval. |

## Archived
| Plan | Outcome |
| --- | --- |
| [Multiplayer rematches, clearer cars, Private Duel fixes and San Diego Fleet](archive/multiplayer-rematch-fleet.md) | Done; owner real-device test folded into the next plans |
| [Release handoff, duel messages, drawing and input cleanup, Fleet fixes](archive/release-multiplayer-input.md) | Done; stages 1 and 2 released (067982d); owner iPhone check and frame-time benchmark carried into paddock-circuits-cup Phase 9 |

Plans moved from the top-level `plans/` folder to `docs/plans/` on 2026-11-28 (owner decision); paths inside archived
plans are historical.
