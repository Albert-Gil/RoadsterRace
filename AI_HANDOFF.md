# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| Claude Code (PM) | 2026-12-13 | Queue refresh after U0.7 and TOOL-01.6.1 (Q98–Q101 A): close TOOL-01.6.1, split U0.11, tidy PROGRESS, archive old handoff entries, index reviews | `docs/plans/**`, `AI_HANDOFF.md`, `docs/handoff-archive/2026-12.md`, `docs/reviews/README.md` (index lines only, Q100 A) |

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

### 2026-12-13 — ChatGPT/Codex (Reviewer) — TOOL-01.6.1 checks complete

- **Commits.** `07f78c3` claim, `ba6e7e4` [review](docs/reviews/2026-12-13-codex-tool-01-6-1.md), this commit releases the turn.
- **Completed.** No findings. Reproduced the seven launcher defaults, three overrides, input and runtime error
  handling, native argument passing and the seven CLI roles in the trusted configuration. The signed-in
  CLI showed both models with the approved efforts and initialized an ephemeral Sol High session.
  The owner confirmed the final `AGENTS.md` rule in a fresh Work Mode chat (Q84 A).
- **Checks.** `pnpm typecheck`, `pnpm test` (147 files passed, 1 skipped, 1,725 tests passed, 19 skipped),
  `pnpm build`, `git diff --check` and review link checks passed. Browser, duel, legacy and device checks
  were outside the tooling diff. Interactive TUI rendering, launcher model generation and a live
  delegate were outside the runtime checks. The review records capability and skill use.
- **Unresolved.** Q80 remains open. U0.7's independent check remains with U0.11.
- **Next action.** PM records TOOL-01.6.1 closure in the [Next queue](docs/plans/PROGRESS.md#next-queue)
  and [TOOL-01 plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists) from the review.

### 2026-12-13 — Claude Code (Developer) — U0.7 save schema reference

- **Commits:** `2eda63d` (claim, on GitHub), `ab10e78` U0.7 work, this commit (PROGRESS, plan note, entry, release).
- **Completed:** [`docs/unity/SAVE_SCHEMAS.md`](docs/unity/SAVE_SCHEMAS.md) documents all 16 web saves in the
  manifest (14 localStorage keys, one sessionStorage key, the `roadster-race-laps` IndexedDB store): fields, versions,
  category, reader with file and line, behaviour on invalid or old data. [`fixtures/reference/saves/`](fixtures/reference/saves/README.md)
  holds 17 files (24 KB) of examples; `tests/unit/reference-saves.test.ts` loads every one through the current reader
  (tournament: Solo Pacific Cup series v2 round trip, legacy v1 migration, older-rules rejection). Owner plan answers:
  Q-A A (the five readers inline in `src/main.ts` or private in `src/cup/client.ts` are documented only, source pinned),
  Q-B A (synthetic four-frame lap record), Q-C yes (manifest regenerated; `reference-manifest` test expects `saves`).
  No `src/` change. U0.7 is off the [Next queue](docs/plans/PROGRESS.md#next-queue) (five rows).
- **Findings:** `roadster-race-graphics-v3` is readable through the exported `readRaceGraphics`, so only five readers are
  document-only, not six. All tokens and seat keys in the fixtures are fake. (verified)
- **Negative controls:** an older `rulesVersion` in the tournament fixture, a wrong expected zoom, a missing coach
  fixture and a changed pinned source string each failed the test; all restored.
- **Unresolved:** Q80; iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4; TOOL-01.6.1.
  U0.7's independent check is part of U0.11.
- **Checks:** `pnpm typecheck` pass; `pnpm test` pass (147 files, 1,725 passed, 19 skipped); `pnpm build` pass;
  relative links in the two new docs resolve. Not run: `test:legacy`, browser, duel, devices (no `src/` change).
- **Next action:** Reviewer (ChatGPT/Codex) takes **TOOL-01.6.1** ([Next queue](docs/plans/PROGRESS.md#next-queue) row 4),
  per [the plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists).

### 2026-12-13 — Claude Code (PM) — U0.8 closed: D1–D7 answered (Q90–Q97 A)

- **Commits:** `c4b1687` (claim, on GitHub), this commit (answers, queue, OI-11 deletion, entry, release). Matrix itself: `13ff267`.
- **Completed:** owner answered all seven decision groups of the [parity matrix](docs/unity/PARITY_MATRIX.md#decisions-for-the-owner)
  with A (Q90–Q96) and added Q97, "keep current version on the web". I read Q97 as: "drop" and "after U6" mean *not
  ported to Unity*, and the web client keeps its current version and features unchanged until U6 cutover. Recorded in the
  matrix (status, legend, decisions table), [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the
  [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decisions-2026-12-13-q90q97). U0.8 is closed and off the
  queue (six rows); the OI-11 row is deleted from `docs/OPEN_ISSUES.md` (its (a)/(b) are PAR-071/072 "fix in Unity").
- **Findings:** none new. No web code, test or fixture was touched; no web behaviour changes from the matrix.
- **Unresolved:** Q80 (audio licence terms); iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4;
  TOOL-01.6.1. The matrix's independent check is part of U0.11. PAR-052 (persist the Sound switch in Unity) stays the
  default "same as web" unless you ask otherwise.
- **Checks:** link check on the 4 edited docs: 171 links, 0 broken. `pnpm test` not re-run: this session's earlier run
  (146 files, 1,707 passed, 19 skipped) covered the matrix, and no unit test reads these docs (grep of `tests/` and `tools/`).
  Not run: typecheck, build, browser, duel, legacy, devices (docs only).
- **Next action:** Developer (Claude Code) takes **U0.7** save schema reference ([Next queue](docs/plans/PROGRESS.md#next-queue)
  row 4): `claude --agent developer`, then "Take U0.7 per docs/plans/pending/unity-u0-u1-delivery.md".

### 2026-12-13 — Claude Code (PM) — U0.8 feature inventory and parity matrix (draft)

- **Commits:** `4e61a09` (claim, on GitHub), this commit (matrix, plan updates, entry, release).
- **Completed:** [`docs/unity/PARITY_MATRIX.md`](docs/unity/PARITY_MATRIX.md), 106 rows (`PAR-001`–`PAR-143`, Q88 A):
  modes, screens, settings, input and accessibility, simulation, presentation and audio, web-only plumbing, ten circuits,
  a cross-mode grid (absorbs UX-08.1) and what is not shipped. OI-11 (a)/(b) are PAR-071/072 "fix in Unity" (Q58 A).
  Seven decision groups D1–D7 hold every "drop" and "after U6" row, each with a recommendation (Q89 A).
  [PROGRESS](docs/plans/PROGRESS.md#next-queue) row 4 and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decisions-2026-12-13-q87q89)
  record Q87–Q89; the UX-08.1 row points to the matrix; the OI-11 row points to it too and stays until you accept.
- **Findings (verified):** Sound is not persisted on the web (in-memory `audio.muted`); there is no haptic code in `src/` or
  `ios/App/App`; `Info.plist` has the Private Race microphone string and full-screen, hidden status bar and orientation lists.
  *Assumed or from helper searches, not re-read:* the screen, input, online and presentation tables; a dust effect exists
  (hit in `vehicle.ts`); tutorial progress is not persisted; 44 px targets come from CSS, not read. Listed in the matrix's
  "Verified and assumed" section.
- **Proposed changes (not done):** none beyond the matrix. Possible product choice for you: persist the Sound switch in
  Unity (PAR-052); web does not.
- **Unresolved:** owner answers on D1–D7 (Q90 onward); Q80; iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1;
  TOOL-01.4; TOOL-01.6.1; OI-11 (a)/(b) until the matrix is accepted.
- **Checks:** `pnpm test` passed (146 files, 1 skipped; 1,707 tests passed, 19 skipped; same as before). Link check on the 5
  changed docs: 181 links, 0 broken. Not run: typecheck, build (docs only), browser, duel, legacy, devices. Helpers: 2 explore, 1 test-runner.
- **Next action:** owner reads [Decisions for the owner](docs/unity/PARITY_MATRIX.md#decisions-for-the-owner) and answers
  D1–D7 (all recommended A is one word). Then a short PM turn records them as Q90 onward, deletes the OI-11 row and takes row 4
  off the queue. The next agent row is **U0.7** (Developer, Claude Code): `claude --agent developer`, then "Take U0.7 per docs/plans/pending/unity-u0-u1-delivery.md".

### 2026-12-13 — Claude Code (PM) — DOC-03 correction and archive (Q83–Q86 A)

- **Commits:** `915459d` (claim, on GitHub), this commit (correction, archive, queue, entry, release).
- **Planning (Q86 A, no separate commit):** read the DOC-03 entries and the [Codex review](docs/reviews/2026-12-13-codex-doc-03.md);
  no other new reviews. Owner answered Q83–Q86 all A (recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue)).
- **Completed:** review [F1](docs/reviews/2026-12-13-codex-doc-03.md#response-by-the-author-of-the-reviewed-work): the
  rules v22 paragraph is back in `AGENTS.md` after the v21 rule (its pre-DOC-03 place) and removed from
  `docs/PHONE_SECTOR_DRAWING.md`; the compiler v18 "14%" sentence stays (Q83 A). F2: "device defaults" now links the
  phone sector binding section. `docs/ai/tool-routing.md` line 26 records the slimmed size (Q85 A). The Work Mode quote
  joins the TOOL-01.6.1 exit gate in PROGRESS and the [AI tooling plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists)
  (Q84 A). DOC-03 closed; plan moved to [archive](docs/plans/archive/agents-md-slimming-doc-03.md); queue now seven rows.
  Links to the old plan path fixed in PROGRESS, this file and the review (links only).
- **Verified (script):** the v22 line equals the `e33c1ae` original, appears once in `AGENTS.md` and 0 times in the
  phone sector doc. `AGENTS.md` 30,661 bytes LF (2,107 below 32,768). Links in the 8 changed files: 429 checked; the one
  flagged is quoted text in the review's loading evidence, not a link.
- **Unresolved:** Q80; iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4; TOOL-01.6.1 (now
  including the Work Mode quote); OI-11 (a)/(b) (U0.8).
- **Checks:** `pnpm test` passed (146 files, 1 skipped; 1,707 tests passed, 19 skipped; same as before). Not run: typecheck, build (docs only), browser, duel, legacy, devices. Helper: test-runner.
- **Next action:** PM (Claude Code) takes **U0.8** feature inventory and parity matrix ([Next queue](docs/plans/PROGRESS.md#next-queue)
  row 4): `claude --agent pm`, then "Take U0.8 per docs/plans/pending/unity-u0-u1-delivery.md".

### 2026-12-13 — ChatGPT/Codex (Reviewer) — DOC-03 independent load check

- **Commits** `a63eb9a` claim, `cddedc2` [review](docs/reviews/2026-12-13-codex-doc-03.md), and this release.
  Reviewed `3dd5aac` against `e33c1ae` within the Q81/Q82 scope.
- **Verified** The CLI startup quote, captured before any repository read, matched the committed last line. A private
  Codex CLI 0.177.4 prompt-input probe matched through that line at the 32,768-byte setting. The committed blob is
  30,313 bytes, down from 73,854. The 67 listed rule openings and their text match across 29 linked destinations. All 36 changed
  local link occurrences resolve. The launcher checks file existence and refers to it in its generated prompt.
- **Open** F1 (P1) restores the global rules-v22 directive from the phone sector binding section to the root. F2 (P2)
  points the retained Auto rule to the relocated defaults. ChatGPT Work still needs a fresh automatic startup quote
  after the correction. DOC-03 stays open and archival remains with PM. Q80, OI-11 (a)/(b) and the existing owner
  checks remain open. No new OI or owner decision.
- **Routing** Searched advertised skills and connector tools, `codex plugin list` and `codex mcp list`. No marketplace
  plugin or CLI MCP server surfaced for this check. Used the approved Git and `gh` route under Q71, plus PowerShell,
  Node, `rg`, Codex CLI and pnpm. The sandbox denied Git index writes, and approved escalation enabled the commits.
  No skill was read or applied. No Work startup evidence was exposed by the available tools.
- **Checks** `pnpm typecheck`, `pnpm build`, `pnpm test` (146 files passed, 1 skipped, 1,707 tests passed, 19 skipped)
  and `git diff --check` passed.
  Browser, duel, legacy, Unity, device and deployment checks were outside this docs-only diff.
- **Next** DOC-03 correction by the PM in Claude Code CLI, Opus High (`claude --agent pm`). Use the
  [review findings](docs/reviews/2026-12-13-codex-doc-03.md#findings) for the correction. U0.8 follows the DOC-03 gate.

### 2026-12-13 — Claude Code (PM) — DOC-03: AGENTS.md below 32 KiB

- **Commits:** `e33c1ae` (claim, on GitHub), this commit (moves, plan, queue, entry, release).
- **Completed:** [DOC-03](docs/plans/archive/agents-md-slimming-doc-03.md) moves (Q81 A): `AGENTS.md` 246 lines /
  73,854 bytes → 180 lines / 30,313 bytes (LF, as on GitHub; 2,455 below 32,768). 68 rule lines moved word for word to
  a `## Binding rules (moved from AGENTS.md, 2026-12-13)` section at the end of 29 docs (9 venue, 12 feature, 8 topic);
  one short linked index line each under **Venue and milestone rules** (visual passes share one); TOOL-01.5's 32 KiB
  note removed; Q82 A rule added after **Where things live**. Deviations recorded in the plan: heading not renamed
  (keeps `docs/roles/reviewer.md`'s check and the REV-01 anchor valid), index links without anchors (long labels left
  10 bytes to spare), note was lines 7–9 not 5–9.
- **Verification (script, against `HEAD` before the edit):** "checked 68 moved nonblank lines in 29 destinations;
  removed 72 lines; failures 0; AGENTS.md 30313 bytes (LF)". It also confirms every other original line is still
  present and each destination keeps its old text as a prefix; `git diff --numstat` shows additions only in the 29
  docs (`AGENTS.md` +31/−97). Links in the 30 changed files: 60 checked, 0 broken. No test, tool or workflow reads
  `AGENTS.md` (`tools/launch-codex.ps1` only checks it exists).
- **Not verified:** that Codex Work Mode now loads the whole file (DOC-03 exit gate, Codex).
- **Rider for the next PM turn (outside this claim):** `docs/ai/tool-routing.md` line 26 still says the note stays
  "until DOC-03 brings the file below 32 KiB"; change it to past tense with the new size.
- **Unresolved:** Q80 (audio licence terms); iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1;
  TOOL-01.4; OI-11 (a)/(b) (U0.8).
- **Checks:** `pnpm test` passed (146 files, 1,707 passed, 19 skipped; same as before). Not run: typecheck, build (docs only), browser, duel, legacy, devices. Helper: test-runner.
- **Next action:** Reviewer (ChatGPT/Codex) does the DOC-03 load check: in Work Mode and in the CLI, quote the last rule
  in `AGENTS.md` (the "Private Duels" index line) and spot-check the moved rules against the plan's table. Then
  Claude Code PM takes **U0.8** ([Next queue](docs/plans/PROGRESS.md#next-queue) row 5).

### 2026-12-13 — Claude Code (PM) — Queue refresh after U0.6; DOC-03 move list approved (Q79–Q82)

- **Commits:** `ace5672` (claim, on GitHub), this commit (queue, plans, entry, release).
- **Completed:** read the TOOL-01.6 and U0.6 entries; no new reviews. [Next queue](docs/plans/PROGRESS.md#next-queue),
  eight rows: U0.6 closed (`fc313ae`), its 10-entry spot-check joins U0.11 (Q79 A); TOOL-01.6 recorded as implemented
  (`c9de6f0`), TOOL-01.6.1 stays; U0.9 rejoins at row 8 (Q76 A). DOC-03 proposal approved:
  [move list](docs/plans/archive/agents-md-slimming-doc-03.md) of 29 destinations (venue, feature and topic docs,
  Q81 A), 45,595 bytes plus the TOOL-01.5 note, projected `AGENTS.md` ≈ 31.0 KB; one working-agreement rule keeps it
  ≤ 32 KiB (Q82 A). Q79–Q82 recorded in PROGRESS and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decision-and-open-question-2026-12-13-q79q80).
- **Findings (verified):** all 21 WAV masters are on the owner's machine in git-ignored `artifacts/audio/source/`, and
  `asset-sources/kenney` and `asset-sources/polyhaven` exist; the inventory's "availability unverified" note can be
  corrected by the next Graphics turn. Block sizes measured by script on `AGENTS.md` at `ace5672` (73,854 bytes).
  *Assumed:* about 115 bytes per index line in the size projection.
- **Unresolved:** **Q80** (licence terms of the 21 recordings; options A/B/C in the U0/U1 plan); iPhone batch; U0.10;
  U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4; OI-11 (a)/(b) (U0.8).
- **Checks:** 145 links in the three edited plan files resolve (0 broken). Not run: typecheck, test, build (docs only,
  no code or generated docs), browser, duel, legacy, devices.
- **Next action:** PM (Claude Code) does the **DOC-03** moves, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4:
  `claude --agent pm`, then "Take DOC-03 moves per docs/plans/archive/agents-md-slimming-doc-03.md".

### 2026-12-13 — ChatGPT/Codex (Graphics) — U0.6 asset inventory

- **Commits:** `d73d037` claim, `fc313ae` [inventory](docs/unity/ASSET_INVENTORY.md), this release. Q41 A, no dependencies. Graphics documentation only.
- **Verified:** Node compared 98 file rows with disk and the production catalog, checked 40 packed model keys, ten light frames, generator paths and links. `pnpm bake:production` exported 12 parts plus catalog without rewriting rails. `pnpm typecheck`, `pnpm test` (1,707 passed, 19 skipped), `pnpm build` and diff checks passed.
- **Open:** All 21 MP3s have owner-supplied provenance but unverified licence terms. Local masters unconfirmed. U0.11 independent ten-entry check pending. No new OI or Q. PM owns queue status.
- **Routing:** Searched advertised skills, plugin catalog, connectors and MCP resources/templates. Unity skills advertised, no Unity MCP tool exposed. U0.6 specifies repo search only, so no skill read or applied. Used plugin discovery, Git fetch/push, gh version, rg, PowerShell, Node and pnpm. Sandbox blocked FETCH_HEAD writes, approved Git access worked. No delegates, deploy, Unity, browser/screenshots, duel, legacy, device or performance runs (no runtime or visual change).
- **Next:** [DOC-03](docs/plans/PROGRESS.md#next-queue) — Claude Code PM, Opus High recommended, `claude --agent pm` to propose the move list and sizes.

### 2026-12-13 — ChatGPT/Codex (PM) — TOOL-01.6 persistent Codex specialists

- **Commits:** `d1dbbe7` claim, `2412087` approved scope (Q78), `c9de6f0` implementation, this commit releases the turn.
- **Completed:** seven native read-only delegates, `tools/launch-codex.ps1` for primary sessions, and
  [CLI and Work instructions](docs/ai/tool-routing.md#launch-a-codex-specialist). Sol High is the default
  except Graphics (Astra Medium). Explicit Astra High is available. The [tooling plan](docs/plans/pending/ai-tool-routing.md#tool-016--persistent-codex-specialists)
  preserves the TOOL-01.5 review response, TOOL-01.4 and DOC-03.
- **Evidence:** Codex CLI 0.177.4 bundled catalog lists both model IDs with the required efforts. Parsed all
  seven agent files with Python 3.12 TOML. PowerShell 7.7 dry runs passed all seven defaults, Astra High and
  Sol High overrides, role paths, required prompt safeguards and six invalid inputs. Windows PowerShell
  5.1 parsed the script and passed the generated arguments through a native command shim. Script execution
  in that host was blocked by its policy. Verified repository file contents against the tested sources.
- **Capability use:** Work's attachment-reading and plugin-selection skill instructions were read and
  applied. Used the Library reader for the owner's scope, the existing GitHub integration to read branches
  and publish parent-checked, non-force updates, and official OpenAI web docs plus the installed CLI to
  check the custom-agent schema, model IDs and flags. Used Q78's transport exception after local
  `git`/`gh` were blocked. No plugin install, login or account setting changes were needed.
- **Checks:** `pnpm typecheck`, `pnpm test` (1,707 passed, 19 skipped) and `pnpm build` passed using cached,
  pinned pnpm 11.25.0 on the local application baseline. Browser, duel, legacy, device and deployment
  checks were outside this tooling change. Model entitlement, a live interactive launch and native delegate
  discovery remain for TOOL-01.6.1. The local CLI probe was blocked before it could establish them.
- **Next action:** Graphics (ChatGPT/Codex), **U0.6** asset inventory, with GPT-6.3 Astra Medium.
  From the updated checkout, run `.\tools\launch-codex.ps1 -Agent graphics -Task U0.6`.

### 2026-12-13 — Claude Code (PM) — TOOL-01.5: TOOL-01.3 F1–F3 answered

- **Commits:** `6043720` (claim, on GitHub), this commit (docs, response, queue, entry, release).
- **Completed:** planning check first: nothing new since `bf125d9` (Q50 A, no files). Then
  [TOOL-01.5](docs/plans/pending/ai-tool-routing.md#phased-plan) under the Q75 A one-off permission, all findings
  accepted ([response](docs/reviews/2026-12-13-codex-tool-01-3.md#response-by-the-author-of-the-reviewed-work)); TOOL-01.3 closed.
  - F1: 3-line note after the intro of `AGENTS.md` (read the rest if your copy ends before **Venue and milestone rules**;
    DOC-03 removes it); same check in `docs/roles/reviewer.md`; `CLAUDE.md` calls `/codex:review` the optional
    Claude-side pre-check; [routing](docs/ai/tool-routing.md) rows for `.codex/config.toml` and the Reviewer state the
    measured CLI (full file) and Work Mode (32,768 bytes) results; stale 73,454 figure gone.
  - F2: owner action 2 is idempotent (adds only missing entries, reports duplicates and conflicts without changing
    them, timestamped backup only before a change, UTF-8-safe read, narrow read-back).
  - F3: 37 Unity skills plus `developing-with-streamlit`; local presence separate from Work Mode's 7 advertised entries.
  - Queue: TOOL-01.5 row deleted, seven rows; closed list, plan status and active-plans row updated.
- **Findings (verified):** your `~/.codex/config.toml` has **one** entry per deploy skill (lines 186–192) and one
  backup, `config.toml.bak-tool-01-2`; the duplicates in the review were probably in its own environment. Both
  scripts tested on copies in the scratchpad: as-is (no change, no backup), duplicate (removes extras only, rest
  byte-identical, rerun no-op), conflict (reported, untouched), empty, and non-ASCII text (preserved). `AGENTS.md` is
  now 73,854 bytes. *Not verified:* whether Codex Work Mode now follows the note (DOC-03's exit gate re-checks).
- **Owner action (Q77), optional because nothing is duplicated now:** removes duplicate disabled entries only, keeps
  the first, backs up only if it changes something, then reads back:

  ```powershell
  Set-Location "$env:USERPROFILE\.codex"
  $file = "config.toml"
  $text = [IO.File]::ReadAllText((Join-Path (Get-Location) $file))
  $new = $text
  foreach ($n in "cloudflare-deploy", "vercel-deploy") {
    $path = "$env:USERPROFILE\.codex\skills\$n\SKILL.md"
    $block = "(\r?\n)*\[\[skills\.config\]\][ \t]*\r?\npath\s*=\s*'" + [regex]::Escape($path) + "'[ \t]*\r?\nenabled\s*=\s*false[ \t]*(?=\r?\n|$)"
    $count = [regex]::Matches($new, $block).Count
    if ($count -le 1) { "${n}: $count entry, nothing to remove"; continue }
    $script:seen = 0
    $new = [regex]::Replace($new, $block, { param($m) $script:seen++; if ($script:seen -eq 1) { $m.Value } else { "" } })
    "${n}: removed $($count - 1) duplicate entries"
  }
  if ($new -ne $text) {
    $backup = "config.toml.bak-" + (Get-Date -Format "yyyyMMdd-HHmmss")
    Copy-Item $file $backup
    [IO.File]::WriteAllText((Join-Path (Get-Location) $file), $new, (New-Object Text.UTF8Encoding $false))
    "backup: $backup"
  }
  Select-String -Path $file -Pattern "-deploy\SKILL.md" -SimpleMatch -Context 1,1
  ```

  Expected today: "1 entry, nothing to remove" for both, and two read-back blocks each ending `enabled = false`.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4 (Unity CLI install);
  OI-11 (a)/(b) (U0.8).
- **Checks:** links in the seven edited docs resolve (127, 0 broken); `pnpm typecheck`, `pnpm test`, `pnpm build`:
  passed (test: 1,707 passed, 19 skipped, 146 files; same as U0.3). Not run: browser, duel, legacy (docs only), `pnpm docs:rules` (no constant change), devices. Helper: test-runner.
- **Next action:** Graphics (ChatGPT/Codex) takes **U0.6** asset inventory,
  [Next queue](docs/plans/PROGRESS.md#next-queue) row 4. Claude Code's next row is DOC-03 (row 5, `claude --agent pm`).

### 2026-12-13 — Claude Code (PM) — Planning refresh after TOOL-01.3; owner Q75–Q77

- **Commits:** `63fbd48` (claim, on GitHub), this commit (queue, plan, entry, release).
- **Completed:** read the U0.3 and TOOL-01.3 entries and the [TOOL-01.3 review](docs/reviews/2026-12-13-codex-tool-01-3.md).
  Owner answered Q75–Q77, all A. [Next queue](docs/plans/PROGRESS.md#next-queue), eight rows: new **TOOL-01.5** (row 4,
  PM) answers F1–F3, all accepted, with a one-off file permission (Q75); **DOC-03** moves from waiting to row 6 (Q76);
  U0.9 goes back to waiting (Q76). The [AI tooling plan](docs/plans/pending/ai-tool-routing.md#phased-plan) gains the
  TOOL-01.5 row and the Q75–Q77 decisions; TOOL-01.3's review is recorded as done in the closed list.
- **Findings (verified):** `AGENTS.md` is 73,561 bytes; GitHub head was `cbe2714` before the claim. OPEN_ISSUES has
  OI-8 (accepted, Q51) and OI-11 (a)/(b) (U0.8), so nothing is untriaged. DOC-03 only moves text, so it is not thrown away at Unity cutover.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build, then Reviewer; U1.2.1; TOOL-01.4 (Unity CLI install);
  duplicate Codex deploy-skill entries in the owner's `~/.codex/config.toml` (cleanup in the TOOL-01.5 handoff, Q77).
- **Checks:** docs only; links in the edited sections checked by hand. Not run: typecheck, test, build (no code or
  generated docs changed), browser, duel, legacy, devices.
- **Next action:** PM (Claude Code) takes **TOOL-01.5**, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4:
  `claude --agent pm`, then "Take TOOL-01.5".

### 2026-12-13 — Claude Code (Developer) — U0.3 offline race fixtures

- **Commits:** `835d58d` (claim, on GitHub), this commit (riders, fixtures, recorder, test, manifest, docs, entry, release).
- **Completed:** [U0.3](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline), owner approved the lean set, the position trace and the extra tool file.
  - [`fixtures/reference/races/`](fixtures/reference/races/README.md): 27 races, 605,823 bytes of race data plus README (about 0.62 MB on disk). Solo Race vs 3 CPU drivers: `normal` on all 10 circuits, `easy` and `hard` on the 5 with a ramp, crest, deck or Hop lane; 3 Time Trials (3 laps; 2 laps; a Hop-lane line with a hazard crash); a 4-round tournament (rotation `r % 4`, seed + round); one 4-car position trace (Newport Island). Per-tick `stateHash` 1, press log (human and CPU), results, standings, event counts. `tournament.json`: the four rounds through `finalizeRound` and `finalizeSeriesRound`, and 12 hand-derived championship rule cases (ties, shared title, commit once and in order, bad circuit, bad places, missing driver, incompatible rules, local and online tables).
  - `tools/reference-races.ts` (shared driver, extra file approved), `tools/record-reference-races.mjs` (`--estimate` dry run, stops above 1.1 MB, Q60 A), `tests/unit/reference-races.test.ts` (48 tests across it and the manifest test: tick-exact replay on the registered **and** the U0.5 contract tracks, 4 negative controls). Manifest regenerated; `reference-manifest.test.ts` lists `drawing` and `races` (Q59 A).
  - Riders (Q65 A): OI-4 comment path in `src/core/computer.ts`; OI-11 (c) message in `src/core/route.ts` now built from `GATE_RULES.leadIn` (30 m). OI-4 row deleted, OI-11 (c) marked fixed (row stays for (a)/(b), U0.8). The stale line in the drawing README is updated.
  - Queue: U0.3 row deleted, rows renumbered (seven), closed list and plan updated.
- **Findings (verified):** estimate 0.58 MB against the 1.1 MB line (my plan guessed 0.8 MB; hashes dominate at about 8.7 bytes a tick, no snapshots). The recorder is byte-identical across two runs. **Grid rotation has no effect on any recorded round** (the CPU lanes are spread, so anchors never tie); my first negative control for it passed vacuously and was replaced by a difficulty control, and the README says so. Rotation therefore stays verified only by the NET corpus. CPU routes are not stored (digest only) and the CPU pace limits are not logged, so a port must reproduce `computerRoute` and `computerPaceLimit` to match the hashes. *Assumed:* Time Trial lap times and the Time Trial setup are checked only through `LocalRace` with one car (`src/main.ts` also wires a ghost recorder, which these fixtures do not cover).
- **Review requests:** none now; U0.11 checks U0.2–U0.10 together.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-11 (a)/(b) (U0.8). Waiting: TOOL-01.3 follow-ups F1–F3 (PM), TOOL-01.4, DOC-03. Q60 headroom: races 0.62 MB, drawing 1.30 MB, tracks 2.38 MB, about 0.7 MB of the 5 MB left for U0.7.
- **Checks:** `pnpm typecheck`, `pnpm test` (1,707 passed, 19 skipped, 146 files; baseline 1,668), `pnpm build` passed; `pnpm test:legacy` matched HEAD (all 30 fixtures) with the riders applied; reference-races and reference-manifest tests 48/48; relative links in the edited docs resolve (107, 0 broken). Not run: browser and duel suites (no UI or room change), `pnpm docs:rules` (no constant or version change), physical devices. Helpers: explore ×2, test-runner (resumed).
- **Next action:** the owner pushes this release (commands in the chat). Then the next agent row is **U0.6** asset inventory (Graphics, ChatGPT/Codex): [Next queue](docs/plans/PROGRESS.md#next-queue) row 4. Developer's next is **U0.7** (row 6).

### 2026-12-13 — ChatGPT/Codex (Reviewer) — TOOL-01.3 discovery and review

- Commits: a587f9b claim, 8d82596 review of 2469eea, 39cef53 decision audit, this release.
- [Findings and reproduction](docs/reviews/2026-12-13-codex-tool-01-3.md): Work Mode loaded 32,768/73,561 bytes, isolated trusted CLI read
  the full text. F1–F3 await PM response. Q66–Q74 reviewed, no new owner decision. No tooling or game changes.
- Checks on 2469eea: pinned pnpm typecheck, test (1,668 passed, 19 skipped), build passed. No browser, duel,
  legacy or device runs for docs only. Local git transport unavailable, GitHub updates non-force with parent checks.
- Next: Developer (Claude Code) read the full applicable rules and take [U0.3](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline)
  offline fixtures including OI-4 and OI-11(c) under Q65. No tooling blocker.

### 2026-12-13 — Claude Code (PM) — TOOL-01.2 AI tooling implemented; owner Q72–Q74

- **Commits:** `2eb27ea` (claim, on GitHub), this commit (config, docs, queue, entry, release).
- **Completed:** owner answered **Q72–Q74 A**. TOOL-01.2 (M1, M5 Claude side, M6) is done under the one-off permission:
  - `.codex/config.toml` (new): `project_doc_max_bytes = 98304`; nothing else, and no path, token or URL.
  - `.claude/settings.json`: 25 synced plugins set to `false`; `codex`, `unity`, `github`, `code-review` stay on. The
    deny list, hook and Codex plugin entry are unchanged. **Tested (verified):** a fresh `claude plugin list` from the
    repo root shows the 25 as `disabled` and the four as enabled or loaded; built-ins unchanged (`sec-default` is
    org-required). So Q72 A worked and no `settings.local.json` or `.gitignore` change was needed. It applies from the
    next session, not this one.
  - [`docs/ai/tool-routing.md`](docs/ai/tool-routing.md) (new): rules for tool use, what is switched on, how each agent
    finds things, registry, routing matrix, owner actions. It is now the canonical copy; the plan keeps findings and
    decisions and points to it. `AGENTS.md` has one link line; the six role agent files have one routing line each.
  - Plan, [Next queue](docs/plans/PROGRESS.md#next-queue) (row 4 deleted, rows renumbered, 8 rows), Q72–Q74 recorded.
- **Not done / owner actions:** Q73 A: the Codex deploy-skill disables are yours. Run the PowerShell block in
  [owner actions](docs/ai/tool-routing.md#owner-actions) (it backs up `~/.codex/config.toml` and reads the result
  back), then open RoadsterRace in Codex and trust the project so `.codex/config.toml` loads.
- **Findings:** Codex docs show `[[skills.config]]` only at user level, and some reports say a disabled skill can still
  appear in the injected list (*unconfirmed*). `.codex/config.toml` is not parsed by any tool here (no TOML parser and
  the project is untrusted), only checked by eye: one `key = integer` line. Not tested: launching Claude Code from a
  subfolder (reports say project `enabledPlugins` may then be ignored).
- **Checks:** docs and config only. `.claude/settings.json` parses as JSON; links and anchors in the edited docs resolve
  (0 broken); no secret, token or credentialed URL in the new files. `pnpm typecheck/test/build` not run (no code
  changed).
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-4 and OI-11 (c)
  (U0.3); OI-11 (a)/(b) (U0.8). Waiting: TOOL-01.3, TOOL-01.4, DOC-03.
- **Next action:** owner runs the two owner actions above; then Developer (Claude Code) does **U0.3**
  (`claude --agent developer`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4).

### 2026-12-13 — Claude Code (PM) — TOOL-01.1 AI tooling plan approved; owner Q65–Q71

- **Commits:** `9b98707` (claim), this commit (plan, queue, OI, entry, release).
- **Completed:** planning check found no new entries or reviews since `98dec51`. Owner answered **Q65 A**: OI-4 and
  OI-11 (c) become riders on U0.3 (no queued Developer row was sure to edit `src/`). **TOOL-01.1** written as
  [`docs/plans/pending/ai-tool-routing.md`](docs/plans/pending/ai-tool-routing.md) and approved with **Q66–Q71 A**:
  - Q66: TOOL-01.2 raises Codex's `project_doc_max_bytes`; DOC-03 (slim `AGENTS.md` below 32 KiB) waits for a PM proposal.
  - Q67: primary Unity integration for both agents is Unity's official agent plugin with the Unity CLI and
    `com.unity.pipeline`; CoplayDev/unity-mcp is the fallback; the AI Assistant MCP is not used.
  - Q68: new TOOL-01.4 (Unity) adds `com.unity.pipeline` before U1.4.
  - Q69: RoadsterRace sessions keep only `codex`, `unity`, `github`, `code-review` and the Unity skills; Codex's
    deploy skills are turned off here. Q70: both Unity skill sources stay. Q71: no GitHub token.
  - Queue: 1 iPhone batch · 2 U0.10 · 3 U1.2 (owner, then Reviewer) · 4 TOOL-01.2 · 5 U0.3 (+ OI-4, OI-11 (c)) · 6 U0.6
    · 7 U0.8 · 8 U0.7 · 9 U0.9. Waiting: TOOL-01.3, TOOL-01.4, DOC-03.
- **Findings (verified on this machine, 2026-12-13):** `AGENTS.md` is 73,454 bytes, but by default Codex reads only
  the first 32 KiB of its instruction files, and `~/.codex/config.toml` does not raise that limit. So Codex has
  probably been working without the later product rules; TOOL-01.3 will measure what it actually loads. Claude Code
  loads 29 plugins synced from claude.ai, `unity@synced` among them; 38 Unity skills sit in `~/.agents/skills`.
  External facts come from official docs and repositories linked in the plan; two research helpers did the web
  searches, and the facts they could not confirm are marked *unconfirmed*.
- **Checks:** docs only. 108 relative links and anchors in the four edited plan/issue files resolve (0 broken).
  `pnpm typecheck/test/build` not run (no code changed). Nothing installed, configured or authenticated.
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-4 and OI-11 (c)
  (U0.3); OI-11 (a)/(b) (U0.8); owner actions M2/M3 (Unity CLI, Codex Unity plugin) in the
  [plan](docs/plans/pending/ai-tool-routing.md#owner-actions).
- **Next action:** PM (Claude Code) does **TOOL-01.2** in a new session (`claude --agent pm`,
  [Next queue](docs/plans/PROGRESS.md#next-queue) row 4).

### 2026-12-13 — Claude Code (PM) — Queue refresh after U0.4; owner Q58–Q64; TOOL-01 queued

- **Commits:** `ddd8fbe` (claim), this commit (plans, OI-11, entry, release).
- **Completed:** read the U0.4 entry (no new reviews since the last refresh). Owner answered **Q58–Q64 A**, applied in
  [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#owner-decisions-2026-12-13-q58q61):
  - U0.4 closed (`1f9f3df`); its independent check stays in U0.11.
  - Q58: new [OI-11](docs/OPEN_ISSUES.md) for U0.4's drawing-copy findings. (a) the unreachable arrow message and
    (b) the curved-gate `lift-too-early` copy go to U0.8 as "fix in Unity" (U0.8 exit gate updated). (c) is not a
    comment, as the U0.4 entry said, but an unreached message string at `src/core/route.ts:74` ("12 metres"). It joins
    OI-4 as a rider on the first Developer row that edits `src/`.
  - Q59/Q60: U0.3 gains the `reference-manifest` test rider and must estimate its gzipped size in its plan, stopping
    for the owner above about 1.1 MB.
  - Q61: U0.9 is queued (row 9).
  - Q62–Q64: the owner's AI tooling and skill-routing request becomes **TOOL-01**. TOOL-01.1 is a PM proposal
    (row 4, `docs/plans/pending/ai-tool-routing.md`, research only: no config, installs or authentication).
    TOOL-01.2 is the PM implementation after plan approval, with a one-off permission for `AGENTS.md`, `CLAUDE.md`,
    `.claude/**`, `.codex/**`, `.agents/**`, `.mcp.json`, `docs/ai/**`. TOOL-01.3 is a Codex discovery check
    and review. Both wait on the TOOL-01.1 plan.
  - Queue: 1 iPhone batch · 2 U0.10 · 3 U1.2 (owner, then Reviewer) · 4 TOOL-01.1 · 5 U0.3 · 6 U0.6 · 7 U0.8 · 8 U0.7
    · 9 U0.9 (nine rows until TOOL-01.1 closes).
- **Checks:** docs only. Relative links in the three edited plan/issue files resolve (0 broken). `pnpm typecheck/test/build` not
  run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer; U1.2.1; OI-4 and OI-11 (c)
  (first Developer row that edits `src/`); OI-11 (a)/(b) (U0.8).
- **Next action:** PM (Claude Code) does **TOOL-01.1** in a new session (`claude --agent pm`,
  [Next queue](docs/plans/PROGRESS.md#next-queue) row 4): research, then the plan for owner approval.

### 2026-12-13 — Claude Code (Developer) — U0.4 drawing traces and compiler fixtures

- **Commits:** `f9b38b8` claim, `1f9f3df` [drawing fixtures](fixtures/reference/drawing/README.md) + OI-10, this release.
- **Completed:** owner-approved plan: session-level traces (2A), full route points for the clean lap and SHA-256 column
  digests elsewhere (1A), shared `tools/drawing-traces.ts` (3A).
  - `node tools/record-drawing-traces.mjs` writes 163 cases on all 10 circuits: the world points and timestamps the page
    passes to `DrawingSession`, plus every expected step (begin-rejected, sector, compile: input digest, result, `accept()`).
  - `tests/unit/reference-drawing.test.ts` replays each case on the registered track and on the U0.5 contract track
    and requires bit-exact canonical equality. It also checks versions, sector settings and the `index.json` coverage table.
  - Events are delta-coded whole-number columns (mm, 0.01 ms), so decoding is exact. That halves their size: 1.30 MB
    committed, leaving about 1.3 MB of the 5 MB budget for U0.3 and U0.7 (tracks 2.38 MB). Manifest regenerated.
  - OI-10: the workflow test normalizes CRLF. It failed on a temporary CRLF copy before the fix and passes on CRLF and
    LF after it. Row deleted.
- **Findings (verified):**
  - No case reaches "Draw the way the big arrows…": backward laps report "Continue around…" or "Start in the glowing
    box…". No existing test reaches it either.
  - `lift-too-early` says "Part of your line is missing" where the gate sits on a curve (Launchsite, Santa Monica, Fleet).
  - `route.ts:74` still says "12 metres behind" against the 30 m `GATE_RULES.leadIn`; the session refuses those
    touches first.
  - These are recorded in the fixture README, not fixed: they would need a `src/` change. Possible OI for the PM.
- **Assumed:** the sectioned/terrain projection uses a top-down `drawingRay`, not the 42° camera ray. The trace
  stores the projected point, so U1.4 capture must store what its own projection returns.
- **Checks:** `pnpm typecheck` and `pnpm build` pass. Full `pnpm test` passed: 145 files, 1668 passed, 19 skipped,
  0 failed. That run was before a type-only cast fix; afterwards the drawing, manifest and workflow tests were re-run
  and pass. Recorder run twice gives byte-identical output. Two checks that the test catches changes, both failing as
  intended: moving one sample by 1 mm (Golden Gate; registered and contract replays both fail) and a fake compiler
  bump in `index.json`. Not run: `pnpm test:legacy` and the browser suites (no `src/` or flow change).
- **Unresolved:** OI-4 still waits for a Developer row that edits `src/`. Optional: add `fixtures/reference/drawing`
  to the `arrayContaining` list in `tests/unit/reference-manifest.test.ts`, which was outside this claim.
- **Next action:** PM refresh closes row 4 ([Next queue](docs/plans/PROGRESS.md#next-queue)); then Developer takes
  **U0.3** (`claude --agent developer`).

### 2026-12-13 — Claude Code (PM) — Queue refresh after U0.5; owner Q53–Q57

- **Commits:** `f3dfbb6` (claim), this commit (plans, OI, entry, release).
- **Completed:** Read the entries since DOC-02 and both new reviews ([DOC-02](docs/reviews/2026-12-13-codex-doc-02.md) accepted; [U1.2](docs/reviews/2026-12-13-codex-u1-2.md) rounds 1–2 fixed). Owner answered **Q53–Q57 A**, applied in [PROGRESS](docs/plans/PROGRESS.md#next-queue):
  - U0.5 closed (`0d5c127`). U1.2 row now reads Owner (Mac build, Sideloadly install), then Reviewer (evidence check); agent work is done.
  - Q53: OI-3 row deleted from [OPEN_ISSUES](docs/OPEN_ISSUES.md); OI-3.1–OI-3.4 marked closed (superseded by the iPhone batch and U0.10) in the [owner steps](docs/plans/pending/paddock-circuits-cup-owner-steps.md); [benchmarks README](docs/benchmarks/README.md) points at OI-3.3. Dated benchmark records that mention OI-3 are left as history.
  - Q54: the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12) queue copy is replaced by a link to PROGRESS plus its standing rules (heading kept for old anchors; last copy linked at `7313028`).
  - Q55: new **OI-10** (Windows CRLF checkout breaks a regex in `tests/unit/unity-ios-workflow.test.ts`) is a rider on U0.4; the plan's U0.4 file list now includes that test.
  - Q56: fixture budget counts bytes as committed; U0.3/U0.4 commit gzipped fixtures (about 2.6 MB left).
  - Q57: U0.7 takes row 8; U0.9 stays on the waiting list.
  - Queue: 1 iPhone batch · 2 U0.10 · 3 U1.2 (owner, then Reviewer) · 4 U0.4 · 5 U0.3 · 6 U0.6 · 7 U0.8 · 8 U0.7.
- **Checks:** docs only; relative links in the five edited files checked (0 broken). `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2 owner Mac build and install, then Reviewer evidence check; U1.2.1 (Q47 A); OI-4 (first Developer row that edits `src/`); OI-10 (U0.4).
- **Next action:** Developer (Claude Code) does **U0.4** (`claude --agent developer`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 4); the owner runs the U1.2 [Mac steps](unity/README.md#owner-gate-mac-build-and-sideloadly-install-u12) whenever convenient.

### 2026-12-13 — Claude Code (Developer) — U0.5 track contract export

- `1a088ef` claim, `0d5c127` [track contract](fixtures/reference/tracks/README.md), this release. Owner-approved plan:
  plain JSON with base64 float32 heightfields (decision 1 A), in-test schema validator (2 A), CRLF test fix left out (3 B).
- `tools/export-tracks.mjs` + `tools/track-contract.ts` write one file per circuit (`track` = registered
  `TrackDefinition`, `phoneDrawingSectors`, derived road/branch edges) and `index.json` (versions, `GATE_RULES`);
  hand-written `track.schema.json` (draft 2020-12). Manifest regenerated (`fixtures/reference/tracks`, 13 files).
  Rider Q44 A done (`.gitignore`). No `src/` change, so OI-4 stays with the next Developer row that edits `src/`.
- Findings (verified): Santa Monica has five `-0` values (written as `-0`, read back exactly); Tahoe/Yosemite points
  carry `sectionId: undefined` (omitted); several tracks share objects (`start` is `centerline[0]`, Fleet decks and
  barrier footprints), which core only uses as cache keys. Size 2.38 MB raw, 0.70 MB gzipped, above my 1.5 MB estimate
  (derived edges 0.53 MB, indentation 0.36 MB); leaves 2.6 MB of the 5 MB budget, so U0.3/U0.4 should gzip.
- `tests/unit/reference-tracks.test.ts` (40 tests): files current; exact round trip on all 10 (Object.is, heights
  byte-equal); practice samples, compiled routes and 900-tick two-car `stateHash` identical on original vs loaded
  track; schema validates all 10 and the index. Negative controls: schema (missing, wrong type, extra, bad enum),
  comparator, exporter (NaN, Infinity, Map, undefined), heights length, car-width change alters the hashes, and a
  hand-edited file fails three tests. Barrier/heightfield edits do not change the 15 s race (line stays on the road),
  so the exact round trip is the primary check.
- Checks (Windows): `pnpm typecheck`, `pnpm test` (144 files pass, 1 skipped; 1,617 pass, 19 skipped, 0 fail; the
  CRLF workflow failure did not reproduce this run), `pnpm build`. Not run: `pnpm test:legacy`, browser, duel (no
  `src/` change).
- Open: U1.2 Mac build and install (owner A), U1.2.1 (Q47 A), OI-4. No review requested beyond U0.11.
- Next: PM refreshes the Next queue (remove U0.5); then Developer takes [U0.4](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline).

### 2026-12-13 — Claude Code (Unity) — U1.2 Windows verification and Mac gate steps

- `617d3ac` claim, `0e0c3b9` `unity/.gitattributes` (`*.sh` LF) and [owner Mac/Sideloadly steps](unity/README.md#owner-gate-mac-build-and-sideloadly-install-u12), this release.
- Round-2 fixes (`7af59d3`, `197bcaf`) re-read: fixed stages and codes only on fd 3/evidence, all tool output private,
  trap before path setup, no Bash 4-only syntax (static; Bash 3.2 not executed). No regression found.
- Linux CI [run 49060285995](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49060285995) at `197bcaf`: 20/20 targeted
  (script 9, workflow 11), all unit shards green. Windows: typecheck and build pass; `pnpm test` 1576 pass, 19 skips,
  1 fail = workflow regex vs CRLF checkout (`core.autocrlf=true`); passes with an LF copy. Developer: normalize `\r\n`
  in `tests/unit/unity-ios-workflow.test.ts`.
- Unity 6000.3.30f1 on Windows, old `Library/` moved aside: packages resolved, no compiler errors, EditMode 15/15,
  PlayMode 1/1, iOS export Succeeded (0 errors/warnings, `com.albertgil.roadsterrace.u1`, iOS 26.0, arm64, no team or
  profile). No tracked or `.meta` changes. Automated only: no Mac compile, IPA or device run.
- Not run: shellcheck, actionlint (install denied), browser, duel, legacy (no web code changed).
- Open: U1.2 Mac build plus install/launch (owner A), U1.2.1 (Q47 A). No review requested.
- Next: owner runs the [Mac steps](unity/README.md#owner-gate-mac-build-and-sideloadly-install-u12) and reports evidence.

### 2026-12-13 — ChatGPT/Codex (Developer) — U1.2 output regression coverage

- `2db51f5` claim, `197bcaf` tests for `7af59d3`, this release. Added marker checks for successful SDK,
  Xcode and Unity output, blocked directory and diagnostic log setup, and failed zip output.
- Windows targeted Vitest 1 pass, 19 platform skips. Typecheck and build passed after dependency copy.
  Full local suite running at handoff. [Linux CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49060285995)
  queued behind prior run. No local browser, duel, legacy, Mac, Unity or device checks.
- Open: U1.2 owner Mac build and deferred install/launch (owner A), U1.2.1 (Q47 A). No additional review requested.
- Next: Unity verifies all 20 tests on Linux/macOS before [Mac build preflight](unity/README.md).

### 2026-12-13 — ChatGPT/Codex (Unity) — U1.2 round 2 corrections

- `a0e3dd8` claim, `7af59d3` script and README, this release. Owner accepted both [findings](docs/reviews/2026-12-13-codex-u1-2.md#round-2).
- Bootstrap trap precedes filesystem operations. Raw streams and provenance stay private. Shared reports use fixed statuses.
- Checked output paths and published script statically. Local Bash blocked. Unit, typecheck and build verification pending.
  No device, Mac, Unity, browser, duel or legacy runs. U1.2 install (owner A) and U1.2.1 (Q47 A) remain open.
- Next: Developer adds U1.2 marker and bootstrap regressions in [the script tests](tests/unit/unity-ios-build-script.test.ts).

### 2026-12-13 — ChatGPT/Codex (Reviewer) — U1.2 round 2

- Commits: `75a658a` claim, `318ef45` [round 2](docs/reviews/2026-12-13-codex-u1-2.md#round-2), this release.
- F2 and F3 freshness verified. Xcode failure tail removed. P1 tool metadata still reaches shared output and
  evidence. P2 bootstrap diagnostics precede the EXIT trap. No actual disclosure observed.
- Windows targeted Vitest 1 pass, 15 skips. Verified 16 Linux passes in GitHub logs at `aafc998`. Diff check clean.
  No local Bash, actionlint, shellcheck, Mac build or device run. Owner reports Unity 6000.3.30f1 installed.
- U1.2 Mac build and Sideloadly install/launch remain open (owner A). U1.2.1 hosted CI still pending (Q47 A).
- Next action: owner decides the two [remaining findings](docs/reviews/2026-12-13-codex-u1-2.md#round-2) after round 2.

### 2026-12-13 — Claude Code (Unity) — U1.2 review response (findings 1–3)

- Commits: `57204bf` claim, `26a278f` F1/F3 private build output and fresh stage-only evidence, `7545f39` F2
  case-sensitive ref guard, `aaa4b3a` [response](docs/reviews/2026-12-13-codex-u1-2.md#response-by-the-author-of-the-reviewed-work) and README, this release.
- All three findings accepted and fixed in `unity/Tools/build-ios-mac.sh` and `.github/workflows/unity-ios.yml`. New
  regressions are `tests/unit/unity-ios-build-script.test.ts` (stub Mac tools, secret and private-path markers) and
  `tests/unit/unity-ios-workflow.test.ts`. They fail on the pre-fix files.
- Run on Linux: `bash -n`, `pnpm typecheck`, `pnpm test` (144 files, 1,592 tests) and `pnpm build`. Not run:
  shellcheck, actionlint (unavailable), macOS, Unity, Xcode, Actions, browser, duel and legacy gates (no web code
  changed). No credentials, licence, Hub session or signing material added.
- Open: U1.2 gate still needs the owner's Mac build and Sideloadly install (deferred, owner A). U1.2.1 waits (Q47 A)
  and now also needs trust enforced outside the workflow before any credential.
- Next action: Reviewer runs a round-2 check of `26a278f` and `7545f39` (`git diff aa3fdb8 aaa4b3a`). Then
  `pnpm exec vitest run tests/unit/unity-ios-build-script.test.ts tests/unit/unity-ios-workflow.test.ts` on Linux/macOS.

### 2026-12-13 — ChatGPT/Codex (Reviewer) — U1.2 independent check

- Commits: `625a793` claim, `4c73658` [review](docs/reviews/2026-12-13-codex-u1-2.md) of `a4534b3`, `9361cfc`, `fa9a3b9`, this release.
- Checked GitHub patches and addition counts (76 files, 6,213 lines), ignore rules, trust settings and planned outputs. No credentials, licence, Hub session or signing material found in U1.2 history. Keep PackageManager.policy local.
- Open: raw Xcode failure tail before U1.2.1 activation, case-insensitive branch filter and failure evidence paths. Q47 A still separates hosted CI. Device install deferred (owner A). Actual logs and IPA unverified.
- Local environment disconnected. No pnpm, browser, duel, legacy, Unity, Mac or Actions runs by Reviewer.
- Next action: U1.2 Unity author responds to [findings 1–3](docs/reviews/2026-12-13-codex-u1-2.md#findings).

### 2026-12-13 — Claude Code (Unity) — U1.2 Unity skeleton and unsigned iOS build script

- **Commits:** `a4534b3` (claim), `9361cfc` (U1.2 work), this commit (entry, release).
- **Completed:** [`unity/`](unity/README.md) project made from the Universal 3D template with the pinned Editor 6000.3.30f1. The ADR pin recheck on 2026-12-13 found no newer 6.3 patch, so the pin is unchanged.
  - The template was pruned by the idempotent `RoadsterRace.EditorTools.ProjectSetup.Apply`.
  - Direct packages: URP 17.3.0, Input System 1.20.1, Test Framework 1.6.0, with `packages-lock.json`.
  - Settings applied: bundle ID `com.albertgil.roadsterrace.u1`, iOS 26.0, IL2CPP ARM64, .NET Standard, Metal, Linear, Input System only, portrait and both landscapes, no signing, Forward/LDR URP on every quality level, a single bootstrap scene with a safe-area label.
  - Core has `noEngineReferences`; Runtime depends on Core only.
  - `BuildIOS.Build` does the batch export. `unity/Tools/build-ios-mac.sh` does the Mac build, app checks, IPA and sanitized evidence.
  - [`.github/workflows/unity-ios.yml`](.github/workflows/unity-ios.yml) runs manually from `main` only, records the runner, then stops at activation until U1.2.1.
- **Automated evidence (Windows 11 PC, supplemental, not device evidence):** on a clean clone of `9361cfc`:
  - import with 0 compile errors;
  - EditMode 15/15 and PlayMode 1/1 (NUnit XML);
  - iOS Xcode export succeeded with 0 errors and 0 warnings; the app target is arm64 with deployment target 26.0, an empty team and no profile;
  - no content changes after import, tests and export: 5 files were rewritten with LF endings only under `core.autocrlf`, and their blobs are identical.
- **Findings:**
  - (verified) `ProjectSettings/PackageManager.policy` is ignored in `unity/.gitignore`. It is an obfuscated, Editor-generated file whose contents can't be audited for account or entitlement data. The Reviewer should confirm.
  - (verified) `PlayerSettings.GetUseDefaultGraphicsAPIs(iOS)` returns true even though Metal-only is set explicitly; the test checks the API list instead.
  - (verified) Root `.gitignore` is unchanged; `Claude outputs/` stays with U0.5.
- **Checks:** run: Unity tests and export above, `bash -n` on the script, `pnpm typecheck`, `pnpm test` (142 files, 1,576 tests), `pnpm build`. Not run:
  - `xcodebuild`, the IPA and the iPhone install: these need the owner's Mac and phone.
  - actionlint: blocked in this session; the workflow was reviewed by hand only.
  - legacy, browser and duel suites: no web code changed.
- **Unresolved:** U1.2 gate still open: the owner's Mac build plus Sideloadly install and launch on iPhone, then the Reviewer's secrets/licence check of history, logs and artifacts. U1.2.1 stays waiting. PROGRESS row 3 is unchanged (outside this claim).
- **Next action:** the owner runs `unity/Tools/build-ios-mac.sh --with-tests` on the Mac, installs `unity/Builds/ios/RoadsterRaceU1-unsigned.ipa` with Sideloadly, launches it on the iPhone 15, and keeps `unity/Builds/ios/evidence.txt` for the Reviewer turn ([commands](unity/README.md#commands)).

### 2026-12-13 — ChatGPT/Codex (Reviewer) — DOC-02 independent review

- Commits: `1448bef` claim, `2a5dd03` [review](docs/reviews/2026-12-13-codex-doc-02.md) of `a44e859`, this release.
- Verdict: **accept**. Finding IDs: none. Q53 (OI-3 and PC benchmark) and Q54 (duplicate queue) remain with the owner.
- Checks: word diff, digit-normalized comparison, historical versions, manifest and CPU constant, queue comparison, Q50–Q52, relative links and OI-3 references passed. No pnpm typecheck/test/build, browser, duel or hardware checks needed or run for this docs-only review.
- Next action: Claude Code (Unity) takes [U1.2](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility).

### 2026-12-13 — Claude Code (PM) — DOC-02: AGENTS.md current version figures

- **Commits:** `c6b0239` (claim), this commit (DOC-02, PROGRESS, entry, release).
- **Completed:** DOC-02. Against [`fixtures/reference/manifest.json`](fixtures/reference/manifest.json) (rules 22, compiler 21, computer 4; `src/core/computer.ts` `COMPUTER_VERSION = 4`), three current-version claims in `AGENTS.md` were stale and now match: line 115 "Current handling uses rules v18" → v22; line 150 "Current physics is v18 and compiler v18" → v22 / v21; line 199 "COMPUTER_VERSION (currently 2)" → 4. Diff is numbers only (word diff: `v18→v22` ×2, `v18→v21`, `2→4`). Kept as history: line 162 "(compiler v18, rules v18)" (owner **Q52 A**), lines 121, 122, 126, 135, 141, 173, 177, 179, 187, 206, 208, 214 and every venue "vN" bullet; lines 228, 231, 240 already matched. Grep used: `rules v?N`, `compiler v?N`, `physics v?N`, `COMPUTER_VERSION`, `currently N`, `current…vN`. Owner **Q50 A** (a planning check with nothing new changes no files, no claim/commit/release) and **Q51** (keep the OI-8 row) recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue). Queue now 8 rows: 1 iPhone batch · 2 U0.10 · 3 U1.2 · 4 U0.5 · 5 U0.4 · 6 U0.3 · 7 U0.6 · 8 U0.8.
- **Not done:** the approved OI-3 row deletion. Its gate (no live links to the row) failed: [`docs/benchmarks/README.md`](docs/benchmarks/README.md) line 25 still cites "pending, `OPEN_ISSUES.md` OI-3" for the PC frame-time benchmark, and [owner steps](docs/plans/pending/paddock-circuits-cup-owner-steps.md) still list OI-3.1–OI-3.4 with no queue row. Both files were outside this claim. Also stale and outside the claim: the queue copy in the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12) still shows DOC-02 as row 3.
- **Proposed (owner questions):** **Q53** OI-3 cleanup: delete the row, point the benchmarks README at OI-3.3 in the owner-steps plan, and either keep OI-3.1–OI-3.4 as owner tasks or close them as superseded by the iPhone batch. **Q54** replace the U0/U1 plan's queue copy with a link to PROGRESS (one tracker).
- **Checks:** docs only; word diff confirmed numbers-only; new relative links checked. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2.1 waits on a supported Unity Personal activation; OI-4 rider on the first Developer row that edits `src/`; Q53, Q54.
- **Next action:** Unity (Claude Code) does **U1.2** (`claude --agent unity`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 3); Q53/Q54 go to the next planning check.

### 2026-12-13 — Claude Code (PM) — Planning check; owner Q49 (ADR-0012 note)

- **Commits:** `2911572` (claim), this commit (ADR note, PROGRESS, entry, release).
- **Completed:** Planning check since `7f6244e`: no new handoff entries, reviews or OI; queue unchanged (9 rows; rows 1–2 are owner checks). Owner **Q49 A**: dated note under the gate line of [ADR-0012](docs/adr/0012-unity-ios-baseline.md) saying that under Q47 A the U1.2 gate is the Mac build, owner install and Reviewer check, and green hosted CI stays required for U1.2.1; original wording kept. Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue). This closes the "Not done" item of the previous entry.
- **Checks:** docs only; relative link checked. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2.1 waits on a supported Unity Personal activation; OI-4 rider on the first Developer row that edits `src/`.
- **Next action:** PM (Claude Code) does **DOC-02** in a new session (`claude --agent pm`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 3).

### 2026-12-13 — Claude Code (PM) — Planning check; owner Q47–Q48 (U1.2 split)

- **Commits:** `d587c7b` (claim), `b60c2f0` (plans), this commit (entry, release).
- **Completed:** Planning check since Q45–Q46: only U1.1 (Codex, `73f0e51`, accepted `e729471`); no new reviews or OI. Owner **Q47 A**: [U1.2](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) closes on the skeleton, the workflow file, an unsigned build from the owner's Mac (Q28 B fallback), owner Sideloadly install and launch, and the Reviewer secrets/licence check; green hosted CI becomes **U1.2.1** on the waiting list until a supported unattended Personal activation exists. U1.3, U1.4 and U1.6 depend on U1.2, not U1.2.1. **Q48 A**: DOC-02 runs in its own PM session. Queue order unchanged (1 iPhone batch · 2 U0.10 · 3 DOC-02 · 4 U1.2 · 5 U0.5 · 6 U0.4 · 7 U0.3 · 8 U0.6 · 9 U0.8). Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12).
- **Not done:** [ADR-0012](docs/adr/0012-unity-ios-baseline.md) still says "Require green CI plus both checks" for U1.2; under Q47 A that CI requirement applies to U1.2.1. Not edited (outside this claim); the U1.2 Unity turn should read it that way, or a later PM turn adds a one-line note.
- **Checks:** docs only; edits applied by exact-match script, links reuse existing anchors. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; U1.2.1 waits on a supported Unity Personal activation; OI-8 decided (Q11); OI-4 rider on the first Developer row that edits `src/`.
- **Next action:** PM (Claude Code) does **DOC-02** in a new session (`claude --agent pm`, [Next queue](docs/plans/PROGRESS.md#next-queue) row 3).

### 2026-12-12 — Codex (PM) — U1.1 accepted, Q45 A applied

- Commits: `43b961e` claim, `e729471` acceptance and queue, this entry releases. Owner approved [ADR-0012](docs/adr/0012-unity-ios-baseline.md) and [Unity role](docs/roles/unity.md) from `73f0e51`, confirmed Q30 eligibility and Q28 fallback Mac access.
- U1.2 (Unity, Claude Code) follows DOC-02 before U0.5. Hosted Personal activation remains blocked, Mac toolchain untested. Local build cannot waive CI, owner install/launch or Reviewer checks. No new OI.
- Verified six published docs and queue order. Reused U1.1 typecheck, 1,576 tests and build on unchanged application. Pages and Capacitor CI passed on `73f0e51`. No rerun, legacy, browser, duel, Unity or hardware checks for status-only changes.
- Next: **DOC-02** (PM), [Next queue](docs/plans/PROGRESS.md#next-queue). Compare current version figures in AGENTS.md with fixtures/reference/manifest.json, numbers only, preserve history and present diff for owner review.

### 2026-12-12 — Codex (PM) — U1.1 proposed, owner acceptance pending

- Commits: `ca4a0b0` claim, `73f0e51` [ADR-0012](docs/adr/0012-unity-ios-baseline.md), [Unity role](docs/roles/unity.md), roster and [Claude launcher](.claude/agents/unity.md). This entry releases the turn. U1.1 scope only.
- Owner gate: accept ADR and role together. Q30 eligibility requires private confirmation. Q28/Q45 hosted activation blocked pending supported Personal activation/return on fresh VMs. Hub required, no transferable secret established. Confirm fallback Mac availability. Local success cannot waive green CI, iPhone launch or Reviewer hygiene check. No new OI.
- Checks: pinned pnpm typecheck, test 1,576/1,576 and build passed locally at `78156d8` (same app/tests). Checked relative links, launcher fields and five published files. Capacitor iOS CI passed, Pages in progress at last check. No legacy/browser/duel runs (docs and agent only), Claude launch, Unity build or hardware checks. Local Git could not fetch here, fast-forward via GitHub against exact heads.
- Next: **DOC-02** (PM), [Next queue](docs/plans/PROGRESS.md#next-queue), current version numbers only against `fixtures/reference/manifest.json`. Q45 A places U1.2 (Unity, Claude Code) immediately after DOC-02 once U1.1 is accepted, before U0.5.

### 2026-12-12 — Claude Code (PM) — Planning check; owner Q45–Q46

- **Commits:** `8a3b634` (claim), this commit (records the answers and releases the turn).
- **Completed:** Planning check: no handoff entries or reviews since `c13422e`. Owner **Q45 A**: [U1.2](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) (Unity, Claude Code) goes in directly after DOC-02 once the owner accepts U1.1; the owner adds the Unity Personal licence as GitHub secrets before its CI runs; U0.7 joins U0.9 on the waiting list. **Q46 B**: U0.10 web performance baseline leaves the [iPhone batch](docs/plans/pending/paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10) and is its own owner row (row 2). Next queue: 1 iPhone batch · 2 U0.10 · 3 U1.1 · 4 DOC-02 · 5 U0.5 · 6 U0.4 · 7 U0.3 · 8 U0.6 · 9 U0.8. Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12).
- **Not done:** the Unity plan's decision log was not claimed this turn; Q45–Q46 are recorded in PROGRESS and the U0/U1 plan only.
- **Checks:** docs only; relative links in edited files resolve. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; U0.10; OI-8 decided (Q11); OI-4 scheduled as a rider.
- **Next action:** PM (Claude Code) writes U1.1, ADR-0012 and the Unity role files (`claude --agent pm`, [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility)).

### 2026-12-12 — Claude Code (PM) — Planning check; owner Q42–Q44

- **Commits:** `954a176` (claim), this commit (records the answers and releases the turn).
- **Completed:** Planning check: no handoff entries or reviews since the last refresh (`7585253`); queue order unchanged. Owner **Q42 A**: OI-4 is a rider on the first Developer row that edits `src/` (comment only; stays deferred if it would change a server contract or version). **Q43 A**: Q23 and Q24 are retired IDs that were never used; they are no longer carried as unresolved. **Q44 A**: U0.5 also adds `Claude outputs/` (the local bundle folder) to `.gitignore`. Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue), the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12) and [OPEN_ISSUES](docs/OPEN_ISSUES.md).
- **Assumed:** Developer owns `.gitignore` (repository/app build config); `docs/roles/README.md` does not name it.
- **Checks:** docs only; relative links in edited files resolve. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch and U0.10; OI-8 decided (Q11); OI-4 scheduled as a rider.
- **Next action:** PM (Claude Code) writes U1.1, ADR-0012 and the Unity role files (`claude --agent pm`, [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility)).

### 2026-12-12 — Claude Code (PM) — Queue refresh after U0.2 (Q39–Q41)

- **Commits:** `dce97d2` (claim), `cfc13d0` (queue, plans, batch checklist), this release.
- **Completed:** Queue review: only new entry since the last PM session is U0.2 (`0dbbc54`); no new reviews. U0.2 closed. Owner **Q39 A**: new **DOC-02**, a PM turn correcting only the stale current-version figures in `AGENTS.md` (rules 22, compiler 21 per the manifest; dated history kept). **Q40 A**: U0.10 web baseline (iPhone 15 and iPad Air) added to the [iPhone batch](docs/plans/pending/paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10). **Q41 A**: U0.6 asset inventory queued for Graphics (ChatGPT/Codex). U0.3 added (needed by U1.4). Fixture rows (U0.3, U0.4, U0.5, U0.7) must regenerate the manifest. Next queue: 1 iPhone batch + U0.10 · 2 U1.1 · 3 DOC-02 · 4 U0.5 · 5 U0.4 · 6 U0.3 · 7 U0.6 · 8 U0.8 · 9 U0.7; U0.9 waits. Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue), the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12) and the Unity plan's [decision log](docs/plans/pending/native-unity-migration.md#decision-log). Also fixed the batch checklist's stale "row 3" pointer.
- **Checks:** docs only; relative links in all edited files resolve (script, 0 missing). `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch and U0.10; Q23/Q24 have no recorded content and stay unpublished; OI-8 decided (Q11); OI-4 deferred.
- **Next action:** PM (Claude Code) writes U1.1, ADR-0012 and the Unity role files (`claude --agent pm`, [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility)).

### 2026-12-12 — Claude Code (Developer) — U0.2 reference manifest

- **Commits:** `7fa2dee` (claim), `0dbbc54` (manifest tool, fixture, test), this release (plan and PROGRESS status, handoff).
- **Completed:** [U0.2](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline). [`fixtures/reference/manifest.json`](fixtures/reference/manifest.json) records rules 22, compiler 21, CPU 4, contact 2, checkpoint 1; 10 circuits with versions and 9 URL aliases; duel protocol 12, cup 1, native net `v` 1 / `stateHash` 1; series 2, tournament 1, lap record 1, progression 1, challenges 1, preferences 1, cup 1; 14 localStorage keys, 1 sessionStorage key and IndexedDB `roadster-race-laps` v1, each tagged preferences/progress/records/online identity/device; one SHA-256 per fixture set (`fixtures/net/*`, later `fixtures/reference/*`), text hashed with LF. Regenerate with `node tools/reference-manifest.mjs` (no `package.json` script, owner choice); it refuses to write while a storage key is unlisted.
- **Test:** [`tests/unit/reference-manifest.test.ts`](tests/unit/reference-manifest.test.ts) (9 tests) fails, naming the field, when code and manifest disagree, and when a `roadster…` literal appears in a storage file without an entry. Live negative controls: `RULES.version` 23 → `versions.rules: manifest 22, code 23`; an unlisted `'roadster-probe-v1'` in `stale-build.ts` → reported; both reverted.
- **Notes for later rows:** inline save versions and keys (for example in `src/main.ts`, `duels/seat.ts`) are checked against source text, so moving them means updating `tools/reference-manifest.ts`. New fixture sets under `fixtures/reference/` (U0.3–U0.5, U0.7) join the manifest automatically; their rows must regenerate it.
- **Checks run:** `pnpm typecheck`; `pnpm test` 1,576/1,576 (142 files); `pnpm build`. **Not run:** `pnpm test:legacy` and browser suites (no `src/` change).
- **Not done:** removing U0.2 from the PROGRESS Next queue table is left to the PM.
- **Unresolved:** iPhone batch; Q23/Q24 unpublished; OI-8 decided (Q11); OI-4 deferred.
- **Next action:** PM (Claude Code) takes U1.1 ADR-0012 (`claude --agent pm`, [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility)); the owner asked for U0.5, U0.4 and U0.7 next, each in its own Developer session (`claude --agent developer`).

### 2026-12-12 — Claude Code (PM) — NET-01 archived; queue refresh (Q36–Q38)

- **Commits:** `b833b30` (claim), `9fa58be` (archive, links, queue), this release.
- **Completed:** Queue review: only new entry since the last PM session is NET-01.2.5 (`9d67324`); no new reviews. Owner **Q36 A**: no further Codex check of NET-01.2.5 (Q26 stands). **Q37 A**: [NET-01 plan](docs/plans/archive/net-01-contracts.md) moved to `archive/`; its links fixed in ADR-0011, `NET_PROTOCOL_V1.md`, the NET-01.2 review, both Unity plans, PROGRESS and the older entries in this file (links only). **Q38 A**: U0.7 save schema reference added. Next queue: 1 iPhone batch · 2 U0.2 · 3 U1.1 · 4 U0.5 · 5 U0.4 · 6 U0.8 · 7 U0.7. Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue), the [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12) and the Unity plan's [decision log](docs/plans/pending/native-unity-migration.md#decision-log).
- **Flag (not PM-owned):** several `AGENTS.md` product lines still say rules/compiler 18 (code: rules 22, compiler 21). U0.10 (owner web performance baseline) has no dependency and can run alongside the iPhone batch.
- **Checks:** docs only; relative links in all edited files resolve (script, 0 missing). `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; Q23/Q24 have no recorded content and stay unpublished; OI-8 decided (Q11); OI-4 deferred.
- **Next action:** Developer (Claude Code) does U0.2 reference manifest (`claude --agent developer`, [U0/U1 plan](docs/plans/pending/unity-u0-u1-delivery.md#u0-tasks--reference-baseline)).

### 2026-12-12 — Claude Code (Netcode) — NET-01.2.5 finish-boundary and ability fixes

- **Commits:** `fe7e1e4` (claim), `9d67324` (fix, fixtures, tests, spec, review response), this release (plan row, OI-9 closed, handoff).
- **Completed:** Both [NET-01.2.4 check](docs/reviews/2026-12-12-codex-net-01-2-4.md#response-by-the-author-of-the-reviewed-work) findings Accepted (owner Q26). P1: a settled replay that cannot advance (all cars finished before the boundary) returns no settled state, so the client counts a full resync and adopts. [Section 7](docs/NET_PROTOCOL_V1.md#7-checksums-checkpoints-and-resync) "Settled state unavailable"; traces 24 (scheduled checkpoint) and 25 (resync reply), whose `finish-stall` control throws instead of hanging. P2: the consistency check compares tick and ability ([7.1](docs/NET_PROTOCOL_V1.md#71-adopting-a-checkpoint) check 5); trace 26 (live relabelled checkpoint, rejected) and its `ability-compare` control (adopted, client differs on 121 ticks), plus Codex's probe as a unit test. OI-9 row deleted per the `OPEN_ISSUES.md` rule.
- **Unchanged:** message fields, `stateHash` 1, the 1 cm rule, Q-NET-4, Q-NET-7, ADR-0011, the corpus. Reference model and spec only: no `server/`, `src/duels/` or `src/online/` change, so no Render redeploy.
- **Checks run:** `pnpm typecheck`; focused net suites 167/167 (all 46 corpus races bit-exact); `pnpm test` 1,567/1,567 (141 files); `pnpm build`; `pnpm test:legacy` 30/30. **Not run:** Private Duels browser suites and `pnpm duel:build` (no room code touched); physical Safari, C#/device parity and NET-03.4 remain pending.
- **Not done:** PROGRESS Next queue row 2 still lists NET-01.2.5 and links OI-9 (PM-owned); the PM archives the NET-01 plan. Q23/Q24 remain unpublished.
- **Unresolved:** iPhone batch; OI-8 decided (Q11); OI-4 deferred.
- **Next action:** PM (Claude Code) archives the [NET-01 plan](docs/plans/archive/net-01-contracts.md) and removes NET-01.2.5 from the [Next queue](docs/plans/PROGRESS.md#next-queue), then Developer takes U0.2 (`claude --agent developer`).

### 2026-12-12 — Claude Code (PM) — U0.1 U0/U1 delivery plan approved

- **Commits:** `141724a` (claim), `e298094` (plan draft), `bf5e4c6` (owner answers, queue), this release.
- **Completed:** Queue review found nothing to close (no entries or reviews since the last PM entry). Owner **Q27 A**: U0.1 written in the same session. [U0/U1 delivery plan](docs/plans/pending/unity-u0-u1-delivery.md) approved with **Q28–Q35 all A**: GitHub-hosted macOS builds, Apple Developer Program at U5, Unity 6 LTS Personal, reference devices iPhone 15 and iPad Air on iOS 26 (floor at U5), project in `unity/`, Unity role written by the PM in U1.1, web saves documented only, ORG/Valor deferred. Tasks U0.2–U0.12 and U1.1–U1.9 have roles, files and exit gates. Next queue: 1 iPhone batch · 2 NET-01.2.5 · 3 U0.2 · 4 U1.1 · 5 U0.5 · 6 U0.4 · 7 U0.8. Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue) and the Unity plan's [decision log](docs/plans/pending/native-unity-migration.md#decision-log).
- **Findings (verified by inventory):** current versions are rules 22, compiler 21, COMPUTER_VERSION 4, ten circuits; several `AGENTS.md` product lines still say rules/compiler 18 (not PM-owned; flag only). No git tags exist yet; `ref-u0` is created by the owner at U0.12.
- **Not done:** `game-mode-consolidation.md` UX-08.1 not yet marked as absorbed by U0.8 (outside this claim; do it with U0.8). Q23/Q24 remain unpublished.
- **Checks:** docs only; relative links and anchors in the three edited plans checked by script (0 problems). `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** OI-9 (NET-01.2.5); iPhone batch; OI-8 decided (Q11); OI-4 deferred.
- **Next action:** Netcode (Claude Code) does NET-01.2.5 (`claude --agent netcode`, [NET-01 plan](docs/plans/archive/net-01-contracts.md#tasks)).

### 2026-12-12 — Claude Code (PM) — NET-01.2.4 recorded; Q26 queues NET-01.2.5

- **Commits:** `af79174` (claim), `a8ea2d2` (plans), this release.
- **Completed:** Recorded Codex's [NET-01.2.4 check](docs/reviews/2026-12-12-codex-net-01-2-4.md) (`6f2de49`): R2.1–R2.5 pass; new P1 (checkpoint replay hangs after an early client finish) and P2 (ability missing from the consistency check). Owner **Q26**: one targeted Netcode fix, **NET-01.2.5**, after U0.1, no Codex recheck. Next queue: 1 iPhone batch · 2 **U0.1** · 3 **NET-01.2.5**. P1 tracked as [OI-9](docs/OPEN_ISSUES.md). Updated [PROGRESS](docs/plans/PROGRESS.md#next-queue), the [NET-01 plan](docs/plans/archive/net-01-contracts.md#tasks) and the Unity plan's [decision log](docs/plans/pending/native-unity-migration.md#decision-log).
- **Not done:** NET-01 plan stays in `pending/` until NET-01.2.5 (then the PM archives it). Q23 and Q24 remain unpublished.
- **Checks:** docs only; new relative links in the four edited files checked by script (0 missing). `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** OI-9 (NET-01.2.5); iPhone batch; OI-8 decided (Q11); OI-4 deferred.
- **Next action:** PM (Claude Code) writes the U0/U1 delivery plan, item U0.1 (`claude --agent pm`, [Unity plan](docs/plans/pending/native-unity-migration.md#migration-packages-and-gates)).

### 2026-12-12 — Codex (Reviewer) — NET-01.2.4 independent check

- **Commits** `344567c` (claim), `6f2de49` ([review](docs/reviews/2026-12-12-codex-net-01-2-4.md)), this release.
- **Verdict** Changes requested. The R2.1–R2.5 probes and regression controls pass. A new P1 shows that a verified checkpoint can hang reconciliation after the client finishes early. A P2 covers a checkpoint changing a previously relayed ability. Q25 B keeps NET-01.2 settled and U0.1 and NET-02 unblocked. ADR-0011, Q-NET-4, Q-NET-7, the 1 cm rule, `stateHash` 1 and the corpus are unchanged.
- **Checks** `pnpm typecheck`, `pnpm test` (1,563/1,563), `pnpm build`, `pnpm test:legacy` (30/30), focused suite (163/163), all 46 corpus replays and independent probes. Latest implementation release `b6d7009` had a green unsigned iOS workflow and Pages #354 was in progress when checked. No local browser, Private Duels or duel build rerun. Physical Safari, C#/device parity and NET-03.4 remain pending.
- **Unresolved** [Owner question on the new P1](docs/reviews/2026-12-12-codex-net-01-2-4.md#findings). Existing iPhone batch remains pending (Q11, OI-8); OI-4 remains deferred.
- **Next action** PM (Claude Code) writes U0.1, the [U0/U1 delivery plan](docs/plans/pending/native-unity-migration.md#migration-packages-and-gates), as queued.

### 2026-12-12 — Claude Code (PM) — NET-01.2 settled (Q25 B); U0.1 next

- **Commits:** `19b6661` (claim), `fe3f3d7` (plans), this release.
- **Completed:** Owner settled NET-01.2 as corrected by NET-01.2.3 (**Q25 B**). Next queue: 1 iPhone batch · 2 **U0.1** (PM, U0/U1 delivery plan) · 3 **NET-01.2.4** (Codex, non-blocking check of NET-01.2.3 against R2.1–R2.5; a new P1 returns to the owner, no automatic fix round). Recorded in [PROGRESS](docs/plans/PROGRESS.md#next-queue), the [NET-01 plan](docs/plans/archive/net-01-contracts.md#tasks) and the Unity plan's [decision log](docs/plans/pending/native-unity-migration.md#decision-log).
- **Not done:** NET-01 plan not archived: NET-01.2.4 is still open, and moving it would break links in ADR-0011, `NET_PROTOCOL_V1.md`, the review and this file (not PM-owned). Archive after NET-01.2.4. Q23, Q24 and B35.5 remain unpublished; Q25 was used to avoid any reuse.
- **Checks:** docs only; relative links and anchors in the three edited plans checked by script (0 problems). `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; [OI-8](docs/OPEN_ISSUES.md) decided (Q11); OI-4 deferred.
- **Next action:** PM (Claude Code) writes the U0/U1 delivery plan, item U0.1 (`claude --agent pm`, [Unity plan](docs/plans/pending/native-unity-migration.md#migration-packages-and-gates)).

### 2026-12-12 — Claude Code (Netcode) — NET-01.2.3 round-2 corrections (owner disposition)

- **Commits:** `ed564b7` claim; `4be6a4b` reference model; `a809361` regression traces 09–23; `b577e81` checkpoint verification fixtures; `c78f1d1` [`NET_PROTOCOL_V1.md`](docs/NET_PROTOCOL_V1.md); `527ae67` [round-2 response](docs/reviews/2026-12-12-codex-net-01-2.md#response-round-2-by-the-author) and the NET-01.2.3 plan row; this release.
- **Completed:** R2.1, R2.2, R2.3, R2.5 Accepted; R2.4 Adapted (hold when ahead instead of half speed; re-estimate after a late retime). Settled checkpoint reconciliation with an authoritative floor and `checkpoint.reason`; per-connection order and fencing at the join boundary; explicit bootstrap state, no press before a verified bootstrap and three fresh pongs; server boundary order and seat-then-ability application everywhere; client lead and render-independent pacing from its own pongs; `marginTicks < earlyTicks`; checkpoints verified in scratch state before adoption. Every probe from the review is a trace with a negative control that reproduces the reviewed failure.
- **Not changed:** Q-NET-4, Q-NET-7, ADR-0011, the 1 cm full-resync rule, `stateHash` 1, the corpus, live web protocol 12, `src/`, `server/`, Render.
- **Checks:** `pnpm typecheck` pass; net tests (3 files, 163 tests) pass; `pnpm test` 141 files / 1,563 tests pass; `pnpm build` pass; `pnpm test:legacy` 30/30 match HEAD; all 46 corpus races bit-exact. Not run: browser and duel suites, `pnpm duel:build` (no room or client code changed); C#/device parity and the NET-03.4 loss/jitter bake-off.
- **Notes:** the round-2 review commit is `523837f` (written `0523837` in the entry below). PROGRESS Next-queue row 2 still names NET-01.2.1/NET-01.2.2; the PM updates it after the owner's disposition.
- **Next action:** Owner — final disposition of NET-01.2 on the [round-2 response](docs/reviews/2026-12-12-codex-net-01-2.md#response-round-2-by-the-author) (settle it, or request another review). No third review was started.

### 2026-12-12 — Codex (Reviewer) — NET-01.2.2 round 2

- **Commits:** `e147161` claim, `0523837` [review and probes](docs/reviews/2026-12-12-codex-net-01-2.md#round-2) of `f27cd81` at `66575e6`, this release.
- **Verdict:** Changes requested (2 P1, 3 P2). Unsettled input can inflate full resyncs. Rejoin can admit stale input and reuse sequences. Corpus and stateHash 1 unchanged. No new OI or Q-NET-4/Q-NET-7 conflict.
- **Checks:** pnpm 11.25.0 typecheck, focused 123, full 1,523, build and legacy 30/30 passed. Independent failures reproduced. Browser/duel suites, duel build, hardware, port and network qualification not run (review only).
- **Next action:** NET-01.2.2 — Owner decides disposition of [R2.1–R2.5](docs/reviews/2026-12-12-codex-net-01-2.md#round-2) at the two-round limit.

### 2026-12-12 — Claude Code (Netcode) — NET-01.2.1 review round 2

- **Commits:** `aead9c2` (claim), `f27cd81` (answers and fixes), this release.
- **Completed:** All seven findings of the [NET-01.2 review](docs/reviews/2026-12-12-codex-net-01-2.md#response-by-the-author-of-the-reviewed-work) are answered: 1 and 5 Adapted, 2, 3, 4, 6 and 7 Accepted. [`NET_PROTOCOL_V1.md`](docs/NET_PROTOCOL_V1.md) gains:
  - tick numbering (§1.1);
  - ping/pong client clock and lead, with timing in `start.timing` as unqualified draft values (§6.1);
  - the press lifecycle and `not-racing` (§6.2);
  - settled-checksum comparison and the drift policy (§7);
  - the reconnect bootstrap (§7.2).

  New reference server and client: `tools/duel-audit/net-trace.ts`, with 8 traces in `fixtures/net/protocol/traces/` and controls showing each rule is needed. A legal Launchsite Hop lane is covered: a press retimed past the takeoff window misses the lane on every device. The checkpoint fixture is now a real corpus snapshot, validated and restored bit-exactly. The corpus and `stateHash` 1 are unchanged (no re-record).
- **Owner decision:** full resync = an exact-field difference or a position difference over 1 cm; smaller differences are numeric corrections (Q-NET-4/Q-NET-7 interpretation, confirmed 2026-12-12).
- **Deviations from the approved plan:** no `acks` on `checksum` (deferral is sufficient; the cursor is in `checkpoint`/`welcome`); `surface` and `drifting` are not exact fields (they flip on sub-cm drift).
- **Not changed:** live web protocol 12, `server/`, `src/` and Render; no redeploy.
- **Checks:** `pnpm typecheck` pass; net tests (3 files, 123 tests) pass; `pnpm test` 141 files / 1,523 tests pass; `pnpm build` pass; `pnpm test:legacy` 30/30 match HEAD. Not run: duel browser suites and `pnpm duel:build` (no room/client code changed); loss/jitter bake-off, C#/device parity and physical devices (NET-02/NET-03.4).
- **Next action:** NET-01.2.2, Codex re-review of `f27cd81` against the response section ([plan](docs/plans/archive/net-01-contracts.md#tasks)). The PM updates the Next queue row after the re-review.

### 2026-12-12 — Claude Code (PM) — Queue refresh after the NET-01.2 review

- **Commits:** `a8a319e` (claim), `b77761a` (queue refresh), this release.
- **Completed:** NET-01.2 round 2 is queued as **NET-01.2.1** (Netcode answers findings 1–7 of [review](docs/reviews/2026-12-12-codex-net-01-2.md) `009d1b6` and fixes the accepted ones) and **NET-01.2.2** (Codex re-review), with roles, files and exit gates in the [NET-01 plan](docs/plans/archive/net-01-contracts.md#tasks). Next queue row 2 and the Active plans row no longer say the review is pending. Queue order unchanged: iPhone batch · NET-01.2.1/NET-01.2.2 · U0.1.
- **Not done:** B35.5, Q23 and Q24, named in the claim, have no source in the repo, the review or the handoff. No ID or question was written; those numbers stay unpublished until the owner supplies their content.
- **Checks:** docs only, two plan files and this file. Relative links and anchors in them checked by script. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** content of B35.5, Q23 and Q24; iPhone batch; [OI-8](docs/OPEN_ISSUES.md); Q10/Q11 in force.
- **Next action:** Netcode (Claude Code) claims and answers NET-01.2 findings 1-7 (`claude --agent netcode`, item NET-01.2.1, [response section](docs/reviews/2026-12-12-codex-net-01-2.md#response-by-the-author-of-the-reviewed-work)).

### 2026-12-12 - ChatGPT/Codex (Reviewer) - NET-01 review handoff encoding

- **Commits:** `b26c638` (published correction claim), this release.
- **Completed and checks:** corrected punctuation damaged by PowerShell's stdin encoding in the preceding handoff; review `009d1b6` is unchanged. Diff checked; reused the preceding passing typecheck, 1,491 tests, build, 91 focused tests and 30 legacy fixtures. No source changes or fresh browser/device run.
- **Unresolved:** author responses to findings 1-7; iPhone batch, [OI-8](docs/OPEN_ISSUES.md), Q10/Q11.
- **Next action:** Netcode responds to findings 1-7 in the [review](docs/reviews/2026-12-12-codex-net-01-2.md#response-by-the-author-of-the-reviewed-work).

### 2026-12-12 — ChatGPT/Codex (Reviewer) — NET-01.2 and NET-01.3 review

- **Commits:** `19a44d4` (published claim), `009d1b6` ([review](docs/reviews/2026-12-12-codex-net-01-2.md)), `985333f` (release).
- **Verdict:** NET-01.2 changes requested: four P1 and three P2 findings covering clock/press retiming, speculative checksums, rejected-input reconciliation, reconnect input state, float tolerance, tick boundaries and the placeholder checkpoint fixture. NET-01.3's TypeScript replay and section-8 encoding verified; native timing/feel remains unqualified. Source, tests, fixtures, plans and assets unchanged.
- **Checks:** pnpm 11.25.0 typecheck, build, 1,491 unit tests (140 files), 91 focused protocol/corpus tests and 30/30 legacy fixtures against HEAD passed. Independent BigInt FNV matched 128 byte vectors; independent tagged encoding matched 138 stored hashes. All 46 tick-300 checkpoints restored and replayed through tick 330 without divergence. The review contains a reproduced Hop/checksum/tick-boundary probe.
- **Not run:** fresh browser/duel suites, duel server build, network-loss bake-off, C#/IL2CPP/device parity or performance benchmarks. No Render deployment. Physical iPhone/iPad and Safari verification remain pending.
- **Unresolved:** author responses to findings 1–7; the iPhone batch; [OI-8](docs/OPEN_ISSUES.md); Q10/Q11 remain in force. The review identifies the Q-NET-4/Q-NET-7 policy interaction without changing either owner decision.
- **Next action:** Netcode evaluates and responds to findings 1–7 in the [review response section](docs/reviews/2026-12-12-codex-net-01-2.md#response-by-the-author-of-the-reviewed-work), starting with press timing and speculative-checksum handling.

### 2026-12-12 — Claude Code (Netcode) — SYNC-01.1d, NET-01.2, NET-01.3

- **Commits:** `4e13fb8` (claim), `357b1ab` SYNC-01.1d, `371d296` NET-01.2, `de35f86` NET-01.3, this release.
- **Owner waiver:** the owner allowed three queue items in one turn (one commit each), and status-only edits outside Netcode files (`tests/unit/own-car-parity.test.ts`, the benchmark record, plan/PROGRESS rows).
- **SYNC-01.1d done:** the parity test is held to the accepted values (gate bend p95 ≤ 0.048 m, at most one aligned reversal on the line and in the world), and the [record](docs/benchmarks/2026-12-10-sync-01-1bc-fallback-lead.md) is marked accepted (Q16 A). The harness rounds to 3 decimals, so the bound applies to the rounded 0.048.
- **NET-01.2 implemented, review pending:** [`NET_PROTOCOL_V1.md`](docs/NET_PROTOCOL_V1.md) defines the `rr-native` namespace, the version gate (protocol, rules, compiler, contact, track, stateHash), the messages, and press timing: 0-tick input delay, a 60-tick late window, a 6-tick early cap, effective tick `max(stamped, server)`, and no reordering. Also checksums every 30 ticks and checkpoints every 300. The timing values are my proposals for Codex to challenge. `fixtures/net/protocol/` holds 16 valid and 9 invalid messages plus 16 press cases; `tests/unit/net-protocol.test.ts` (43 tests) carries a reference judge. v1 leaves out rematch votes, lobby circuit changes, Grand Prix and Radio. Live protocol 12 is unchanged.
- **NET-01.3 done:** [`tools/duel-audit/net-corpus.ts`](tools/duel-audit/net-corpus.ts) (library) and `record-net-corpus.mjs` (CLI) record 46 races to `fixtures/net/corpus/`: 3.48 MB with 405 contacts, 111 recoveries, 25 hazard crashes and 686 Hops. The hash is FNV-1a 64 over tagged float64 bits, specified in [section 8](docs/NET_PROTOCOL_V1.md#8-state-hash-and-snapshot-statehash-1). `tests/unit/net-corpus.test.ts` replays all of them bit-exactly in about 45 s, which lengthens `pnpm test` by that much. A negative check catches a press moved by one tick, a sample moved by 1e-9 m and an altered stored hash. 46 races rather than the planned 45: the barrier-cut line is its own race. `src/core` is unchanged.
- **Checks:** `pnpm typecheck`, `pnpm test` (140 files, 1491 tests), `pnpm build` and `pnpm test:legacy` (30 fixtures match HEAD) all pass on the final tree. `pnpm test` ran in full after SYNC-01.1d (1400 tests) and on the final tree. The NET-01.2 commit was checked with typecheck and its own test, and is covered by the final full run. Duel browser suites and `pnpm duel:build` were not run: no `server/`, `src/duels` or `src/online` changes. **No Render redeploy:** the server bundle is unchanged.
- **Unresolved:** the iPhone batch; [OI-8](docs/OPEN_ISSUES.md); Q10/Q11 remain in force. Re-record the corpus after any rules, compiler, contact, checkpoint or track version change (the command is in `record-net-corpus.mjs`).
- **Next action:** Codex (Reviewer) reviews NET-01.2 (and optionally NET-01.3) in `docs/reviews/` ([Next queue](docs/plans/PROGRESS.md#next-queue) row 2).

### 2026-12-12 — Claude Code (PM) — Q21a web defect fixes; Q22 U0/U1 planning queued

- **Commits.** `285cedf` (claim), this release. A stale local claim `c6363bf` (made on `af93431` before ChatGPT’s `4bd54b1` landed) was never pushed; the owner kept it on branch `stale-pm-claim-c6363bf` and reset `main`.
- **Owner decisions:** Q21a A, a failed physical check on existing graphics or UX/UI gets a defect or regression fix in the web client, never a redesign (replaces the “recorded for Unity, no web fix” wording from `c3e4e39`; the rest of the Unity-only decision stands). Q22 A, the PM plans U0/U1.
- **Queue (5 rows):** iPhone batch · SYNC-01.1d · NET-01.2 · NET-01.3 · **U0.1** [U0/U1 delivery plan](docs/plans/pending/native-unity-migration.md#migration-packages-and-gates) (PM). Decision log updated in the [Unity plan](docs/plans/pending/native-unity-migration.md#decision-log).
- **Checks:** docs only; two plan files and this file. `pnpm typecheck/test/build` not run (no code changed).
- **Unresolved:** iPhone batch; [OI-8](docs/OPEN_ISSUES.md), Q10/Q11 in force.
- **Next action:** Claude Code as Netcode takes [SYNC-01.1d](docs/plans/PROGRESS.md#next-queue) (`claude --agent netcode`, item SYNC-01.1d).

### 2026-12-12 — ChatGPT (PM) — Owner decision: Unity-only graphics and UX/UI

- **Commits:** `6e9f694` (claim), `c3e4e39` (plan updates), this release.
- **Decision:** Supersede Q18 A. Defer all new graphics and UX/UI improvements until after U6 native cutover; implement in Unity only. Existing presentation migrates for parity. GFX-01 and UX-14.1–14.4 retain their IDs and historical requirements; native scope and gates need approval before work. Record device findings without starting web redesigns. Escalate critical parity or maintenance blockers to the owner.
- **Checks:** Verified the four changed files are canonical planning documents and their published statuses agree. No code, tests, CI or assets changed; typecheck/test/build and browser suites not rerun. Physical-device checks remain pending.
- **Unresolved:** iPhone batch, OI-8, and native migration gates. Q16 and Q20 unchanged.
- **Next action:** Claude Code as Netcode specialist takes [SYNC-01.1d](docs/plans/PROGRESS.md#next-queue), then NET-01.2 and NET-01.3 in separate turns.

### 2026-12-12 — Claude Code (PM) — NET-01.1 ADR-0011

- **Start line:** [NET-01 plan](docs/plans/archive/net-01-contracts.md#tasks), item NET-01.1.
- **Commits.** Owner commits the claim and this release (files written from a cloud session; no git access here).
- **Completed:** [ADR-0011](docs/adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) accepted: inputs-plus-checkpoints target, candidates A/B/C, Q-NET-7 thresholds (every row must pass; Feel is the owner's call), Q-NET-4 float rule, no cross-play. ADR index, NET-01 plan and Next queue updated (NET-01.1 closed, rows renumbered).
- **Owner decisions:** Q-NET-9 yes (A wins if A and B both pass, unless the owner prefers B on feel); Q-NET-10 yes (ADR-0011 supersedes no ADR; the NET-03.4 ADR supersedes 0001/0002 for Unity only). Also accepted: if C is measured and fails, work returns to the owner with numbers; .NET version pinned at NET-02.1; corpus re-recorded after any rules/compiler/track version change.
- **Checks:** docs only; relative links in the touched files checked by script. `pnpm typecheck/test/build` not run (no code changed).
- **Next action:** next agent item is GFX-01 (Graphics) per the [Next queue](docs/plans/PROGRESS.md#next-queue); NET-01.2 (Netcode) follows SYNC-01.1d.

### 2026-12-12 — Claude Code (PM) — Queue refresh: NET-01 plan, GFX-01, UX-14

- **Start line:** [Next queue](docs/plans/PROGRESS.md#next-queue); [NET-01 plan](docs/plans/archive/net-01-contracts.md).
- **Commits.** `d0b23ac` (claim), this release (plans, archive moves and release in one commit).
- **Owner decisions:** NET-01.1–01.3 plan approved; Q-NET-6 A, Q-NET-7 bake-off thresholds, Q-NET-8 A (corpus ≤ 5 MB); Q16 A (SYNC-01.1b/c accepted at 0.048 m / one reversal); Q17 `GFX-` prefix; Q18 A (web-only GFX/UX work records reusable art and layout choices for Unity U3); Q19 all four screens, one per turn (UX-14.1–14.4); Q20 preferred agent per role (Claude Code: PM, netcode, backend, C#; ChatGPT/Codex: graphics, UX/UI; each reviews the other).
- **Queue (7 rows):** iPhone batch · NET-01.1 ADR (PM) · GFX-01 [Newport visual pass](docs/plans/pending/newport-visual-pass.md) · UX-14.1 Home · SYNC-01.1d close-out · NET-01.2 wire contract · NET-01.3 corpus.
- **Tidy:** archived `agents-md-slimming.md` (DOC-01) and `b33-4-contact-pack-phase.md`, fixing their links; compressed the closed-item paragraphs; moved entries from 2026-12-09 and earlier to the [December archive](docs/handoff-archive/2026-12.md) with links rebased; fixed the AGENTS.md anchor in the Turn note.
- **Checks:** docs only. Relative links and anchors in every touched file checked by script; two broken links remain in older archive entries (`server/duel-room.ts`, `#cup-03-speed-cup-name`), pre-existing and untouched. No test reads these files; `pnpm typecheck/test/build` not run (no code or generated docs changed).
- **Unresolved:** iPhone batch; [OI-8](docs/OPEN_ISSUES.md) and Q10/Q11 stay in force.
- **Next action:** PM drafts ADR-0011 for [NET-01.1](docs/plans/archive/net-01-contracts.md#tasks) (`claude --agent pm`, item NET-01.1).

### 2026-12-11 — ChatGPT/Codex (Graphics) — OI-2 Launchsite effects budget

- **Commits.** `96095e2` (claim), `ad36776` (effects test and issue closure), this release.
- **Result.** Launchsite's original Time Trial case paused at 1.35 s and failed the dust assertion. Solo Race paused at 1.08 s and timed out at 180 s before the 1.2 s sampling point. The effects spec now uses the development real-speed clock and collects 10 distinct rendered frames after enabling the stress effects.
- **Checks.** Windows Chrome 159 / SwiftShader, fixed Medium at 844 × 390. Launchsite peaked at 47/90 and 73/150 draw calls for one and four cars. Newport Island control results were 59/90 and 85/150. All 40 sampled frames met the dust counts, all 20 Time Trial frames showed the ghost, and there were zero page errors. The five Developer checks also passed. Reused the B33.5 typecheck, 1,400 unit tests and web/duel builds on identical inputs. The change is confined to browser tests and documentation. The full browser suite and physical iPhone checks were skipped.
- **Unresolved.** Owner iPhone checks and [OI-8](docs/OPEN_ISSUES.md) remain pending. OI-2 is closed.
- **Next action.** The PM drafts the [NET-01.1–01.3 plan](docs/plans/PROGRESS.md#next-queue) for owner approval.

### 2026-12-11 — ChatGPT/Codex (Developer) — OI-2 browser test line endings

- **Commits.** `356654a` (claim), `dd482f9` (line endings), this release.
- **Result and checks.** Restored LF in the two test files. All test text matches the preceding successful browser run after line-ending normalization. Reused the checks from that turn.
- **Unresolved and next action.** Graphics takes the two Launchsite cases in [OI-2](docs/plans/PROGRESS.md#next-queue).

### 2026-12-11 — ChatGPT/Codex (Developer) — OI-2 mode and perspective checks

- **Commits.** `55513d6` (claim), `77b0e78` (test corrections), this release.
- **Result.** The perspective test measured depth on world Z while the course camera faces a different direction. The test now compares equal segments along the view axis. The mode specs use the existing development test clock to keep fixed-step races moving through slow render frames.
- **Checks.** Windows Chrome with SwiftShader passed all five targeted tests, including the ten-round Full Tour, in 6 minutes. Reused the B33.5 typecheck, 1,400 unit tests and web/duel builds on identical inputs. Fresh unrelated suites and physical iPhone checks were skipped.
- **Unresolved.** Both Launchsite effects-budget cases reproduced at a paused race. [OI-2 and reproduction details](docs/OPEN_ISSUES.md).
- **Next action.** Graphics takes [OI-2 in the Next queue](docs/plans/PROGRESS.md#next-queue) and verifies both Launchsite effects-budget cases.

### 2026-12-11 — ChatGPT/Codex (Netcode) — B33.5 room-audit circuit matrix

- **Commits.** `aa6c4e7` (claim), `b7cbfc8` (verification), this release.
- **Result.** Verified and closed B33.5. In one local concurrent run on the existing `31e9b24` implementation, two seats raced at Golden Gate and two at Newport Island. All four clients reached tick 120 and server stats recorded 122 fixed steps per circuit. [Evidence](docs/benchmarks/2026-12-06-gate-b-six-seat-render.md#b335-room-audit-circuit-verification--2026-12-11).
- **Checks.** Passed typecheck, 1,400 unit tests (including three matrix parser tests), web build, duel build and the local two-room matrix. Local commands invoked the locked workspace binaries directly because Corepack could not reach npm. Reused the passing [browser and Private Duels CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48619264945) on identical product, test and configuration files. Fresh browser runs and hosted capacity qualification were skipped. Physical iPhone checks remain pending.
- **Unresolved.** [OI-8](docs/OPEN_ISSUES.md) and Q10/Q11 remain in force.
- **Next action.** The Developer takes [OI-2 in the Next queue](docs/plans/PROGRESS.md#next-queue) for the local-only browser failures.

### 2026-12-11 — ChatGPT/Codex (Netcode) — B26.3 owner disposition

- **Commits.** `268cc66` (claim), `d2feeaa` (decision), this release.
- **Result.** Albert accepted attribution to Colyseus’ bounded 1 s presence timer and withdrew the unmet idle Node resource gate. B26.3 is closed by owner disposition. The official qualification remains failed. [Decision and archived evidence](docs/benchmarks/b26-3-official-linux.md).
- **Checks.** Verified the disposition commit touches only the three canonical documentation files. Reused the preceding investigation’s passing typecheck, 1,400 tests, web build, duel build and linked browser evidence. Fresh suites and the four-hour soak were skipped for this documentation-only disposition. Physical iPhone checks remain pending.
- **Unresolved.** [OI-8](docs/OPEN_ISSUES.md) and Q10/Q11 remain in force.
- **Next action.** Claim a separate Netcode turn for [B33.5 in the Next queue](docs/plans/PROGRESS.md#next-queue).

### 2026-12-11 — ChatGPT/Codex (Netcode) — B26.3 resource lifecycle investigation

- **Commits:** `5fd53e6` (claim), `add9114` (benchmark and plans), this release.
- **Result.** The third Node `Timeout` was Colyseus' 1 s presence-stats one-shot. The matching server bundle reproduced it after three races and five lobby closures. Once drained, the count returned to the same two startup timers. The original Linux result stays failed and acceptance remains open. [Attribution and limitations](docs/benchmarks/b26-3-official-linux.md#b263-resource-lifecycle-follow-up--2026-12-11).
- **Checks.** Verified all six archive checksums. Passed `pnpm typecheck`, `pnpm test` (1,400 tests), `pnpm build` and `pnpm duel:build`. Reused [browser and Private Duels CI](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48619264945) on identical product, test and configuration files. Fresh browser runs and the four-hour soak were skipped in this documentation-only turn. Physical iPhone checks remain pending.
- **Unresolved.** B26.3 acceptance awaits owner disposition. [OI-8](docs/OPEN_ISSUES.md) and Q10/Q11 remain in force.
- **Next action.** Owner decides whether to authorize a new qualifying Linux run with matched quiescent endpoints. [B26.3 queue](docs/plans/PROGRESS.md#next-queue).

### 2026-12-11 — ChatGPT/Codex (Netcode) — B26.3 official Linux soak

- **Commits:** `86c6b55` (claim), `0180737` (run), `958ea7b` (evidence), this release.
- **Result:** B26.3 failed the idle Node resource gate. The official runner passed: 240.25 min, 491 races, 0 errors and 1.217 MiB/h RSS growth (limit <5 MiB/h). Idle Timeout count rose from 2 to 3 on the first subsequent sample and stayed at 3 for the remaining 164 samples. File descriptors went from 31 to 30 and timerfds stayed at 0. [Measurements and raw evidence](docs/benchmarks/b26-3-official-linux.md).
- **Checks:** Dry run, pinned Linux build and official soak completed. Verified every archived checksum and independently recalculated RSS slopes and resource counts. The [finalizer](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48694534960) published the evidence but its token lacked permission to push workflow changes. Recovered the release from the evidence commit and restored the pre-soak workflow configuration. [CI #345](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48619264945) covers the same product source. The product suite and soak were not repeated. Physical iPhone checks remain pending.
- **Unresolved:** B26.3 acceptance remains open. OI-8 and Q10/Q11 remain in force.
- **Next action:** Owner reviews [the Linux evidence](docs/benchmarks/b26-3-official-linux.md) and records the B26.3 acceptance disposition in the [queue](docs/plans/PROGRESS.md#next-queue).


### 2026-12-10 — ChatGPT/Codex (Netcode) — B33.4 owner disposition

- **Commits:** `208d163` (claim), `5b316bb` (disposition), this release.
- **Decision:** B33.4 failed on Render Free. Keep four seats per room, two concurrent rooms and the existing 9.2 capacity setting. Defer capacity optimization until new evidence warrants it or the Unity migration reaches this work. [Roadmap](docs/plans/PROGRESS.md#next-queue) · [measurements](docs/benchmarks/2026-12-03-grand-canyon-online.md#2026-12-10--b334-four-seat-grand-canyon-qualification).
- **Checks:** Documentation diff and evidence links checked. [CI #345](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48619264945) verifies typecheck, unit, build, browser and Private Duels for the same product source. No duplicate runs for this documentation change. Physical iPhone checks remain pending.
- **Unresolved:** Q10/Q11 remain in force under [OI-8](docs/OPEN_ISSUES.md).
- **Next action:** B26.3 [official four-hour soak](docs/benchmarks/2026-12-03-b26-soak-windows.md#b263-verification-checklist-for-a-future-approval).

### 2026-12-10 — ChatGPT/Codex (Netcode) — B33.4 four-seat Grand Canyon on Render

- **Commits:** `7501a80` (claim), `594c176` and `f92dee3` (temporary replay), `4999cba` ([evidence](docs/benchmarks/2026-12-03-grand-canyon-online.md#2026-12-10--b334-four-seat-grand-canyon-qualification) and replay cleanup), this release.
- **Result:** Four connected cars, four 721-sample lines and four finishers on Render Free `d871689`. The 60.05 Hz race discarded 0 ms. The shared gap reached 339.38–340.50 ms during five of five throttled periods. Completed-minute excess lag p99 reached 78.47 ms. B33.4 failed playability. Teardown left no rooms.
- **Checks:** [Production SDK replay](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48649011493), local stroke compilation and Render telemetry verified. The first workflow attempt stopped at source loading before contacting Render. The product tree matches [green release CI #345](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48619264945) for typecheck, unit, build and browser/duel checks. No separate local full-suite rerun. Physical iPhone verification remains pending.
- **Unresolved:** B33.4. The existing [OI-8](docs/OPEN_ISSUES.md) and Q10/Q11 owner decisions apply.
- **Next action:** Owner reviews the [B33.4 failure on Free](docs/benchmarks/2026-12-03-grand-canyon-online.md#2026-12-10--b334-four-seat-grand-canyon-qualification) and records its disposition in [the canonical queue](docs/plans/PROGRESS.md#next-queue).

### 2026-12-10 — ChatGPT/Codex (Netcode) — REV-01.2 Private Duels CI fix

- **Commits:** `5f6dc9c` (claim) · `3f8a7a3` ([correction](docs/reviews/2026-12-10-codex-rev-01-follow-up.md#response-by-the-author-of-the-reviewed-work)) · this release.
- **Finding:** [CI #344](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48605665322/job/149363763408) failed the owner Thrust marker assertion. It now checks visible provisional frames and the exact confirmed fixed-step interval separately.
- **Checks:** Local typecheck, production build, the Chrome 150 ± 40 ms case and five synthetic timing checks passed. Playwright reported the case pass before local runner shutdown stalled. Reused #344's three passing unit shards on identical application and unit-test sources. [CI #345](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48619264945) in progress. Other browser cases, legacy replay and physical iPhone checks were not rerun locally.
- **Unresolved:** [OI-2](docs/OPEN_ISSUES.md), SYNC-01.1b/c qualification and the owner's iPhone batch.
- **Next:** B33.4 [four-seat Grand Canyon playability on Render](docs/plans/PROGRESS.md#next-queue).

### 2026-12-10 — ChatGPT/Codex (Netcode) — REV-01.1 Hop trace verified

- **Commits:** `d5145ad` (claim) · `249598a` ([fix and evidence](docs/reviews/2026-12-10-codex-rev-01-follow-up.md#response-by-the-author-of-the-reviewed-work)) · this release.
- **Checks:** Typecheck, production build, 1,400 unit tests, 30 legacy fixtures and the Chrome Private Duels latency case at 150 ± 40 ms passed locally with installed executables. The case recorded a visible lift before room confirmation and one marker of each kind. [CI #344](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48605665322) in progress at handoff. Other browser cases, benchmarks and physical iPhone checks were not rerun locally.
- **Unresolved:** [OI-2](docs/OPEN_ISSUES.md), the SYNC-01.1b/c qualification gates and the owner's iPhone batch.
- **Next:** B33.4 [four-seat Grand Canyon playability on Render](docs/plans/PROGRESS.md#next-queue).

### 2026-12-10 — ChatGPT/Codex (Reviewer) — REV-01 follow-up complete

- **Commits:** `030b835` (claim) · `b03965c` ([round two](docs/reviews/2026-12-10-codex-rev-01-follow-up.md)) · this release.
- **Verdict:** Predicted Hop visual inputs, the world-space 1.5 m assertion, replay counting and drawing deadline correction verified. Codex previously implemented some of the corrections. Round two records one P2 for the owner Hop trace’s tick attribution and duplicate appearance marker.
- **Checks:** Local typecheck, 41 focused tests, 30/30 legacy fixtures against `a40b936` and the 40-scenario reversal sweep passed using installed tools. [CI #343](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48554720699) passed all 26 jobs. Render recovery and the public create/join smoke were verified. Full browser and forced-fallback suites were not rerun locally. The matched performance benchmark and physical iPhone checks were not repeated.
- **Unresolved:** The round-two P2, the SYNC-01.1b/c qualification gates (0.048 m vs ≤0.040 m bend p95 and 1 vs 0 aligned reversals), [OI-2](docs/OPEN_ISSUES.md), and the owner’s physical iPhone batch.
- **Next:** Owner to decide the disposition of the [round-two P2](docs/reviews/2026-12-10-codex-rev-01-follow-up.md#findings).

### 2026-12-10 — ChatGPT/Codex (Netcode) — Render build unblocked

- **Commits:** `aff6338` (claim) · `d871689` (build command and runbook) · this release.
- **Cause and fix:** The 14:14 CET production build failed at `corepack enable` with `EROFS` for `/usr/bin/pnpm`. The existing auto-syncing Blueprint now invokes the pinned package manager directly with `corepack pnpm` for install and build.
- **Evidence:** Local server build passed. Render used pnpm 11.25.0, built and marked deploy `dep-dcdad20m7kps73b29rp0` live at `d871689`. [Pages #342](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48548521590) verified the live server contract, published the REV-01 client and passed its public create/join smoke test. No physical iPhone run. The intervening commit changes build config and documentation; [#343](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48554720699) runs the full matrix again.
- **Next:** Independently verify the [REV-01 responses](docs/reviews/2026-12-10-codex-rev-01.md#response-by-the-author-of-the-reviewed-work).

### 2026-12-10 — ChatGPT/Codex (Netcode) — REV-01 response and Pages recovery

- **Start line:** [REV-01 responses](docs/reviews/2026-12-10-codex-rev-01.md#response-by-the-author-of-the-reviewed-work). Range `1bd116f` (claim) · `a85283a` (netcode and tests) · `8ad1791` (CI) · this release.
- **Completed:** Hop effects and trace fields use the predicted pose's flight clock. The latency assertion compares signed world-space travel and limits excess reverse travel. The drawing test checks the deadline across the first submission. The replay counts 20 reversal episodes across 15 of 40 runs.
- **Pages:** [run #341](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48542606725) failed before the multiplayer tests because the Ubuntu 26.04 runner could not resolve Chromium's font packages. The job passed on rerun. Chromium jobs are pinned to Ubuntu 24.04. [Run #342](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48548521590) has 23 passing verification jobs at handoff. The final Private Duels shard and the Pages deployment are pending in that run.
- **Checks:** Typecheck, build, 1,400 unit tests and 30/30 legacy fixtures passed locally with installed tooling. Both 150 ± 40 ms browser cases passed their assertions (prediction and forced fallback). Windows Playwright teardown timed out after each test. No physical iPhone run.
- **Open:** SYNC-01.1b/c remains implemented with acceptance open for the 0.040 m gate bend and zero four-car aligned reversals. OI-2 remains queued.
- **Next:** Independently verify the [REV-01 responses](docs/reviews/2026-12-10-codex-rev-01.md#response-by-the-author-of-the-reviewed-work).

### 2026-12-10 — ChatGPT/Codex (Reviewer) — REV-01 netcode and DOC-01

- **Start line:** [REV-01 review](docs/reviews/2026-12-10-codex-rev-01.md). Range `7222724` (claim) · `fc3e344` (review) · this release. Reviewed `388c2a4..4da2261`, DOC-01 `bc8b666`, and fallback SYNC-01.1b/c `91214cb`.
- **Completed:** answered both Codex verification requests, confirmed opt-in rival contact, and verified 57 DOC-01 moved lines and all five binding links. Matched parity reruns reproduced both fallback gate misses and identical prediction rows.
- **Findings:** P1 predicted Hop visual state lags its mesh; P2 for the projected-step assertion and replay count, the two unmet SYNC-01.1b/c thresholds, and drawing-window documentation. Author responses and the SYNC acceptance decision remain open. Existing OI-2 browser work remains queued.
- **Checks:** TypeScript and Vite build passed, 111 focused tests passed, 30/30 legacy fixtures matched `1d345f7`, parity and reversal replay ran. The 150 ± 40 ms browser latency assertion failed in both prediction modes. The fallback teardown timed out; full Vitest was stopped without a result. Pinned pnpm download was unavailable; used installed tooling. No full browser/duel matrix, Render, live Radio, or physical iPhone run.
- **Next:** Netcode responds to the [REV-01 findings](docs/reviews/2026-12-10-codex-rev-01.md#findings), starting with the predicted Hop visual-state mismatch.

### 2026-12-10 — Claude Code (Netcode) — SYNC-01.1b/c fallback own-car lead

- **Start line:** [record](docs/benchmarks/2026-12-10-sync-01-1bc-fallback-lead.md); [plan row](docs/plans/pending/online-prediction-refresh.md#follow-ups-after-prediction-became-the-default-2026-12-08).
- Range `1d345f7` (claim) · `91214cb` (work) · this release. Owner chose option A (fix the fallback, not close against the evidence), with out-of-role edits to `tests/unit/own-car*.test.ts`, `docs/benchmarks/` and the plan/queue rows.
- **What changed (client only, `src/duels/own-car.ts`):**
  - The fallback lead moves at the car's progress along its line, not at its speed.
  - From 2 to 4 m off the line it blends into a world-space lead along the direction of travel, and the easing there is anchored on the newest target.
  - The prediction path is untouched: its harness rows are byte-identical. No server, protocol or rules change, so the push does not redeploy Render.
- **Numbers (offline harness, before → after):**
  - Four cars, aligned: travel p95 0.194 → 0.104 m, reversals 20 → 1 (world 19 → 1), maximum step 3.75 → 1.90 m (the rest is a landing).
  - Gate: p95 0.058 → 0.035 m, straights 0.010 m.
  - **Gate bend 0.048 m misses the 0.04 m target.** A yaw-rate variant reached 0.020 m but raised contact-race holds to 48; both are recorded.
  - Four-car straight p95 rose 0.017 → 0.025 m.
- **Harness:** off-line and world-space reversal metrics; the CLI now runs on Windows (`pathToFileURL`).
- **Docs:** `PRIVATE_DUELS.md` now describes prediction as the default and when the fallback is drawn. Also fixed the stale "45 ticks" (now 150) note in the SYNC-04.3 record. Queue row 3 removed, rows renumbered.
- Checks (via `corepack.cmd pnpm`; bare `pnpm` is not on PATH): typecheck ✓; `pnpm test` 1399/1399 ✓; build ✓; `test:legacy` 30/30 fixtures match HEAD ✓.
  - Full duel suite: 29 passed, 3 skipped (not identified; probably the env-gated live specs). The two Newport private-room tests (2 and 4 devices) timed out once; the run lasted 3.5 h, apparently with the PC asleep. A rerun of just those two passed 2/2 in 3.8 min.
  - `latency.spec` with `DUEL_OWN_PREDICT=0` (the fallback path) ✓.
  - `pnpm duel:build` not run (no `server/` change).
  - Physical iPhone: not run (the fallback only shows with prediction off or unavailable).
- **Next:** REV-01 as Reviewer (Codex), [queue row 1](docs/plans/PROGRESS.md#next-queue); this range can be added to its review.

### 2026-12-10 — Claude Code (PM) — DOC-01 AGENTS.md slimmed; Q-NET-1–5 answered

- **Start line:** [Next queue](docs/plans/PROGRESS.md#next-queue); [DOC-01 plan](docs/plans/archive/agents-md-slimming.md).
- Range `6af729a` (claim) · this release. Before the claim, `92c5410` committed the owner's `.claude/settings.json` change (Codex plugin enabled), pushed by the owner.
- **DOC-01:** Fleet, LAX, recovery and Grand Canyon milestone rules moved word for word to `docs/FLEET_RULES.md` (new), `docs/LAX.md`, `docs/RECOVERY_ABILITIES.md`, `docs/GRAND_CANYON_RETIREMENT.md` and `docs/GRAND_CANYON.md`, each under "Binding rules (moved from AGENTS.md, 2026-12-10)". `AGENTS.md` now ends with a linked **Venue and milestone rules** index: 304 lines / 95,859 bytes → 241 / 73,708 (−23%). Script output: `moved lines checked: 57; problems: 0` (each removed line appears verbatim exactly once in a destination). Deviations are listed in the plan: visual passes 3–7 stay in `AGENTS.md`, Fleet headings are nested one level, and the LAX "retirement above" wording is now stale but was moved verbatim.
- **Q-NET-1–5 (owner):** no cross-play, and the web game stays live on its own server until cutover. The other answers were "whatever is best", recorded as the recommendations ([decision log](docs/plans/pending/native-unity-migration.md#decision-log)). NET-01 is now "PM writes the NET-01.1–01.3 plan".
- **Queue:** DOC-01 left the queue; its Reviewer confirmation is folded into REV-01 (now row 1). The iPhone batch is marked as not blocking agent rows. 8 rows.
- Checks: link targets and anchors checked by search. **Not run: `pnpm test`.** pnpm isn't on PATH in this shell, and the fallback was blocked. No test reads the moved docs (checked 2026-12-10); owner may run `pnpm test` to close the DOC-01 gate.
- **Next:** REV-01 as Reviewer (Codex), including the DOC-01 confirmation ([queue row 1](docs/plans/PROGRESS.md#next-queue)).

### 2026-12-10 — Claude Code (PM) — Next-queue refresh with roles; DOC-01 approved

- **Start line:** [Next queue](docs/plans/PROGRESS.md#next-queue).
- Range `fb50dbb` (claim) · this release. Queue cut from 14 rows to 9, each tagged with its role. Released rows closed and their remaining iPhone checks merged into one [iPhone batch](docs/plans/pending/paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10). New: REV-01 (review `388c2a4..4da2261`), B33.5 (audit matrix circuit per room), DOC-01 ([slim AGENTS.md](docs/plans/archive/agents-md-slimming.md)). Corrected: six seats closed for Free (Q10 decided, four seats), B35.3 withdrawn, camera plan implemented. OPEN_ISSUES: OI-2 queued, OI-4 deferred, OI-8 decided.
- **Owner decisions 2026-12-10:** the ~110° sand slide is intended; keep improving web netcode (SYNC-01.1b/c stay queued); B26.3 follow-up approved; `REV-`/`DOC-` prefixes; DOC-01 approved with a new `docs/FLEET_RULES.md` and word-for-word moves.
- Checks: docs only; link targets and anchors checked by search. Not run: `pnpm test` (no code or generated docs changed).
- Local `.claude/settings.json` has an uncommitted change (not mine, not in this commit).
- **Next:** DOC-01 as PM (`claude --agent pm`, item DOC-01).

### 2026-12-10 — Claude (chat, owner request) — Specialist roles and Claude Code guardrails

- **Start line:** [`docs/roles/README.md`](docs/roles/README.md).
- Added role files (PM, Developer, Graphics, UX/UI, Netcode, Reviewer) with file ownership and starter prompts for
  Claude Code and Codex; `.claude/agents/` launchers plus `explore` and `test-runner` helpers; `.claude/settings.json`
  deny rules and a PreToolUse hook that blocks push/release/publish/deploy; a "Specialist roles" paragraph in AGENTS.md;
  Claude-only notes in CLAUDE.md. Process and docs only; no game, server, test or CI code changed.
- Committed and pushed by the owner as `4da2261`. No turn was claimed.
- Checks: hook tested on sample commands (blocks `git -C . push`, `git reset --hard`, `gh pr merge`; allows
  `git status`, `pnpm test`); agent frontmatter parses as YAML; settings.json parses. Not run: a live Claude Code session
  with the new agents.
- **Next:** owner runs a PM planning session (`claude --agent pm`) to tag Next-queue items with roles.
