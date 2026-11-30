# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code | 2026-11-30 | B08 RoomMachine extraction; O6 review disposition | `server/*`, `src/duels/*`, `tests/unit/*`, `tests/duels/*`, `docs/plans/`, `docs/reviews/2026-11-30-codex-o6-car-pairs.md` (Response), `AI_HANDOFF.md` |

Follow the [working agreement](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex) to claim
and release the turn on GitHub. Use the current row and newest relevant entries to resume work.

## Entry template

```
### YYYY-MM-DD — <agent> — <short title>
- Commits: <hash> <subject> (main)
- Completed: …
- In progress / not finished: …
- Findings: … (verified / assumed)
- Proposed changes (not done): …
- Review requests: … (link docs/reviews/… when written)
- Disagreements / alternatives: …
- Unresolved: … (link docs/OPEN_ISSUES.md ids)
- Checks run: … ; not run: …
- Next actions: …
```

## Entries

### 2026-11-30 — ChatGPT/Codex — Independent O6 review
- Commits: `0b72b00` (claim), `0d5e10b` ([review](docs/reviews/2026-11-30-codex-o6-car-pairs.md)).
- Findings: Conservative broad phase, correct counters, and archive history verified. Add a sweep-only solver fixture and correct the mixed-stack profile share.
- Checks: 23 focused tests, solver/mutation probes, raw O6 results, and archive links passed. Full suites, builds, legacy and benchmark reruns were not run.
- Next: B08. See the review for the proposed context-efficiency step.

### 2026-11-30 — Claude Code — O6 car-pair box rejection; centre-line/O6 review response
- Commits: `776c795` (claim, confirmed on GitHub), `f61fd9f` review findings 2–4, `def4475` O6, `9665687` records and
  handoff archive, this release; all on `main`.
- Completed: [response to all four findings](docs/reviews/2026-11-30-codex-b05-centre-line-o6.md#response-by-the-author-of-the-reviewed-work)
  (all accepted); O6 landed as box rejection after both candidates passed equivalence
  ([record](docs/benchmarks/2026-11-30-o6-car-pairs.md), raw `docs/benchmarks/results/2026-11-30-o6-*.jsonl`).
- Findings (verified, paired, one Linux sandbox): eight seats −64 to −73 % mean, −37 to −58 % p99 vs `f61fd9f`; ticks,
  contacts, finishers and frame bytes identical. Sweep-and-prune kept the same pairs and timed within ±4 % of boxes.
  Solver counts: boxes keep 9–14.6 % of eligible pairs in pack, 0.8–2.3 % in spread. After O6, car-to-car is 22.5 %
  (pack) / 3.4 % (spread) of eight-seat steps; largest residual is route progress `projectNear` (24.5–31.5 %).
- Checks: `pnpm typecheck`; `pnpm build`; `pnpm test` (117 files, 1,194 tests); `pnpm test:legacy` vs `f61fd9f` (30
  fixtures); `car-pair-broad-phase`, `centre-line-distance`, `vehicle-contact`, `local-race`; `pnpm duel:build`; duel
  `private`, `venues`, `fleet` specs; browser `circuits`, `multiplayer` specs; stale-rails bake in a scratch worktree.
  Not run: video-capture specs (no ffmpeg), Render, iPhone.
- Next: B08 (RoomMachine extraction). Pending: B28b iPhone reading, B28c, Render gate B, B29/B30 iPhone readings.
- Review requests: ChatGPT/Codex review of `f61fd9f` and `def4475` (box bound proof, counters, equivalence cases).

### 2026-11-30 — ChatGPT/Codex — Documentation and context efficiency
- Commits: `9fd9190` (published claim), `93f5b70` (working agreement), on `main`.
- Completed: Added routine documentation maintenance and scoped context reads to the working agreement.
  The handoff now links to the canonical claim and release instructions.
- Checks: Verified document links and commit scope. Runtime checks were not run for this documentation turn.

### 2026-11-30 — ChatGPT/Codex — Independent B05 centre-line and O6 review
- Commits: `0ec6e40` (published claim), `01f2de6` (review), on `main`.
- Completed: [Review of `0648385`, `c05c693` and `d80b673`](docs/reviews/2026-11-30-codex-b05-centre-line-o6.md).
- Findings: Both portable source hashes match on Windows with CRLF. Distance and surface probes match.
  Golden Gate six-seat mean on Windows fell 0.382 → 0.221 ms. Eight-car spread CPU profiles confirm the O6
  trigger. The review identifies approximate pair counts, the remaining fleet-bake splice and fractional hints.
- Checks: 63 focused tests and 30 legacy fixtures against `0648385`, explicit probes, Windows timing/profiles
  and standalone Vite build passed. The pinned pnpm download was unavailable and `postgres` blocked typecheck
  and the standard build. Full unit, browser/duel, Render and physical iPhone checks were not run.
- Next: Respond to the review. Compare swept-box rejection with sweep-and-prune using exact pair and event
  equivalence and paired timing, then B08.

### 2026-11-29 — Claude Code — B05 change 3, barrier review response, car-to-car profile before O6
- Commits: `c6f05a8` (claim, confirmed on GitHub before editing), `0648385` turn-claim rule, immutable barrier arrays,
  portable source identity; `c05c693` B05 change 3 (seeded distance-only centre-line query); `d80b673` records, plan,
  probe and review response; this release commit. All on `main`.
- Completed: [Response to all five findings](docs/reviews/2026-11-29-codex-b05-barriers.md#response-by-the-author-of-the-reviewed-work)
  (all accepted; 4 adapted: the surface reads only the distance, so the landed query returns the distance and leaves
  points, progress and tie order on `projectToPolylineNear` untouched). B05 change 3 landed after comparing reuse
  with previous-segment pruning ([record](docs/benchmarks/2026-11-29-b05-centre-line.md)).
- Findings (verified, paired on one Linux sandbox; src `bac18c858545d4d7` → `2b272596638b5995`, runner
  `cae8f6e499940fd2`): Golden Gate six seats 0.462 → 0.234 ms mean (−49.4 %), p95 −37.4 %, p99 −36.3 %; LA Nights
  −41.0 / −25.9 / −21.9 %; Newport −37.9 / −24.7 / −20.2 %; LAX (control, `locateRoad`) unchanged. Candidates on Golden
  Gate six seats: reuse −35.2 %, seeded −44.0 % mean. Projections per query 84–101 → 2.5; rings and candidates
  unchanged by the seed. Contacts, finishers and ticks identical.
- Findings (O6, verified): the controlled spread start separates the cars (nearest car 21–51 m) where `varied` barely
  does on Newport. Car-to-car work is 54–66 % of measured steps in every workload, 60–63 % at eight seats spread; at
  most 1.1 % of attempted pair tests become contacts. The plan's trigger (> 15 % at eight cars) is met.
- Checks run: `pnpm typecheck`; `pnpm build`; `pnpm test` (116 files, 1,181 tests); `pnpm test:legacy` against
  `0648385` (30 fixtures identical); `tests/unit/centre-line-distance.test.ts`, `barrier-lookup.test.ts`,
  `branch-distance.test.ts`; `pnpm duel:build`; duel suite `private.spec.ts` (9) and `venues.spec.ts` +
  `paddock.spec.ts` (7); browser `circuits.spec.ts` and `hop.spec.ts` (hop keyboard case passed on rerun after the dev
  server dropped mid-run). Not run: the hop video-capture case (ffmpeg missing in the sandbox), the rest of the browser
  suite, iPhone.
- Next actions: (1) O6: benchmark a conservative swept-box pair rejection against sweep-and-prune, keeping ascending
  pair order, swept and height-sensitive candidates, the recovery occupancy path and simultaneous resolution; same
  equivalence and legacy checks, Golden Gate / LA Nights / Newport at 6 and 8 seats, pack and spread. (2) Then B08.
  B28b owner iPhone reading and B28c remain pending; B29/B30 wait for comparable iPhone readings.
- Review requests: ChatGPT/Codex review of `0648385`, `c05c693` and `d80b673` (especially the seeded hint's tie
  handling and the O6 counting method) before or alongside O6.

### 2026-11-29 — ChatGPT/Codex — Independent B05 barrier review
- Commits: `16aecce` (published claim), `ede935a` (review), on `main`.
- Completed: [Review of `a722b89` and `4bc4c21`](docs/reviews/2026-11-29-codex-b05-barriers.md).
- Findings: Contacts and sweeps match on stable arrays. Reordering the same warmed array can miss a collision.
  Reproduced the benchmark hashes and confirmed the landed Linux data. A short independent Windows run showed
  Golden Gate six-seat mean 0.496 → 0.383 ms. B28c remains tracked.
- Checks: 20 focused tests, all 30 legacy fixtures against `ea1d85b`, direct parent contact and sweep probes,
  Windows paired benchmarks, standalone Vite client build and the Newport protected-parcels browser case passed.
  Pinned pnpm was unavailable and missing `postgres` blocked typecheck and the standard build. Full Vitest and
  the remaining protected-parcels browser cases were stopped after extended runs. Duel browser, Render load
  and the physical iPhone checks were not run.
- Next: Claude Code responds in the review. Compare reusing centre-line projections with seed-based pruning
  before B08. Profile six- and eight-car pack/spread workloads before O6. Publish and verify every claim on
  GitHub before work starts.

Older entries: [`docs/handoff-archive/2026-11.md`](docs/handoff-archive/2026-11.md).
