# Open technical issues

Known problems not yet scheduled or not yet understood. One row per issue; close it by deleting the row in the commit
that fixes it (git history keeps it). Plan work is tracked in the plan's backlog, not here.

| ID | Issue | Evidence | Impact | Next step |
| --- | --- | --- | --- | --- |
| OI-2 | Local-only browser failures: two specs in `tests/browser/modes.spec.ts`, the `presentation` perspective check, and (2026-11-29) both `orbital-launchyard` cases of `tests/browser/car-effects-budget.spec.ts`, which time out at 180 s on the sandbox also at `6156685`, before the B27 follow-up/B28b changes | Seen in the cloud sandbox, not in CI groups | Unknown; may hide regressions | Reproduce in CI or on the owner PC |
| OI-3 | Owner physical checks pending: iPhone (Private Race, Fleet duel, Weekend Cup), PC frame-time benchmark, phone first load | `docs/plans/pending/paddock-circuits-cup-owner-steps.md` | No real-device evidence for online play | Owner |
| OI-4 | `src/core/computer.ts` comment still points at `plans/pending/multiplayer-rematch-fleet.md` (moved to `docs/plans/archive/`) | `grep -n "plans/pending" src/core/computer.ts` | Cosmetic | Fix with the next real change to that file (avoids a server contract change only for a comment) |
| OI-5 | `docs/plans/pending/paddock-circuits-cup-owner-steps.md` status line is older than the project copy | File header | Cosmetic | Refresh or archive the plan when the owner steps are done |
| OI-7 | Root planning documents `ROADSTER_RACE_PLAN.md` and `ROADSTER_RACE_EXECUTION_PLAN.md` predate `docs/plans/` | Repository root | Two places agents may look | Keep (AGENTS.md: preserve planning documents); treat as historical |
| OI-8 | Default `DUEL_CAPACITY` 9.2 admits two four-seat San Diego Fleet rooms at once (two Grand Canyon rooms are refused: 9.4 > 9.2; corrected 2026-11-29): about 125 % of Render Free's CPU allowance if Render's CPU matches the benchmark machine; the 9.2 budget is ≈ 1.5× the allowance on those numbers | `docs/benchmarks/2026-11-29-baseline.md` §4; `admits()` with default settings; review finding 3 | Rooms would fall behind real time (stutter) | Owner decision Q11 (plan §16): `DUEL_CAPACITY=6` now, or watch `/stats` `behindMs`; B31 adds process CPU to `/stats` |
| OI-9 | The Windows server build's release contract can omit the bundled source modules | B26 Windows build transformed 68 modules but wrote `modules: 1` in `dist-server/contract.json`; `server/vite.config.ts` filters Vite module IDs by a native absolute path | The Windows contract identifies the lockfile alone. Linux release impact has not been observed. | Normalize paths before selecting bundle sources. Verify Windows and Linux produce the same contract and a server source change alters it. |
