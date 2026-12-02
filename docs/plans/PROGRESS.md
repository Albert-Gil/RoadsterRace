# Plans in progress

Current development status for every agent. Update a row when a phase lands, in the same commit. The live state of
work in progress (who holds the turn, what is half done) is in [`AI_HANDOFF.md`](../../AI_HANDOFF.md).

## Next queue

Ordered work for every agent. Do one item (or the published verification) per turn. Do not invent work above the head.

1. **P0 — Radio release evidence.** Public `VOICE_PROVIDER` stays off. Eight-seat staging recorded (`docs/benchmarks/2026-12-01-b-voice-staging.md`); still open: unused grants, Safari/iPhone edge cases, Restart cutoff tail, provider outage leaves race playable ([Roadster Radio](../PRIVATE_DUELS.md#roadster-radio)).
2. **P1 — Reliability and capacity.** B26 reconnect matrix / Away / soak / SIGTERM; owner B14 gate A (quiet-hours Free preflight); OI-3 device checks and B28b iPhone graphics reading; Q11 `DUEL_CAPACITY` setting (OI-8).
3. **P2 — Polish without raising flags.** B32 lobby car previews and room-code/Join visibility; B29/B30 only after B28b iPhone evidence; CI/public-smoke flakes when they block releases.
4. **P3 — After measured gates.** Phase 9 (7–8 seats) only if §12 passes; paid hosting / Redis / multi-process / second region only on plan §10 triggers.
5. **Deferred.** [race-camera-zoom.md](pending/race-camera-zoom.md) until owner design approval; public Radio; `DUEL_MAX_SEATS` above 4; public Grand Prix flag; ORG/Valor migration; commercial release.

Owner-only: B14, OI-3 / B28b iPhone reading, Q11, Radio device credentials, Q10 / Q14 / camera zoom.

| Plan | Status |
| --- | --- |
| [Private Multiplayer 2.0: 2–8 seat rooms, room lifecycle, Private Race UI, Private Grand Prix, Roadster Radio](pending/private-multiplayer-2.md) | Approved 2026-11-29; reviewed by ChatGPT/Codex 2026-11-29 (11 findings answered, plan §18); Phase 0 partly done (baseline `docs/benchmarks/2026-11-29-baseline.md`; B02b/B03b/B31 done; live Free via B14); B27 (Results → Change circuit, protocol 5) and its review follow-up done; B28b (race graphics snapshot in Settings) done and revised twice after review, owner iPhone reading pending; Phase 1: B05–B09 and O6 done; B10–B13 done (capacity, seat budget, room size, six-seat spec; flag default 4); B31 done; B15–B19, B18a, B20–B23 and B28c done; B14 runbook ready for the owner; B24/B25 Roadster Radio implemented and off by default; eight-seat staging recorded with Restart cutoff tail, unused grants and device checks still open; B26 local reconnect runner and partial evidence recorded, complete reconnect, soak and restart runs pending |
| [Online fixes, CI and load time, capacity, paddock, more online circuits, Weekend Cup](pending/paddock-circuits-cup.md) | Approved 2026-11-27; stages 1–5 released (release run #110, `00939c4`); online setup screens in the Race Setup layout and 2-lap default released (`a66e2e6`); seven online circuits enabled 2026-11-29; owner device checks remain ([owner steps](pending/paddock-circuits-cup-owner-steps.md)) |
| [Dynamic race camera zoom](pending/race-camera-zoom.md) | Future idea recorded 2026-11-29. Draft pending design and approval. |

## Archived
| Plan | Outcome |
| --- | --- |
| [Multiplayer rematches, clearer cars, Private Duel fixes and San Diego Fleet](archive/multiplayer-rematch-fleet.md) | Done; owner real-device test folded into the next plans |
| [Release handoff, duel messages, drawing and input cleanup, Fleet fixes](archive/release-multiplayer-input.md) | Done; stages 1 and 2 released (067982d); owner iPhone check and frame-time benchmark carried into paddock-circuits-cup Phase 9 |

Plans moved from the top-level `plans/` folder to `docs/plans/` on 2026-11-28 (owner decision); paths inside archived
plans are historical.
