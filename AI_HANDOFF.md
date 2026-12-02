# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| ChatGPT/Codex | 2026-12-01 | Cursor and Claude reviews, Radio restage | `AI_HANDOFF.md`, `docs/reviews/`, Radio staging evidence |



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

Older entries are in the [December](docs/handoff-archive/2026-12.md) and [November](docs/handoff-archive/2026-11.md) handoff archives.

## Entries

### 2026-12-01 — Cursor — Codex-pause review + Albert→Codex handoff
- Commits: `299e053` claim; `b7bc2c6` land reviews + Next queue; this commit release (main).
- Completed: Docs-only turn. Landed [`docs/reviews/2026-12-01-cursor-codex-since-claude-pause.md`](docs/reviews/2026-12-01-cursor-codex-since-claude-pause.md) (independent Cursor review of Codex Claude-pause window `10625c6`→`5d4ba55` + docs consolidation), plus [`2026-12-01-codex-radio-leftovers-smoke.md`](docs/reviews/2026-12-01-codex-radio-leftovers-smoke.md) and [`2026-12-01-cursor-b26-matrix.md`](docs/reviews/2026-12-01-cursor-b26-matrix.md). Refreshed Next queue P0/P1/P2 notes (restage leftover Radio gate; B26 soak/OI-3; Claude pause review still owed; lobby identity note). Paste-ready Albert→Codex brief in Project store `docs/codex-handoff.md`.
- In progress / not finished: LiveKit Cloud restage (owner secrets; prep `internal/livekit-restage-prep.md`); Codex Response slots; independent review of Claude `ba81ab6`/`5d053c7`.
- Findings: Public Radio stays off; B26 Gate B not closed (soak deferred, OI-3 open); hosted tip `public-smoke` already green on `d4d2c3f` (assumed from prior Pages run).
- Proposed changes (not done): none code.
- Review requests: Codex fill Response on the landed pause review; write Claude pause-commit review.
- Disagreements / alternatives: none.
- Unresolved: P0 Radio restage/devices; B26 soak/OI-3; B14 Gate A; OI-3.
- Checks run: docs review/link edit only. Not run: `pnpm typecheck`/`test`/`build`, Playwright, LiveKit restage, physical Safari.
- Next actions: Albert paste Project-store `docs/codex-handoff.md` brief to ChatGPT/Codex; Codex claims next review/docs seat for Response + Claude pause review. Owner schedules Radio restage via `internal/livekit-restage-prep.md`. Public Radio stays off.

### 2026-12-01 — ChatGPT/Codex — Lobby racer identity
- Commits: `9d95521` (claim), `967c5db` (plan), on `main`.
- Completed: Added [lobby name and car color editing](docs/plans/pending/game-mode-consolidation.md#private-lobby-racer-identity) to the existing P2 lobby UX scope.
- Checks: Reviewed the plan and existing queue. No game tests run for this documentation change.

### 2026-12-02 — Cursor — B26 WAN/latency reconnect profiles
- Commits: `93e7546` claim; evidence+docs+release (this commit) (main).
- Completed: Latency-proxy reconnect profiles **0 / 50 / 150±40 / 250 ms** via `bench-reconnect.mjs`; primary 150±40 **200/200** all phases; companions 100/100 each ([WAN record](docs/benchmarks/2026-12-02-b26-wan-reconnect.md)). Next queue P1 and B26/Phase 7 updated. Flags untouched (`VOICE_PROVIDER` off, four seats). Skipped B32 and 4 h soak (deferred).
- In progress / not finished: 4 h B-soak (owner-deferred), owner physical Safari/cellular/app-close (OI-3).
- Findings: Resume medians ~3–4× injected RTT; no phase needed a widened pass floor (verified). Wait budgets scaled with RTT only.
- Proposed changes (not done): none.
- Review requests: none for this evidence turn.
- Disagreements / alternatives: none.
- Unresolved: B26 soak/OI-3; B14 Gate A formal judgment; Radio P0 leftovers; B32 still Next-queue P2.
- Checks run: `pnpm typecheck`; `pnpm duel:build`; reconnect runner profiles exit 0. Not run: full `pnpm test`/`pnpm build`, Playwright duels, soak, physical WAN/cellular.
- Next actions: Owner-scheduled 4 h soak via `bench-soak.mjs`; OI-3 remains owner. Public Radio stays off. B32 not started this turn.

### 2026-12-02 — Cursor — B26 SIGTERM drain; soak deferred
- Commits: `f982945` claim; `09ae420` Add B26 SIGTERM drain and soak audit runners; evidence+docs+release (this commit) (main).
- Completed: Process SIGTERM B-restart bench exit 0 — lobby `4003`/`server-updating`, creates refused, racing finished then `4003` within 25 s, process exit 0 ([record](docs/benchmarks/2026-12-02-b26-restart.md)). Runners on main. Owner stopped in-progress 4 h soak; **full soak deferred** (no Gate B soak JSONL published). Next queue P1 and B26/Phase 7 updated. Flags untouched (`VOICE_PROVIDER` off, four seats).
- In progress / not finished: 4 h B-soak (deferred), WAN/latency reconnect profiles, owner physical Safari/cellular/app-close (OI-3).
- Findings: Colyseus matchmaking refuses creates with `server is shutting down` after real SIGTERM; in-room clients still get `server-updating`/4003 (verified).
- Proposed changes (not done): none; soak run later when owner schedules it.
- Review requests: none for this evidence turn.
- Disagreements / alternatives: none.
- Unresolved: B26 soak/WAN/OI-3; B14 Gate A formal judgment; Radio P0 leftovers.
- Checks run: `pnpm typecheck`; `pnpm duel:build`; focused `vitest` B18 drain; `bench-restart.mjs` exit 0. Not run: full `pnpm test`/`pnpm build`, Playwright duels, completed 4 h soak, WAN.
- Next actions: Owner-scheduled 4 h soak via `bench-soak.mjs`; then WAN/latency reconnect; OI-3 remains owner. Public Radio stays off.

### 2026-12-01 — Cursor — B26 full local reconnect + Away
- Commits: `c13c93a` claim; `5c543ea` Record full B26 local reconnect matrix and Away (main).
- Completed: Isolated `pnpm duel:serve` (`PORT=2701`, `VOICE_PROVIDER=off`, `CUP_MEMORY=1`, `maxSeats=4`); token matrix **200/200** and lobby Away 1/1 with key rotation; published JSONL + updated [B26 record](docs/benchmarks/2026-12-01-b26-reconnect.md), Next queue P1 and B26/B18a/Phase 7 rows.
- In progress / not finished: B-soak, SIGTERM drain JSONL, WAN/latency reconnect profiles, owner physical Safari/cellular/app-close (OI-3).
- Findings: Loopback resume medians ~8 ms per phase; Away resume 15.33 ms after ~300 s hold (verified). Public Radio and production seat flags untouched.
- Proposed changes (not done): soak runner, formal SIGTERM harness, latency-proxy matrix.
- Review requests: none for this evidence-only turn.
- Disagreements / alternatives: none.
- Unresolved: B26 remainder above; B14 Gate A formal judgment; Radio P0 owner/staging leftovers.
- Checks run: `pnpm typecheck`; `pnpm duel:build`; focused `vitest` `tests/unit/private-duels.test.ts` (25); reconnect runner token+Away exit 0. Not run: full `pnpm test`, `pnpm build`, Playwright duels/`rejoin.spec.ts`, soak, SIGTERM process bench, WAN.
- Next actions: Next B26 turn adds SIGTERM harness and soak runner/start; WAN profiles after; owner device remains OI-3. Public Radio stays off.

### 2026-12-01 — Cursor — public-smoke Private Race locator
- Commits: `c858218` claim; `83da49e` Drop exact Private Race match in public-smoke (main).
- Completed: `tools/public-smoke.mjs` no longer uses `exact: true` for Private Race so the trailing `↗` accessible name matches (same class of fix as `f929e15` in B-voice).
- In progress / not finished: none for this turn.
- Findings: Pages public-smoke timed out on `getByRole('button', { name: 'Private Race', exact: true })` while markup is `Private Race ↗` (verified from diagnosis + source).
- Proposed changes (not done): none.
- Review requests: none.
- Disagreements / alternatives: none.
- Unresolved: none from this locator turn; Radio P0 device/staging remainder unchanged and untouched.
- Checks run: none beyond source/diff review; not run: hosted public-smoke, typecheck, test, build, duels.
- Next actions: Pages public-smoke on next main deploy; Radio leftovers remain owner/staging per prior entry.

### 2026-12-01 — Cursor — P0 Radio leftovers cutoff packet
- Commits: `3aa7e84` claim; `f85e339` DeleteRoom-first cutoff + unused revoke + staging unused probe; `42be009` Safari freeze/pageshow + mic-denial unit; `be35899` Next queue / Radio docs (main).
- Completed: Unused/departed revoke no longer retries on 404; generation close clears the LiveKit room once then revokes identities; bench measures unused grant after Restart; client stops Radio on `freeze` and restores muted after bfcache `pageshow`. Public `VOICE_PROVIDER` unchanged (off unless livekit).
- In progress / not finished: Restart-tail LiveKit remeasure on isolated staging; physical Safari/iPhone matrix; live provider-outage on devices.
- Findings: Prior Restart 1,029 ms / 698 ms evidence still stands until restaged (verified from benchmark JSONL). Unit coverage for clear/unused/404 and permission denial (verified). Assumed DeleteRoom + numeric revoke_token_ts will shrink Restart variance on Cloud.
- Proposed changes (not done): none beyond owner re-run of Radio staging gate and device checklist.
- Review requests: none.
- Disagreements / alternatives: none.
- Unresolved: P0 owner-device remainder; B26; B14 / OI-3 / Q11; B32; B29/B30 after B28b iPhone reading.
- Checks run: `pnpm typecheck`; focused vitest voice/radio/radio-media + private-duels/duel-screen/room-machine (82); `pnpm duel:build`; `pnpm build`; `pnpm build:app`. Not run: full `pnpm test`, legacy, live LiveKit staging gate, Playwright duels, physical Safari/iOS.
- Next actions: Owner/staging re-run Roadster Radio staging gate after deploy; Safari/iPhone + provider-outage per `docs/PRIVATE_DUELS.md` and review checklist. Public Radio stays off. Then P1 from Next queue.

### 2026-12-01 — ChatGPT — Roadmap consolidation and Apple-first native direction
- Commits: `53628ae` claim, `525da19` docs-only consolidation (main).
- [Canonical Next queue](docs/plans/PROGRESS.md); added native Unity cutover, game-mode consolidation and exploratory commercial plans. Owner direction: iPhone/iPad primary, Android secondary, web/Capacitor retired after verified parity and cutover; no code or flag changes.
- Removed four superseded planning files from the active tree; pinned historical versions in PROGRESS.md and repaired known references. Kept technical specifications, decisions, benchmarks and evidence. Closed stale-doc issues OI-5/OI-7.
- Reconciled Radio lobby/Results policy and B14 evidence status; preserved release gates. ORG/Valor identity and migration scope still require owner confirmation.
- Checks: GitHub compare verified 20 Markdown-only changes; tree/link check 111 relative file links, eight pre-existing README local artifact paths absent from tracked tree, no other missing target paths in the checked docs. No runtime/build/browser suites run (docs-only connector work; no local execution).
- Next: resume P0 Radio evidence per Next queue. Unity delivery plan and dynamic camera design require approval before code.

### 2026-12-01 — Cursor — Next queue and three-AI handoff roles
- Commits: `7486d00` Claim docs-only Next queue and three-AI handoff turn (main); `adfee7f` Document Next queue and three-AI handoff roles (main)
- Completed: Added Roles and turns to `AGENTS.md`; Next queue (P0–deferred) to `docs/plans/PROGRESS.md`; corrected stale Progress table in `docs/plans/pending/private-multiplayer-2.md` to match backlog rows. Cursor store kept as pointers only.
- In progress / not finished: none for this docs turn.
- Findings: Eight-seat Radio staging already recorded by Codex; unused grants, device edge cases and Restart cutoff tail remain (verified from newest handoff entry).
- Proposed changes (not done): none.
- Review requests: none.
- Disagreements / alternatives: none.
- Unresolved: Radio P0 evidence; B26; B14 / OI-3 / Q11 (owner); B32; B29/B30 after B28b iPhone reading.
- Checks run: none (docs only); not run: typecheck, test, build, browser, duels.
- Next actions: Next agent takes P0 Radio leftovers from `docs/plans/PROGRESS.md` Next queue (unused grants, Safari/iPhone edge cases, Restart cutoff tail); public Radio stays off.

### 2026-12-01 — Codex — Eight-seat Radio staging validation
- **Start:** [Eight-seat Radio results](docs/benchmarks/2026-12-01-b-voice-staging.md). Run `node --experimental-transform-types tools/duel-audit/bench-radio.mjs` only with the isolated staging eight-seat override.
- Eight joined muted in both windows. LiveKit max cutoff in ms was 164/1,029 on Start Drawing/Restart, then 291/698 on repeat. One Restart exceeded the gate.
- Restored staging's four-seat configuration. The CI gate is manual. Unused grants, device edge cases and the Restart tail remain open.

### 2026-12-01 — Codex — Owner confirmed updated Roadster Radio
- **Start:** [Radio validation](docs/PRIVATE_DUELS.md#roadster-radio). Run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/radio-live.spec.ts --reporter=line` with the test project.
- The owner confirmed Roadster Radio worked as intended after automatic muted joining and Results audio (`48ce6cd`) reached the isolated test services.
- Remaining release evidence: device edge cases, eight participants and provider cutoff timing. Public Radio stays off.

### 2026-12-01 — Codex — Automatic muted Radio and simpler Results
- **Start:** [Radio validation](docs/PRIVATE_DUELS.md#roadster-radio). Run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/radio-live.spec.ts --reporter=line` with the test project.
- `48ce6cd` auto-joins muted at lobby and Results, adds mic status badges and changes the Results actions to Restart or Back to lobby. Grand Prix keeps Next race.
- Verified 57 focused unit tests, typecheck and both builds. The two-browser mocked run covered lobby, cutoff, Results and return to lobby. Real LiveKit and device checks remain.
- Next: verify the update on Safari and iPhone against the isolated test services. Radio remains gated for public rooms.

### 2026-12-01 — Codex — Portable server contract and iPhone test build
- **Start:** [B-voice runbook](docs/PRIVATE_DUELS.md#roadster-radio). Run `pnpm duel:build` to check the staging manifest.
- `f0dde9d` closes OI-9. Windows counts 68 inputs, a server edit changes the hash, a Safari-only edit does not, and the server bundle bytes match the previous build. Builds and 6 release unit tests passed.
- `63f88f5` adds optional `duel_server` to the manual iOS workflow. Local app bundle and origin validator passed. Signed-device and hosted Safari checks are pending.
- Next: confirm the separate HTTPS environment with the owner, then run B-voice on devices. Public Radio stays off. B26 remains partial.

### 2026-12-01 — Codex — B26 reconnect and LiveKit smoke result
- **Start:** [B26 reconnect record](docs/benchmarks/2026-12-01-b26-reconnect.md). Run `node --experimental-transform-types tools/duel-audit/bench-reconnect.mjs` on a verified isolated host.
- `eee8e6e` adds the runner. Smoke 8/8 and matrix 70/70 attempted. Automatic review stopped the matrix, Away and focused run after flagging unidentified external telemetry. See OI-9 for the Windows contract issue.
- `f929e15` fixes the B-voice locator. Owner verified real LiveKit two-Chromium run, 1 passed (30.0 s). Recorded in `b9fb250`.
- Next: isolated HTTPS Safari/iOS and provider cutoff for B-voice. Finish the B26 matrix and Away run, then soak and SIGTERM. Public Radio stays off.
