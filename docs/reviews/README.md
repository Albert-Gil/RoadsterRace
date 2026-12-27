# Independent reviews

Reviews of plans, designs or changes written by one agent (or a person) about another agent's work. A review is
engineering input: the receiving agent evaluates each point on evidence and answers it; nothing is applied
automatically.

File name: `YYYY-MM-DD-<reviewer>-<subject>.md` (for example `2026-11-29-codex-private-multiplayer-2-plan.md`).

```
# Review: <subject> (<commit or plan section reviewed>)
Reviewer: <agent/person> · Date: <YYYY-MM-DD>

## Findings
1. <finding> — severity (blocker/major/minor), evidence (file:line, numbers, command), recommendation.

## Response (by the author of the reviewed work)
1. Accepted / Adapted / Declined — reason; commit or plan change that addresses it.
```

Keep one file per review round; a later round is a new file that links the earlier one. Summarize accepted changes in
the plan's decision log or an ADR; record significant disagreements in `AI_HANDOFF.md` so the owner can decide.

## Periodic deep audits

**AUD-01 (owner-approved 2026-12-17).** Independent project-wide audits supplement, not replace, item-level reviews.
AUD-01.1, the first audit, was completed on 2026-12-22 ([report](2026-12-22-codex-audit-01-1.md)). **The next one, AUD-01.2,
is due 2027-01-06.** Start a deep audit only at a meaningful,
completed and evidenced engineering milestone. Prefer substantial U2 C# core/parity completion (single-car and
multi-car simulation, corpus and recovery/route parity where available), ideally before U3; an equivalent milestone
is acceptable if the roadmap changes. Instrumentation or scaffolding alone is insufficient. A lightweight daily
readiness check is allowed. If not ready, defer without interrupting the active queue. Subsequent deep
audits are due 15 calendar days after the last completed deep audit; assign each a fresh AUD-01.n ID. A readiness
check or blocked/provisional assessment is not a completed audit and does not reset the cadence.

The external ChatGPT automation may check readiness and deliver reports; GitHub remains the source of truth for
formal reports, actual task status and owner decisions. The PM and Reviewer coordinate a free turn when due. Read
AGENTS, role rules, handoff, roadmap, plans, ADRs, architecture, OPEN_ISSUES, prior reviews and benchmark evidence;
verify HEAD and material changes since the last audit, CI and release status. Use targeted source/diff inspection,
reproducible tests and comparable performance evidence. Audit architecture/maintainability, deterministic physics
and parity, Unity/IL2CPP, gameplay, networking, security/privacy/abuse, performance/memory/thermal, graphics/UX and
accessibility, CI/deployment/reliability, coverage, technical debt, roadmap dependencies and agent workflow efficiency.
Focus on the current milestone, high-risk regressions and previous open findings; avoid speculative work on deferred
features. Discover approved capabilities and disclose missing tools, device evidence and checks not run.

File name: `YYYY-MM-DD-<reviewer>-audit-01-<n>.md`. Index it below and link the preceding completed deep audit.
Each report includes ID, date, exact reviewed HEAD, milestone trigger, executive verdict, changes since last audit,
coverage and limits, findings ranked P0/P1/P2/P3 with file:line or commit evidence, impact, confidence, recommended
remediation and verification gate, CI/device evidence, residual risk, prior-finding closure/disposition, proposed
numbered tasks with role/priority/dependencies/model/effort, owner questions and one next action. P0 blocks release;
P1 must fix before the relevant gate; P2 should fix; P3 is low-priority improvement. Consolidate related findings and
record material risks rather than silently dropping them to fit a routine-review length cap. The normal response
section and two-round review convention apply to individual follow-ups. PM links accepted findings to the canonical
plans or OPEN_ISSUES; no parallel backlog. No automatic roadmap or code edits, new product approval, spending or
release. Respect the published claim and non-force release protocol; if unable to claim, do not edit or perform a
formal review contrary to AGENTS. Report a blocker/provisional assessment as appropriate and retry when permitted.

## December 2026 reviews

Index of the reviews since 2026-12-10 (added 2026-12-13, Q100 A); older files are in this folder by date.

| Review | Subject |
| --- | --- |
| [REV-01](2026-12-10-codex-rev-01.md), [follow-up](2026-12-10-codex-rev-01-follow-up.md) | Private Duels netcode and DOC-01 |
| [NET-01.2 and NET-01.3](2026-12-12-codex-net-01-2.md), [NET-01.2.4](2026-12-12-codex-net-01-2-4.md) | Unity wire contract and reference corpus |
| [DOC-02](2026-12-13-codex-doc-02.md) | `AGENTS.md` current version figures |
| [DOC-03](2026-12-13-codex-doc-03.md) | `AGENTS.md` slimmed below 32 KiB |
| [U1.2](2026-12-13-codex-u1-2.md) | Unity skeleton and unsigned iOS workflow (rounds 1–2) |
| [TOOL-01.3](2026-12-13-codex-tool-01-3.md) | AI tooling discovery and routing |
| [TOOL-01.6.1](2026-12-13-codex-tool-01-6-1.md) | Codex specialists and launcher; no findings |
| [U0.11a](2026-12-13-codex-u0-11a.md) | Unity reference baseline, U0.2–U0.8 |
| [U0.10.1 and CUP-08](2026-12-14-codex-u0-10-cup-08.md) | iOS benchmark export and the watched Speed Cup fix; F1 and F2 fixed in `3e03a2d` |
| [U0.11b](2026-12-15-codex-u0-11b.md) | Service contracts (U0.9) and iPhone captures (U0.10); changes requested, F2 answered, F1 with Netcode |
| [U1.2.2 / U1.2](2026-12-15-claude-u1-2-2.md) | Hybrid Windows export, encrypted transfer, hosted Xcode build and IPA; accepted, two P2 findings |
| [Strategic architecture audit](2026-12-15-chatgpt-strategic-architecture-audit.md) | Owner-requested independent architecture assessment; answered by the PM 2026-12-16 (Q150 A) |
| [GAME-06.5](2026-12-16-claude-game-06.md) | GAME-06/06.1 three-second ghost start, contact v3, protocol 13 and rollout; accepted, one P1 (Private Duels binding text), three P2 |
| [U1.8](2026-12-16-claude-u1-8.md) | Whole U1 Unity feasibility milestone before U1.9; accepted with conditions, one P1 (no device-performance gate before U5) and nine P2; F1 and F2 block U1.9 |
| [NET-02.2a.5](2026-12-18-codex-net-02-2a-5.md) | Compiler v21 stage B passed Q146 parity. The author accepted the inherited P2 early-lift finding and fixed it in `f60b907` (Q159 A, Q160 A). See NET-02.2a.5.1.2. |
| [NET-02.2a.6](2026-12-20-codex-net-02-2a-6.md) | All 63,029 ground substeps matched Q146. Two P2 findings on barrier coverage and surface transition checks; both accepted and fixed by the author 2026-12-20. |
| [NET-02.2a.6 round 2](2026-12-20-codex-net-02-2a-6-round-2.md) | F1 and F2 closed. Independent replay passed and the tests detected the missing LAX trace and each width change. No new findings. |
| [NET-02.2a.7](2026-12-20-codex-net-02-2a-7.md) | All 97,009 flight-suite digests and 19 recovery stops matched. The author accepted both P2 findings on Hop case selection and coverage assertions. |
| [NET-02.2a.7 round 2](2026-12-20-codex-net-02-2a-7-round-2.md) | F1 and F2 closed on `82aaac9`. All ten obstacle lanes have a verified clear and miss. All 97,201 digests matched and the replay caught five coverage changes. |
| [NET-02.2a.8](2026-12-20-codex-net-02-2a-8.md) | All 21,929 recovery, hold and post-hold calls matched across 55 traces. Separate probes covered waiting and blocked repeat. No findings. |
| [U2.REV-1](2026-12-21-codex-u2-rev-1.md) | NET-02.2a single-car parity passed across ten races and 22,803 hashes. The author accepted three P2 findings on replay diagnostics and test loops. |
| [U2.REV-1 round 2](2026-12-21-codex-u2-rev-1-round-2.md) | F1–F3 closed on `4fd423f`. Both truncations were rejected, both snapshots matched the reference and the early-finish assertion fired promptly. |
| [NET-02.2a.5.1.2](2026-12-21-codex-net-02-2a-5-1-2.md) | Early-lift runtime checks passed in TypeScript and C#. All 285 prior acceptances were unchanged. The author accepted the P2 and corrected the Golden Gate fixture note; no event, result or route digest changed. |
| [AUD-01.1 and U2.REV-2](2026-12-22-codex-audit-01-1.md) | First periodic deep audit of `4064152`. Replay passed. Three P1 and five P2 findings. Hold the iPhone run for answers and build selection. The PM answered F3, F6, F7 and F8 on 2026-12-23; Unity closed F1, F2 and F5 the same day, and Netcode F3 and F4. F7 closed with U3.1.2. F6 and F8 closed with NET-03.1.5 on 2026-12-25. |
| [U3.2.8.a](2026-12-24-codex-u3-2-8-a.md) | Early review of rules, game logic and app core at `4b4382e7`. Two P1 shared-camera misses and two P2 findings on save recovery and sound tests. All four fixes verified in U3.2.8.b. |
| [NET-03.1.6](2026-12-25-codex-net-03-1-6.md) | Prototype race server through `438aa018`. The author [accepted all five findings](2026-12-25-codex-net-03-1-6.md#response-by-the-author) on 27 December. See [round 2](2026-12-28-codex-net-03-1-6-round-2.md) for the independent recheck. |
| [U3.2.8.b](2026-12-26-codex-u3-2-8-b.md) | Graphics, screens and Solo Race integration through `53cd7bc0`. Earlier F1–F4 closed. Seven P1 and three P2 findings. On 2026-12-27 the author reproduced nine, confirmed B8 from the recorded run, accepted all but part of B10, and reported one more fault (C1). The fixes, U3.2.8.b.1 to .12, were assigned and done the same day, checked in the Editor only; U3.4.5.a rechecks them. |
| [NET-03.1.7 · Round 2](2026-12-28-codex-net-03-1-6-round-2.md) | F1, F3 and F4 closed. F2 and F5 reopened at P2 for missed checksums before a disconnect and a change of circuit on resume. No P0 or P1 blocks NET-03.2. |
