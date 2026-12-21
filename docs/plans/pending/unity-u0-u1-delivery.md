# U0.1 · Unity U0/U1 delivery plan (reference baseline and feasibility)

Status: **approved (owner 2026-12-12)**: plan written under Q27 A; Q28–Q35 all answered A (see [owner decisions](#owner-decisions-2026-12-12)). Reference device (owner 2026-12-13, Q110 A, replacing the iPhone 15 and iPad Air planned under Q31): an **iPhone 16 Pro Max** (`iPhone17,2`) on iOS 26 for U0 and U1. iPad support stays a product requirement; physical iPad checks are deferred (U1.7.2).
**U1 status 2026-12-17: U1 closed by owner approval (Q152–Q155 A).** U1.1, U1.2, U1.2.2, U1.2.3, U1.2.4, U1.3, U1.4, U1.4.1, U1.4.2, U1.5 and U1.6 are closed. See [consolidated closure](#consolidated-u141-u124-and-u142-closure-2026-12-16) and [U1.6 report](../../benchmarks/2026-12-15-u1-6-float-determinism.md). [U1.5 physical evidence](../../benchmarks/2026-12-16-u1-5-mobile-rendering.md) validated; U1.7 is closed by owner acceptance ([final evidence](../../benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16)); U1.7.1 validated, released and closed ([closure](#u171-closure-2026-12-16)); U1.8 closed (accepted with conditions), U1.9 closed and U1.9.1 closed, with iPad deferred under U1.7.2 and U1.7.3 engineering complete (corrected hosted IPA 49853817810). U1.2.1 stays deferred.
Parent: [native Unity migration](native-unity-migration.md#migration-packages-and-gates), packages U0 and U1.
Related: [NET-01 plan](../archive/net-01-contracts.md) (wire contract, race corpus), [UX-08.1 mode-parity matrix](game-mode-consolidation.md)
(absorbed by U0.8 below), [iOS test app](../../IOS_APP.md).

## Goal

- **U0** freezes what the Unity game must reproduce: one tagged reference commit, a version manifest, golden fixtures
  for drawing, offline races and tracks, documented save and service contracts, an asset inventory, a parity matrix
  and measured web performance on the owner's devices. Nothing in U0 changes rules, compiler, track versions,
  `src/core` behaviour, the live room protocol or saved formats.
- **U1** answers "can we build and run it well on iPhone and iPad?" with a bounded Unity scene and measured device
  numbers, ending with the owner approving the engine configuration and device targets. No gameplay port (that is
  U2/NET-02), no store work (U5).

## Current reference state (inventory 2026-12-12, at `141724a`)

| Contract | Current value / location |
| --- | --- |
| Rules / compiler / CPU controller | `RULES.version` 22 (`src/core/rules.ts`), `COMPILER_VERSION` 21 (`src/core/route.ts`), `COMPUTER_VERSION` 4 (`src/core/computer.ts`), `CONTACT_RULES.version` 2 |
| Tracks (10 registered, `src/content/circuits.ts`) | coastal-launch 8, orbital-launchyard 12, golden-gate 8, santa-monica 5, canyon-south-rim 3, la-nights 5, snowy-tahoe 6, capitan-yosemite 5, san-diego-fleet 6, lax 6 (`TrackDefinition` in `src/core/types.ts`) |
| Protocols | Web Colyseus `DUEL_PROTOCOL` 12 (not ported: no cross-play, Q-NET-2); native [`NET_PROTOCOL_V1`](../../NET_PROTOCOL_V1.md) `v` 1, `stateHash` 1 |
| Existing fixtures | `fixtures/net/protocol/**` (valid, invalid, 23 traces), `fixtures/net/corpus/` (46 room races). `pnpm test:legacy` compares against a git revision, not stored fixtures |
| Saves | localStorage `roadster-race.{preferences,tournament,progression,challenges,graphics}.v1`, `roadster-race-graphics-v3`, `roadster-cup-tokens-v1`, `roadster-duel-coach-v1`, seat keys, loose `roadster.*` keys; IndexedDB `roadster-race-laps` v1; series schema v2, tournament v1 |
| Tags | none yet |
| Parity matrix / feature inventory | none yet (UX-08.1 planned it "for Unity U0") |

## U0 tasks — reference baseline

Sizes as in the NET breakdown: S ≤ 1 focused session, M ≤ 2–3. Files listed are what the role may touch for that row
(approving this plan grants them). Fixture budget: all new `fixtures/reference/**` ≤ 5 MB in git, gzipped like the
NET corpus (same rule as Q-NET-8). Q56 A (2026-12-13): the budget counts bytes as committed; U0.3 and U0.4 commit gzipped
fixtures, and U0.5's plain JSON stays as approved (its decision 1 A): it uses 2.38 MB, leaving about 2.6 MB.

| ID | Role | Deliverable | Files the role may touch | Exit gate | Size | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U0.2 | Developer | Reference manifest: a tool writes `fixtures/reference/manifest.json` with every version above, circuit IDs/versions, save keys and versions, both protocol versions, `stateHash`, and content hashes of the fixture sets; a test fails when code and manifest disagree | `tools/reference-manifest.mjs`, `fixtures/reference/manifest.json`, `tests/unit/reference-manifest.test.ts` | Test green and fails on a deliberately bumped version (negative control); `pnpm typecheck`, `pnpm test`, `pnpm build` | S | none |
| U0.3 | Developer | Offline race fixtures: Solo Race vs CPU (each difficulty, fixed seeds), multiplayer local races (2–4 cars, contact ghosting), Time Trial and one tournament (points, ties, series commit) on all 10 circuits, with recoveries, hazards, Hops, ramps and crests. Per-tick `stateHash` 1, results and standings. Extends the NET corpus to the CPU controller and championship rules it does not cover | `tools/record-reference-races.mjs`, `fixtures/reference/races/**`, `tests/unit/reference-races.test.ts`, `tests/unit/reference-manifest.test.ts` (one-line rider, Q59 A); riders `src/core/computer.ts` (OI-4 comment) and `src/core/route.ts` (OI-11 (c) message), Q65 A | Replays bit-exactly in Vitest; `pnpm test:legacy` matches HEAD; coverage table in the fixture index; budget kept; the plan carries a gzipped size estimate and stops for the owner above about 1.1 MB (Q60 A) | M | U0.2 |
| U0.4 | Developer | Drawing input traces → compiler fixtures: raw timestamped pointer samples (lead-in, overshoot, lift before the line, pauses and resting finger, sector-drawing joins, wrong-way, incomplete, off-road, Hop-lane and jump traversals) with the expected compiled route, pace, hazards and validation result, on every circuit | `tools/record-drawing-traces.mjs`, `fixtures/reference/drawing/**`, `tests/unit/reference-drawing.test.ts`; OI-10 rider: `tests/unit/unity-ios-workflow.test.ts` (Q55 A) | Compiler v21 reproduces every fixture exactly; each rejection case has its expected error; budget kept | M | U0.2 |
| U0.5 | Developer | Track contract export: per-circuit versioned JSON (geometry, road edges, sections and height/width profiles, heightfields for Tahoe/Yosemite, barriers and parcels with kinds and heights, Hop lanes, jumps/crests, water openings, gate rules, `phoneDrawingSectors`) plus a JSON Schema | `tools/export-tracks.mjs`, `fixtures/reference/tracks/**`, `tests/unit/reference-tracks.test.ts` | Round-trip: loading the JSON into TypeScript gives tracks equal to the registered ones (deep-equal and identical compiled fixtures from U0.4); schema validates all 10 | M | U0.2 |
| U0.6 | Graphics | Asset inventory: every shipped model, baked prop file, environment, texture, key art, card, sound and music file with its role, source location, licence and Unity plan (import as is, re-bake, or regenerate). Lists the procedural generators (landscape, scenery workers) that exist only as TypeScript code | `docs/unity/ASSET_INVENTORY.md` (new), `docs/ASSET_RIGHTS.md` (corrections only) | Every file under `public/assets/` and every bake output is listed with a licence; Reviewer spot-checks 10 entries. Done 2026-12-13 (`fc313ae`, [inventory](../../unity/ASSET_INVENTORY.md)); the 10-entry spot-check moves into U0.11 (Q79 A); rights for the 21 recordings stay open (Q80) | S | none |
| U0.7 | Developer | Save schema reference: each localStorage key and IndexedDB store with version, fields and an example fixture; marks preferences vs progress vs records vs online identity | `docs/unity/SAVE_SCHEMAS.md` (new), `fixtures/reference/saves/**`, `tests/unit/reference-saves.test.ts` | Example fixtures load through the current readers in Vitest; migration scope follows Q34 | S | U0.2 |
| U0.8 | PM | Feature inventory and parity matrix (absorbs UX-08.1): every mode (Solo, Multiplayer, Time Trial, Tutorial, Challenges, Collection, tournaments and cups, Private Race, Grand Prix, Speed Cup, Radio), screen, setting, accessibility and device feature, with a column: U3 parity, U4 online, drop, or after U6 (GFX-01, UX-14 stay after U6) | `docs/unity/PARITY_MATRIX.md` (new), this plan | Owner approves every "drop" and "after U6" row. **Done 2026-12-13** (`13ff267`; [matrix](../../unity/PARITY_MATRIX.md), 106 `PAR-` rows; owner approved D1–D7, Q90–Q97) | M | none |
| U0.9 | Netcode | Reused service contracts: Speed Cup HTTP API and tokens (Neon), LiveKit Radio token service, `/health` and `/stats`, with endpoints, payloads, versions and example fixtures that NET-04.4–04.6 will call from Unity | `docs/unity/SERVICE_CONTRACTS.md` (new), `fixtures/reference/services/**`, `tests/unit/reference-services.test.ts` | Fixtures validated against the current server handlers in Vitest; no live service or secret touched. **Done 2026-12-13** (`f3d7534`; [contracts](../../unity/SERVICE_CONTRACTS.md), [fixtures](../../../fixtures/reference/services/README.md), 7 files, 0.15 MB; owner chose `/health` checked without a `server/` change and the manifest regenerated by its tool); its independent check is U0.11b | S | none |
| U0.10 | Owner (Developer for tooling) | Web performance reference on the owner's **iPhone 16 Pro Max** (Q31, reconciled Q110 A): frame time p50/p95/p99, memory (app process only), thermal state after 10 minutes of racing, load time and app size, for the Capacitor app. Four runs in **portrait** (owner, 2026-12-14): Newport Island and Snowy Tahoe, each at Auto and Medium. Race setup: Solo Race, 3 laps, Whole course camera. Measured at the refresh rate the device gives the page (120 Hz is not forced). **Status 2026-12-13:** Developer export done (iOS app Settings › Benchmark (U0.10), [procedure](../../benchmarks/2026-12-13-u0-10-procedure.md)); use one build (IPA #357 or newer) for all four runs. iPad is not measured (U1.7.2) **Done 2026-12-14:** the owner accepted all four [captures](../../benchmarks/2026-12-14-u0-10-baseline.md), including the documented Newport visibility interruptions and delayed Medium probe. App sizes recorded. | `docs/benchmarks/` (new record); Developer: `src/app/**` export only if needed | Record committed with device model, iOS version, build, orientation and the four exports; this is the U1 comparison baseline | S | Q31 |
| U0.10.1 | Reviewer | Independent review of the U0.10 export (`844e4c8`, `ebccef8`) and the CUP-08 fix (`3b74855`), one review file; non-blocking for the owner's runs (Q113 A) | `docs/reviews/` | Findings answered by the authors; the Swift plugin checked for data leaving the device. **Done 2026-12-14 (changes requested; F1 and F2 fixed in `3e03a2d`, accepted 2026-12-15)** | S | U0.10 export |
| U0.11 | Reviewer | Independent check of U0.2–U0.10: completeness against the manifest, fixture determinism with negative controls, round-trip claims, inventory spot checks. **Split 2026-12-13 (Q99 A):** **U0.11a** checks U0.2–U0.8 (queued now); **U0.11b** checks U0.9 and U0.10 (queued 2026-12-14). **U0.11b done 2026-12-15 (changes requested):** finding 2 (probe clocks) answered by the PM in the [review](../../reviews/2026-12-15-codex-u0-11b.md#response-by-the-authors-of-the-reviewed-work); finding 1 (missing-cup rule) is U0.11b.1, with no Reviewer re-check (Q117 A). U0.11a done 2026-12-13 (changes requested); every finding answered by the PM (U0.11a.2) and the Developer (U0.11a.1) in the [review](../../reviews/2026-12-13-codex-u0-11a.md#response-by-the-authors-of-the-reviewed-work) | `docs/reviews/` | Verdict recorded; findings answered by the authoring roles | S | U0.11a: U0.2–U0.8; U0.11b: U0.9, U0.10 |
| U0.11b.1 | Netcode | Answer U0.11b finding 1: one shared `cup-not-found` rule (HTTP 404, checked before player and run, `run-not-found` told apart by body) for the six draft, start, finish and watch operations in `SERVICE_CONTRACTS.md`, plus unknown-cup coverage for those routes (queue row 5; Q115 A, Claude Code). **Done 2026-12-15:** contract rule and per-route errors, seven `*-unknown-cup` fixture steps, a route-coverage test and the regenerated manifest hash; response 1 written in the [review](../../reviews/2026-12-15-codex-u0-11b.md#response-by-the-authors-of-the-reviewed-work) | `docs/unity/SERVICE_CONTRACTS.md`, `fixtures/reference/services/**` and `fixtures/reference/manifest.json` only if a fixture changes, `tests/unit/reference-services.test.ts` | `pnpm typecheck`, `pnpm test` and `pnpm build` pass; no `server/` change; response written in the [review](../../reviews/2026-12-15-codex-u0-11b.md#response-by-the-authors-of-the-reviewed-work) | S | U0.11b |
| U0.12 | PM + Owner | U0 gate: owner approves the parity matrix and baseline; the owner creates annotated tag `ref-u0` on the verified commit (agents cannot push tags); the PM records it here and in the [Unity plan](native-unity-migration.md#decision-log) | this plan, the Unity plan, `PROGRESS.md` | Tag visible on GitHub; manifest hashes match the tagged commit | S | U0.11, U0.11b.1 |

**U0.12 done 2026-12-15.** The owner approved the parity matrix and the U0.10 baseline (Q121 A) and created the annotated tag `ref-u0` (tag object `25dc1eb67a5df6dc16f21dd30eb1b00fdf982d20`) on `a5ec9a2be2f269af4251cef7d8d4961758a7574b`; `git ls-remote --tags origin` shows it and its peeled commit. The reference manifest and service tests passed on that tree (24 tests). The tagged tree keeps the five-second starting ghost; GAME-06 changes it afterwards.

## U1 tasks — feasibility

U1.1–U1.3 can run alongside U0 once Q28–Q33 are answered; U1.4 needs U0.3 and U0.5.

| ID | Role | Deliverable | Files the role may touch | Exit gate | Size | Blocked by |
| --- | --- | --- | --- | --- | --- | --- |
| U1.1 | PM | ADR-0012 Unity project configuration: pinned Unity version and licence (Q30), URP, IL2CPP ARM64, Input System touch, minimum iOS (Q31), repository layout (Q32), Force Text serialization, ignored `Library/`/`Temp/`/`Builds/`, binary asset policy (Git LFS only if a file exceeds what plain git handles), build path (Q28). Plus the Unity role definition text (Q33) | `docs/adr/0012-*.md`, `docs/adr/README.md`; role files only as Q33 authorizes | Done 2026-12-12 (`73f0e51`). Owner accepted [ADR-0012](../../adr/0012-unity-ios-baseline.md) and the [Unity role](../../roles/unity.md) | S | Q28–Q33 |
| U1.2 | Unity, Owner, Reviewer (Q33) | **Done 2026-12-15** ([closure record](#u12-and-u122-closure-2026-12-15)). Skeleton, pure C# assembly and unsigned iOS workflow already implemented. Q128 A: prefer the U1.2.2 Windows export + hosted Xcode route; original owner Mac route remains an optional fallback. | `unity/**`, `.github/workflows/unity-ios.yml`, `.gitignore` | Actual unsigned IPA from U1.2.2 or original Mac build installs and launches on iPhone via Sideloadly; independent Reviewer confirms build evidence, IPA and pipeline do not expose secrets/licence files. Full hosted Unity CI is U1.2.1. | M | U1.1; U1.2.2 for hybrid route |
| U1.2.1 | Unity | Hosted CI green: the U1.2 workflow builds the unsigned iOS app on a GitHub-hosted macOS runner, licence activated only through a supported method the owner provisions in GitHub Secrets (ADR-0012 hosted preflight). Waiting list, not queued (Q47 A) | `.github/workflows/unity-ios.yml`, `unity/**` only if the build needs it | CI green on `main`; Reviewer confirms no secrets or licence files in git, logs or artifacts | S | U1.2; a supported unattended Personal activation |
| U1.2.2 | Unity | **Done 2026-12-15** ([review](../../reviews/2026-12-15-claude-u1-2-2.md): accept). Hybrid Windows Unity export and GitHub-hosted Xcode-only compilation (Q128 A; details below) | `unity/**`, `.github/workflows/unity-ios-hybrid.yml` (new), focused build/workflow tests in `tests/unit/` with owner-approved scope for this task | Clean export and tests on Windows; secure transfer; unsigned ARM64 IPA and sanitized evidence from actual hosted compilation; no Unity activation or paid service on runner | M | U1.2 skeleton implemented, U1.1 |
| U1.2.3 | Unity (Codex, GPT-6.2 Sol High) | Follow-up to the two P2 findings of the [U1.2.2 review](../../reviews/2026-12-15-claude-u1-2-2.md#findings): F1 exchange cleanup, F2 missing regression tests ([scope and gate](#u123--exchange-cleanup-and-regression-tests)) | `unity/Tools/**`; `unity/README.md` (evidence lines); the response section of that review | See [gate](#u123--exchange-cleanup-and-regression-tests) | S | U1.2.2 |
| U1.2.4 | Unity (Claude Code) | **Closed 2026-12-16** (engineering gates met; OI-16 stays open). Relay transfer retry (OI-16 triggered twice: runs 49591996623 and 49648579978): bounded retry of the `peer-download` step in `message()` ([scope](#u124--relay-transfer-retry-oi-16)) | `unity/Tools/**`; `unity/README.md` (evidence lines); `.github/workflows/unity-ios-hybrid.yml` only if the retry needs it; `docs/OPEN_ISSUES.md` OI-16 row | See scope | S | U1.2.3 |
| U1.3 | Unity | Device diagnostics in the skeleton: in-app capture of frame times, memory, thermal state, cold launch time, exported to a file the owner can share, matching U0.10's fields | `unity/**` | Agent: applicable tests pass and one hybrid IPA is built. Owner: installs it and shares one export from the iPhone 16 Pro Max with every field filled or marked unavailable (iPad deferred, U1.7.2). The row stays open until that export is recorded | S | U1.2 |
| U1.4 | Unity | Bounded feasibility scene, Newport Island: road, gate, barriers and parcels from the U0.5 JSON; the roadster model; one and four cars replaying recorded positions from a U0.3 fixture (rendering only, no C# simulation yet); fixed whole-course camera fit in the safe area; Thrust and Hop pads at their sizes with independent touch ownership; drawing capture that writes U0.4 trace format; engine, thrust and Hop sounds | `unity/**` | Runs on the iPhone 16 Pro Max in both orientations, with safe-area framing checked and reported separately (neither was reported for U1.2; iPad deferred, U1.7.2, Q110 A); a captured trace compiles in the TypeScript compiler (U0.4 test harness) with the same timestamps; multitouch: two simultaneous pads plus drawing never cross-assign | M | U1.3, TOOL-01.4, U0.3, U0.5 |
| U1.4.1 | Developer (Claude Code) | **Closed 2026-12-16** (validated). Add the `positions` trace to the existing `solo-normal-snowy-tahoe-1l` race fixture, as Newport Island already has, so Unity can replay four cars there. No `src/` change ([why](#newport-and-tahoe-scope-reconciled-2026-12-15)) | `fixtures/reference/races/**`, its generator in `tools/`, the manifest and its tests in `tests/unit/` | State hashes, routes and summary of every race unchanged; manifest regenerated; fixture budget kept; `pnpm typecheck`, `pnpm test`, `pnpm build` | S | U0.3 |
| U1.4.2 | Unity (Claude Code) | **Closed 2026-12-16** (owner disposition; separate physical results not supplied). Load Snowy Tahoe into the U1.4 scene from its U0.5 JSON and replay the U1.4.1 trace. Measurement scene only: reuse U1.4 code, no new controls, drawing or audio work | `unity/**` | Tahoe renders and replays one and four cars on the iPhone 16 Pro Max in the fixed whole-course view; Newport unchanged | S | U1.4, U1.4.1 |
| U1.5 | Graphics (Codex CLI, GPT-6.3 Astra Medium) | **Closed 2026-12-16 (validated)** ([six physical exports, verified build and results](../../benchmarks/2026-12-16-u1-5-mobile-rendering.md)). URP mobile configuration for the Newport Island and Snowy Tahoe scenes: shadows, resolution scale, MSAA, road/car/water materials, batching; a first mapping of Low/Medium/High tiers; screenshots against the web reference at the same camera | `unity/**` (render settings, materials, shaders); `docs/benchmarks/` (PM evidence) | Scene draw calls and frame times recorded per tier on device; visual comparison attached; no new art direction (after U6 rule) | M | U1.4, U1.4.2 |
| U1.6 | Netcode | **Done 2026-12-15** ([report](../../benchmarks/2026-12-15-u1-6-float-determinism.md)). Owner approved the plan 2026-12-15: own Linux workflow `unity-math-probe.yml` instead of a job in the U1.2 workflow (Q144 A), V8 column added (Q145 A). Early float-determinism smoke probe: the math operations the simulation uses (sqrt, trig, atan2, fused paths) run in the pure C# assembly under IL2CPP ARM64 on the iPhone 16 Pro Max (iPad deferred) and under .NET on Linux CI; bit comparison report. Informs Q-NET-4 early; NET-02.3 remains the real test | `unity/**` (test assembly), CI job in the U1.2 workflow | Report in `docs/benchmarks/`; any mismatch flagged to the owner before NET-02 starts | S | U1.2 |
| U1.7 | Owner | **Closed 2026-12-16 by owner acceptance** ([final evidence](../../benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16)); four capped records, corrected-build Tahoe native-max 118.578 FPS for 732.523 s, two ink proxy captures (39/59 strokes), 138.1 MB installed App Size on original build, shorter rests accepted and supplemental control omitted. Rendering-only and no display-latency claim. Device measurement run of U1.4/U1.5 on the iPhone 16 Pro Max (the U0.10 device) with the same procedure, portrait orientation and four configurations (Newport Island and Snowy Tahoe, each at the Unity tiers that U1.5 maps to the web's Auto and Medium; the four-car replay looped for at least ten minutes, Whole course view; U1 has no C# simulation, so this is not a three-lap Solo Race and the record must label it [rendering-only](#newport-and-tahoe-scope-reconciled-2026-12-15)): frame pacing, memory, thermals after 10 minutes, app size, cold launch, touch-to-ink latency (slow-motion video or in-app timestamps). **Notes (Q110 A):** cap Unity at 60 fps (WKWebView normally runs the web page at 60, see the procedure) and also record one uncapped run; compare memory as Unity's single process against the web app's process only, because the web figure is not a total (WebContent and GPU processes are not readable; a total needs Xcode Instruments) | `docs/benchmarks/` (record via the PM or Unity role) | Record committed beside the U0.10 web numbers | S | U1.5, U0.10 |
| U1.7.1 | Developer | After U1.7 (Q111 A): remove the temporary U0.10 tooling: the Settings › Benchmark row, `src/app/benchmark*.ts`, the `PerfProbe` plugin in `ios/App/App/SceneDelegate.swift`, the sampler additions if unused, the `roadster-u010-benchmark` save fixture and its manifest, test and `SAVE_SCHEMAS.md` entries. **Closed 2026-12-16** on removal `fde63b9`, green required checks and hosted runs 49896388393/49896388197; [closure](#u171-closure-2026-12-16). One-off owner permission for SAVE_SCHEMAS.md recorded by Developer | `src/app/**`, `src/ui/panels/settings.ts`, `src/presentation/race-sampler.ts`, `ios/App/App/SceneDelegate.swift`, `fixtures/reference/**`, `tests/unit/**`, `docs/unity/SAVE_SCHEMAS.md` (one-off permission needed then) | `pnpm typecheck`, `pnpm test`, `pnpm build`, `pnpm test:legacy`, unsigned IPA build green | S | U1.7 |
| U1.7.2 | Owner | Deferred: physical iPad checks (U0.10 and U1.7 repeated) once an iPad is available; iPad support remains a product requirement (parity matrix PAR-067) | `docs/benchmarks/` | Record beside the iPhone numbers, or an owner decision to set a floor at U5 | S | U1.7 |
| U1.7.3 | Unity | **Engineering complete 2026-12-16.** `8dd6fec` adds `capped-60` default, `native-max` diagnostic and exported requested rate, plus input-to-ink update/render-submission proxy (not display latency); `25f229e` enables ProMotion and pins configuration in a test. [run 49853817810](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49853817810) passed; build `unity-0.1.0-312afb16`. Run 49848901873 is superseded (ProMotion disabled). [Evidence and owner procedure](../../../unity/README.md#u173-maximum-refresh-diagnostic-and-ink-submission-proxy). | `unity/**` | Engineering gate met (100 EditMode, 16 PlayMode, typecheck/test/build per engineering record; corrected hosted run all three jobs green; IPA plist true per committed inspection). Owner supplied separate U1.7 runs; see closure evidence (118.578 effective Update FPS and CPU-side proxy, not display latency). | S | U1.5 |
| U1.8 | Reviewer | Independent check of U1.1–U1.7: configuration, CI hygiene, measurement method and claims | `docs/reviews/` | **Closed 2026-12-16:** [accepted with conditions](../../reviews/2026-12-16-claude-u1-8.md); PM answered F1–F5, F7, F8, F10 | S | U1.7 |
| U1.9.1 | Unity | **Closed 2026-12-17 (PM):** correction `d90b2ca` verified (procedure marked historical, U1.7 closure linked, stale wording removed, [F9 answered](../../reviews/2026-12-16-claude-u1-8.md#response-by-the-authors-of-the-reviewed-work)). Docs only (U1.8 F9): mark the `unity/README.md` U1.7.3 owner procedure and stale line 92 historical, link the [U1.7 closure](../../benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16); write the author response to F9 | `unity/README.md`, review response | Read-back shows no pending-status wording; no code change | S | U1.8 |
| U2.0 | Unity | **Engineering closed by PM 2026-12-17** ([record](unity-u2-evidence.md#u20-engineering-closure-2026-12-17)); F6 answered. Hosted Unity Xcode and physical timing check (U2.0.1) and first-stable-frame measurement readiness (U2.0.2) block only U2.1-G. Instrumentation before U2.1-G (U1.8 F6): Frame Timing Stats with CPU/GPU frame time p50/p95; missed-frame counts over 1.5 target periods; ten-minute probe anchored to each run; timestamps for frames over 100 ms; author response to F6; also p99 frame interval, memory-warning count and footprint sampling for [Q157](unity-u2-delivery.md#u21-g-gate). See the [U2 plan](unity-u2-delivery.md) | `unity/**` | EditMode tests; exports carry the new fields; U1.7 export compatibility kept | M | U1.9 |
| U2.1-G | PM + Owner (Unity runs) | **Mandatory gameplay performance gate before U3; thresholds approved Q157 A 2026-12-17, detail and dependencies in the [U2 plan](unity-u2-delivery.md#u21-g-gate)** (U1.8 F1, F4): U1.7 protocol (12 min, Tahoe Medium, four cars, portrait, ProMotion-on `capped-60`) with the ported C# simulation and CPU drivers, not replayed trajectories. Evidence: frame timing, CPU/GPU timing, ten-minute memory, thermal, cold launch (U1 baseline 2609–2775 ms), first stable frame; compare with U1 rendering budgets and U0.10 web Tahoe Medium (48.3 fps) | `docs/benchmarks/` | Owner decision recorded; failure blocks U3 | M | U2.0, U2.0.1/.2, NET-02.3.3, U2.2.3 |
| U1.9 | PM + Owner | **Closed 2026-12-17: owner approved Q152–Q155 A** ([record](#u19-record-pm-2026-12-16)). U1 gate: PM summarizes measured targets (frame time, memory, thermal, size) and the proposed configuration; **owner approves engine configuration and device targets**. Then the PM queues NET-02.1 and writes the U2 plan (U2.1) | this plan, the Unity plan, `PROGRESS.md` | Owner approval recorded in the decision log | S | U1.8 |


## U1.2.2 — hybrid iOS build

**Approved by owner 2026-12-15 (Q128 A).** Prefer the hybrid route so the owner can work from Windows and an iPhone alone. The hosted runner is still macOS; Windows never compiles or signs the final iOS binary. See [Unity 6.3 iOS setup](https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/iphone/getting-started/ios-environment-setup) and [GitHub-hosted runners](https://docs.github.com/en/actions/reference/runners/github-hosted-runners).

Implementation (Unity role, Claude Code; use the relevant Unity skills/plugin and existing build tests):

1. Provide a PowerShell command/script for a clean, pinned `main` checkout with activated Unity Personal 6000.3.30f1 and iOS Build Support. Run EditMode/PlayMode tests, export the Xcode project using the existing C# entry point, validate exit codes and absence of tracked-file changes, and create a fresh bounded archive with the originating commit and SHA-256. Include all required generated IL2CPP tooling/resources and verify cross-host executability; do not assume a Windows export is self-contained.
2. Select a supported, authenticated, temporary transfer mechanism. Investigate GitHub-native private staging (e.g. draft release asset with least-privilege access) first; verify actual permissions and retention before using it. The [Actions artifacts REST API](https://docs.github.com/en/rest/actions/artifacts) lists/downloads/deletes artifacts but does not provide a general local upload endpoint. Do not commit generated output, publish a release or plaintext generated source to the public repository, use unsupported runtime-token tricks, expose the owner's PC as a public self-hosted runner, or provision credentials/storage/paid services without further owner approval. If no safe zero-cost transfer is available, stop at this gate and present the smallest owner decision needed. No raw export or logs in public Actions artifacts.
3. Add a separate manual, exact `refs/heads/main`, owner-authorized Xcode-only workflow using a standard GitHub-hosted ARM64 macOS runner with Xcode 26.x and iPhoneOS 26.x SDK. Keep the existing full Mac script and inactive U1.2.1 workflow intact; reuse their validated app-check/packaging logic where practical. Validate archive digest, expected commit and layout, reject path traversal/unsafe links, check disk and toolchain, restore required executable bits safely, isolate transfer credentials from compilation, and fail closed. Use least privilege, pinned trusted actions, no signing/Unity Hub/licence material, no arbitrary download URL or untrusted code trigger. Avoid Unity installation unless proven necessary and approved.
4. Compile Release unsigned with Xcode, check bundle ID, iOS floor, ARM64 executable and UnityFramework, absence of signing/provisioning material, then package the IPA. Publish only the validated unsigned IPA and fresh sanitized fixed-stage evidence (short retention); keep raw diagnostics private, never upload them to this public repo. Record commit, tool versions, archive/IPA SHA-256 and test outcomes via safe provenance. Follow the previous U1.2 review's stage/code-only log discipline.
5. Run focused script/workflow regressions (including malicious archive, hash/commit mismatch, wrong ref, secret-marker logging and failure freshness), typecheck, unit and build checks; perform actual Windows export and hosted compile. Record untested items and measured disk/size/usage. Owner checks quota before execution and no spending is authorized. If cross-platform IL2CPP or runner capacity fails, report exact failure before proposing a workaround.

**Exit and handoff:** on a real passing hybrid build, queue U1.2 owner install/launch on iPhone 16 Pro Max and independent Codex review of the new workflow, transfer, sanitized evidence and IPA (review may be needed before any credentialed run). Keep the original Mac route optional; do not mark U1.2 complete on export or CI alone. U1.3/U1.4/U1.6 retain their U1.2 dependency; U1.2.1 remains separately deferred. No gameplay, web client, Render, Pages or product-rule changes.

## U1.2 and U1.2.2 closure (2026-12-15)

Closed by the PM on the owner's instruction. Each gate and its source:

| Gate | Evidence |
| --- | --- |
| Hybrid build | [Run 49551425796](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49551425796) on `c6bf295` passed; unsigned IPA SHA-256 `862cd4183e8ec3d6372abbdce460b1c41928e8ad9d0631d7af9ced6e2ebc8528`; hosted artifact digest `sha256:5f4be8d5b629b9746f8a914592f1223513af3c9a82ccba84c0496b77bebcafd1` (expires 2026-12-16; the owner keeps a local copy). [Build evidence](../../../unity/README.md#u122-build-evidence) |
| Independent review | [Accept](../../reviews/2026-12-15-claude-u1-2-2.md), no P0/P1. Two non-blocking P2 findings go to U1.2.3 |
| Physical install and launch | **Owner-reported** 2026-12-15 on the iPhone 16 Pro Max |

**Not reported, so not passed:** orientation, safe area, the iOS version, touch, performance and thermals. U1.3, U1.4 and
U1.7 cover them. No iPad check was made (U1.7.2).

The Windows export plus hosted Xcode build is the standard route. The full Mac build stays an optional fallback, and
hosted Unity activation (U1.2.1) stays deferred. The Q128 limits still apply.

## U1.2.3 — exchange cleanup and regression tests

Small follow-up; it blocks nothing formally, but runs first because U1.3 reuses this pipeline.

- **F1.** After a successful receive, require each exchange artifact exactly once in the listing before deleting. On the
  failure or timeout path, wait for the run to complete, or cancel it, before listing. If absence cannot be confirmed, end
  with `FAIL stage=exchange-cleanup`. Never delete the IPA artifact.
- **F2.** Behavioral tests for every surviving mutation: M1, M8, M9, M10, M11, M12 and M14. The review's text says six
  survive, but its table and list name these seven; cover all seven. Change production code only where a test needs a small
  seam, such as an exported `context()` helper.

**Gate:** each of the seven mutations makes the suite fail; tests cover a missing, duplicate and late exchange artifact;
existing tests, `pnpm typecheck`, `pnpm test` and `pnpm build` pass; both findings are answered in the review. No
hosted run: the U1.3 build is the live check. No workflow permission, credential or route change.

## U1.2.4 — relay transfer retry (OI-16)

Q147 A (2026-12-16). OI-16 recurred in run 49648579978 (`peer-download` failed before compilation; the same export passed in run 49649390989). Scope: retry only the download step, at most three attempts with a short pause, keep the run id and the relay log lines of every attempt, fail loudly after the last. Add unit tests with a negative control (a permanent failure still fails; a one-off failure succeeds). No change to cleanup, keys or exchange format. Gate: tests pass, one hosted hybrid run is green, OI-16 row updated (kept open until a retry fires and recovers, or 30 days pass without a transfer failure, through 2027-01-15; see OI-16).

## U1.2.3 and U1.3 closure (2026-12-15)

Closed by the PM on the owner's answers (Q141 A, Q142 A, Q143 A).

| Item | Gate | Evidence |
| --- | --- | --- |
| U1.2.3 | Seven surviving mutations caught (plus eight on the new cleanup); missing, duplicate and late artifacts covered; repo checks pass; review answered | `06fb5c4`; [review response](../../reviews/2026-12-15-claude-u1-2-2.md#response-by-the-author-of-the-reviewed-work). Live check: the U1.3 build, [run 49593958562](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49593958562), cleaned up on the success path |
| U1.3 | Tests pass, one hybrid IPA built, owner's export from the iPhone 16 Pro Max recorded with every field filled or marked unavailable | Hybrid IPA from run 49593958562; [device evidence](../../../unity/README.md#u13-device-evidence-owner-iphone-16-pro-max) and the raw exports in `unity/Evidence/u1-3/`. 14.1 min run: p95 16.842 ms, p99 16.925 ms, 2 frames over 20 ms, thermal nominal, footprint flat at 259 MiB, cold launch 2,658 ms. 10 web-only fields unavailable |

- **One device (Q141 A).** U1.3 closes on the iPhone 16 Pro Max alone; the iPad export stays U1.7.2.
- **iOS version (Q142 A).** The device ran iOS 27.2.1 while U0.10 and Q31 name iOS 26. Numbers are per device, so U0.10 is
  not re-baselined; U1.4 and U1.7 comparisons against the web baseline carry this note.
- **Relay failure (Q143 A).** The one-off `peer-download` failure in run 49591996623 is deferred as
  [OI-16](../../OPEN_ISSUES.md), triggered by a second occurrence.
- **Not covered.** No landscape export was taken (owner report only: the overlay stays on screen in both landscapes);
  U1.4 and U1.7 repeat orientation checks.

## Consolidated U1.4.1, U1.2.4 and U1.4.2 closure (2026-12-16)

| Item | Disposition | Committed evidence |
| --- | --- | --- |
| U1.4.1 | Validated and closed | `f06d100`: four-car Tahoe positions every two ticks through tick 1,996; 26 other race files byte-identical; Tahoe routes, presses, state hashes and summary unchanged; manifest regenerated. Race fixture total 619,174 of 1,153,434 bytes. Reference race/manifest tests 51/51; pnpm typecheck, test (1,792 passed, 19 skipped), build passed. [Fixture record](../../../fixtures/reference/races/README.md). |
| U1.2.4 | Validated and closed; OI-16 remains open | `7849749`, evidence `9f034e3`: 49/49 hybrid tests, 12 mutations caught, hosted [run 49702375268](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49702375268) authorize/transfer/build green; cleanup confirmed in committed evidence. No live retry fired. [Evidence](../../../unity/README.md#u124-relay-retry-evidence-oi-16). |
| U1.4.2 | Closed by explicit owner acceptance on 2026-12-16 | Bake `c957f29`, scene/tests/captures `64a9286`, evidence `5067979`; Editor 102/102, Windows export 89 EditMode and 13 PlayMode, 464-event round-trip, 49 hybrid tests, pnpm typecheck/test/build/legacy passed; hosted [run 49708320202](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49708320202) green on first attempt. [Acceptance and build record](../../../unity/README.md#u142-iphone-16-pro-max-acceptance). No individual physical check results, device diagnostics JSON or other exports supplied for this acceptance. |

The owner disposition closes the U1.4.2 physical acceptance gate administratively; it is not a claim that each physical procedure step was independently evidenced. At that closure U1.5 was assigned next; its per-tier gate has since been validated ([U1.5 evidence](../../benchmarks/2026-12-16-u1-5-mobile-rendering.md)). U1.7 remains a rendering-only comparison, U1.7.1 waits on it, U1.7.2 stays deferred, and U1.8 and U1.9 remain required. [OI-16](../../OPEN_ISSUES.md) retains its approved observation criteria; no other issue disposition changes.

## U1.5 closure (2026-12-16)

Engineering `5901f2c`, visual comparison and hosted Xcode run 49775786390 passed; six physical exports on iPhone 16 Pro Max match the downloaded IPA's GUID prefix and app version. [Raw evidence, selection, frame times, draw calls, memory, thermals and limits](../../benchmarks/2026-12-16-u1-5-mobile-rendering.md). All six configurations measured (59.7–60.0 fps, peak total calls 55–64). Medium stays provisional; High is a candidate pending sustained tests. No gameplay or sustained thermal claim. U1.7 is the next owner verification ([procedure](../../benchmarks/2026-12-16-u1-7-procedure.md)); U1.7.3 has supplied the max-refresh control and optional CPU-side latency proxy; use corrected run 49853817810 for the remaining owner measurements. Preserve U1.7.1, U1.7.2, U1.8 and U1.9, and all outstanding technical issues.

## Newport and Tahoe scope (reconciled 2026-12-15)

U1.4 builds only Newport Island, while U1.7 compares Newport and Snowy Tahoe with the U0.10 web numbers. Two more gaps:
only `solo-normal-coastal-launch-1l` has the position trace a replay needs, and U1 has no simulation to run a three-lap race.

- U1.4 stays Newport-only and waits for none of the Tahoe work.
- U1.4.1 (trace) and U1.4.2 (scene) add Tahoe before U1.5. Tahoe is kept because it was the slower web case in the
  [U0.10 baseline](../../benchmarks/2026-12-14-u0-10-baseline.md).
- U1.7 measures looped replays. Results are **rendering-only**: the web figures include simulation and CPU drivers, so U1.7
  cannot claim a like-for-like speed-up. A full comparison waits for the native simulation (U2).

## Owner decisions (2026-12-12)

All eight questions answered with the recommended option A. Spending in U0/U1: none.

- **Q28 A** builds on GitHub-hosted macOS runners, Unity licence in GitHub secrets; own Mac only as the U1.2 fallback.
- **Q29 A** Apple Developer Program at U5; free Apple ID 7-day sideloads until then.
- **Q30 A** current Unity 6 LTS, pinned exactly in ADR-0012, Unity Personal.
- **Q31 A** reference devices **iPhone 15** and **iPad Air** (iOS 26; record the exact iPad Air generation and iOS build in U0.10); device/iOS floor set at U5. **Reconciled 2026-12-13 (Q110 A):** neither device is available, so the only physical reference device for U0 and U1 is an iPhone 16 Pro Max (`iPhone17,2`, iOS 26); iPad stays a product requirement with physical checks deferred (U1.7.2); the original wording is kept.
- **Q32 A** Unity project in this repository under `unity/`.
- **Q33 A** new Unity role; the PM writes `docs/roles/unity.md`, its row in `docs/roles/README.md` and `.claude/agents/unity.md` in U1.1.
- **Q34 A** U0.7 documents web saves only; transfer decided at U5.
- **Q35 A** ORG and Valor stay outside U0, deferred (UX-09, UX-10).

### Questions as asked

| Q | Question | Options |
| --- | --- | --- |
| Q28 | How are iOS builds made? | **A (recommended):** GitHub-hosted macOS runners, as the current `ios.yml` does, with the Unity licence in GitHub secrets; a Mac of your own optional for debugging. **B:** your own Mac (which?). **C:** Unity Build Automation (paid credits). Unity's CI licence activation for Personal is confirmed in U1.2; if it fails, U1.2 falls back to B |
| Q29 | Apple Developer Program ($99/year)? | **A (recommended):** enroll at U5 for TestFlight; keep free Apple ID 7-day sideloads through U1–U4 as today. **B:** enroll now |
| Q30 | Unity version and licence? | **A (recommended):** the current Unity 6 LTS release at U1.2, pinned exactly, on Unity Personal (no cost; confirm Personal eligibility terms at U1.1). **B:** Unity Pro (paid seat) |
| Q31 | Which devices are the test and reference devices? | Tell the PM your iPhone and iPad models and iOS versions. **A (recommended):** these two define U0.10/U1.7 targets; the supported device and iOS floor is set at U5. **B:** set a floor now |
| Q32 | Where does the Unity project live? | **A (recommended):** this repository under `unity/`, so one `main`, one turn and one review flow cover web and native. **B:** a separate repository (needs its own handoff and claim rules) |
| Q33 | Unity role? | **A (recommended):** a new Unity role owning `unity/**` and the Unity CI workflow; the PM writes `docs/roles/unity.md`, its row in `docs/roles/README.md` and `.claude/agents/unity.md` in U1.1 (files the PM does not own today). Preferred agents follow Q20: Claude Code for C#, architecture and diagnostics; Codex for URP and visual work (U1.5). **B:** you or another agent write the role |
| Q34 | Web saves in the native app? | **A (recommended):** U0.7 documents them only; the migration decision stays in U5 (records and tours would be version-invalidated anyway). **B:** plan a transfer of collection/medals now |
| Q35 | ORG and Valor (UX-09, UX-10)? | **A (recommended):** outside U0; they stay deferred until you identify them. **B:** identify them now so U0.8 maps them |

Spending under the recommended answers: none in U0/U1.

## Next queue (adopted 2026-12-12)

The order of work lives only in [PROGRESS](../PROGRESS.md#next-queue), the single tracker (owner Q54 A, 2026-12-13).
The queue copy kept here until then is at
[`7313028`](https://github.com/Albert-Gil/RoadsterRace/blob/73130281b457a10574386b52a14743b43e8cf4a8/docs/plans/pending/unity-u0-u1-delivery.md#next-queue-adopted-2026-12-12).
Standing rules for the U0/U1 rows:

- Every row that adds a fixture set under `fixtures/reference/` (U0.3, U0.4, U0.5, U0.7) regenerates the manifest
  (`node tools/reference-manifest.mjs`), keeps `tests/unit/reference-manifest.test.ts` green and stays within the budget
  above (Q56 A).
- U0.4 and U0.3 also run their fixtures against tracks loaded from the U0.5 contract (`contractToTrack` in
  `tools/track-contract.ts`).
- U1.3, U1.4 and U1.6 depend on U1.2, not on the hosted CI build U1.2.1 (Q47 A). Hosted activation stays blocked until
  a supported method exists; only the owner provisions credentials in GitHub Secrets.
- Riders on Developer rows: OI-4 (comment-only, on U0.3 with OI-11 (c), Q42 A, Q65 A) and OI-10 (U0.4, Q55 A; done in
  `1f9f3df`). U0.4 done 2026-12-13 (`1f9f3df`): [drawing fixtures](../../../fixtures/reference/drawing/README.md), 1.30 MB
  committed, leaving about 1.3 MB of the budget for U0.3 and U0.7; see
  [PROGRESS](../PROGRESS.md#next-queue).
- U0.3 also adds `fixtures/reference/drawing` to the `arrayContaining` list in
  `tests/unit/reference-manifest.test.ts` (Q59 A). Its plan estimates the gzipped size first and stops for the owner
  above about 1.1 MB, leaving room for U0.7 (Q60 A).
  **Done 2026-12-13:** [race fixtures](../../../fixtures/reference/races/README.md), 0.6 MB committed (27 races, lean set: `normal` on all ten circuits, `easy` and `hard` on the five with a ramp, crest, deck or Hop lane; the full 10 × 3 matrix was estimated at about 0.8 MB and not recorded), leaving about 0.7 MB of the 5 MB budget for U0.7; riders OI-4 and OI-11 (c) fixed; the `arrayContaining` list now names `drawing` and `races`.
- U0.7 done 2026-12-13: [save schema reference](../../unity/SAVE_SCHEMAS.md) and [save examples](../../../fixtures/reference/saves/README.md), 24 KB committed (about 0.68 MB of the 5 MB budget left). Owner answers for its plan: Q-A A, the five readers that cannot be imported (four inline in `src/main.ts`, `loadTokens` in `src/cup/client.ts`) are documented only, with their source text pinned in `tests/unit/reference-saves.test.ts`; Q-B A, the lap record example is synthetic; Q-C yes, the `arrayContaining` list also names `saves`. No `src/` change.
- U0.8 recorded the U0.4 drawing-copy findings OI-11 (a) and (b) as "fix in Unity" rows PAR-071 and PAR-072 (Q58 A); the OI-11 row is deleted (Q90–Q97).
- U0.11 includes U0.6's 10-entry inventory spot-check (Q79 A), as it does the independent checks of U0.3 and U0.4.
  Q99 A (2026-12-13) splits it: U0.11a covers U0.2–U0.8, including the U0.7 and U0.8 checks, and does not wait for
  U0.9 or U0.10; U0.11b covers U0.9 and U0.10. U0.12 needs both.

## Owner decisions (2026-12-13, Q53–Q57)

All answered with the recommended option A. Q53 OI-3 row deleted and OI-3.1–OI-3.4 closed as superseded. Q54 the queue
copy above is replaced by a link. Q55 new [OI-10](../../OPEN_ISSUES.md) (Windows line endings break a regex in
`tests/unit/unity-ios-workflow.test.ts`) is fixed as a rider on U0.4, which may also touch that test file. Q56 the
fixture budget counts bytes as committed (above). Q57 U0.7 takes the free Next-queue row; U0.9 still waits.

## Owner decisions (2026-12-13, Q58–Q61)

All A. Q58 the U0.4 drawing-copy findings become [OI-11](../../OPEN_ISSUES.md): the unreachable arrow message and the
curved-gate `lift-too-early` copy go to U0.8 as "fix in Unity"; only the stale, unreached "12 metres" message in
`src/core/route.ts` is corrected on the web, as a rider with OI-4. Q59 U0.3 carries the manifest-test rider. Q60 U0.3
estimates its size and stops above about 1.1 MB. Q61 U0.9 takes Next-queue row 8.

## Owner decisions (2026-12-13, Q87–Q89)

All A. Q87 U0.8 aims for the whole matrix in one session. Q88 matrix rows use the prefix `PAR-`. Q89 the owner approves
"drop" and "after U6" rows by group (D1–D7 in the [matrix](../../unity/PARITY_MATRIX.md#decisions-for-the-owner)); the
PM records each answer as Q90 onward and then deletes the [OI-11](../../OPEN_ISSUES.md) row (its (a) and (b) are PAR-071
and PAR-072, "fix in Unity").

## Owner decisions (2026-12-13, Q90–Q97)

All A. The owner approved the seven decision groups of the [parity matrix](../../unity/PARITY_MATRIX.md#decisions-for-the-owner):
Q90 D1 (drop web hosting, stale-build reload, zoom guard and web dev tools; the Capacitor wrapper stays until U6), Q91 D2
(drop the WebGL/WebGPU renderer switch), Q92 D3 (Ultra tier after U6), Q93 D4 (drop the `?theme=graphite` toggle), Q94 D5
(GFX-01 and UX-14.1–14.4 after U6), Q95 D6 (the very-long-term plans after U6), Q96 D7 (leaderboards and accounts, public
Radio, haptics, in-app reduced-motion toggle, extra seats, public Grand Prix after U6). **Q97:** "drop" and "after U6"
mean not ported to Unity; the web client keeps its current version and features unchanged until U6 cutover. U0.8 is done;
the independent check of the matrix is part of U0.11.

## Owner decision and open question (2026-12-13, Q79–Q80)

**Q80 answered 2026-12-13:** the owner holds an ElevenLabs licence for the 21 recordings; the terms are not in the
repository. Remaining: before U5 the owner confirms the plan covers native distribution, and a Graphics turn records the
plan name and date in `docs/ASSET_RIGHTS.md` (option A, as put below). **Q108 A (2026-12-13): tracked as task U5.1** (Owner, before U5 starts): confirm the ElevenLabs plan covers distribution in a native app and tell the PM the plan name and date; Graphics then records them in `docs/ASSET_RIGHTS.md`. Not queued until U5 is near. The text below is the original question.

Q79 A: U0.6 closes on its inventory; the Reviewer's 10-entry spot-check is part of U0.11. **Q80 (was open):** the repository
has no verified licence or account terms for the 21 owner-supplied recordings (`public/audio/*.mp3`). Options put to
the owner: (A) the owner states their source and terms, and a later Graphics turn records them in
`docs/ASSET_RIGHTS.md` and the inventory; (B) settle before U5 (App Store distribution); (C) replace them with CC0 or
new audio in Unity after U1. Sideloaded testing is unaffected. PM check 2026-12-13: all 21 WAV masters are present on
the owner's machine in the git-ignored `artifacts/audio/source/`, as are `asset-sources/kenney` and
`asset-sources/polyhaven`; the inventory's "availability unverified" note can be corrected by the next Graphics turn.

## Owner decision (2026-12-13, Q65)

A. No queued Developer row was sure to edit `src/`, so U0.3 fixes [OI-4](../../OPEN_ISSUES.md) (comment in
`src/core/computer.ts`) and [OI-11](../../OPEN_ISSUES.md) (c) (unreached message in `src/core/route.ts`) with no
behaviour change: `pnpm test:legacy` matches HEAD and the drawing fixtures still pass.

## Out of scope

No C# simulation port (U2/NET-02), no online play (U4), no store, signing or TestFlight (U5), no new graphics or UX/UI
design (after U6), no change to web gameplay, rules, compiler, tracks, saves or the live room service. Web-only
throwaway: none; U0 tools and fixtures stay as the cross-runtime reference after cutover.


## U1.7.1 closure (2026-12-16)

**Validated, released and formally closed at owner request.** Developer implementation [`fde63b9`](https://github.com/Albert-Gil/RoadsterRace/commit/fde63b9a68b88193c12b8de670355ba71e13fbb9); Developer handoff in [AI_HANDOFF.md](../../../AI_HANDOFF.md). Temporary Settings entry, handlers, benchmark modules/hooks, native PerfProbe registration, benchmark-only sampler fields and save fixture/manifest/reader tests removed. SAVE_SCHEMAS.md updated under one-off owner permission as reported by Developer. Permanent diagnostics and idle-timer functionality retained per Developer evidence.

- Developer reports typecheck, 1777 unit tests passed (19 skipped), build and all 30 legacy handling fixtures matching HEAD. Local browser timeout retained as environment-limited evidence, not a local pass.
- PM verified hosted [Pages run 49896388393](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49896388393) on the removal SHA: all 26 jobs successful, including unit, browser, private-duel, verify, deploy and public-smoke. [Unsigned iOS run 49896388197](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49896388197) on the same SHA successful; build job green, artifact RoadsterRace-unsigned-ipa-367 (reported artifact size 9,393,287 bytes). No new Render deployment required (no server changes).
- PM compared the removal range to prior U1.7 release: no changes under docs/benchmarks; ref-u0 tag object remains `25dc1eb67a5df6dc16f21dd30eb1b00fdf982d20`. No physical iPhone check of the removed row, independent artifact inspection, or rerun of local engineering suites in this PM turn. Developer reported stale Unity README/code-comment links to removed tooling; retain as non-executable follow-up for the appropriate role after U1.8 review, not fixed by PM. U1.7.2 deferred; U1.8 review next, U1.9 owner gate remains mandatory. No change to other issue dispositions or GAME-06.5 proposals.

## U1.9 record (PM, 2026-12-16)

Prepared after the [U1.8 review](../../reviews/2026-12-16-claude-u1-8.md). **Approved by the owner 2026-12-17 (Q152–Q155 all A).**

- **Rendering budgets (F1).** Medium tier, 60 fps, 245–346 MiB whole-process memory (Unity numbers only; no whole-app web baseline), nominal thermal, App Size 138.1 MB. These are rendering-only budgets; gameplay is gated by U2.1-G.
- **Added targets (F7).** Cold launch 2609–2775 ms (process start to first `Update`) and time to first stable frame, baselines today's values; also in the U5 device matrix.
- **Deferred by name (F2).** iPad: U1.7.2 or U5 floor. Distribution signing: U5. Racing follow camera: U3. OI-16 open (to 2027-01-15 or an observed retry); OI-15 open.
- **Open observations (F3–F5).** Launch/first-load stall of about 285–297 ms, cause unproven, U3 warm-up work. Only 44.07 s of capped evidence on the ProMotion-on build, covered by U2.1-G. The ink proxy is insensitive to refresh rate and decides nothing about native maximum.
- **Configuration.** [ADR-0012 record](../../adr/0012-unity-ios-baseline.md#u19-configuration-record-approved-2026-12-17) (proposed).
- **After approval.** Queue NET-02.1, U1.9.1 and U2.0, and write the U2 plan (U2.1) carrying U2.1-G and the F10 rule.
