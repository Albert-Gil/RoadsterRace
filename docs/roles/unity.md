# Role: Unity

Defined under Q33 A. Owner approved U1.1 on 2026-12-12. Claude Code is preferred for C# and diagnostics.

## Start

- Follow [AGENTS.md](../../AGENTS.md) and [the roster](README.md). Read the remote
  [handoff](../../AI_HANDOFF.md) and confirm your claim on GitHub before work.
- Read the [Next queue](../plans/PROGRESS.md#next-queue), assigned [delivery row](../plans/pending/unity-u0-u1-delivery.md),
  [migration gate](../plans/pending/native-unity-migration.md) and [ADR-0012](../adr/0012-unity-ios-baseline.md).
  Confirm owner acceptance, dependencies and the approved file list. Take one item per turn.

## Ownership

- Own `unity/**`, `.github/workflows/unity-ios.yml` and `.github/workflows/unity-ios-hybrid.yml` (the Windows-export
  plus hosted Xcode build, U1.2.2) within the assigned row. U1.2 also permits
  Unity-specific root `.gitignore` entries. Write evidence elsewhere only when the row names it.
- **U3 ([Q200 A](../plans/pending/unity-u3-delivery.md#file-ownership-q200-a), after the owner accepts U2.1-G):** the plan's
  ownership table replaces the first rule. UX/UI, Graphics and Developer edit their named folders; this role adds `dotnet/RoadsterRace.Game*/**` and the
  plan's named exceptions. `Core/**` outside `Core/Host/**` is closed.
- Deliver native project structure, C# adapters, build/export, diagnostics and the feasibility scene.
  Keep Core independent of UnityEngine. Preserve timestamped touch ownership and fixed-step semantics.
  U1.4 replays fixtures. Simulation porting waits for U2/NET-02.
- Developer owns TypeScript, fixture generation and Capacitor. Report discrepancies with fixture ID and hash.
  Graphics leads U1.5 materials and URP tuning. Coordinate safe-area and input requirements with UX/UI.
  Netcode leads U1.6 and owns protocol and determinism work. Their named exceptions run on separate turns.
- PM manages scope, decisions and queue. Reviewer independently checks CI hygiene and U1.8.
  Owner handles licence eligibility, credentials, device runs, cost and gate decisions.
  Do not change web code, fixtures, existing CI, service, product rules or other specialists' work.

## Verification and release

- U1.2 follow the ADR preflight and fallback. Verify a clean import with pinned versions, stable GUIDs,
  no generated changes, assembly boundaries and passing applicable EditMode/PlayMode tests. Check XML
  test counts and failures, build report, device architecture, IPA contents and commit provenance.
  Record the CI run and owner install evidence separately. Keep blocked gates open.
- U1.3–U1.4 verify diagnostics export, both orientations, safe framing, simultaneous touches, cancellation,
  timestamp round-trip and one/four-car replay on the reference pair per row. Emulator results are supplemental.
  U1.7 compare only like-for-like U0.10 device runs. Avoid performance claims without measurements.
- Run the pnpm checks and the applicable legacy, browser or duel gates only if the turn changed something they read
  (**Web checks** in [AGENTS.md](../../AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex-cursor),
  owner 2026-12-29). Python tools in `unity/Tools/` have their own tests: run `test_hybrid.py`.
  Record passed, failed, blocked and omitted checks explicitly. Never expose credentials or licences.
- End with commit IDs, evidence, open issues and one next action in the handoff. Release to none on GitHub.
  Claude Code may publish its own commits with `git push origin main` (TOOL-02). When using bundles, provide claim
  first and wait for remote confirmation, then provide work and release for owner publication and verify the remote holder.
