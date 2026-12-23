# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-23 | Queue U3.2.4, and U3.2.5 + U3.2.6 behind session A; record Q236–Q238; defer OI-22 | `docs/plans/PROGRESS.md`, `docs/plans/DECISIONS.md`, `docs/plans/pending/unity-u3-delivery.md`, `docs/OPEN_ISSUES.md`, `docs/handoff-archive/2026-12.md`, `AI_HANDOFF.md` |
Follow the [working agreement](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex-cursor) to claim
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

### 2026-12-23 — Claude Code (Unity) — U3.2.1 to U3.2.3: drawing, cameras, sound and preferences

- **Commits.** Claim `6e9245f` on `916a4d0`; `1a92f9b` U3.2.1; `a23da98` U3.2.2; `59c9840` U3.2.3; `4f00454` a sound test; then the records and this release (`[skip ci]`).
- **Completed.** Drawing a lap by the web's rules, the fixed and race cameras for all ten circuits, the full sound mix, and stored preferences. The owner answered Q234 with A and added U3.2.3 to the turn. [Evidence, and a table of the parts for U3.2.6 and U3.2.7](docs/plans/pending/unity-u3-evidence.md#u321-drawing-a-lap).
- **Not in the app yet.** No screen uses these parts until U3.2.6 and U3.2.7, so nothing looks or sounds different. The session A app is unaffected.
- **Different from the plan.** The sound mix is in code, because Unity cannot create a mixer asset from a script, and the web's compressor is left out. Sound files are WAV and Ogg, because Unity keeps the silence that MP3 adds. iPhone sizes are in the tests, not in the Device Simulator window.
- **Findings.** The web's fixed view moves the course toward the larger margin, up to 28 points on an iPhone: [OI-22](docs/OPEN_ISSUES.md), not copied. The fixed view of Tahoe and Yosemite takes 1.4 to 1.8 s in the Editor and is unmeasured on an iPhone, so U3.2.7 should calculate it while loading.
- **Checks run.** Clean import on `59c9840`: EditMode 189, PlayMode 54, none skipped; the six sound tests again on `4f00454`. `dotnet test` 313 and 80 races with 0 divergences on Windows x64 and, on `4f00454`, on Linux x64 and arm64 ([run 51428923529](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51428923529)). Faults put in on purpose, `git diff --check`.
- **Not completed: iOS export.** An extra, not an agreed check. It was stopped at step 2,596 of 2,612 because the PC ran low on memory. Run it before the next hosted build, with other programs closed.
- **Not run.** iPhone: nothing here has run on one, and nobody has listened to the sound. `pnpm` checks (Q200 A) and browser or duel suites: no web file changed.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `optimize-audio`, `route-audio-to-mixer-groups`.
- **Deployment.** None: these paths do not deploy Pages, Render or an IPA. The previous turn's [Pages run 51403973422](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51403973422) finished successfully.
- **Review requests.** U3.2.8.a covers the four commits.
- **Unresolved.** F6 and the heavy-room part of F8 (row 2); OI-8, OI-12 to OI-16, OI-19, OI-20, OI-22.
- **Next action.** PM: add U3.2.4 (Graphics) to the [Next queue](docs/plans/PROGRESS.md#next-queue). It may start before session A (Q232 A) but has no row of its own: `claude --agent pm --model opus --effort high`. The owner's [session A](unity/README.md#owner-iphone-session-a-u316) stays planned for 25 December.

### 2026-12-23 — Claude Code (Unity) — U3.1.5: both UI frameworks on a played race, app ready for iPhone session A

- **Commits.** Claim `2039c0b` on `af78b86`; `f0cd3b1` OI-21; `bfdac1f` cars and two-thumb pads; `6e17373` named runs in the export; `2ad242b` both variants; `08e31bc` fair comparison; `24158e2` a test; then the records and this release (`[skip ci]`).
- **Completed.** The same setup list, race display, pause and results in UI Toolkit and uGUI, around a real four-car race with cars on screen and a finger each for Thrust and Hop. [ADR-0013](docs/adr/0013-unity-ui-framework.md) proposes **UI Toolkit** and says beforehand how session A decides; the owner accepts it in U3.1.6. OI-21 is closed.
- **App for session A.** Built on GitHub from `24158e2` and already on the owner's PC, so the one-day limit does not matter: [check and install](unity/README.md#session-a-build), [steps](unity/README.md#owner-iphone-session-a-u316).
- **Findings.** START RACE could stay grey after a fast load (fixed, tested); uGUI's font lacked accented letters (fixed); the older test overlay makes 736 bytes of garbage per frame, so check in U3.2.5 that no `OnGUI` runs in a race. [All of them](docs/plans/pending/unity-u3-evidence.md#found-on-the-way).
- **Checks run.** Clean import and iOS export on `24158e2`: EditMode 157, PlayMode 47, none skipped. Hosted build: `result: PASS`. `pnpm typecheck`, `pnpm test` and `pnpm build` on `24158e2` (1,950 passed and 19 skipped when counted on `2ad242b`; only Unity files and the ADR changed since); `dotnet test` 284 and 80 races with 0 divergences on `2ad242b`, no Core or Game change since. [Runs that failed first, and why](docs/plans/pending/unity-u3-evidence.md#found-on-the-way).
- **Also run.** Both variants in a throwaway Windows app of the same commit: drawn, touchable, both pads at once, no error in its log.
- **Not run.** iPhone and VoiceOver: nothing here has run on one. Browser and duel suites locally: `src/` and `server/` did not change.
- **Skills used.** `unity:using-unity`, `unity-cli`, `unity-pipeline`, `create-ui`, `optimize-text-mesh-pro`, `craft-game-floors`.
- **Deployment.** The push of `24158e2` started [Pages run 51403973422](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51403973422); **still running at this release**, with only `private-duels (1)` and the deployment left; read the result with `gh run view 51403973422`. The web app's test IPA (51403973500) and .NET (51403973496) passed. The web game itself did not change. [Hosted Unity build 51404311056](https://github.com/Albert-Gil/RoadsterRace/actions/runs/51404311056) used the owner's approval for this turn (Q232 A); the temporary draft and exchange files are deleted.
- **Review requests.** U3.2.8.a covers the code commits.
- **Unresolved.** Q234 (needed during row 2); F6 and the heavy-room part of F8 (row 3); OI-8, OI-12 to OI-16, OI-19, OI-20.
- **Next action.** Owner: [iPhone session A](unity/README.md#owner-iphone-session-a-u316), planned for 25 December. An agent may take [row 2](docs/plans/PROGRESS.md#next-queue) meanwhile (Q232 A).

### 2026-12-23 — ChatGPT/Codex (PM) — GFX-01.1: defer sea and ocean rendering improvements

- **Commits.** Claim `b620bef`; planning `0a5a648`; this release.
- **Completed.** Owner's [Q235](docs/plans/DECISIONS.md#decision-log-owner-decisions-from-2026-12-14) playtest feedback and [GFX-01.1](docs/plans/pending/newport-visual-pass.md#gfx-011--sea-and-ocean-rendering) recorded in the existing plan and roadmap. Latest Unity sea reportedly looks worse than first Unity release, itself worse than the web version. Deferred after U6; Graphics, Unity only, high priority in that stage. Exact scope, date and measured performance gate require post-U6 approval. No current queue or parity gate changes.
- **Authorization.** Owner explicitly allowed this one-off PM edit; Q233 remains in force for all other work.
- **Skills used.** `unity:using-unity` index and project routing table to identify later Graphics skills; no Editor work or plugin changes.
- **Checks run.** Verified task/decision IDs unused on the starting revision; checked new cross-links and identical Next queue. Not run: pnpm typecheck/test/build, Unity, browser, duel or device checks (documentation only; no gameplay, asset or workflow changes). Owner observation not independently simulated.
- **Deployment.** Documentation-only commits use `[skip ci]`; no new game build or deployment requested.
- **Unresolved.** Existing blockers and owner questions unchanged (including Q232 and Q234).
- **Next action.** Resume [row 1, U3.1.5](docs/plans/PROGRESS.md#next-queue) starting with OI-21: `claude --agent unity --model opus --effort xhigh`.
