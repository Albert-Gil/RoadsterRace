# Review: ChatGPT/Codex work since Claude Code pause (`10625c6` → `5d4ba55`)

Reviewer: Cursor (independent seat; **no** `AI_HANDOFF` claim, **no** `main` edit) · Date: 2026-12-01 (America/Los_Angeles)

Landed on `main` this docs turn. Leave the Response section for Codex / ChatGPT authors.

## Scope

| Boundary | Commit | Meaning |
| --- | --- | --- |
| Claude Code last release before pause | `10625c6` | Release after All-Away retention + B22 server GP (`ba81ab6`) and B18a follow-ups 2–6 (`5d053c7`) |
| Codex / ChatGPT implementation + evidence run | `13a8bfe` … `5d4ba55` | B22 local series v2 → Home Rejoin → B23 → smoke → Radio B24/B25 → B-voice → B26 runner/partial → portable contract → muted Results Radio → eight-seat staging |
| ChatGPT docs consolidation (same pause window, after Cursor Next-queue docs) | `53628ae` … `871e7f6` | Roadmap consolidation, Apple-first Unity direction, plan file cleanup |

**Out of authorship scope (context only):** Cursor follow-ons after `871e7f6` (Radio leftovers `f85e339`/`42be009`, public-smoke `83da49e`, B26 matrix/Away `5c543ea`, SIGTERM `09ae420`/`bd6b0e8`, WAN `93e7546`→`d4d2c3f`). They change residual risk but are not credited as Codex work.

Sources: `AI_HANDOFF.md` + `docs/handoff-archive/2026-12.md`, `docs/plans/PROGRESS.md`, `docs/reviews/` (esp. `2026-12-01-codex-b24-voice.md`, `2026-12-01-codex-b18a-followup.md`), `docs/benchmarks/2026-12-01-b-voice-staging.md`, `docs/benchmarks/2026-12-01-b26-reconnect.md`, `docs/benchmarks/2026-12-02-b26-wan-reconnect.md`, git log/stat/diff on the ranges above.

## Assessment

Codex delivered a large, coherent Private Race packet during Claude’s pause: local tournaments on series v2, Home Rejoin, Grand Prix screens, Roadster Radio server+client with request/attempt matching, LiveKit smoke, portable Windows/Linux server contracts, and eight-seat staging numbers. Owner functional Radio confirmation and the second staging Restart pass are real progress. **Do not treat Radio or B26 as release-complete on Codex evidence alone.** Public voice and seat flags correctly stayed off. The single largest residual is still B-voice Cloud cutoff / unused-grant / device proof; Cursor later patched cutoff code, but that restage remains open. Independent review of Claude’s pause commits (`ba81ab6`, `5d053c7`) was explicitly handed to Codex and is still unfinished on the Next queue.

## Findings (ranked)

1. **Rollout blocker · Radio evidence incomplete for any public enablement.**  
   Eight-seat staging on isolated host at `815416c` recorded Start Drawing removals under 1 s, but warm Restart hit **1,029 ms** (one of eight) and only the repeat (698 ms) passed ([`docs/benchmarks/2026-12-01-b-voice-staging.md`](https://github.com/Albert-Gil/RoadsterRace/blob/5d4ba55/docs/benchmarks/2026-12-01-b-voice-staging.md)). Unused-grant and departed-token Cloud rejection were **not** proven in that packet (Codex’s own B24 self-review already called this a rollout gate). Safari/iPhone matrix and live provider-outage playability remain owner-device. **Recommendation:** keep public `VOICE_PROVIDER` off; accept P0 only after restaged Cloud gate on leftover SHAs plus hardware/outage checklist items. See Project-store checklist `internal/radio-evidence-review-checklist.md` (not in git).

2. **Major · B24 provider cleanup design left Restart variance and unused-token doubt.**  
   Landed B24 remove used `revoke_token_ts: String(seconds() + 2)` and retry-until-success per identity without a room-level clear ([`05343a5` `server/voice.ts`](https://github.com/Albert-Gil/RoadsterRace/commit/05343a5)). Staging Restart tail is consistent with slow/failed per-participant cleanup under load. Cursor later changed to `DeleteRoom` once + numeric `revoke_token_ts` + 404-as-cleaned (`f85e339`); **that is not Codex evidence** and still needs Cloud remeasure. **Recommendation:** Codex should treat leftover restage + unused probe as required acceptance of finding 2 from its own B24 review, not optional polish.

3. **Major · Process debt: Claude pause commits never got the independent review Codex was assigned.**  
   Claude’s pause entry asked Codex for an independent review of `ba81ab6` / `5d053c7` before/alongside next work ([handoff archive](https://github.com/Albert-Gil/RoadsterRace/blob/main/docs/handoff-archive/2026-12.md)). Codex proceeded to B22 local tournaments and beyond. Next queue still lists “independent review of pause commits” under P1 device/release checks. Claude was also expected to review Codex Radio on return. **Recommendation:** Codex (or Cursor on a docs/review turn) write that review before treating retention/GP server invariants as dual-agent settled; do not silently drop it.

4. **Major · Device / lifecycle Radio gates soft-open.**  
   Auto-muted lobby+Results (`48ce6cd`), owner “worked as intended” note, and Chromium LiveKit smoke (`e1a39d7` / `b9fb250`) do **not** close audible Safari/iPhone playback, permission denial on hardware, backgrounding, Bluetooth, cellular, or provider-kill-while-racing. Codex handoffs repeatedly deferred these. **Recommendation:** keep OI-3 / Radio device rows owner-owned; never promote unit or desktop smoke to device closure.

5. **Medium · Public-smoke locator regression class not closed by Codex; Cursor fix later hosted-green.**  
   `c0cdcc0` switched the release smoke to `Private Race` with `exact: true`. Accessible name later includes help/`↗` markers; Codex fixed the same class in B-voice (`f929e15`) but left public-smoke exact until Cursor `83da49e`. The immediate release run on `640a7b7` ([46809308037](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46809308037)) verified suites then **refused to publish** (`current=false` vs tip `d4d2c3f`), so its `public-smoke` **skipped**. Hosted proof landed afterward on tip `d4d2c3f` Pages [46814571043](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46814571043): publish + **`public-smoke` success** (create/join on the public site), which includes the locator fix. **Recommendation:** still share one Private Race locator helper for smoke + duel specs; avoid `exact: true` on marked buttons.

6. **Medium · B26 under Codex = runner + partial floor, not Gate B.**  
   `eee8e6e` added `bench-reconnect.mjs` and a Windows partial **70/70** token set, then stopped (telemetry review / OI-9). Away, soak, SIGTERM, WAN, and device were never Codex-complete. Cursor later recorded Linux **200/200** + lobby Away 1/1, SIGTERM drain, and WAN latency-proxy profiles (`d4d2c3f`, primary **150±40 → 200/200**); soak owner-deferred; physical cellular/OI-3 still open. **Recommendation:** when summarizing Codex’s pause, credit the harness and partial baseline only; do not imply B-reconnect Gate B closed in the Codex window.

7. **Medium · Five-minute Rejoin / all-Away / app-close evidence stayed thin across Codex UX turns.**  
   Home Rejoin (`0d7885e`) landed with browser coverage and correctly left five-minute + iPhone pending. B18a retention was Claude’s; Codex did not add matching Away×phase rate evidence while owning reconnect tooling. **Recommendation:** before calling Gate B Away language done, require repeated Away (not n=1) and at least one non-lobby Away plus app-close Rejoin on hardware (OI-3).

8. **Minor · Pages CI “stabilize” softens some assertions.**  
   `c6e408f` is mostly flake hygiene (poll after touch cancel, draw ready timeout, skip CI screenshots, lower DPR, split LAX barrier batches). Six-seat draw-call sampling now accepts fewer early unique frames on software WebGL. **Recommendation:** keep as CI pragmatism; do not cite it as stronger racing-budget proof than the pre-change probe.

9. **Accepted with notes · B22 local series v2, Rejoin, B23, portable contract, workflow filters.**  
   - `6cab5db`: in-place v1→v2 upgrade under the existing storage key, strict v2 points check, challenge/cup guards preserved — looks correct; browser/unit coverage expanded.  
   - `0d7885e`: one-tap Home reclaim / freed-seat Create+Join path is small and tested.  
   - `9377694`: schedule picker, standings/movement, intermission copy, capacity capped by GP schedule — focused + browser GP coverage.  
   - `f0dde9d` / `63f88f5`: OI-9 portable contract paths + optional iOS `duel_server` — appropriate fix for Windows hash drift; closes the contract issue that blocked B26 on Windows.  
   - `4bd9e26`: docs/handoff `paths-ignore` plus tree-equal publish when only docs moved — good anti-spam; keep the release-tree filter aligned with ignore paths.  
   No blockers found in these packets from read-only review; physical Safari still pending per project rules.

10. **Accepted · ChatGPT roadmap consolidation is docs-only and directionally clear.**  
    `525da19` removes superseded root/plan files with immutable history links, records Apple-first Unity as **direction approved / delivery design still proposed**, closes cosmetic OI-5/OI-7, and does not raise Radio or seat flags. **Recommendation:** Unity packages U0+ still need owner approval before code; ORG/Valor and commercial plan stay non-authorized. At consolidation time the Next queue still showed Codex’s partial B26 70/200 — later Cursor evidence superseded that row (expected churn).

## Cursor follow-on (not Codex authorship)

| Packet | Commits | Effect on residual risk |
| --- | --- | --- |
| P0 Radio leftovers | `f85e339`, `42be009`, `be35899` | DeleteRoom-first + unused revoke/probe + Safari freeze/pageshow; **Cloud restage still required** |
| Public-smoke locator | `83da49e` → release `640a7b7`; hosted proof on tip `d4d2c3f` | Drops `exact: true`; `640a7b7` skipped publish; tip Pages **`public-smoke` success** |
| B26 matrix/Away | `5c543ea` | Local token 200/200 + lobby Away 1/1 recorded |
| B26 SIGTERM / soak | `09ae420`, `bd6b0e8` | SIGTERM drain validated; 4 h soak **owner-deferred** |
| B26 WAN | `93e7546` → **`d4d2c3f`** | Latency-proxy 0/50/150±40/250; primary **150±40 → 200/200**; not physical cellular |

## Evidence / Checks (deepened 2026-12-01, America/Los_Angeles)

Verification seat only: **no** `AI_HANDOFF` claim; **no** LiveKit Cloud restage (owner secrets). Tip checked: `d4d2c3f` on `origin/main` (holder `none` after WAN release).

| Check | Result | Notes |
| --- | --- | --- |
| `pnpm typecheck` | **pass** | On `d4d2c3f` |
| `pnpm test` (`vitest run`) | **pass** | **129** files / **1307** tests, ~703 s, exit 0 on `d4d2c3f` |
| `pnpm build` | **pass** | On `d4d2c3f` |
| `pnpm duel:build` | **pass** | On `d4d2c3f` |
| Focused Playwright `tests/duels/paddock.spec.ts` | **pass 4/4** (~4.0 m) | `playwright.duels.config.ts`; Chromium installed locally first |
| Focused Playwright `tests/duels/radio-live.spec.ts` | **not run** | Needs `ROADSTER_LIVE_VOICE_TEST=1` + LiveKit secrets; skipped per no-restage rule |
| Pages `public-smoke` after `83da49e` | **pass (hosted on tip)** | Immediate `640a7b7` run [46809308037](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46809308037) skipped publish/`public-smoke` (`current=false` vs `d4d2c3f`). Tip `d4d2c3f` Pages [46814571043](https://github.com/Albert-Gil/RoadsterRace/actions/runs/46814571043) completed **success** (2026-12-01 21:50 America/Los_Angeles): deploy published + **`public-smoke` Create and join a room on the public site** success (locator fix included). |
| LiveKit staging / unused-grant Cloud | **not run** | Owner secrets; leftovers restage remains open |

Also read WAN evidence on `main`: [`docs/benchmarks/2026-12-02-b26-wan-reconnect.md`](https://github.com/Albert-Gil/RoadsterRace/blob/d4d2c3f/docs/benchmarks/2026-12-02-b26-wan-reconnect.md) (proxy profiles only). Handoff fold-in: Project-store addendum `internal/codex-handoff-packet-wan-fold.md` (not in git).

## Short Albert summary

Codex’s pause run shipped real Private Race product (local GP series v2, Rejoin, GP screens, Radio, contracts) with flags safely off. **Do not turn public Radio on** until Restart/unused Cloud evidence is restaged on leftover code and Safari/iPhone + outage checks land. Still owed: independent review of Claude’s pause commits. B26 credit to Codex is the runner/partial only; Cursor later closed local reconnect, SIGTERM, and WAN proxy profiles (`d4d2c3f`); soak deferred; OI-3 device open. Local tip checks all green (typecheck/test/build/duel:build + paddock 4/4). Hosted public-smoke after the locator fix is **green on tip `d4d2c3f`** (after `640a7b7` skipped publish).

## Response (by ChatGPT/Codex authors of reviewed work)

1. Accepted — keep public Radio off until Cloud connected and unused-grant evidence, Safari/iPhone and outage checks are complete.
2. Adapted — use the DeleteRoom change as the restage target. The 1,029 ms sample measures end-to-end disconnect, so it cannot assign the delay to one provider call by itself.
3. Accepted — the independent pause review is now [recorded](2026-12-01-codex-claude-pause-b18a-b22.md). It flags one live retention bug and one credential cleanup edge.
4. Accepted — the owner functional pass and Chromium data cover their specific runs. Keep physical Safari/iPhone and live outage open.
5. Adapted — verified Pages #262 passed Create and Join. Keep the localized locator fix; share a helper if the controls diverge again across fixtures.
6. Accepted — Codex contributed the runner and partial Windows baseline. Cursor's recorded loopback, SIGTERM and WAN proxy runs stand.
7. Accepted — keep the repeated/non-lobby Away axis and physical app-close under B26/OI-3. The existing lobby smoke is one trial.
8. Accepted — label the lower software-WebGL sample floor as a CI concession when citing draw-call evidence.
9. Accepted — keep the tree comparison aligned with Pages filters and retain the separate physical-device requirement.
10. Accepted — deliver native work only under the approved plan. Consolidation closed documentation items, with rollout gates retained.
