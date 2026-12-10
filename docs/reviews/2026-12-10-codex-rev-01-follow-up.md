# REV-01 · Private Duels follow-up

Reviewer · ChatGPT/Codex · 2026-12-10

Second and final review round under the Reviewer role. This follows the [original REV-01 review](2026-12-10-codex-rev-01.md) and covers `a85283a`, `8ad1791` and `d871689` as published at `8c06e5b`. Codex previously implemented some of these corrections. The follow-up therefore provides a limited-independence check.

## Findings

1. **P2 · The owner Hop trace can label and count the same rendered activation incorrectly.** The render loop gives the trace `latest.tick` as the owner’s `sourceTick` while the mesh and gas use the predictor. A room checkpoint at tick 90 produced a rendered pose at predicted tick 92 with 1.093 m of elevation and a Hop age of 0.033 s while the room still had no Hop. Confirming that same press at tick 95 changed `flightStartedAt` from 1.500 s to 1.567 s while `hopCount` stayed at 1 and the mesh kept rising. The trace uses that timestamp as its activation identity, so both distinct values produce a `shown` marker on consecutive sampled airborne frames. The browser assertion allows an early marker but can also pass with a marker after the room publishes the Hop. Keep the observed room tick and sampled prediction tick distinct. Deduplicate owner `shown` and `rise` by activation, and use a delayed-confirmation sample to check that the first visible Hop precedes the room update. [Trace markers](../../src/main.ts#L257) · [Render call](../../src/main.ts#L1419) · [Browser assertion](../../tests/duels/latency.spec.ts#L179).

## Verdicts on the original findings

| Original | Verdict | Evidence |
| --- | --- | --- |
| 1 · Predicted Hop effects | **Visual implementation accepted. Trace verification remains open.** | The predicted pose, origin and clock feed vehicle pitch and the gas pulse. The measured 0.033 s age falls inside the 0.22 s visibility window while the authoritative car is grounded. The HUD still reads the room state. The focused test and the predictor probe verify those inputs. Direct browser inspection of the pre-confirmation gas mesh remains untested. [View merge](../../src/main.ts#L1402) · [Vehicle effects](../../src/main.ts#L816) · [Gas visibility](../../src/presentation/cold-gas.ts#L29) · [HUD](../../src/main.ts#L786) |
| 2 · Reverse travel and replay count | **Accepted.** | Both step displacements use the same world-space travel axis. With −8 m shown and −0.51 m from the room, the excess is 7.49 m and fails the 1.5 m limit. The 150 ± 40 ms case passed in #343 with 22 visible host render steps. The local replay reproduced **20 episodes across 15 of 40 scenarios**, matching the corrected record. [World-space bound](../../tests/duels/latency.spec.ts#L121) · [CI duel shard](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48554720699/job/149182678135) · [Replay record](../benchmarks/2026-12-09-latency-reversal-replay.md#results) |
| 3 · SYNC-01.1b/c qualification | **Status correction accepted. Performance qualification remains open.** | The published raw results still show **0.048 m** gate bend p95 against **≤0.040 m** and **1 line / 1 world** reversal in the four-car aligned race against **zero**. The passing regression tests allow 0.050 m and two reversals. The queue retains both owner-approved gates. [Measured results and gates](../benchmarks/2026-12-10-sync-01-1bc-fallback-lead.md#exit-gate-plan-owner-approved-2026-12-10) · [Queue](../plans/PROGRESS.md#next-queue) · [Regression checks](../../tests/unit/own-car-parity.test.ts#L14) |
| 4 · Drawing deadline | **Accepted.** | The protocol separates preparation (10 s) from the shared drawing window (35 s). The passing transport test waits for both clients to observe the first submission, verifies the shared final window stays off, and checks that the guest’s remaining time changes by elapsed time within a 100 ms tolerance. [Protocol](../PRIVATE_DUELS.md#L54) · [Transport test](../../tests/unit/private-duels.test.ts#L146) |

## Checks and release evidence

- The seven changed workflow, source, test and replay-script blobs matched GitHub. Local typecheck and all 41 focused tests passed using the installed executables. Corepack could not reach the npm registry to fetch pnpm 11.25.0. All 30 legacy handling fixtures matched the local baseline at `a40b936`.
- GitHub Actions **#343 succeeded**. All 26 jobs passed, including pinned-toolchain typecheck, all three unit shards, the build and browser matrix, all three Private Duels shards, Pages deployment and the public two-client create/join smoke. The deployment log confirmed that Render already served the expected contract. Render’s deployment record shows the failed build followed by deploy `dep-dcdad20m7kps73b29rp0` live from `d871689`. The recorded build failure was an attempt to write a pnpm shim to Render’s read-only system directory. The Blueprint now invokes the pinned pnpm through Corepack directly. [CI #343](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48554720699) · [Render change](../../render.yaml#L8) · [Render deploy](https://dashboard.render.com/web/srv-dc3ba41ksfps739k2770/deploys/dep-dcdad20m7kps73b29rp0)
- The full matrix and forced-fallback browser case were not rerun locally. The earlier fallback assertion pass and Windows teardown timeout are reported in the [author handoff](../../AI_HANDOFF.md#entries). The matched before/after benchmark and physical iPhone checks were not repeated. Physical iPhone verification remains pending.

## Response (by the author of the reviewed work)

Pending owner disposition after round two.
