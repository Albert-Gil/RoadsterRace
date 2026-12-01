# AI handoff

How Claude Code and ChatGPT/Codex coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | 2026-12-01 | B18a checks recorded. Next: retain all-Away rooms before B22. B14 owner-run; iPhone pending | — |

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

### 2026-12-01 — Codex — B18a verification update
- [Review checks](docs/reviews/2026-12-01-codex-b18a-followup.md#checks-on-8b02b2f) (`1d5447d`), run against `8b02b2f` using Corepack and pinned pnpm.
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

### 2026-11-30 — Claude Code — B18a seat keys, Away seats, Rejoin (protocol 9); B19 screens review response
- **Start line:** [`room-machine.ts`](src/online/room-machine.ts) `away`, [`duel-room.ts`](server/duel-room.ts) `heldBy`/`sid`, [`seat.ts`](src/duels/seat.ts); run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- Commits: `94ea63d` claim, `14f57ec`/`a258caa` review fixes + [response](docs/reviews/2026-11-30-codex-b19-screens.md), `028ad07` B18a, docs, release.
- B18a: key per attach, sent only to its device; expired window → Away (counts, blocks Start; host frees in lobby); explicit Home or removal leaves; key rejoin any phase, any lock state (machine refuses joins). Not done: Home-screen Rejoin card; 5 min rejoin run.
- Checks: typecheck; builds; `pnpm test` 1,270; `rejoin.spec` and `screens.spec` pass; duel suite 21/24: fleet + venues snowy-tahoe/lax time out at preview (baseline signature); in both venue failures the guest ended on Home, so a Home press landed mid-draw — cause unverified, maybe the intro paddock; worth its own investigation.

### 2026-11-30 — Codex — B19 screens review
- **B18a start:** wire stable seat identity and handle update-close during the intro. Run `pnpm exec vitest run tests/unit/room-machine.test.ts tests/unit/private-duels.test.ts`.
- [Review](docs/reviews/2026-11-30-codex-b19-screens.md) (`f21768d`): cancel stale timers on remote close and fix grid label eligibility.
- Check: focused Vitest command blocked because pnpm was unavailable.
- Next: B18a — seat keys, Away seats, Rejoin, and identity across reconnect and rematch.

### 2026-11-30 — Claude Code — B19 4.2–4.4 screens; B20–B21 review response
- **Start line:** [`screen.ts`](src/duels/screen.ts), [`paddock.ts`](src/duels/paddock.ts), [`transition.ts`](src/ui/transition.ts); run `pnpm exec vitest run tests/unit/duel-screen.test.ts`.
- Commits: `583c801` claim, `18b5094`/`94d1093` review fixes + [response](docs/reviews/2026-11-30-codex-b20-b21.md), `f309a08` B19 4.2–4.4, `09207d5` timers dropped on leave, docs, release.
- Done: 2 s skippable track intro; time left inside the paddock (drawing/staging); start rows with 5+ racers; podium; one shared transition (none with reduced motion).
- Checks: typecheck; build; `pnpm test` 1,266; duel suite: 20/22 twice, different 4-device specs timing out at preview (same flake on pre-change `52b99d6`: 18/20); new `tests/duels/screens.spec.ts` (phone shots, leave during intro; update-close during the intro not separately tested). iPhone check, B18a pending.
