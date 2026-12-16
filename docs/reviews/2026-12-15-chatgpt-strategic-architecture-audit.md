# RoadsterRace — Comprehensive strategic architecture audit
Independent Reviewer · 2026-12-15 · Snapshot: `13b87d02c114e7ede4f1fa2fd7f8e465611550f6`

## Findings (strategic; not authorized implementation tasks)

| ID | Severity | Evidence and consequence | Recommendation |
|---|---|---|---|
| A1 | P1 before external beta | OI-8: admitted heavy room pairs fell 3.6 s/min behind; gaps up to 901 ms. Capacity is local and first room always admitted (server/capacity.ts). | Keep approved Free testing policy; qualify paid capacity, conservative circuit weights, hard limits and overload behavior before launch. |
| A2 | P1 before U2 commitment | ADR-0011 depends on cross-runtime determinism; C# kernel not built. NET_PROTOCOL_V1 contact v2 is drafting reference; ref-u0 five seconds versus live GAME-06 three seconds/contact v3. | Separate historical parity and target release; define numeric/hash/discrete-event equivalence before port; run U1.6 and NET-02.3. |
| A3 | P1 before NET-03.4 | Quantum verified inputs do not automatically mean trusted server-executed simulation; full rollback not demonstrated. | Bake-off must compare authority, cost, corrections, rollback workload and migration effort; retain snapshot-first C# fallback option subject to owner approval. |
| A4 | P1 before scaling out | Local rooms, seat keys and admission; single Render service. Arbitrary reconnect routing or deployment can lose ownership. | Room allocation/locator boundary, drain and explicit crash/reconnect policy. |
| A5 | P1 before ranked competition | Cup replays submitted inputs; this verifies a legal trace, not human real-time generation. Settlement queue is process-local and shares live room resources. | Define trust level, bound workloads, preserve authoritative result validation and idempotency. |
| A6 | P1 before release | U1 native skeleton, unsigned IPA and one-phone diagnostics are not production gameplay or signed release. Exact protocol gating lacks a demonstrated staggered app-update strategy. | Representative device measurements, TestFlight, staged versions, rollback and restore gates. |
| A7 | P2 before content expansion | Shared TS core strong but complex track/contact rules could diverge during manual port. | Canonical immutable track/rule bundles, automated validation, thin Unity adapters. |
| A8 | P2 before beta | Seat keys, hashed Cup tokens and version checks exist; durable identity, moderation, restore guarantees and production security not evidenced. | Decide guest/accounts, threat model, secure storage, abuse quotas, privacy and SLOs. |
| A9 | P2 now | Serial handoff and detailed approval logs protect integrity but cost owner time. Bespoke hybrid build relay has OI-15/16 failure modes. | Keep one writer, reduce repetitive process, automate mechanical checks, revisit standard signing pipeline at U5. |

## 6.1 Executive summary
**Yes, RoadsterRace is on the right architectural path.** Retain Unity, a pure C# custom simulation, small authoritative rooms and PostgreSQL. Progressively retire the prototype rather than rewrite everything or migrate technology for its own sake. The unusual interaction model—upload a line before racing and then sparse Hop/Thrust inputs—makes independent races naturally shardable and permits efficient input replays. This is not a continuous-input MMO.

Current maturity is **6.1/10**; the direction is stronger than the operational readiness. The current TS backend proves useful mechanics and authority. The critical risks are cross-platform numeric behavior, choosing networking before proving authority and feel, and known hosting saturation. Do not equate a working Unity skeleton or a passed private duel with commercial readiness.

Scope: GitHub pinned snapshot, complete tree listing (1,553 entries, not truncated), architecture/roadmap/ADR/role and tool-routing docs, representative source, benchmark records, dependencies and workflows. Historical tests are reported, not rerun. No code, configuration or roadmap change is authorized by this report.

## 6.2 Current architecture
### System
```mermaid
flowchart LR
 P[Pages: Vite/Babylon] -->|WebSocket| R[Render: Node 24 / Colyseus]
 C[Capacitor iOS: same web client] -->|WebSocket| R
 P -->|HTTPS Cup| R
 C -->|HTTPS Cup| R
 R --> M[RoomMachine + LocalRace]
 R --> S[Speed Cup replay service]
 S --> N[(Neon Postgres)]
 R -->|token grant| V[LiveKit]
 P -. media .-> V
 C -. media .-> V
 U[Unity U1 diagnostics skeleton] -. not connected .-> R
```
Sources: docs/ARCHITECTURE.md; render.yaml; package.json; server/index.ts. Voice configuration and rollout are documented; actual live flags were not verified. Native is not yet a playable network client.

### Game-state and interactions
```mermaid
sequenceDiagram
 participant A as Player A
 participant S as Authoritative room
 participant B as Player B
 A->>S: Join + version set
 B->>S: Join + version set
 A->>S: Timed drawing samples
 B->>S: Timed drawing samples
 S->>S: Validate and compile
 S-->>A: Countdown and initial state
 S-->>B: Countdown and initial state
 loop Fixed 60 Hz simulation
  A->>S: Sparse Hop/Thrust
  S->>S: Advance physics and contacts
  S-->>A: 20 Hz frame + periodic own checkpoint
  S-->>B: 20 Hz frame + periodic own checkpoint
 end
 S-->>A: Authoritative finish
 S-->>B: Authoritative finish
```
Room lifecycle lobby → drawing → staging → countdown → racing → results, then rematch/lobby or series continuation. Current rivals interpolate; own prediction is bounded. Reconnect uses a 30-second reservation followed by Away-seat key semantics, not crash recovery. Evidence: server/duel-room.ts:279–345, src/duels/own-predictor.ts:18–71, docs/ARCHITECTURE.md.

### Dependencies
```mermaid
flowchart TD
 APP[src/main / app / UI / input] --> CORE[src/core: route, simulation, stepping, track, series]
 APP --> PRESENT[src/presentation: Babylon scenes]
 PRESENT --> CORE
 APP --> DUEL[src/duels: protocol and prediction]
 DUEL --> CORE
 SERVER[server/duel-room] --> MACHINE[src/online/room-machine]
 SERVER --> CORE
 CUP[server/cup] --> CORE
 CUP --> DB[(Postgres)]
 CORE -. reference .-> F[Versioned fixtures / track data]
 NATIVE[Unity Runtime] --> CS[Pure C# Core: diagnostics today]
 CS -. future parity .-> F
```
Single fixed-step implementation resolves contacts before progress (src/core/stepping.ts:1–100). RoomMachine command/effect separation (src/online/room-machine.ts:39–125) is an excellent migration seam. Core must stay independent of UnityEngine. Pinned package versions include Babylon 9.31.0, Colyseus core 0.18.29, pnpm 11.25.0, Unity 6000.3.30f1, URP 17.3.0 and Input System 1.20.1. Retain locks and controlled upgrades.

### Deployment
```mermaid
flowchart LR
 G[GitHub main] --> CI[Unit/browser/duel verification]
 CI --> P[Pages deployment]
 CI -->|changed server contract| R[Render Oregon Free]
 R --> DB[(Neon)]
 G --> I[Unsigned Capacitor IPA workflow]
 G --> W[Local Windows Unity export]
 W --> E[Encrypted exchange via transient draft asset]
 E --> X[Hosted macOS Xcode]
 X --> A[Unsigned IPA / owner sideload]
```
Source: .github/workflows/pages.yml:1–22,186–236; render.yaml; unity/README.md. Hybrid pipeline avoids local Mac/activation blocker but is a feasibility solution, not a signed store pipeline.

## 6.3 Architectural scorecard
Weights selected by Reviewer: networking and Unity prioritized. Score 0 absent, 5 functional early stage with major gaps, 8 strong suitable design, 10 demonstrated mature operation. H/M/L = evidence confidence, not statistical probability.

| Area | Weight | Score | Risk / confidence | Strength, weakness and improvement |
|---|---:|---:|---|---|
| Overall architecture | 15% | 7.5 | M/H | Shared core and pure room state; dual-runtime transition; enforce native source of truth |
| Stack | 10% | 8 | M/H | Mature, pinned platforms; NET choice unresolved; retain and measure |
| Multiplayer | 20% | 7 | H/M | Authority and reconnect exist; cross-device rollback not proven; gate hybrid |
| Scalability | 15% | 4 | H/H | Capacity telemetry; measured Free overload; qualify paid hosts |
| Unity | 15% | 5 | H/H | Pure assembly boundary, URP baseline; no race kernel; finish U1/U2 |
| Extensibility | 5% | 7 | M/M | Tracks/series/replays; content migration risk; data contracts |
| Security/reliability | 10% | 5.5 | H/M | Keys, validation, version checks; crash/abuse/ranked gaps |
| Workflow | 3% | 7 | M/H | Fixtures and review trail; owner overhead; streamline |
| Commercial readiness | 5% | 4 | H/M | Unsigned device feasibility; no verified store/live ops |
| Simplicity | 2% | 6.5 | M/M | Modular monolith; potential rollback/process overengineering |

Weighted sum = 6.115 → 6.1/10. Current state only; planned features do not count as validated. Not a product-quality rating.

## 6.4 Principal structural weaknesses
### Capacity and isolation (A1)
2026-12-08 OI-8 benchmark: 48 room runs completed, no real players. Newport pair used median 52 ms CPU/s; Grand Canyon+Golden Gate 89; San Diego Fleet pair 119. Heavy pair p99 receive gaps reached 411 ms across runs, worst gap 901 ms. 301/304 stalls coincided with throttled windows. Historical cgroup quota was 0.15 CPU; not a current guarantee. Newport gaps' cause was inconclusive. The owner deliberately retained Free limits. Respect that for testing; commercial limits must be validated independently. Use actual step p95/p99, memory, bandwidth, queue and CPU headroom, not just average circuit weights. Cup work shares the host; bound it, then separate workers only when contention warrants.

### Determinism and networking (A2/A3)
ADR-0011's target is plausible: one pure C# kernel on clients/server, 60 Hz, sparse input relays, rewind/replay, checksums and authoritative checkpoints. Sparse inputs reduce traffic but the server still simulates every race; clients may need several catch-up ticks per rendered frame. Test heavy circuit rollback bursts on older phones. WebSocket is a reasonable starting transport; reliable ordered traffic can stall after loss, so measure before switching to UDP/QUIC.

Float precision, math libraries, optimization, order of operations and quantization can differ across TS, .NET and IL2CPP. C# alone is not deterministic. The owner gate of p99 position corrections <1 cm may miss discrete contact, cooldown, finish-order or hash divergence. Define widths, rounding, trig, iteration order, overflow, RNG and canonical serialization. Compare discrete events/standings as well as continuous tolerances and exact hashes where required. If a fixed-point choice invalidates exact historical hashes, retain historical corpus and explicitly approve a versioned new equivalence method, never silently weaken parity. U1.6 probe is not a substitute for NET-02.3 actual kernel test.

| Candidate | Benefits | Tradeoffs |
|---|---|---|
| A: shared .NET authoritative rooms | One native kernel, full authority, control and portability | Implement rollback, security and operations |
| B: Photon Quantum | Mature deterministic rollback, fixed-point ecosystem | Rewrite/adapt to ECS/math, vendor cost and authority model |
| C: existing Colyseus snapshots | Already implemented; simplest near-term network port | Two runtimes, rival interpolation, higher traffic |
| A variant: C# server snapshots first | One kernel, simpler path, incremental prediction | May not meet bandwidth/feel thresholds; requires owner approval to adjust fallback order |

Prefer A if measured gates pass. Photon standard verified input path is not automatically equivalent to a trusted server executing full simulation; confirm enterprise/server-side result validation needs and cost. Do not implement all four. Keep ADR-0011 criteria: 150±40 ms RTT/1% loss, correction p95 ≤0.04 m, rival error ≤0.25 m, own response ≤1 frame, ≤2 KB/s per seat, ≥2 four-seat rooms, zero full resyncs/100 races, owner feel on two phones. Add authoritative anti-cheat checks, rollback CPU/memory, and specify whether bandwidth includes both directions, overhead and join bursts. No candidate pass claimed.

### Room routing, reliability and release (A4/A6)
server/index.ts creates a local Colyseus server; server/duel-room.ts holds room ownership/seat keys in memory. Render assigns new WebSockets without guaranteed affinity [E3]. Blind scale-out cannot guarantee reconnect. Introduce a room allocation interface now conceptually; external TTL ownership directory only when adding hosts. Route to owning process via signed reservation, stop allocating to draining hosts, bound drain period, release capacity on failure. Keep per-tick simulation local. Initial unranked release can cancel crashed races with clear UX/retry; persistent in-progress checkpoints only if stakes justify it. Regional placement, not cross-region synchronous races.

Before U5/U6 specify supported protocol/rules versions, minimum client version, expiry and clear upgrade messaging. Store releases are staggered; exact matching alone is insufficient. Stage new hosts alongside old versions, retain previous build/contract and verify rollback. Separate gameplay versioning from feature flags. No web/native cross-play during migration is sensible.

### Security, persistence and competition (A5/A8)
Cup settlement replays line+presses, rather than trusting submitted time (server/cup/service.ts:162–180); conditional database finish preserves idempotency (server/cup/postgres.ts). This checks legal traces, not human execution: offline optimization or automation can still produce valid traces. Define casual versus ranked trust. Server-issued run IDs/deadlines, authoritative results, bounded input sizes/work, anti-abuse controls and monitoring are necessary. Existing 768 KiB WebSocket limit, join limiter, key rotation and hashed Cup tokens are beginnings. Verify round/seat/sequence/window, cooldown, line compilation resource ceilings and authorization in tests. Store credentials in native secure storage, never log secrets.

Postgres is appropriate for durable Cup, identity, progression and results, not live tick state. Existing four-table Cup schema uses JSONB traces, pool max 3, cup-wide player/run reads and local settlement queue. Scale with indexed token lookup, bounded result pagination, idempotent jobs and pooling; no database sharding today. Establish versioned migrations, retention, backups and actual restore drill before paid features. LiveKit is appropriate for media; public voice requires consent, moderation/reporting, revocation and youth/privacy controls. No compliance determination made.

### Unity and content (A7)
Pure C# owns route compilation, fixed time, vehicles, collision, outcomes. Unity owns touch mapping, interpolation, VFX, audio and UI. Thin app state machine with explicit cancellation, scene resource disposal and ownership; never put authoritative physics into rendering callbacks. Canonical track bundles must include geometry, gates, support, collision and version metadata generated/validated once. ScriptableObjects can author data, not serve as a separate server truth. Avoid per-track hand-copied physics. Keep URP and bundled assets initially; pool/load asynchronously where profiling justifies. Do not adopt DOTS or replace custom physics absent evidence.

U1.3 skeleton: iPhone 16 Pro Max, 848.618 s active, p95 16.842 ms, 259 MiB process footprint and nominal thermal, unsigned IPA 38.87 MB. U0.10 web race runs: 48.3–58.7 FPS, frame p95 summaries 17–24.5 ms, IPA 9.50 MB; web memory excludes WebContent/GPU, thermal clocks have historical caveats. Different workloads and instrumentation: **no native-vs-web performance verdict**. Compare same Newport and Tahoe race workload at U1.7; CPU/GPU, peak/steady memory, thermal, load time and sustained pacing on phone/tablet and target floor. See unity/README.md:243–270 and docs/benchmarks/2026-12-14-u0-10-baseline.md.

## 6.5 Strengths
Preserve the custom sparse-input mechanics, single stepping implementation, pure RoomMachine, server authority, versioned protocol, golden fixtures, ref-u0, asset/save inventory, circuit-specific capacity metrics, stall monitoring, health/smoke checks and negative controls. Small independent rooms plus Postgres and a managed voice adapter are a sensible modular monolith. iOS-first/Android-second, no permanent playable web client, is a good resource allocation decision. One writer and explicit review boundaries protect a solo-owner project; keep reproducibility while shrinking administrative overhead.

## 6.6 Scalability model
Illustrative planning assumptions, not validated native benchmarks: CCU = peak concurrently online players; 50% racing, three occupied seats per room, 30% capacity headroom, 6–12 concurrent rooms per provisioned vCPU. Historical heavy TS pair used 0.119 CPU-seconds/second, ~0.060 vCPU/room; at 60% utilization ~10 rooms/vCPU on that host before other work. Different CPUs, workloads and C# implementation will change this. Assume $20–60/vCPU-month, a sensitivity band rather than vendor quote; peak capacity billed for a full month. Room count R=ceil(0.5×CCU/3); vCPU=ceil(1.3R/(6–12)); peak egress at target 2 kB/s per racing seat=1 kB/s per online player.

| CCU | Racing rooms | vCPU | Compute USD/mo | Peak target egress | Architectural transition |
|---:|---:|---:|---:|---:|---|
| 10 | 2 | 1 | 20–60 | 10 kB/s | Free controlled tests; qualify paid if reliability needed |
| 100 | 17 | 2–4 | 40–240 | 100 kB/s | Paid host; conservative admission, bounded settlement |
| 1,000 | 167 | 19–37 | 380–2,220 | 1 MB/s | Process/host allocation, drain, pooling, monitoring |
| 10,000 | 1,667 | 181–362 | 3,620–21,720 | 10 MB/s | Regional pools, autoscaling by room capacity |
| 100,000 | 16,667 | 1,806–3,612 | 36,120–216,720 | 100 MB/s | Fleet automation, SRE, database tuning |
| 1,000,000 | 166,667 | 18,056–36,112 | 361,120–2,166,720 | 1 GB/s | Multi-region fleet, forecasting, cost engineering, specialist operations |

If average activity is 35% peak over 30 days, downstream ≈0.907 GB per peak CCU/month; assumed $0.02–0.10/GB gives $0.018–0.091 per peak CCU/mo (1k: $18–91; 1M: $18k–91k). Historical local 121 kbps per seat (own-predictor.ts:22, different checkpoint configuration) is ~7.6× target egress, not native evidence. Peak compute ~$0.36–2.17 per peak CCU/month at scale, not per MAU. Voice, database, storage, vendor CCU fees, monitoring, taxes, labor and protocol overhead excluded. If 100% racing, double capacity; two seats instead of three means 1.5× rooms. Elastic capacity may reduce cost, redundancy increase it. Measure cost per completed race.

If half of CCU finish a counted run every 180 s, peak result writes ≈CCU/360 per second: 2.8 at 1k, 28 at 10k, 278 at 100k, 2,778 at 1M. Hypothetical, not observed Cup participation. Keep SQL off per-tick path; use indexes/pooling/idempotency first, replicas and partitioning only when justified.

Qualify actual host with 15–60 minute steady/burst runs, heavy/light track mix, join/rejoin storms, Cup settlement, memory/GC, network variation and real devices. Measure bottlenecks independently; scale-out trigger = demand beyond tested single-host headroom or availability needs, not a magic CCU. Larger rooms require separate benchmarks because contact cost may grow nonlinearly. Single region is reasonable until geographic demand/latency justify placement; avoid splitting matchmaking population prematurely.

## 6.7 Target architecture
### Current development U1–U4
```mermaid
flowchart LR
 W[Web test client] --> TS[Existing Node authoritative rooms]
 TS --> DB[(Neon)]
 U[Unity presentation] --> K[Pure C# core]
 K --> F[Golden fixtures and canonical data]
 TS -. reference .-> F
 U -. NET-03 spike .-> S[Candidate server]
```
Complete U1.6 numeric probe and representative U1 scenes first. No accounts, Redis, Kubernetes or new production backend now. Keep prototype approved limits.

### Initial release U5/U6
```mermaid
flowchart LR
 C[Signed Unity client] --> A[Room API / allocator]
 A --> R[Authoritative C# room host or bake-off winner]
 C -->|Inputs/checkpoints| R
 A --> D[(Postgres: Cup/results/identity if needed)]
 R -->|Idempotent results| A
 A --> V[Voice grant adapter]
 V --> L[LiveKit]
 C -. media .-> L
 R --> O[Metrics/logs/crash monitoring]
```
Modular monolith; allocator can be internal initially. Staging and production, signed builds, paid capacity, version coexistence, drain and explicit reconnect/cancel. Guest identity until durable features require accounts. Bound Cup workloads without unnecessary services.

### Measured growth
```mermaid
flowchart LR
 U[Native clients] --> G[Regional selection / matchmaking]
 G --> A[Regional allocator]
 A --> D[(TTL room directory)]
 A --> F1[Region A room fleet]
 A --> F2[Region B room fleet]
 U -->|Routed session| F1
 U -->|Routed session| F2
 F1 --> Q[Durable results / queue if needed]
 F2 --> Q
 Q --> B[Backend workers]
 B --> P[(Postgres)]
 F1 --> O[Observability / autoscale]
 F2 --> O
```
Each match has one owner and region. No distributed tick writes. Prefer managed fleet orchestration if costs/authority fit, not self-operated Kubernetes by default. Keep vendor boundaries small.

### Feature extensibility (hypothetical)
| Feature | Fit | Condition |
|---|---|---|
| Tracks/environments | Natural | Canonical data, validator, versioned assets |
| Vehicles/cosmetics | Natural/moderate | Separate cosmetic and physical config |
| Modes, tournaments | Moderate | Rule profiles and authoritative series/scoring |
| Larger sessions | Moderate/high | Seat-count physics, traffic, UI benchmarks |
| Replays/ghosts/spectator | Moderate | Input log and immutable rules; spectator fanout |
| Friends/ranked/leagues | New domain | Durable identity, matchmaking, skill, moderation |
| Progression/leaderboards | Moderate | Transactional verified results |
| Monetization/seasons/events | New domain | Entitlements, purchase verification, idempotency, privacy, remote config |
| Cross-platform | Natural for core | Shared protocol, determinism and platform tests |

## 6.8 Strategic roadmap
Recommendations mapped to existing queue; no changes automatically approved.

| ID | Phase/priority | Exit evidence | Complexity/dependency/risk of deferral |
|---|---|---|---|
| A2 | Now: U1.6, NET-02.1–3 | Numeric decision; ref-u0/current target; event/hash/tolerance specification and first divergence | M; U0/U1; high later rewrite |
| A7 | U1.4/U1.7 then U2/U3 | Portable track data, scene lifecycle, comparable device workload | M–L; U1; high content rework |
| A3 | Before NET-03.4 | Fair A/B authority, latency, CPU, cost and feel; fallback decision | M–L; U2; very high lock-in |
| A1 | NET-04.6/pre-beta | Paid mixed/worst-case workload and admission SLO | M; chosen candidate; stutter/churn |
| A4 | NET-04.1–6/NET-05 | Allocation interface, signed routing, drain, crash policy and versions | M; server choice; session failures |
| A5/A8 | NET-04.3–5/U5 | Threat model, abuse/competitive trust, token storage, privacy, DB migration/restore | M; contracts; high for ranked/purchases |
| A6 | U5/U6 | Signed TestFlight, device floor, crash reporting, staged versions, rollback | M; U3/U4; high release risk |
| A9 | Now/U5 | Lean handoffs, automated mechanical checks, standard build path | S/M; owner approval; medium process cost |
| Growth | Measured triggers | Regional fleet, capacity scaling, job/DB tuning and staffing | L; measured adoption; defer |

Beta SLO proposals: p99 tick within 16.67 ms with spare capacity, no sustained backlog, track join/reconnect success, interrupted races, crash-free sessions and cost per completed race; set numeric reliability thresholds after baseline. Keep ADR-0011 rollback gates. Unjustified now: Kubernetes, custom UDP, event sourcing, database sharding, universal ECS, multi-cloud, permanent web client, public matchmaking without population.

## 6.9 Owner decisions
1. At NET-03.4 choose A (.NET authority/control), B (managed rollback but rewrite/lock-in/authority questions), or approved fallback (snapshots, simpler but traffic/feel tradeoffs). Recommend A if gates pass; consider C# snapshot-first escape hatch before full rollback commitment.
2. Numeric model after U1.6/NET-02.3: floats preserve easier TS parity; fixed-point may deliver determinism but requires precision/range and rebaselining. Recommend no premature conversion; approve explicit equivalence rules.
3. Paid beta capacity: Free controlled testing versus paid reliable headroom. Recommend measured paid-host beta, one region and drain; no spending now. Preserve owner OI-8 decision until changed.
4. Competition/identity: guest/private frictionless versus ranked/paid durable accounts, verified results, moderation. Recommend guest/private first, determine stakes before investment.
5. Native distribution/device floor: current Windows/Xcode hybrid avoids Mac but manual relay has overhead. Retain U1–U4, evaluate supported automated signed distribution at U5. Set floor using actual representative workloads. Do not maintain two products indefinitely.

## 6.10 Final verdict
1. Right path? Yes, conditional on validating native kernel and network authority.
2. Same stack from scratch? Unity + pure C# + authoritative rooms + Postgres, yes; for greenfield native-only skip web. Existing prototype has valuable evidence.
3. Scalable? Room architecture naturally shardable, current Free single-process operation demonstrably constrained, target unproven.
4. Maintainable? Good core/state seams and tests; dual-runtime and administrative complexity must shrink.
5. Over/underengineering? Some workflow excess, insufficient production capacity/release/competitive trust. Rollback must earn complexity.
6. Top five improvements: numeric/parity contract; fair netcode/authority bake-off; capacity and allocation; native data/lifecycle/performance; release/security/versioning.
7. Regrets in 2–3 years: vendor authority assumptions, fixed-point rewrite without evidence, stale version contracts, local-only routing assumptions, permanent dual implementation.
8. Fundamental redesign before continuing? No. Establish numerical and allocation interfaces early, retain custom core and modular monolith.
9. Commercially successful? Technically plausible, contingent on product demand, retention, execution and validation.
10. CTO action today? Continue U1.6/U1.4, deliver a complete native racing vertical slice, qualify network and paid beta, defer big infrastructure and cosmetic redesign until cutover.

## External references
Reviewed 2026-12-15; practices, not RoadsterRace measured performance.
- E1 [Colyseus scalability](https://docs.colyseus.io/scalability): shared presence/driver.
- E2 [Render Free](https://render.com/docs/free), [compute plans](https://render.com/docs/compute-plans), [pricing](https://render.com/pricing): free constraints and paid options; model uses independent assumptions.
- E3 [Render WebSockets](https://render.com/docs/websocket), [deployment behavior](https://render.com/articles/how-render-handles-zero-downtime-deploys): new connection distribution, old connections end on replacement.
- E4 [Photon Quantum overview](https://doc.photonengine.com/quantum/v3/quantum-intro), [fixed-point math](https://doc.photonengine.com/quantum/v3/manual/quantum-ecs/fixed-point), [verified/predicted frames](https://doc.photonengine.com/quantum/v3/manual/frames), [cheat protection](https://doc.photonengine.com/quantum/v3/manual/cheat-protection): rollback, numerical model, server simulation distinctions.
- E5 Glenn Fiedler [Deterministic Lockstep](https://www.gafferongames.com/post/deterministic_lockstep/), [Snapshot Interpolation](https://gafferongames.com/post/snapshot_interpolation/), [Floating Point Determinism](https://gafferongames.com/post/floating_point_determinism/): synchronization and numeric tradeoffs.
- E6 [Unity device profiling](https://docs.unity3d.com/2022.2/Documentation/Manual/profiler-profiling-applications.html): measure actual player workloads.
- E7 [Among Us / InnerSloth Unity case study](https://unity.com/resources/innersloth-among-us), [Streamline / Proletariat AWS case study](https://aws.amazon.com/blogs/gametech/streamline-case-study-amazon-gamelift/): managed hosting can reduce small-team launch burden. Vendor-authored, different workloads, no proof of provider superiority.
- E8 [Neon FAQ](https://neon.com/faqs): pooling availability; no project DB capacity inferred.

## Verification and limitations
Strategic desk audit, not exhaustive source or security review. Inspected selected source ranges, docs and historical benchmark summaries, not all implementations/decisions or raw logs. No local checkout, native run, test rerun, live Render/Neon configuration, pricing quote, penetration or load test. Catalog checked; project-local Unity CLI skills not available in this chat; no installs, deploy or config changes. Estimates and scores are reviewer assumptions/judgments. Owner-requested exception to ordinary next-queue ordering; recommend resuming U1.6. Existing decisions remain binding; no code or roadmap modified.

## Response (owner / receiving agents)
Answered by the PM on 2026-12-16 (Q150 A). Findings are input, not instructions; none is implementation authority.

| Finding | Disposition | Where |
| --- | --- | --- |
| A2 | Accepted. U1.6 done; owner chose shared C# math with a re-recorded reference (Q146 A). The target ruleset (contact v3 and 3 s ghost versus `ref-u0`) is decided at NET-02.2b (Q149 A). | [ADR-0011 §6](../adr/0011-unity-netcode-inputs-plus-checkpoints-bake-off-net-vs-photon.md), NET-02.2a and NET-02.3 in the [migration plan](../plans/pending/native-unity-migration.md) |
| A3 | Accepted. Comparison criteria and the snapshot-first fallback added to the NET-03.4 bake-off. | NET-03.4 |
| A7 | Accepted; covered by U1.4, U1.4.2 and U1.7 (scenes from the U0.5 JSON) and the U2/U3 plans. | Unity delivery plan |
| A1, A4, A5, A6, A8 | Accepted as deferred. Triggers: paid or external beta (A1), room-scaling work NET-04.1–6 (A4), ranked competition or accounts (A5, A8), U5 release work (A6). No spending now. | NET-04, NET-05, U5 |
| A9 | Declined for now (Q151 A); revisit at U5. The relay retry U1.2.4 addresses the OI-16 failure mode. | U1.2.4 |

Audit owner decisions: 1 (authority model) at NET-03.4; 2 answered as Q146 A (floats with shared math, no fixed-point conversion); 3 (paid capacity) before external beta, Free policy and OI-8 unchanged; 4 (identity) guest and private first; 5 (distribution and device floor) at U5.
