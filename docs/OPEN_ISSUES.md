# Open technical issues

Known problems not yet scheduled or not yet understood. One row per issue; close it by deleting the row in the commit
that fixes it (git history keeps it). Plan work is tracked in the plan's backlog, not here.

| ID | Issue | Evidence | Impact | Next step |
| --- | --- | --- | --- | --- |
| OI-1 | The renderer crashes when a fifth car is added without an explicit paint (`VehicleView.setTheme` reads `theme.players[4]`, palettes have four colours) | `src/presentation/vehicle.ts` `setTheme`; probe in `docs/plans/pending/private-multiplayer-2-evidence/` | Not reachable today (max four cars); blocks 5+ seats | Plan B06 |
| OI-2 | Three local-only browser failures: two specs in `tests/browser/modes.spec.ts` and the `presentation` perspective check | Seen in the cloud sandbox, not in CI groups | Unknown; may hide regressions | Reproduce in CI or on the owner PC |
| OI-3 | Owner physical checks pending: iPhone (Private Race, Fleet duel, Weekend Cup), PC frame-time benchmark, phone first load | `docs/plans/pending/paddock-circuits-cup-owner-steps.md` | No real-device evidence for online play | Owner |
| OI-4 | `src/core/computer.ts` comment still points at `plans/pending/multiplayer-rematch-fleet.md` (moved to `docs/plans/archive/`) | `grep -n "plans/pending" src/core/computer.ts` | Cosmetic | Fix with the next real change to that file (avoids a server contract change only for a comment) |
| OI-5 | `docs/plans/pending/paddock-circuits-cup-owner-steps.md` status line is older than the project copy | File header | Cosmetic | Refresh or archive the plan when the owner steps are done |
| OI-6 | Release run #111 (`a66e2e6`): the latency duel test did not open a room within 45 s; no `server-full` in the log, passes locally | Job log 141202671505 | Blocks deploy when it recurs | Diagnostic message added to `tests/duels/latency.spec.ts`; read it on the next failure |
| OI-7 | Root planning documents `ROADSTER_RACE_PLAN.md` and `ROADSTER_RACE_EXECUTION_PLAN.md` predate `docs/plans/` | Repository root | Two places agents may look | Keep (AGENTS.md: preserve planning documents); treat as historical |
