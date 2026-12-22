# ADR 0011: Unity online races send inputs plus checkpoints; .NET server vs Photon Quantum bake-off

Status: Accepted (owner Q-NET-1–10) · Date: 2026-12-12

## Context
The definitive client is a native Unity app ([migration plan](../plans/pending/native-unity-migration.md#u4-networking-breakdown-net-owner-2026-12-09)). Private races today run one authoritative Colyseus room per race (ADR 0001) streaming 20 Hz full-state quantized frames (ADR 0002); the web client predicts only its own car (SYNC-01). Inputs are sparse: each line is fixed before the race and only Hop/Thrust presses happen during it, so sending inputs and simulating locally costs less than streaming state and shows rivals exactly. Owner answers: Q-NET-1–5 (2026-12-10), Q-NET-6–10 (2026-12-12; [NET-01 plan](../plans/archive/net-01-contracts.md)).

## Decision
1. **Target design (Unity stack only).** One deterministic simulation library in pure C# (no UnityEngine) runs on every phone and on the server. Lines upload before the race; during it only presses `{seat, tick, ability, sequence}` travel, relayed by the server. Each phone simulates all cars and rewinds/replays when a rival's press arrives late. The server runs the same race, sends periodic checksums and checkpoints that correct drift, and decides results. Wire contract: `docs/NET_PROTOCOL_V1.md` (NET-01.2).
2. **Candidates, chosen by the NET-03.4 bake-off (owner gate).**
   - **A (target):** .NET room server on the shared library; current .NET LTS on Linux (Q-NET-3), version pinned at NET-02.1.
   - **B:** Photon Quantum: the same design, managed, physics rewritten in Quantum's fixed-point framework. Spike on the free development tier only.
   - **C (fallback):** keep Colyseus and port only client prediction to C#. Measured only if A and B both fail.

   If A and B both pass, A is chosen unless the owner prefers B on feel (Q-NET-9). If C is measured and fails too, work stops and returns to the owner with the numbers.

   **Amendment 2026-12-22 (Q211 A).** The candidates are no longer built side by side. A is built and measured first (NET-03.1, NET-03.2, NET-03.4). B is built only if A misses a threshold or the owner
   rejects its feel. If A passes and the owner accepts the feel, A is chosen without a Photon comparison; this replaces the Q-NET-9 preference in that case. C stays the fallback if both fail.
3. **Pass thresholds (Q-NET-7).** Measured at 150 ± 40 ms round trip with 1 % loss; 50 and 250 ms are reported, not gated. A candidate passes only if it meets every row; Feel is the owner's call alone.

   | Metric | Pass |
   | --- | --- |
   | Visible correction | p95 ≤ 0.04 m |
   | Rival position error against server truth | p95 ≤ 0.25 m |
   | Own-car press-to-response | ≤ 1 rendered frame |
   | Data per seat | ≤ 2 KB/s |
   | Server CPU | At least two four-seat rooms on the chosen plan |
   | Drift | 0 full resyncs per 100 races |
   | Feel | Owner passes it on two iPhones |

   **Clarification 2026-12-23 (Q220 A).** "Data per seat" is what the server sends one player while racing: at most 2,000 bytes per second on average, from the start of the race to its finish. The `start` and rejoin messages get their own size and time limits, which the owner sets from the NET-03.1.5 figures before NET-03.4 ([NET-03.1 amendment](../plans/pending/net-03-1-prototype-server.md#amendment-from-the-audit-aud-0114)). The limit itself is unchanged.

4. **Floats vs fixed-point (Q-NET-4).** Keep ordinary floats if checkpoint corrections caused by device differences stay under 1 cm at p99 across the NET-01.3 corpus on the NET-02.3 devices (iPhone IL2CPP ARM64, iPad, Linux .NET server); otherwise switch the core to fixed-point. The result is recorded at NET-02.3. **Result 2026-12-22 (Q189 A): ordinary floats are kept.** Linux x64, Linux ARM64, the Unity Editor and the iPhone 16 Pro Max match all 80 corpus races with 0 divergences; iPad is deferred and the Render host is not measured ([NET-02.3.3](../benchmarks/2026-12-22-net-02-3-3-determinism.md)).
5. **No cross-play (Q-NET-2).** Web and Unity use separate servers and separate protocol version namespaces; neither client can join the other's rooms. The web game stays live on Colyseus until cutover (NET-05).
6. **Equivalence by fixtures.** C# and TypeScript share no code. The TypeScript simulation is the reference until cutover; the port must match the NET-01.3 corpus hashes tick by tick (NET-02.2a–c).
   **Amendment 2026-12-16 (Q146 A, after U1.6).** .NET and V8 differ by one ulp in `sin`, `cos`, `atan2` and `exp` and in the sign of zero for `Min`/`Max`, so exact hashes cannot be met with each runtime's own math functions. The port and the server use one shared set of these functions, and the corpus reference is re-recorded from a JavaScript twin of the same functions before NET-02.2a. The live web game keeps its own math until cutover. Whether the corpus is also regenerated at contact v3 and the 3 s ghost is decided at NET-02.2b (Q149 A). See the [U1.6 report](../benchmarks/2026-12-15-u1-6-float-determinism.md#for-the-owner-and-pm-before-net-02).
    **Scope amendment 2026-12-17 (Q146, owner-directed after U2.R.0).** Add shared two-argument `hypot` (runtime ulp differences) and `round` (JavaScript ties toward +∞, preserves negative zero), in addition to the original six; `Min`/`Max` support actual multi-argument and array shapes with signed-zero semantics. Keep canonical `fixtures/reference/tracks/` geometry and historical fixtures unchanged: realize all tracks and lazy fields under native V8 math before installing the twin, and check canonical checksums. `tan` and `sign` stay construction-only/deferred; no change to live web math, Q149, or the floats-versus-fixed gate. See the [inventory](../benchmarks/2026-12-17-u2-r0-math-inventory.md) and [U2 plan](../plans/pending/unity-u2-delivery.md#u2r--shared-deterministic-math-q146-a).

## Alternatives considered
Stream full state to Unity as today (ADR 0002): simplest port, but rivals stay interpolated and bandwidth grows ~n² per room. C as the target: least server work, but two simulation runtimes (TS server, C# client) must stay in lockstep for good.

## Consequences
- ADR 0001, 0002, 0009 and 0010 stay in force for the web stack; this ADR supersedes none of them (Q-NET-10). The NET-03.4 record adds an ADR naming the chosen candidate, which supersedes 0001 and 0002 for the Unity stack only.
- Hosting for A and any Photon spending beyond the free tier are owner decisions at NET-03.4; ADR 0010's limits still apply until then.
- Neon Cup storage and the LiveKit Radio token service are reused by either candidate (NET-04.4, NET-04.5).
- A change to rules, compiler or track versions after the corpus is recorded means re-recording it.
- NET-01 changes nothing in the live protocol, Render configuration or `src/core`.
