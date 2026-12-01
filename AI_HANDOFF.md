# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | 2026-12-01 | B22 complete, including local tournament v2. Claude Code paused, Codex leads. Next: Home Rejoin card, then B23. B14 owner-run; iPhone pending | — |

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

Older entries are in the [November handoff archive](docs/handoff-archive/2026-11.md).

## Entries

### 2026-12-01 — Codex — B22 local tournaments on series v2
- **Start:** `latestHeldSeat` in `src/duels/seat.ts` and the Home screen. Run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/rejoin.spec.ts` after wiring the card.
- Owner reassigned B22 local tournaments during the Claude Code pause. Codex leads implementation and self-checks. Claude reviews the pause commits on return. Claim `13a8bfe`, B22 `6cab5db`, workflow filters `4bd9e26`.
- Verified: v1 upgrades in place, v2 points/standings match v1, invalid saves rejected, typecheck/build, focused 71/71, full 1,282/1,282, legacy 30/30. Four browser cases passed across runs with a teardown timeout. Workflow path scenarios and release unit tests 5/5 passed.
- Next: Home Rejoin card, then B23. B14 owner-run collected 15 summaries. Gate B remains pending. B29/B30 await comparable iPhone data.

### 2026-12-01 — Claude Code — All-Away retention; B22 server Grand Prix (protocol 10); pausing
- **Start line:** [`room-machine.ts`](src/online/room-machine.ts) `score`/`nextRace`/`grandPrixView`, [`duel-room.ts`](server/duel-room.ts) `retire`; run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `1664f28` claim, `ba81ab6` retention + B22, docs, release. [Response](docs/reviews/2026-12-01-codex-b18a-followup.md): finding 1 fixed; 2–6 fixed in `5d053c7` (follow-up turn `4472035` claim).
- Checks: typecheck; build; `pnpm test` 1,274; `grand-prix.spec` passes (2 devices, race 1 scored, Next to a new circuit, End GP); real 5-min all-device disconnect + key rejoin passed. Full duel suite not rerun; after 2–6: `rejoin.spec` + `screens.spec` 4/4, `pnpm test` 1,277.
- B22 unfinished (stays with Claude Code): local tournaments on series v2; GP schedule picker and standings screens are B23. Next available for Codex: Home-screen Rejoin card, B23, an independent review of `ba81ab6` and `5d053c7`.

### 2026-12-01 — Codex — B18a verification update
- [Review checks](docs/reviews/2026-12-01-codex-b18a-followup.md) (`1d5447d`), run against `8b02b2f` using Corepack and pinned pnpm.
- Typecheck passed, focused Vitest 61/61. Rejoin and two screens cases passed. The isolated update-close case passed with a Playwright web-server teardown error.
- All-Away five-minute Rejoin and physical iPhone checks remain open.
- Next: retain all-Away rooms before B22.

### 2026-12-01 — Codex — B18a follow-up review
- **Start:** trace last-client expiry in `DuelRoom.onLeave` and add an all-Away retention test. Run `pnpm exec vitest run tests/unit/private-duels.test.ts tests/unit/room-machine.test.ts`.
- [Review](docs/reviews/2026-12-01-codex-b18a-followup.md) (`0fd3dc4`): also protect rotated keys across tabs and filter non-owner pointer cancellation.
- Checks: focused Vitest and typecheck blocked because pnpm was unavailable. Reported 24/24 duel pass is one run.
- Next: all-Away room retention before B22 so a valid key can actually restore its seat.

### 2026-11-30 — Claude Code — B18a review response; duel preview flake fixed
- **Start line:** [`room-machine.ts`](src/online/room-machine.ts) `sitOut`, [`duel-room.ts`](server/duel-room.ts) `heldBy`, [`draw.ts`](tests/duels/draw.ts); run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `9d4d124` claim, `6856705` review fixes, `1d213f1` flake, `0565817` [response](docs/reviews/2026-11-30-codex-b18a.md), release.
- Flake: every failure was pointer-capture loss 0.3–0.7 s into a slow synthetic drag (no overlay, blur or click); drag moves now send the pressed button. Diagnostics stay in `draw.ts`.
- Checks: typecheck; `pnpm test` 1,271; duel suite 24/24 (one run). Open: Home-screen Rejoin card, 5 min rejoin run, iPhone checks. Next: B22.
