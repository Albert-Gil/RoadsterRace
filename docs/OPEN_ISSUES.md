# Open technical issues

Known problems not yet scheduled or not yet understood. One row per issue; close it by deleting the row in the commit
that fixes it (git history keeps it). Plan work is tracked in the plan's backlog, not here.

| ID | Issue | Evidence | Impact | Next step |
| --- | --- | --- | --- | --- |
| OI-8 | Default `DUEL_CAPACITY` 9.2 admits two four-seat San Diego Fleet rooms at once (two Grand Canyon rooms are refused: 9.4 > 9.2; corrected 2026-11-29): about 125 % of Render Free's CPU allowance if Render's CPU matches the benchmark machine; the 9.2 budget is ≈ 1.5× the allowance on those numbers | `docs/benchmarks/2026-11-29-baseline.md` §4; `admits()` with default settings; review finding 3 | Rooms would fall behind real time (stutter) | Q11 decided 2026-12-02: keep 9.2 and watch `/stats` `behindMs`. Do not set `DUEL_CAPACITY=6`. B31 process CPU is already on `/stats`. **Measured live 2026-12-08 ([results](benchmarks/2026-12-08-oi8-four-seat-pairs-render.md)):** San Diego Fleet × 2 fell up to 3.6 s behind per minute (gaps to 0.9 s every race); Grand Canyon + Golden Gate up to 0.7 s; Newport × 2 light on CPU. Owner kept the current limits (2026-12-08); `DUEL_CAPACITY=2.7` or `DUEL_MAX_ROOMS=1` remain dashboard options. Re-run with owner checkpoints for every seat 2026-12-09 ([results](benchmarks/2026-12-09-sync-04-4-checkpoints-render.md)): same overload, CPU unchanged within run spread. No queue item: decided (Q11; owner kept limits 2026-12-08) |
