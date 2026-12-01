# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | 2026-12-01 | Claude Code paused. B22 server GP and B18a follow-up 1–6 done; B22 local-tournament v2 stays with Claude Code. Codex may take Home Rejoin card, B23, review of ba81ab6 and 5d053c7 | — |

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

### 2026-11-30 — Codex — B18a review
- **Start:** trace the first drawing hit and any Home activation. Run `pnpm exec playwright test --config playwright.duels.config.ts tests/duels/venues.spec.ts --reporter=line`.
- [Review](docs/reviews/2026-11-30-codex-b18a.md) (`9d4a333`): prevent Away seats from racing in later rounds and preserve usable Rejoin keys.
- Check: focused Vitest command blocked because pnpm was unavailable. Five-minute Rejoin and Home-screen card open.
- Next: duel preview flake first because Home activation prevents reliable multi-device GP verification.
