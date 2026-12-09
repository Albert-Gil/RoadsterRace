# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | — | — | — |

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

### 2026-12-09 — Claude Code — Fix CI run #335: predicted Hop may show before the room's snapshot

- **Start line:** "shown in a rendered frame" check in [`latency.spec.ts`](tests/duels/latency.spec.ts).
- Range `1be0935` · this release (claimed and released in one commit). Run #335 (private-duels shard 1, runner at 4.1 frames/s) failed `host hop: shown in a rendered frame`. The host's own car is predicted, so its Hop appears up to the prediction lead (≤ 400 ms) before the room's snapshot; the marker's room tick can then precede the authoritative interval. The host now accepts a marker from 60 ticks before the interval; the guest keeps the exact interval. Not related to the drawing-time or contact changes. Deploy was skipped, so those go live with this push.
- Checks: duel `latency` locally (pass).
- **Codex verify:** the 60-tick allowance cannot match an earlier press of the same ability.

### 2026-12-09 — Claude Code — SYNC-01.7 predicted rival contact off by default again (owner)

- **Start line:** `ownContact` in [`main.ts`](src/main.ts) (new opt-in key `roadster.ownContactTrial`).
- Same release as the drawing-time entry below. Owner: "cars swap positions all of a sudden". Likely cause (not measured): your car is drawn ahead (prediction) while rivals are drawn behind (buffer + one-way delay), so the phone bumps a rival where it was, not where the room has it; the room's correction then snaps both cars. Contact prediction is now opt-in (`?ownContact=1`); own-car prediction itself stays on. `DUEL_OWN_CONTACT=1` runs the latency spec with it.
- Checks: typecheck; `vitest` 1,395 before this flag change (flag only).
- **Next:** a real fix needs rivals simulated at the same moment as your car (the NET inputs-plus-checkpoints design), not a tweak to SYNC-01.7.

### 2026-12-09 — Claude Code — Private rooms: nobody's drawing time is cut short (owner)

- **Start line:** `finalDrawingWindow:false` and `drawingSeconds + DRAWING_EXTRA_SECONDS` in [`duel-room.ts`](server/duel-room.ts); `DRAWING_EXTRA_SECONDS` in [`room-machine.ts`](src/online/room-machine.ts).
- Range `4a76619` · this release (claimed and released in one commit). Owner: after the host submitted, the other driver's time dropped to 5 s (B35.3's shared final window). Now the first line changes nothing; every driver keeps the full 30 s plus 5 s for loading (35 s shown), and the race still starts early once every line is in. The machine keeps the B35.3 capability (its unit tests unchanged) but the room server no longer enables it. Server bundle changed: CI redeploys Render. Docs: PRIVATE_DUELS, B35.3 row withdrawn.
- Checks: typecheck, `vitest` private-duels 26/26 (rewritten: host submits, guest still has > 25 s and no `finalDrawing`), room-machine 38/38.
- **Codex verify:** nothing else shortens the window (preparation, Away seats). **Owner:** a two-phone private race where one submits early.

### 2026-12-09 — Claude Code — Fix CI run #333: latency check now allows a real room reversal

- **Start line:** own-car backward check in [`latency.spec.ts`](tests/duels/latency.spec.ts).
- Range `a773b15` · this release (claimed and released in one commit). Run #333 (`a773b15`, private-duels shard 1) failed `latency 150 ms ± 40 ms`: the shown car stepped back about 4 m three times. The failure report shows the room's own car itself moving back along its route (`serverDistance` 209.6 → 200.8 m over ticks 651–738, about 6 m/s, grounded, no recovery, no predicted contact), and the prediction following it, so this was room physics, not a display fault, and unrelated to the zoom/ramp/Radio changes (Radio passed in #332; ramps are not on Newport). The check now fails only on a backward step the room's car did not make (its route distance fell by more than 0.5 m).
- Checks: duel `latency` locally (pass). Deploy was skipped in #333, so the zoom and ramps go live with this push.
- **Codex verify:** why the room car reversed for 1.5 s (contact push at low speed?) — open question, not covered by this fix.
