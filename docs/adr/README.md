# Architecture decision records

One file per significant decision: context, decision, alternatives, consequences. Change a decision with a new ADR
that supersedes the old one (mark the old one Superseded). Plan: `../plans/pending/private-multiplayer-2.md` §15.

| ADR | Title | Status |
| --- | --- | --- |
| [0001](0001-one-authoritative-room-per-race-in-a-node-process-scale-by.md) | One authoritative room per race in a Node process; scale by processes | Accepted (existing) |
| [0002](0002-keep-60-hz-simulation-and-20-hz-full-state-quantized-frames.md) | Keep 60 Hz simulation and 20 Hz full-state quantized frames | Accepted (existing) |
| [0003](0003-optimize-static-track-queries-before-car-to-car-broad-phase.md) | Optimize static track queries before car-to-car broad phase | Accepted (planned, Phase 1) |
| [0004](0004-one-championship-engine-for-local-and-online-grand-prix.md) | One championship engine for local and online Grand Prix | Accepted (planned, Phase 5) |
| [0005](0005-roadster-radio-on-livekit-cloud-behind-an-adapter-lobby-onl.md) | Roadster Radio on LiveKit Cloud behind an adapter, lobby and Results, server-enforced | Accepted (Q4/Q12/Q13); release validation pending |
| [0006](0006-rooms-and-grand-prix-state-in-memory-postgres-only-for-cups.md) | Rooms and Grand Prix state in memory; Postgres only for cups | Accepted (owner Q8) |
| [0007](0007-seat-count-is-configuration-and-a-server-flag.md) | Seat count is configuration and a server flag | Accepted (planned, Phases 1–2, 9) |
| [0008](0008-two-row-starting-grid-for-more-than-four-cars-rotating.md) | Two-row starting grid for more than four cars, rotating | Accepted (owner Q1) |
| [0009](0009-seats-survive-drops-for-the-room-s-life.md) | Seats survive drops for the room's life | Accepted (owner Q7; planned, Phase 3) |
| [0010](0010-stay-on-render-free-larger-rooms-only-on-light-circuits.md) | Stay on Render Free; larger rooms only on light circuits | Accepted (owner Q3) |
| [0011](0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md) | Unity online races send inputs plus checkpoints; .NET server vs Photon Quantum bake-off | Accepted (owner Q-NET-1–10); amended 2026-12-22 (Q211 A): .NET server measured first, Photon only if needed |
| [0012](0012-unity-ios-baseline.md) | Unity baseline for the iOS feasibility build | Accepted (U1.1, owner 2026-12-12) |
| [0013](0013-unity-ui-framework.md) | UI framework for the Unity client: UI Toolkit, if iPhone session A finds no fault in it alone | Proposed (U3.1.5); the owner decides in U3.1.6 |
