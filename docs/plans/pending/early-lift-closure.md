# NET-02.2a.5.1 · Early-lift lap closure up to 40 m of road (OI-17)

Status: **approved by the owner 2026-12-21 (Q169–Q172 all A, the recommended options); drafted by the PM the same day. NET-02.2a.5.1.1 implemented 2026-12-21 ([evidence](unity-u2-evidence.md#net-022a511-verification-2026-12-21)): compiler 21 kept, no previously accepted line changed, OI-17 and PAR-072 closed. NET-02.2a.5.1.2 [reviewed](../../reviews/2026-12-21-codex-net-02-2a-5-1-2.md) 2026-12-21: runtime passed; F1 (Golden Gate fixture note) fixed by the author.** Only the optional owner check NET-02.2a.5.1.3 remains, in the grouped owner device session. Fixes
[OI-17](../../OPEN_ISSUES.md) as decided in Q159 A and Q160 A
([review response](../../reviews/2026-12-18-codex-net-02-2a-5.md#response-by-the-author-of-the-reviewed-work)); scheduled
before NET-02.2b.2 (Q162 A). Queue row: [PROGRESS](../PROGRESS.md#next-queue). U2 row:
[NET-02.2a.5.1](unity-u2-delivery.md#net-022a--single-car).

## Problem (verified 2026-12-21)

- The binding rule ([AGENTS.md](../../../AGENTS.md)) says lifting up to 40 m before the line closes the lap onto the gate at
  the recent pace. In code, `trimDrawing` (`src/core/start-finish.ts`, `GATE_RULES.closeDistance` 40) accepts the lift
  when it is at most 40 m before the gate **along the gate axis**. It then adds one straight closing step from the last
  drawn sample to the gate.
- `compileRoute` (`src/core/route.ts`) then rejects any step longer than two road widths, which is 32 m on 16 m roads
  (`DRAWING_RULES.longestStepRoadWidths`), as "Part of your line is missing". It treats the synthetic closing step as if
  contact had been lost. So an early lift closes only within about 32 m.
- The C# port (`unity/Assets/RoadsterRace/Core/Route/StartFinish.cs`, `RouteCompiler.cs`) matches this exactly, and so
  does the room server, which compiles submitted lines with the same `compileRoute`
  (`server/line-compiler-worker.ts`, Speed Cup `server/cup/runs.ts`).
- Evidence: Launchsite `clean#0` prefix 448 (36.46 m along the axis, 37.40 m of road left) is rejected; prefix 452
  (31.82 m) is accepted, identically in TypeScript and C#. The three curved-gate `lift-too-early` reference drawings
  (Launchsite, Santa Monica, San Diego Fleet; 60 m of road left) are rejected by the same step check, which is why they
  report the wrong message (PAR-072).

## Rule after the fix (Q160 A)

"40 m before the line" is measured as **road left to drive**: course distance along the circuit from the last counted
sample's course position to the start/finish line. Only the synthetic closing step is affected. All three conditions:

1. A closing step of at most 32 m is unchanged, whatever the road left. Every drawing accepted today compiles to the
   same route.
2. A closing step over 32 m with **at most 40 m of road left** is exempt from the lost-contact check. The lap closes onto
   the gate at the recent pace, as the rule already says.
3. A closing step over 32 m with **more than 40 m of road left** is rejected with
   "Complete one lap and finish anywhere across the start/finish line.", not "Part of your line is missing".

Unchanged: the gate-axis, lateral and 45% travelled checks in `trimDrawing`; every recorded touch step (mid-lap gaps
over 32 m stay rejected as lost contact); closure pace; the 72% coverage rule; hazards; jump and Hop approvals.
The implementer defines "course position" with the existing course-station projection used for lap progress (including
authored branches near the gate) and documents it next to the rule. If the projection is ambiguous on any circuit, stop
and report before choosing. **Defined 2026-12-21 (`roadLeftToLine`):** the lap-progress projection followed along the
stroke from its first sample, as lap validation does but without its pace hint; unambiguous on all ten circuits where
the rule applies ([diagnostic](unity-u2-evidence.md#net-022a511-verification-2026-12-21)).

## Expected effects

| Case | Today | After |
| --- | --- | --- |
| Drawings accepted today (all 103 accepted U0.4 compile cases, corpus-2, duel fixtures) | Accepted | Byte-identical route |
| Launchsite `clean#0` prefixes 440, 444, 448, 451 (47.09, 42.45, 37.40, 33.30 m road left) | "Part of your line is missing" | 448 and 451 accepted; 440 and 444 rejected with "Complete one lap…" |
| Three curved-gate `lift-too-early` (60 m road left) | "Part of your line is missing" | "Complete one lap…" (closes PAR-072) |
| Seven straight-gate `lift-too-early` | "Complete one lap…" | Unchanged |
| Ten `lift-before-line` (30.01–30.44 m road left) | Accepted | Unchanged |
| Ten `lost-contact` (40 m mid-lap gaps) | "Part of your line is missing" | Unchanged |

Only previously rejected lines change, so race results for every accepted line stay identical (`pnpm test:legacy`).

## Owner decisions needed

**Answered 2026-12-21: Q169 A (keep compiler 21), Q170 A (extend U0.4), Q171 A (wording as drafted), Q172 A (one Netcode turn with the one-off permissions listed).** The options are kept below as the record.

- **Q169 · Compiler version.**
  - **A (recommended):** keep `COMPILER_VERSION` 21. Every line accepted today compiles identically (gate: the
    byte-identical check above), so Time Trial records and ghosts, saved tournaments and series, and Speed Cup runs stay
    valid. During the deploy window an older cached client may reject a 32–40 m lift locally that the updated server
    would accept. That is harmless because the server is the authority, and Pages publishes only after Render updates.
    Cost: the fixture index keeps version 21 while three rejection messages and the new cases change. Git history and
    the `ref-u0` tag keep the old behaviour.
  - **B:** bump to 22. The versioning is cleaner, but Time Trial records and ghosts, saved tournaments and series, and
    Speed Cup runs keyed to 21 become invalid. Clients still on 21 get `version-mismatch` from the room server until they
    reload. The C# `CompilerVersion`, both vector generators and the fixture index must change with it.
- **Q170 · Reference fixtures.**
  - **A (recommended):** add cases to the U0.4 drawing set with the existing generator (`tools/drawing-traces.ts`,
    `node tools/record-drawing-traces.mjs`, `node tools/reference-manifest.mjs`): per circuit, 35 m of road left
    (accepted), exactly 40 m (accepted) and 41 m (rejected, "Complete one lap…"), all with a closing step over 32 m where
    the geometry allows (otherwise record why). Regenerate the index and manifest. The three changed messages become the
    new expectations. Regenerate the Q146 compile vectors (`dotnet/RoadsterRace.Core.Tests/drawing-route.mjs`) so the C#
    port is pinned on the same cases.
  - **B:** leave U0.4 untouched apart from the three message expectations, and pin the new cases only in unit tests and a
    separate vector file.
- **Q171 · AGENTS.md wording.** Replace "Lifting up to 40 m before the line closes the lap onto the gate at the recent
  pace." with: "Lifting with up to 40 m of road left before the line (measured along the course) closes the lap onto
  the gate at the recent pace; that closing step is never treated as lost contact."
  - **A (recommended):** approve this wording.
  - **B:** give other wording.
- **Q172 · Who implements.**
  - **A (recommended):** one Netcode turn (Claude Code, Opus High) with one-off permission for the Developer-owned
    `src/core/start-finish.ts`, `src/core/route.ts`, `tests/unit/**`, `tools/drawing-traces.ts`,
    `tools/current-rules.ts` and the fixtures, plus `unity/Assets/RoadsterRace/Core/Route/**` and `dotnet/**`. Web, room
    server and C# change in one push (Q159: they must change together), with no window where the .NET tests and the
    fixtures disagree.
  - **B:** two turns: Developer (web compiler, fixtures, docs; deploys Pages and Render), then Netcode (C# port and
    vectors). The .NET tests fail against the new fixtures between the two pushes.

## Tasks

| ID | Work and files | Role | Exit gate |
| --- | --- | --- | --- |
| NET-02.2a.5.1.1 | Implement the rule above in `src/core/start-finish.ts` / `route.ts` and the C# mirror (`StartFinish.cs`, `RouteCompiler.cs`). Add unit tests (both Launchsite prefixes, the 40 m boundary on a straight and a curved gate, a real mid-lap 40 m gap, the 60 m cases). Fixtures and vectors per Q170, AGENTS.md wording per Q171, `pnpm docs:rules`. Update PAR-072 in `docs/unity/PARITY_MATRIX.md` to closed, and delete the OI-17 row in the fixing commit. No `server/` change is needed: the release contract covers bundled `src/core`. | Netcode (Q172 A) | Expected-effects table reproduced. Every previously accepted U0.4 case, the corpus-2 races and the duel fixtures compile byte-identically. `pnpm typecheck`, `pnpm test`, `pnpm build`, `pnpm test:legacy` (all races match HEAD), browser drawing specs and the duel suites (`pnpm duel:build` and the `playwright.duels.config.ts` specs, [PRIVATE_DUELS](../../PRIVATE_DUELS.md)). Release .NET tests pass, and C# matches the TypeScript twin on every compile vector. After the push: Pages `deploy` and `public-smoke` green, and Render `/health` shows the new contract. Handoff names both deploys. |
| NET-02.2a.5.1.2 | Independent review in `docs/reviews/` (Q161 A). Reproduce prefixes 448 and 452, the 40 m boundary and the identical-output check in both compilers. | Reviewer (Codex, Astra High) | Review filed and indexed; findings answered. |
| NET-02.2a.5.1.3 | Owner iPhone check: lift about 35 m of road before the line on Launchsite and confirm the lap is accepted; lift about 60 m early and confirm "Complete one lap…". | Owner (optional) | Recorded here as done, or as physical verification still pending (AGENTS.md rule). Not a release gate. Since 2026-12-21 (Q174 A) it is taken in the one owner device session with U2.0.1 and NET-02.3.2, not as its own queue turn. **Not reported in the 2026-12-22 session, so still pending physical verification;** since Q195 A it is optional after the U2.1-G gate run. |

## Risks and limits

- Render redeploys when the contract changes, which ends live Private Duels at that moment (existing behaviour for any
  `src/core` change).
- With Q169 A, a line lifted 32–40 m early can now set a Time Trial record. Closure runs at the recent pace, the same as
  drawing those metres, so it gives no speed advantage. The reviewer checks this.
- If the byte-identical gate fails for any previously accepted line, stop and return to the owner: Q169 A then no longer
  holds.
