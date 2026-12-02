# Native Unity migration — Apple first

Status: owner-approved product direction, 2026-12-01. Delivery design is proposed; no Unity implementation, purchase, public release or retirement is authorized by this document alone.

## Decision and scope

RoadsterRace's definitive product is a compiled Unity application for iPhone and iPad. Android is a secondary export from the same Unity project after Apple validation. Babylon.js/Vite and the Capacitor wrapper are temporary development and testing clients, not permanent products. Retire them after a verified native cutover. A marketing/support website may exist but is not a playable client. Do not build Unity Web as another shipping game.

## Migration packages and gates

| Package | Deliverable | Exit gate |
| --- | --- | --- |
| U0 Reference baseline | Freeze a versioned reference release, game rules, fixtures, input traces, track/asset contracts, room wire protocol and save schemas. Inventory every mode and UX feature; resolve ORG/Valor if relevant. | Reproducible baseline and approved parity matrix. |
| U1 Feasibility | Bounded Unity/C# scene on physical iPhone and iPad; evaluate URP, touch, camera, audio, build size, memory, thermals, frame pacing and build/signing access. | Owner approves engine configuration and measured device targets; no assumption that native automatically performs better. |
| U2 Portable core | Port authoritative offline simulation, route compilation, 60 Hz timing, CPU drivers, collisions, Hop/Thrust, points and recovery; import track data/geometry and original licensed art. | Golden fixtures, cross-runtime tolerances and explicit version policy; compare against legacy tests. Do not substitute Unity rigid-body behavior without approval. |
| U3 Native presentation | Drawing/sector input, multitouch ownership, camera, HUD, menus, Collection, challenges, audio, accessibility, safe areas and orientation; migrate approved UX and dynamic camera. | Feature parity across supported modes, physical phone/tablet checks. |
| U4 Networking | Reuse or adapt Node/Colyseus authoritative backend, Neon Cup storage and LiveKit; prototype Unity transport, wire codecs, identity, reconnect, race/GP/Radio and version gates. | Cross-client staging races, reconnect, voice cutoff, capacity and security tests. No backend rewrite presumed necessary. |
| U5 Apple beta | Native iOS/iPadOS builds, signing, privacy disclosures, app lifecycle, microphone permissions, save migration, TestFlight. | Device matrix, store-readiness and owner release approval. |
| U6 Cutover | Replace playable web and Capacitor distributions; stop their deployment workflows, remove obsolete client code only after parity and rollback plan. | Preserve reference tag/commit, portable fixtures and shared server contracts; verify native live service and rollback; owner approves retirement. |
| U7 Android | Export same Unity project; adapt input, safe areas, audio, permissions, graphics and packaging. | Physical Android matrix and release approval. |

## Rules and open decisions

- Maintain one authoritative simulation contract and versioned fixtures. C# and TypeScript do not automatically share executable code; test equivalence.
- Preserve existing prototype while needed for development, verification and controlled rollback. Scope fixes to useful parity work, not a permanent web product.
- No credentials/signing assets in git. Decide Mac/Xcode/CI access, Apple developer enrollment, supported OS/device floor, Android release timing, save/account migration, Unity version and license/budget before the relevant package.
- Keep backend migration separate from client retirement; do not remove server dependencies that still use src/core or other shared modules.
- [Current architecture](../../ARCHITECTURE.md), [current rules](../../CURRENT_RULES.md), [master roadmap](../PROGRESS.md), [mode consolidation](game-mode-consolidation.md), [camera proposal](race-camera-zoom.md).
