# GAME-06 · Three-second starting ghost period

**Owner decision, 2026-12-14:** reduce the startup car-to-car no-contact period from five seconds to three. Schedule after U0.12 tags the current reference so the five-second fixtures and the U0.10 benchmark build remain reproducible.

Owner decision Q123 A (2026-12-15): the Developer may edit `src/core/vehicle-contact.ts`, the affected tests and fixtures, the binding duration in `AGENTS.md`, the current docs and `docs/CURRENT_RULES.md` (via `pnpm docs:rules`) for GAME-06. Nothing is pushed until GAME-06.1 is ready, so Pages and Render ship one start rule.

## Acceptance

- Multi-car races, including Solo Race against CPU drivers, local multiplayer, tournaments, and Private Duels, suppress car-to-car contact for the first **3.0 seconds of race time** (180 ticks at 60 Hz). Countdown time and time spent paused do not consume the window. A race, rematch or new round starts a new window. The HUD and ready text use the simulation duration.
- Barriers, terrain and abilities stay active. Keep pairs already overlapping at expiry ghosted until they separate, as under the current rule. Time Trial and the one-car Tutorial have no starting ghost period.
- Local simulation, online authority, client prediction and the HUD use the same duration. Mixed versions may not join the same race. Use the save compatibility policy for changed contact rules and preserve driver preferences and unaffected single-car records.

## Tasks

| ID | Work and files | Role | Exit gate |
| --- | --- | --- | --- |
| GAME-06 | Update the shared duration in `src/core/vehicle-contact.ts`, version the contact behavior and update affected tests and fixtures using their existing generators. Update the binding duration in `AGENTS.md`, the current multiplayer and vehicle docs, and regenerate `docs/CURRENT_RULES.md` via `pnpm docs:rules`. Coordinate online compatibility with GAME-06.1 before merging; confirm the scoped cross-role edit and release plan first. | Developer | Fixed-clock tests cover the boundary, pause, restarts, overlapping pairs, solid barriers and single-car behavior. Typecheck, full unit suite, build and multiplayer browser checks pass. Record the version and save effects. |
| GAME-06.1 | Verify the room and predictor, update compatibility in `src/duels/` and `server/` and their tests as needed, and coordinate the GitHub Pages and Render rollout with GAME-06. Avoid publishing different start rules under the same accepted room version. | Netcode | Duel build and suites pass. Both ends agree at three seconds and incompatible builds are rejected. Verify public Pages smoke and Render health before marking online release complete. |
| GAME-06.2 | **Closed by owner approval 2026-12-15** ([handoff archive](../../handoff-archive/2026-12.md)); no separate physical results supplied. Original task: verify the released behavior on iPhone in local multiplayer and with a second client in a Private Duel. Record the revision and results here. | Owner | Three-second countdown and transition confirmed, including restart in local play. |
| GAME-06.4 | **Closed 2026-12-15, already covered:** `tests/unit/vehicle-contact.test.ts` ("the opening ghost period still collides with physical barriers", since 2026-10-22) drives a car into a barrier in the first tick of the ghost period and passes under contact rules v3; no test added. Original task: add one unit test that solid barriers stay active during the 180-tick ghost period (a car meets a barrier at tick below 180 and is stopped as usual). Found as a gap in the GAME-06 result; no source change expected. Added by the PM 2026-12-15 (Q124–Q127 A round). Ride with the IOS-03.2 Developer turn or the next Developer turn. | Developer | `tests/unit` only; typecheck and the new test pass; any failure is reported, not fixed in the same turn. |
| GAME-06.3 | Carry the newer contact revision into the shared Unity simulation under `unity/` with U2 and update the current target in the parity matrix. Retain the tagged reference evidence. **Queued 2026-12-22 with U2.0.2.2 (Q190 A):** the C# core already runs contact v3; what remains is to confirm that the native fixtures cover the 180-tick transition and to correct PAR-080, PAR-081 and the mode table. **Done 2026-12-22:** covered by 20 existing races, documents corrected ([evidence](unity-u2-evidence.md#queue-row-3-verification-2026-12-22)). | Unity | Native fixtures cover the 180-tick transition and use the matching rule for later native online races. |
| GAME-06.5 | Combined independent review delivered and accepted 2026-12-16: [review](../../reviews/2026-12-16-claude-game-06.md), no confirmed gameplay/netcode defect. F1 answered and closed by GAME-06.5.1 (2026-12-21); F2/F3 answered and closed by GAME-06.5.2 (2026-12-21, `fffc2c1`, [closure](#game-0652-closure-2026-12-21-pm)); F4 deferred as GAME-06.5.3 (Q164 A). Follow-up proposals below; parent remains open. | Reviewer (Claude Code delivered) | Findings with evidence; authors answer in the response section; PM records disposition and any owner approvals. |

Reference: [U0.12](unity-u0-u1-delivery.md#u0-tasks--reference-baseline) and [Private Duels](../../PRIVATE_DUELS.md).

## GAME-06 result (2026-12-15, Developer)

Implemented and committed locally; **not pushed** (owner: hold until GAME-06.1 is ready, Q123 A). Pages and Render must ship one start rule.

- **Rule.** `CONTACT_RULES` is now `{ version: 3, ghostStartSeconds: 3 }` (180 ticks). Every consumer reads the constant: `LocalRace`, `stepRacersUsing`, the CPU driver, `OwnPredictor`, the ready panel and the remote-duel session.
- **Version and save effects.** Contact version 2 → 3. Saved series and tournaments written with contact version 2 are rejected (`src/core/series.ts`); saves with no contact field still load as current. Driver names, paints and laps survive. Time Trial records and lap replays key on rules and compiler versions only, so they are unaffected. `RULES` (22) and the compiler (21) are unchanged.
- **Tests (`tests/unit`).** New fixed-clock cases: the constant and version, countdown to zero at tick 180, frozen while no step runs, a fresh window per race, no window for one car, the ghost list seeded only after tick 180. Existing cases keep overlapping pairs ghosted. No new test covers barriers during the ghost period (a gap): `stepRacersUsing` gates only car-to-car contact on the window, and the 3 s change does not touch it. Tests that hard-coded 5 s or 300 ticks now read `CONTACT_RULES`.
- **Fixtures regenerated.** `fixtures/reference` (races, manifest; 0.58 MB, under the Q60 A line), `fixtures/net/corpus`, `tests/fixtures/duel-reference.json`, the reference tournament save (current example now contact 3, plus a new "older contact rules version is rejected" example) and `fixtures/net/protocol/valid/checkpoint.json` (re-cut at tick 1800: the 2-car Yosemite recording now ends at tick 2051, so tick 2100 no longer exists). The five-second evidence stays reproducible at tag `ref-u0`.
- **Docs.** `AGENTS.md` (still under 32 KiB), `MULTIPLAYER.md`, `CAR_SIZE_AND_AERO.md`, `NET_PROTOCOL_V1.md`, the fixture READMEs, the generator text in `tools/current-rules.ts` and `CURRENT_RULES.md` (via `pnpm docs:rules`).
- **Checks.** `pnpm typecheck` and `pnpm build` pass. `pnpm test`: 1776 passed, 4 failed before the checkpoint fixture fix; after it 2 fail (below). Browser specs edited for 3 s (`modes`, `roadster-model`, `fleet-rebuild`, `lax`). Retry with one worker (2026-12-15, 3 GB free): **11 of 14 passed** across `modes`, `multiplayer`, `roadster-model` and `fleet-rebuild`, including the four-player ghost start and pause/rematch (`multiplayer.spec.ts:32`) and the Solo Race restart that expects 3 s (`modes.spec.ts:15`). **3 timed out and are unverified:** `roadster-model.spec.ts:57` (the edited three-second pause test; a rerun alone timed out in `page.goto`), `roadster-model.spec.ts:5` (steel paint race, not ghost-related, same timeout) and `fleet-rebuild.spec.ts:4` (timed out in `page.goto`). The environment, not the rule, is the likely cause (software rendering with memory low) but this is assumed, not shown: rerun them on a machine with free memory. The two LAX specs I edited (`lax.spec.ts`) have not run to completion. `pnpm test:legacy` not run (this is an intended result change; multi-car races differ by design).

### Handed to GAME-06.1 (Netcode; not edited by the Developer)

1. **Two prediction gates fail** with contacts starting at tick 180: `tests/unit/own-car-parity.test.ts` (four cars, aligned: 6 reversals, gate is at most 1, Q16 A) and `tests/unit/own-predictor.test.ts` (matched replay: travel p95 0.057 m, gate 0.05 m). The harness presses at ticks 240/480/720, so contacts now overlap that schedule. The owner-accepted gates were not loosened.
2. `DUEL_PROTOCOL` 12 → 13 (`src/duels/protocol.ts`): the room checks protocol, physics and compiler versions, not the contact version.
3. `src/duels/paddock.ts:907` says "first five seconds" as literal text.
4. `server/contact-warmup.ts` warms ticks 300–304 for the old ghost end; the end is now tick 180.
5. `tools/duel-audit/profile-duel-simulation.mjs:112` (tick <= 300) and the "five-second ghost" comments in `probe-car-contacts.mjs` and `trace-contact-start.mjs`.
6. Duel suites, public Pages smoke and Render health.

## GAME-06.1 proposed plan (2026-12-15, Developer session; for the Netcode session)

Findings (verified by reading code): `pages.yml` builds the room server and runs `tools/deploy-duel-server.mjs` **before** it publishes Pages. That script redeploys Render when the server contract hash changes (`server/contract.ts` hashes every bundled module, and `vehicle-contact.ts` is bundled). So one normal push of `main` ships Render first, then Pages, then the public smoke. The room rejects joins on protocol, physics, compiler and track mismatches (`server/duel-room.ts:261`), not on the contact version; `judgeHealth` and `compareVersions` turn a protocol mismatch into the normal "updating" flow. Contact v2 bumped `DUEL_PROTOCOL` to 12, so the precedent is a bump to 13.

1. **Diagnose the two failing gates first (read-only).** `tests/unit/own-car-parity.test.ts` (four cars aligned: 6 reversals, gate at most 1) and `tests/unit/own-predictor.test.ts` (matched replay p95 0.057 m, gate 0.05 m). The harness (`tools/duel-audit/own-car-parity.ts`) presses at ticks 240/480/720 and contacts now begin at tick 180. Run it at 5 s and 3 s, find where the extra reversals occur, and decide: predictor fix, or a gate change. The gates are owner-accepted (Q16 A), so a gate change is the owner's decision on the evidence.
2. `src/duels/protocol.ts`: `DUEL_PROTOCOL` 12 → 13 with a contact rules v3 comment (owner to confirm the bump over an explicit contact-version join field).
3. Text and comments: the `src/duels/paddock.ts:907` tip ("first five seconds"); the `server/contact-warmup.ts` comment (its default 360 ticks already covers the tick-180 transition); `tools/duel-audit/profile-duel-simulation.mjs:112` (`tick <= 300`, derive it from `CONTACT_RULES`); the "five-second ghost" comments in `probe-car-contacts.mjs` and `trace-contact-start.mjs`.
4. Predictor or harness change only if step 1 shows a real regression, with a test.
5. After the bump, regenerate `tests/fixtures/duel-reference.json` (`node --experimental-transform-types tools/duel-references.mjs`) and `fixtures/reference/manifest.json` (`node tools/reference-manifest.mjs`). Update the "protocol 12" mentions in `docs/PRIVATE_DUELS.md`, `tests/unit/net-protocol.test.ts`, `tools/duel-audit/net-trace.ts` and `tests/unit/reference-services.test.ts`, then this plan, PROGRESS and the handoff.
6. Fix the stale `AGENTS.md` car-enlargement bullet that still says starting ghosting lasts "exactly five fixed-clock seconds" (missed in GAME-06).

Checks: `pnpm typecheck`, `pnpm test`, `pnpm build`, `pnpm duel:build`; duel suites with `playwright.duels.config.ts`, one worker, one spec at a time (`private`, `paddock`, `latency`, `rejoin`, `venues`; memory was 3–4 GB free); rerun the three timed-out GAME-06 browser specs and the LAX specs if memory allows. After the push (only when the owner lifts the hold): watch the Pages run, confirm `/health` reports protocol 13 on the new revision, check the public smoke. A push redeploys Render, which ends live duels, and deploys Pages.

## GAME-06.1 result (2026-12-15, Netcode)

Owner decisions (2026-12-15): keep both prediction limits and improve the behavior (option B), `DUEL_PROTOCOL` 13, and one final push under the held turn.

- **Compatibility.** `DUEL_PROTOCOL` 12 → 13. A room refuses a protocol 12 client with `version-mismatch` (tested), and clients show the usual updating flow. Messages are unchanged.
- **Prediction.** Both gates pass at their original limits. The room sends the owner checkpoint with every frame for 0.25 s after that car's contact, and the fallback display follows the car itself far off its line. Numbers, cause and cost: [record](../../benchmarks/2026-12-15-game-06-1-contact-corrections.md). `own-car-parity-no-contact.test.ts` holds the same limits with contact off.
- **Text and tools.** The waiting tip reads `CONTACT_RULES`; the "final five seconds" tip is removed (that cutoff has been off since 2026-12-09). The audit tools derive the ghost end from `CONTACT_RULES`.
- **Fixtures.** `duel-reference.json`, the reference manifest and `services/health.json` regenerated for protocol 13.
- **Outdated browser test (owner approved the cross-role edit).** The LAX 2- and 4-player tests looked for one "Home" button; the results screen has had one per player since `799ae10`. CI does not run `lax.spec.ts`.
- **Checks.** See the [handoff](../../../AI_HANDOFF.md).
- **Installed iOS builds** made before this push cannot join rooms; install the new IPA before GAME-06.2.


## Release verification (2026-12-15, PM)

- **Pages.** [Run 49497828956](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49497828956), `Verify and deploy testing site` on `e9ec4ab`: completed, success; all 26 jobs green, including `deploy` and `public-smoke`.
- **Render.** `https://roadster-race-duels.onrender.com/health`: `ok`, revision `e9ec4abb693e718fc4f629e0e0944be2b9b9ab92`, protocol 13, physics 22, compiler 21, contract `cc5e8dd7dc84848ad0fcd435a6948ecd`, `maxSeats` 4.
- **Result.** GAME-06 and GAME-06.1 acceptance gates (suites, one start rule on both ends, public smoke, Render health) are met; both closed. Not shown by CI: `roadster-model.spec.ts:57` and `:5`, `fleet-rebuild.spec.ts:4` and the LAX specs; GAME-06.5 covers them. GAME-06.2 (owner) subsequently closed by owner approval on 2026-12-15.
- **Later deploy.** `a398f82` (IOS-03.2) was still deploying at check time; it changes no `server/` file.

## GAME-06.2 owner acceptance (2026-12-15)

Owner approved the full physical-check queue row, including local restart and the two-client Private Duel check. Closed by owner disposition; actual IPA/revision, per-check results and second-client details were not supplied. GAME-06.3 and GAME-06.5 remain open.


## GAME-06.5 follow-up plan (2026-12-16)

The independent verdict is **accepted**, not a gameplay/netcode regression. PM recommends the following bounded tasks; **proposed, not implementation authorization**. Owner must explicitly approve the scope (including the Tahoe locator rider) before the relevant task is claimed. Each is a separate turn; U1.7 owner measurements can proceed independently. Preserve contact rules v3, protocol 13, Q16 prediction limits, released behavior and the historical `ref-u0` reference.

**Owner decision Q164 A (2026-12-21):** GAME-06.5.1 is **approved**. GAME-06.5.2 is **approved including the Tahoe locator rider**, after .1 and before NET-02.2a.5.1 changes the web compiler (so that item's browser checks run on corrected specs). GAME-06.5.3 is **deferred** until [OI-8](../../OPEN_ISSUES.md) capacity or Render cost needs action again; it is web-only measurement that the native cutover would retire. Owner decision Q165 B (same day): the GAME-06.5.1 Developer turn also commits the uncommitted local `tools/launch-codex.ps1` edit carried across turns since at least 2026-12-18 (task-ID pattern that accepts letter segments such as `U2.R.4`, plus a UTF-8 byte-order mark) as a separate commit, after `pwsh`/PowerShell parses it, with no other change to that file.

| ID | Role / preferred agent | Scope and allowed files | Dependencies and exit gate |
| --- | --- | --- | --- |
| GAME-06.5.1 | Developer / Codex CLI, GPT-6.2 Sol High | F1 (P1): only `docs/PRIVATE_DUELS.md` binding section and `docs/CAR_SIZE_AND_AERO.md` title; replace current five-second wording with shared `CONTACT_RULES` start ghost (3 s, contact rules v3). Preserve historical five-second references and all other rules. Author response in the existing review and handoff. | Owner approval; no dependency on U1.7. Read back both docs; targeted search for contradictory **current binding** text, verify against AGENTS and shared constant; report any other mismatch without broad edits. Docs-only, no deployment; reuse prior engineering checks and disclose omissions. |
| GAME-06.5.2 | Developer / Codex CLI, GPT-6.2 Sol High | F2/F3: only `tests/browser/roadster-model.spec.ts`, `fleet-rebuild.spec.ts`, `lax.spec.ts` and minimal phase-wait diagnostics in `tests/browser/ui.ts` if needed. Use existing REAL_SPEED (`simRate=1`) for racing tests as in multiplayer; expose `getState().pauseReason` on failed phase waits. Replace fixed ghost timing window with one paused snapshot asserting remaining ≈ `CONTACT_RULES.ghostStartSeconds - race.time` (clamped at zero), and verify time/remaining frozen across 300 ms; ensure the test actually exercises the ghost window (controlled clock if necessary), not a vacuous post-ghost assertion. **Rider only if owner explicitly approves:** `tests/browser/snowy-tahoe.spec.ts` four-player/Full Tour outdated locators (results Home is per player; verify setup and resume against current UI); retain four-driver finish and saved six-round assertions, no redesign or unrelated cleanup. Author responses F2/F3 in existing review. | Owner approval, after .1. Run targeted roadster-model (both cases), fleet-rebuild, LAX solo/2/4-player where available, relevant multiplayer ghost reference and approved Tahoe rider; record pause reason and environment limits (including ffmpeg). Run applicable typecheck/test/build and relevant browser checks; retain test semantics, no blanket timeout inflation, no production or fixture changes. OI-12/13/14 remain open unless separately evidenced and dispositioned. |
| GAME-06.5.3 | Netcode / Claude Code CLI, Sonnet High | F4: measurement first, no production predictor or room changes. Proposed scope `tools/duel-audit/` measurement-only harness if existing tooling insufficient; `docs/benchmarks/` measurement report, author response and handoff. Reproduce a sustained wall scrape in four-seat room, count owner checkpoints per seat/sec and aggregate, payload/bytes and duration; compare ordinary contact/no-contact and sustained contact under identical conditions to the existing GAME-06.1 cost and OI-8 CPU evidence. Record CPU/throughput and environment, use local benchmark first; no live load testing or paid hosting without separate owner approval. | Owner approval, after .2 (independent of native work). Reproducible benchmark with protocol 13 and unchanged Q16 limits; distinguish local measurement from live Render cost and document what remains unknown. Report F4 recommendation; if mitigation is justified, propose a separate owner-approved netcode change with parity/prediction and cost gates. Do not throttle checkpoints or alter prediction in this task. |

The authors answer F1–F4 in the [accepted review](../../reviews/2026-12-16-claude-game-06.md#response-by-the-authors-of-the-reviewed-work) only when their evidence is available. The PM retains closure/disposition and any additional review or release approval. GAME-06.3 remains in U2; no change to GAME-06/06.1/06.2/06.4 closure, production code, existing technical issues or native migration.

## GAME-06.5.1 closure (2026-12-21, PM)

**Closed.** Developer (Codex) turn: claim `c4cdcda`, docs and F1 response `fd0e957`, launcher `4550840`, release `ca98009`, all `[skip ci]`, no deployment. The PM verified the following on `48ce950`:

- **F1 correction.** The [Private Duels binding rule](../../PRIVATE_DUELS.md#binding-rules-moved-from-agentsmd-2026-12-13) now preserves "the shared three-second starting ghost (`CONTACT_RULES`, contact rules v3)". The [car and aero](../../CAR_SIZE_AND_AERO.md) title reads "three-second ghost start (contact rules v3)". Both match `AGENTS.md` and `src/core/vehicle-contact.ts` (`version: 3`, `ghostStartSeconds: 3`). `fd0e957` touches only those two lines and the F1 response. No inbound link uses the old title anchor outside the frozen `artifacts/` snapshot.
- **Author response.** [F1](../../reviews/2026-12-16-claude-game-06.md#response-by-the-authors-of-the-reviewed-work) is answered as accepted and corrected; F2–F4 stay `_Pending._`.
- **Launcher (Q165 B).** `4550840` changes only `tools/launch-codex.ps1`: a UTF-8 byte-order mark and the task-ID pattern. Windows PowerShell 5.1 parses it with 0 errors, and the pattern accepts `U2.R.4` and `GAME-06.5.1`. The file is unchanged since that commit.
- **Remaining historical wording (not current binding, no edit).** `CAR_SIZE_AND_AERO.md` keeps "five-second contact boundary" in the rules-17 verification paragraph and the five-second browser-check bullet. These record the evidence of that earlier change. `PRIVATE_DUELS.md` line 54 "five-second final window" is B35.3 drawing, unrelated to ghosting. `docs/unity/PARITY_MATRIX.md` (PAR-080, PAR-081) stays with GAME-06.3.

GAME-06.5.2 is the next Developer item (queue row 1). OI-12/13/14 remain open.

## GAME-06.5.2 verification (2026-12-21, Developer)

- **Browser checks.** 15 passed in 10.3 minutes. Roadster Model 3/3, Fleet Rebuild 1/1, LAX 9/9 (including solo,
  two-player and four-player finishes), the multiplayer ghost/rematch reference 1/1, and the Snowy Tahoe
  four-driver/Full Tour case 1/1. The Solo Race pause reported `user` during the active three-second ghost window.
  Race time and ghost time stayed fixed for 300 ms, then the window expired after Resume and reset on Restart.
  The Tahoe run verified all four finishes and matched the six resumed rounds to their saved schedule in order.
- **Environment.** Windows, Node 24.20.0, pnpm 11.25.0, Playwright 1.64.1, Chrome 159.0.8154.59 with
  `WEBGL_BACKEND=d3d11`, one browser worker. Cold runs hit the existing 180 s limit on Fleet (SwiftShader and D3D11)
  and on the first LAX case (D3D11). For the rerun, a standalone Vite server bound to `127.0.0.1:5173` with file
  watching disabled was warmed to `renderReady` before Playwright started. Test timeouts stayed at their existing
  values. Playwright ffmpeg was installed and the LAX solo run produced `artifacts/lax-v5/gameplay.webm`.
- **Repository checks.** `pnpm typecheck`, `pnpm test` (156 files and 1,792 tests passed, 1 file and 19 tests skipped),
  `pnpm build`, and `pnpm test:legacy` (30 fixtures match HEAD) passed. Local duel suites and physical-device tests
  were outside this browser-only follow-up.
- **Diagnostics.** A browser probe of `waitForPhase` reported `phase=paused, pauseReason=render-delay` and handled
  the inspector being absent. That probe injected the reason. The historical OI-13 pause cause remains unverified.
- **Disposition.** [F2 and F3 author response](../../reviews/2026-12-16-claude-game-06.md#response-by-the-authors-of-the-reviewed-work).
  OI-12/13/14 remain open, GAME-06.3 remains with U2, and GAME-06.5.3 remains deferred under Q164 A.

## GAME-06.5.2 closure (2026-12-21, PM)

**Closed.** Developer (Codex) turn: claim `bbda7fd`, browser tests and F2/F3 responses `fffc2c1`, release `7a040d8`.
The release push ran the Pages workflow and the unsigned iOS test build; the Render server contract is unchanged.
The PM verified the following on `e804759`:

- **Scope.** `fffc2c1` changes only the approved files: `tests/browser/roadster-model.spec.ts`, `fleet-rebuild.spec.ts`,
  `lax.spec.ts`, the phase-wait diagnostics in `tests/browser/ui.ts`, the Q164 A rider `snowy-tahoe.spec.ts`, this plan
  and the review. No `src/`, `server/`, fixture or timeout-value change.
- **F2.** Racing flows load `REAL_SPEED`. `waitForPhase` reports the observed phase and `pauseReason` on failure, and
  fails fast on a non-user pause while waiting for `racing` or `results`. LAX phase waits use the same helper, and the
  LAX solo video goes through the existing optional-video helper.
- **F3.** The Solo Race ghost check is not vacuous. It pauses on the first live tick and asserts a `user` pause, a positive
  remainder equal to `CONTACT_RULES.ghostStartSeconds - race.time` (clamped at zero, two decimals), and an unchanged
  snapshot after 300 ms. It then checks expiry after Resume and a fresh `ghostStartSeconds` on Restart.
- **Tahoe rider.** All four results Home votes, explicit Single race, Tournament and Full Tour selection, and the current
  save-and-resume controls. The four-driver finish and six-round resume assertions are kept and tightened: the resumed
  rounds must equal the first six of the new ten-round schedule (the spec trims the save to simulate an older schedule).
- **Evidence (local, not in Git: `artifacts/` is ignored).** `artifacts/lax-v5/gameplay.webm` (07:21) and
  `artifacts/snowy-tahoe/multiplayer-tour-report.json` (07:28: finished, 10 new rounds, 6 resumed rounds equal to the
  first six). The PM did not rerun the browser suites; the 15 passes, the warmed-Vite setup and the cold-start limits are
  the Developer's record above.
- **Author responses.** [F2 and F3](../../reviews/2026-12-16-claude-game-06.md#response-by-the-authors-of-the-reviewed-work)
  are answered as accepted and corrected. F4 stays `_Pending._` as GAME-06.5.3, deferred under Q164 A.

**Unchanged.** OI-12 (cold Vite over 180 s, seen again in this pass), OI-13 (historical LAX pause cause still unknown;
the new diagnostic would now capture it) and OI-14 stay open. GAME-06.3 stays with U2. NET-02.5.1 is now queue row 1.
