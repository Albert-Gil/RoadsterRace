# ADR-0012 — Unity baseline for the iOS feasibility build

**Accepted by owner 2026-12-12 · U1.1 · together with the [Unity role](../roles/unity.md).**
[Delivery plan](../plans/pending/unity-u0-u1-delivery.md#u1-tasks--feasibility) · Q28–Q33 A, Q45 A.

## Context

Prove an unsigned install before porting gameplay. Keep the web reference and Capacitor build intact.
U1 measures feasibility on iPhone 15 and iPad Air running OS 26. Record the Air generation and OS builds in U0.10.
*Note 2026-12-13 (owner, Q110 A):* neither device is available. The only physical reference device for U0 and U1 is an
iPhone 16 Pro Max on iOS 26 ("the test pair" below means that device); iPad support stays a product requirement and
physical iPad checks are deferred (U1.7.2). The original wording above is kept.
U1.9 decides the measured configuration. U5 decides the shipping floor and Apple program enrollment.

## Decision

| Area | U1 baseline |
| --- | --- |
| Editor | [Unity 6.3 LTS](https://unity.com/releases/unity-6/support), **[6000.3.30f1](https://unity.com/releases/editor/whats-new/6000.3.30f1)** (3 December, macOS ARM64 and iOS Build Support listed). Install that module. Commit the Editor-generated version and revision in `unity/ProjectSettings/ProjectVersion.txt`. Fail on mismatch. Recheck support/security before U1.2 and bring any pin change back for approval. |
| Rendering | Universal 3D template, URP Universal Renderer, Forward, Metal only, Linear color. One camera, LDR, no post effects for the skeleton. Since U3.2.4: colour grade and vignette are part of the venue and car shaders on every tier, and soft shadow edges from Medium up, so Low and Medium have no post pass, depth texture or colour copy. High alone uses a second Forward renderer (`RoadsterRace_High.asset`) with ambient occlusion after opaque objects, and bloom from the prefab `HighLook`. Both are assets, so that builds keep them. HDR stays off. Enlarging uses the Linear filter. Assign the pipeline in Graphics and all active Quality levels. U1.5 measures quality settings. HDRP and a custom pipeline add unnecessary work for this mobile probe. |
| Runtime | iOS Device SDK, IL2CPP, ARM64 only, .NET Standard 2.1 API compatibility. Separate pure C# from Unity adapters. Editor/Mono results cannot establish device parity. |
| Input | Input System Package (New) only, dynamic update. Enable EnhancedTouch for gameplay, pair enable/disable, assign each contact by touch ID at begin until end/cancel. Clear on interruption. Preserve timestamps and history across frames, convert to the U0.4 clock once. No primary-only routing or duplicate UI dispatch. Keep simulation at 60 Hz independent of rendering. |
| Player | `com.albertgil.roadsterrace.u1`, Roadster Race U1, iPhone + iPad, provisional deployment target **26.0** for the test pair only. Portrait and both landscapes, respect safe areas. Release, Development Build off, no script debugging, profiling or signing. Distinct ID preserves Capacitor test data. |
| Packages | Resolve Editor-compatible released URP and Input System versions once in U1.2. Commit exact direct versions in `Packages/manifest.json` and transitive resolution in `Packages/packages-lock.json`. Reject drift on clean import. |

### Repository and assets

One project in `unity/` on main. Track Assets, Packages and ProjectSettings. Under `Assets/RoadsterRace/` use
`Core/` (assembly definition with `noEngineReferences: true`, no Unity package dependencies, empty of game logic
in U1.2), `Runtime/` (depends on Core), `Editor/` (Editor-only build entry), `Tests/{EditMode,PlayMode}/`,
`Scenes/`, `Settings/` and `Art/`. Keep editor/test references out of player assemblies.
Use Force Text and Visible Meta Files. Move assets with their committed .meta files to preserve GUIDs.
Ignore project-local Library/, Temp/, Logs/, Obj/, obj/, UserSettings/, Builds/, generated IDE files and captures.
Export only into ignored Builds/. Never track activation files, keychains, signing material or generated Xcode output.

Keep U0 fixtures authoritative outside Assets. Import only the required versioned subset and check source hashes.
Use U0.6 and [asset rights](../ASSET_RIGHTS.md) to check provenance and redistribution before importing.
Prefer serialized references and ordinary Git for small, optimized binaries. Keep source packs out.
Only consider Git LFS when a required file exceeds ordinary Git limits, after checking quota and owner cost approval.
Defer Addressables and remote delivery until measured need.

## Feasibility and build gates

**U1.1 — Personal eligibility.** The [Editor terms §§1, 2.5](https://unity.com/legal/editor-terms-of-service/software)
checked 2026-12-12 cap Personal at USD 200,000 Total Finances over the latest 12 months. For an individual making
their own game count amounts generated in connection with Unity use. For an entity count aggregate gross revenue
and funding. Third-party services use client finances. Observe tier consistency. Owner confirmed eligibility on 2026-12-12.
Retain evidence privately and recheck as finances change. No financial records in Git. Unity Build Server excludes Personal.

**U1.2 — hosted preflight.** Q28's preferred route is blocked pending a supported unattended Personal activation
and return method. The [6.3 activation guide](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/licenses-and-activation/license-activation-methods)
requires Hub for Personal. A repository secret alone cannot establish activation on a fresh VM. Do not copy a
workstation licence, password or Hub session. Only the owner provisions any supported credential via GitHub Secrets
after the method is verified. No paid seat, larger runner or new hosting. Keep credentialed steps off untrusted code.

[Standard macos-26](https://docs.github.com/en/actions/reference/runners/github-hosted-runners) is ARM64 with
3 cores, 7 GB RAM and 14 GB SSD advertised. Standard compute is free for this public repo. Disk headroom for
Editor + module + import + IL2CPP + DerivedData is unproven. Existing ios.yml demonstrates the Capacitor pattern only.
In the separate `.github/workflows/unity-ios.yml`, use trusted main, manual dispatch, read-only contents and
one job at a time. Record commit, runner image, architecture, free disk before/after each stage, Xcode 26.x
version and iPhoneOS 26.x SDK. Fail on missing prerequisites. Limit artifact retention and check quota.

**U1.2 — build proof.** On an activated machine use batch mode with an Editor build method, explicit iOS
target and a single bootstrap scene. Check BuildReport success and generated project. From the clean export run
the [Xcode build](https://docs.unity.com/en-us/engine/6000.3/manual/platform-specific/iphone/ios-building-and-delivering/build-settings-ios)
with an explicit output directory, for example:

```sh
xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release \
  -sdk iphoneos -destination 'generic/platform=iOS' -derivedDataPath "$PWD/DerivedData" \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" build
```

Check one Release-iphoneos app, bundle ID, minimum OS, ARM64 executable and UnityFramework, no embedded profile
or distribution identity. Zip only Payload/<app>.app as an unsigned IPA. Record SHA-256 and sanitized evidence.
Owner signs locally with Sideloadly and a free Apple ID (seven-day refresh), installs and launches on iPhone.
Reviewer checks history, logs and artifacts for licence or secret leakage. Require green CI plus both checks.

> **Note (owner Q47 A, 2026-12-13; added under Q49 A):** for U1.2 the gate is the build from the owner's Mac, the
> owner's install and launch, and the Reviewer check; green hosted CI is tracked separately as U1.2.1 and stays
> required there. The wording above is kept as written.

**U1.2 — fallback.** If hosted activation remains unavailable, use Q28 B on an owner-controlled Mac with Hub,
the same Editor/module and Xcode. Owner confirmed Mac access on 2026-12-12. Toolchain compatibility remains untested. A local success leaves CI open. If no Mac is available
or CI cannot be completed, report the exact failed gate to the owner. A split local export/hosted compile would
need owner approval and a safe transfer path for generated sources. Never silently substitute it or waive CI.

> **Update (owner Q128 A, 2026-12-15):** the [U1.2.2 hybrid route](../plans/pending/unity-u0-u1-delivery.md#u122--hybrid-ios-build) is approved as the preferred alternative to Q28 B: locally activated Windows Unity exports; a standard GitHub-hosted macOS runner compiles with Xcode only. A successful hybrid unsigned build may satisfy the U1.2 build gate; device launch and independent review remain mandatory. Full hosted Unity activation remains U1.2.1. Secure transfer, cross-host IL2CPP compatibility, runner disk and real compilation must be verified; no paid service or credential provisioning is authorized by this decision. Original decision text above is retained for history.

> **Result (2026-12-15):** the hybrid route is verified and U1.2 is closed ([closure record](../plans/pending/unity-u0-u1-delivery.md#u12-and-u122-closure-2026-12-15)). It is the standard build route; the full Mac build stays an optional fallback and U1.2.1 stays deferred.

## U1.9 configuration record (approved 2026-12-17)

**Status: approved by owner 2026-12-17 (Q152 A); Medium and 60 fps stay provisional defaults.** Responds to [U1.8 F8](../reviews/2026-12-16-claude-u1-8.md).
Evidence: [U1.5](../benchmarks/2026-12-16-u1-5-mobile-rendering.md), [U1.7](../benchmarks/2026-12-16-u1-7-capped-results.md).

| Area | Proposed configuration |
| --- | --- |
| Refresh | ProMotion support on (`appleEnableProMotion: 1`, pinned by a test). Default target 60 fps (`capped-60`). Native maximum is a diagnostic only; the ink proxy shows no latency advantage. |
| URP tiers | Low / Medium / High: render scale 1/3, 1/2, 2/3; MSAA 1, 1, 4; main shadow map 1024, 2048, 2048 (`MobileRendering.cs`). |
| Default | Medium, provisional. High is unqualified for sustained use (short runs only). |
| Scope | **Rendering feasibility budgets only** (replayed trajectories; no C# simulation, CPU drivers, contacts or race camera). Gameplay performance is gated by U2.1-G before U3. |
| Deferred | iPad (U1.7.2 or U5), distribution signing (U5), racing follow camera (U3). |
| Open observation | Launch / first-venue stall of about 285–297 ms, cause unproven; warm-up work in U3. |
| Regression rule | Amended 2026-12-22 (Q194 A): any Unity or Xcode version change reruns all 80 corpus races and the math probe on the iPhone before acceptance; the same on Android IL2CPP before U7 acceptance ([rule](../plans/pending/unity-u2-delivery.md#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16)); NET-02.3 remains the determinism gate. |

## Consequences

Q45 places U1.2 between DOC-02 and U0.5. Approval permits skeleton work.
Hosted activation, available disk, real compilation and physical launch remain separate evidence requirements.
No native performance claim, gameplay port, signing service or web retirement follows from this decision.
