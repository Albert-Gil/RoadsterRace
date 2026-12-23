# Native Unity migration — Apple first

Status: owner-approved product direction, 2026-12-01. Delivery design is proposed; no Unity implementation, purchase, public release or retirement is authorized by this document alone.

## Decision and scope

RoadsterRace's definitive product is a compiled Unity application for iPhone and iPad. Android is a secondary export from the same Unity project after Apple validation. Babylon.js/Vite and the Capacitor wrapper are temporary development and testing clients, not permanent products. Retire them after a verified native cutover. A marketing/support website may exist but is not a playable client. Do not build Unity Web as another shipping game.

## Migration packages and gates

U0 and U1 task breakdown: [U0/U1 delivery plan](unity-u0-u1-delivery.md) (U0.1, approved 2026-12-12). Owner Q128 A (2026-12-15): [U1.2.2 hybrid iOS build](unity-u0-u1-delivery.md#u122--hybrid-ios-build) is verified and replaces the personal-Mac requirement. U1.2 closed 2026-12-15 after independent review and the owner's reported install and launch; U1 stays open until its exit gate below. Full hosted Unity CI stays deferred as U1.2.1.

**Milestone status 2026-12-23:** U0 is closed at `ref-u0`; **U1 is closed (owner Q152–Q155 A, 2026-12-17) and U2 is closed (Q229 A, 2026-12-23)** ([U2 delivery plan](unity-u2-delivery.md)): the C# core, CPU drivers, rules, checkpoints and determinism checks (NET-02) are done, and the iPhone gameplay gate U2.1-G [met every measured limit](../../benchmarks/2026-12-23-u2-1-g-gate.md) on 2026-12-23 and was accepted by the owner the same day (Q227 A). The [U3](unity-u3-delivery.md) plan is approved and its first milestone U3.1 is queued; [NET-03.1](net-03-1-prototype-server.md) .1–.4 are implemented, .5 measurements and .6 independent review remain. Q228 [accelerates U3](unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228), aiming for 2–3 January with 4 January contingency and frequent Claude Opus 5.6/XHigh (Claude only) through that date. Order of work: [Next queue](../PROGRESS.md#next-queue). U1 details: U1.4.1 and U1.2.4 are validated and closed, U1.4.2 is closed by explicit owner acceptance (no separate physical results or exports supplied). [Closure record](unity-u0-u1-delivery.md#consolidated-u141-u124-and-u142-closure-2026-12-16). U1.5 is validated and closed ([physical evidence](../../benchmarks/2026-12-16-u1-5-mobile-rendering.md)); U1.7 closed by owner acceptance ([final evidence](../../benchmarks/2026-12-16-u1-7-capped-results.md#owner-closure-and-maximum-refresh-evidence-2026-12-16)); U1.7.3 diagnostic engineering and U1.7.1 temporary web benchmark removal are closed ([cleanup closure](unity-u0-u1-delivery.md#u171-closure-2026-12-16)). The U1.8 review and U1.9.1 correction are closed, and physical iPad checks stay deferred under U1.7.2. OI-16 remains open under its approved observation criteria. No change to the U1 exit gate or later packages.

| Package | Deliverable | Exit gate |
| --- | --- | --- |
| U0 Reference baseline | Freeze a versioned reference release, game rules, fixtures, input traces, track/asset contracts, room wire protocol and save schemas. Inventory every mode and UX feature; resolve ORG/Valor if relevant. | Reproducible baseline and approved parity matrix. |
| U1 Feasibility | Bounded Unity/C# scene on physical iPhone and iPad; evaluate URP, touch, camera, audio, build size, memory, thermals, frame pacing and build/signing access. | Owner approves engine configuration and measured device targets; no assumption that native automatically performs better. *PM note 2026-12-16 (U1.8 F1, F2):* U1 targets are rendering feasibility budgets only; iPad (U1.7.2 or U5 floor), distribution signing (U5) and the racing follow camera (U3) are deferred, not evidenced by U1. |
| U2 Portable core | Port authoritative offline simulation, route compilation, 60 Hz timing, CPU drivers, collisions, Hop/Thrust, points and recovery; import track data/geometry and original licensed art. | Golden fixtures, cross-runtime tolerances and explicit version policy; compare against legacy tests. Do not substitute Unity rigid-body behavior without approval. **Performance gate U2.1-G (mandatory before U3, U1.8 F1):** repeat the U1.7 protocol (12 min, Tahoe Medium, four cars, portrait, ProMotion-on `capped-60` build) with the real C# simulation and CPU drivers; record frame timing, CPU/GPU timing, memory, thermal state, cold launch and first stable frame. U2.0 engineering closed 2026-12-17 ([record](unity-u2-evidence.md#u20-engineering-closure-2026-12-17)); U2.0.1, U2.2.3 and NET-02.3.3 are done (2026-12-22). The checker and named build U2.1-G.2 are verified; U2.1-G and U2.0.2.3 physically measured 2026-12-23 and every limit met. Accepted by the owner (Q227 A). **U2 closed 2026-12-23 (Q229 A).** **Thresholds approved as Q157 A (2026-12-17); see the [U2 plan](unity-u2-delivery.md#u21-g-gate).** |
| U3 Native presentation | Drawing/sector input, multitouch ownership, camera, HUD, menus, Collection, challenges, audio, accessibility, safe areas and orientation; migrate existing UX and dynamic camera with the same features. **Since Q242 A and Q243 (2026-12-23) the look may be better than the web,** and Home, race setup and results get new layouts. | Feature parity across supported modes, physical phone/tablet checks. **U3.0 (PM, Q192 A, 2026-12-22):** the [U3 delivery plan](unity-u3-delivery.md) is approved (Q199–Q204 A); U2.1-G, which blocked U3 code, was accepted 2026-12-23 (Q227 A). **Q196 A, Q197 A (2026-12-22):** one complete Solo Race on Newport Island first, then the other modes and circuits; the iPhone decides U3, iPad layouts are checked in the Editor and the physical iPad check moves to U5. **Q228 (2026-12-23):** [accelerated U3 plan](unity-u3-delivery.md#acceleration-window-through-2027-01-04-q228), no gate reductions. |
| U4 Networking | [NET breakdown](#u4-networking-breakdown-net-owner-2026-12-09): inputs-plus-checkpoints hybrid on one shared C# simulation, bake-off against Photon Quantum, then rooms, reconnect, validation, Cup/Radio reuse, hosting and transition. | Cross-client staging races, reconnect, voice cutoff, capacity and security tests. Owner 2026-12-09: the race-room server may move from Node/Colyseus to .NET if the NET-03 bake-off chooses it; Neon Cup storage and LiveKit are reused. |
| U5 Apple beta | Native iOS/iPadOS builds, signing, privacy disclosures, app lifecycle, microphone permissions, save migration, TestFlight. | Device matrix, including the physical iPad check moved from U3 (Q197 A) with hardware keyboard and pointer support (Q204 A), store-readiness and owner release approval. |
| U6 Cutover | Replace playable web and Capacitor distributions; stop their deployment workflows, remove obsolete client code only after parity and rollback plan. | Preserve reference tag/commit, portable fixtures and shared server contracts; verify native live service and rollback; owner approves retirement. |
| U7 Android | Export same Unity project; adapt input, safe areas, audio, permissions, graphics and packaging. | Physical Android matrix and release approval. |

The proposed [foreground screen policy](foreground-screen-awake.md#tasks) adds IOS-02 and IOS-02.1 to the U5 app lifecycle and IOS-02.2 to the U7 physical Android matrix, subject to owner approval.

## Rules and open decisions

- Maintain one authoritative simulation contract and versioned fixtures. C# and TypeScript do not automatically share executable code; test equivalence.
- Preserve existing prototype while needed for development, verification and controlled rollback. Scope fixes to useful parity work, not a permanent web product.
- Owner 2026-12-12 (supersedes Q18 A): defer all new graphics and UX/UI improvements until after U6 native cutover. Implement them exclusively in Unity, not Babylon/Vite/Capacitor. U1–U5 retain only the native presentation, input, accessibility and device checks needed for feasibility and feature parity. Keep [GFX-01](newport-visual-pass.md) and [UX-14.1–14.4](game-mode-consolidation.md#ux-14--screen-redesigns-owner-2026-12-12) as deferred tasks with stable IDs; approve Unity-specific scope and verification before implementation. **Changed 2026-12-23 (Q242 A, Q243):** light, sky, water, materials, car and effects are improved during U3 with Newport first, and UX-14.1 to 14.3 are designed and built in U3. New scenery models and UX-14.4 stay after U6. Escalate any critical web presentation or parity blocker for owner disposition.
- No credentials/signing assets in git. Decide Mac/Xcode/CI access, Apple developer enrollment, supported OS/device floor, Android release timing, save/account migration, Unity version and license/budget before the relevant package.
- Keep backend migration separate from client retirement; do not remove server dependencies that still use src/core or other shared modules.
- [Current architecture](../../ARCHITECTURE.md), [current rules](../../CURRENT_RULES.md), [master roadmap](../PROGRESS.md), [mode consolidation](game-mode-consolidation.md), [camera proposal](race-camera-zoom.md).

## U4 networking breakdown (NET, owner 2026-12-09)

Owner asked for the inputs-plus-checkpoints design to be broken into tasks. No implementation, purchase or backend change is authorized until the approval gate below and the relevant U-package gates.

**Target design.** One deterministic simulation library in pure C# (no UnityEngine) runs on every phone and on the server. Lines are sent before the race (as now); during the race only Hop/Thrust presses travel, stamped with their tick and relayed by the server. Every phone simulates all cars and rewinds/replays briefly when a rival's press arrives late. The server runs the same race, sends periodic checksums/checkpoints that correct any drift, and decides results. The current TypeScript prediction (SYNC-01) is this design for your own car; NET extends it to rivals.

**Candidates for the bake-off:** A, a .NET room server built on the shared library (the target); B, Photon Quantum (the same design, managed, physics rewritten in Quantum's fixed-point framework); C, keep Colyseus and port only the client prediction to C#. C is the fallback, measured only if A and B both fail their gates. Since Q211 A (2026-12-22), A is measured first and B is built only if A misses a limit or the owner dislikes its feel.

Sizes: S ≤ 1 focused session, M ≤ 2–3 sessions. Each task lists its verification.

### NET-01 · Contracts and evidence (can start now, in the web project)

Implementation plan: [net-01-contracts.md](../archive/net-01-contracts.md) (approved 2026-12-12).

| Code | Task / deliverable | Size | Verification | Blocked by |
| --- | --- | --- | --- | --- |
| NET-01.1 | Decision record: target design, candidates A/B/C, what "pass" means for the bake-off (metrics below). | S | Owner approves the record. | none |
| NET-01.2 | Wire contract v1 (docs + JSON fixtures): join, line upload, press `{seat, tick, ability, sequence}`, relay, checksum, checkpoint/resync, finish, version gate; input-delay and late-press rules. | S | Fixtures parse in TS tests; reviewed by Codex. | NET-01.1 |
| NET-01.3 | Recorded race corpus from the current TypeScript server: lines, presses and a per-tick state hash for every circuit, 1–6 seats, with contacts, recoveries and Hops (tool in `tools/duel-audit/`). | M | Corpus replays bit-exactly in TS (`vitest`); committed under `fixtures/net/`. | none |

### NET-02 · Deterministic C# core (part of U2)

| Code | Task / deliverable | Size | Verification | Blocked by |
| --- | --- | --- | --- | --- |
| NET-02.1 | Pure C# library and .NET test project; builds and tests on Linux CI with no Unity. **Implemented 2026-12-17** (`2915c5c`): [`dotnet/`](../../../dotnet/README.md), .NET 10 LTS pinned, [CI run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49942594926) green; see the [U2 plan](unity-u2-evidence.md#net-021-record-2026-12-17). | S | CI job green. | U1 |
| NET-02.2a | **Done: validated 2026-12-21 by U2.REV-1** ([evidence](unity-u2-evidence.md#net-022a-integration-verification-2026-12-20)). Port one car: route, 60 Hz physics, Hop/Thrust, recovery. **Broken down 2026-12-17 into NET-02.2a.1–.8 plus the integration gate; U2.R.0 closed; U2.R.1–.4 first** ([U2 plan](unity-u2-delivery.md#tasks)); the state hash moves to NET-02.2a.1. **Math (Q146 A, 2026-12-16):** use the shared C# `sin`, `cos`, `atan2`, `exp`, `Min` and `Max` of the [U1.6 report](../../benchmarks/2026-12-15-u1-6-float-determinism.md#for-the-owner-and-pm-before-net-02), plus two-argument `hypot` and JS-semantics `round` (owner-directed 2026-12-17 after [U2.R.0](../../benchmarks/2026-12-17-u2-r0-math-inventory.md)); re-record the corpus reference with the eight-function JavaScript twin only after native V8 track/lazy-field realization. Canonical track geometry and historical fixtures remain unchanged; the live web game keeps its own math. Target ruleset: whether the corpus is regenerated at contact v3 and the 3 s ghost is decided at NET-02.2b (Q149 A); `ref-u0` stays the historical reference. | M | Single-car corpus races match the TS hashes tick by tick; first-divergence report tool. | NET-01.3, NET-02.1, U2.R |
| NET-02.2b | **Done 2026-12-21, contact v3 with the 3 s ghost (Q173 A)** ([evidence](unity-u2-evidence.md#net-022b24-verification-2026-12-21)). Port multi-car stepping and contacts (target ruleset decided at NET-02.2b.1, Q149 A: the corpus already carries contact 3 and `ref-u0` keeps v2; ghost start; broken down in the [U2 plan](unity-u2-delivery.md#tasks)). | M | Multi-car corpus matches. | NET-02.2a |
| NET-02.2c | **Done 2026-12-21** ([evidence](unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21)). Port race rules: laps, finish, standings, points, GP rounds. | M | Corpus results and standings match. | NET-02.2b |
| NET-02.3 | **Done 2026-12-22: 0 divergences, ordinary floats kept (Q189 A); iPad deferred (Q154)** ([report](../../benchmarks/2026-12-22-net-02-3-3-determinism.md)). Cross-device determinism probe: corpus on iPhone (IL2CPP ARM64), iPad and the Linux .NET server. Decide floats vs fixed-point by the rule in Q-NET-4 (U1.6 and Q146 A already chose shared C# math with a re-recorded reference; this row confirms it on the full corpus and the server). | M | Divergence report per device; owner decision recorded. Also (U1.8 F10): all 80 corpus races and the math probe must match on Android IL2CPP before U7 acceptance, and on the iPhone before any Unity or Xcode change is accepted (Q194 A, [rule](unity-u2-delivery.md#f10-determinism-rule-u18-accepted-by-the-pm-2026-12-16)). | NET-02.2c.2, NET-02.4, NET-02.5.3, U2.2.3, U1 |
| NET-02.4 | **Done 2026-12-21** ([evidence](unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21)). State hash and compact checkpoint format per NET-01.2. | S | Round-trip and size tests (target under 1.5 KB per checkpoint; for the recorded races only, Q231 A); the hash part is NET-02.2a.1. | NET-02.2b |

### NET-03 · Prototypes and bake-off

| Code | Task / deliverable | Size | Verification | Blocked by |
| --- | --- | --- | --- | --- |
| NET-03.1 | **[Plan](net-03-1-prototype-server.md) approved 2026-12-22 (Q208–Q211 A);** .1–.4 done 2026-12-23; .5 measurements and .6 review remain; U3 has priority since the gate was accepted (Q209 A, Q227 A). Prototype A server: .NET room with 2–6 seats, one circuit, press relay, authoritative race, checksums and checkpoints. | M | Headless bots finish races; server hashes match the corpus. Measure checkpoint size in long six-car races first: a built six-car, six-lap worst case is 2,159 B against the 1.5 KB target ([NET-02.4](unity-u2-evidence.md#net-022c12-and-net-024-verification-2026-12-21)). | NET-02.2b, NET-02.4 |
| NET-03.2 | Prototype A client in Unity: all cars simulated locally, presses applied at their tick, rewind/replay on late presses, smoothing of visible corrections. | M | Two iPhones race through the prototype server. | NET-03.1 |
| NET-03.3 | **Conditional (Q211 A, 2026-12-22):** built only if A misses a NET-03.4 limit or the owner dislikes its feel. Prototype B: Photon Quantum spike, one circuit with a simplified car on the free development tier; estimate the full physics rewrite. | M | Two iPhones race; written effort estimate. | NET-03.4 result for A |
| NET-03.4 | Bake-off at 50, 150 ± 40 and 250 ms round trip, 1 % loss and bunched packets: visible corrections (m), rival error against server truth, press-to-response time, data per seat, server CPU per room, drift incidents; owner feel test on two iPhones. **Also compare (audit A3, 2026-12-15):** authority model (trusted server execution versus verified inputs), cost, correction behavior, rollback workload and migration effort; keep a snapshot-first C# fallback as an owner option. | S | Benchmark record in `docs/benchmarks/`; **owner decides (gate)**: accept A, or have B built and compared (Q211 A). | NET-03.2 |

### NET-04 · Production netcode (path A shown; B replaces the server tasks with Photon configuration)

| Code | Task / deliverable | Size | Verification | Blocked by |
| --- | --- | --- | --- | --- |
| NET-04.1 | Room lifecycle: create/join by code, seats, ready, drawing phase, Grand Prix rounds, results, same flows as today's private races. Its plan must ask the owner whether a player who leaves during the race keeps a result; in the prototype the car drives on and its result counts. | M | Ported private-race scenarios pass against staging. | NET-03.4 |
| NET-04.2 | Reconnect and late join from a checkpoint. | S | Reconnect matrix (as B26) 100/100 locally. | NET-04.1 |
| NET-04.3 | Server validation: line compile check, press cooldowns, result authority. | S | Tampered-client tests rejected. | NET-04.1 |
| NET-04.4 | Identity, version gates and Speed Cup on the existing Neon storage and HTTP APIs; decide whether Colyseus stays as lobby or retires. | M | Cup create/join/race/standings scenarios pass. | NET-04.1 |
| NET-04.5 | Radio: reuse the LiveKit token service. | S | Voice join and cutoff tests. | NET-04.1 |
| NET-04.6 | Hosting and capacity: deploy the .NET server, `/stats` parity, capacity run like `sync044.ps1`. | M | Target capacity met on the chosen plan (set at NET-03.4). | NET-04.1 |
| NET-04.7 | Replays from line plus presses (optional). | S | A replay reproduces the race hash. | NET-04.1 |

### NET-05 · Transition (with U5/U6)

| Code | Task / deliverable | Size | Verification | Blocked by |
| --- | --- | --- | --- | --- |
| NET-05.1 | Dual stack: the web client stays on the Colyseus server and Unity uses the new one, separated by version gates (see Q-NET-2). | S | A web and a Unity client cannot join each other's rooms by mistake. | NET-04.1 |
| NET-05.2 | Staging cross-device races and TestFlight online test. | S | Device matrix record. | NET-04.1–04.6, U5 |
| NET-05.3 | Retire the Colyseus race rooms after cutover. | S | U6 rollback plan verified first. | U6 |

### Owner questions (answer before NET-01.1 is approved)

**Answered 2026-12-10 (owner):** Q-NET-2 yes: no cross-play; the web game stays live on its own Colyseus server until
cutover. Q-NET-1, Q-NET-3, Q-NET-4 and Q-NET-5: "whatever is best", recorded as the recommendation (yes). Next:
The NET-01.1–01.3 implementation plan was approved on 2026-12-12: [NET-01 plan](../archive/net-01-contracts.md) (Q-NET-6–8 answered there).

- **Q-NET-1 Direction:** adopt the inputs-plus-checkpoints hybrid as the target, with a bake-off against Photon Quantum before production work. *Recommended: yes.*
- **Q-NET-2 Cross-play:** web and Unity players cannot race each other during the beta (separate servers, version-gated). *Recommended: yes, no cross-play until cutover.*
- **Q-NET-3 Server runtime:** current .NET LTS on Linux. *Recommended: yes.*
- **Q-NET-4 Floats vs fixed-point rule:** keep ordinary floats if checkpoint corrections caused by device differences stay under 1 cm at p99 across the corpus; otherwise switch the core to fixed-point. *Recommended: yes.*
- **Q-NET-5 Start now:** do NET-01.1–01.3 in the current web project before U1, since they need no Unity. *Recommended: yes.*

### Decision log

| Date | Decision | Why |
| --- | --- | --- |
| 2026-12-23 (Q242 A, Q243) | Unity need not look like the web. Newport sets a better look during U3, the other circuits follow it, and Home, race setup and results are redesigned now. Partly supersedes the 2026-12-12 deferral of new graphics and UX work. | The owner wants a great, professional look and expects Unity to reach it. |
| 2026-12-23 (Q229–Q232) | All A: U2 closed and U3.1 queued (Q229); 1,500 bytes per checkpoint applies to the recorded races only, 2,000 B/s per seat decides for longer ones (Q231); U3.2.1 to U3.2.4 need not wait for iPhone session A (Q232). [All four](../DECISIONS.md#decision-log-owner-decisions-from-2026-12-14) | The gate met every limit. Long six-car races reach 1,714 bytes per checkpoint but only about 0.9 KB/s by calculation. |
| 2026-12-23 (Q215–Q220) | All A after the first deep audit: no allocation in the whole racing loop, fixed after the U2.1-G gate (Q216); each role fixes its own U3 review findings (Q218); NET-03.1 adds traffic windows, bounded queues and load tests (Q219); "2 KB/s per seat" counts racing traffic only (Q220). [All six](../PROGRESS.md#questions-q215q220-as-asked) | [Audit](../../reviews/2026-12-22-codex-audit-01-1.md) findings F1 to F8. The gate build stays valid, because no app change comes before the gate. |
| 2026-12-22 (Q208–Q211) | All A: NET-03.1 plan approved; code after AUD-01.1.1 and U2.1-G.2; no hosting before NET-03.4; Photon (NET-03.3) only if A misses a limit or the owner dislikes its feel. | The C# core matches on every tested platform and A already wins if both pass, so the Photon work may never be needed. The cost: no feel comparison if A passes. |
| 2026-12-15 (Q121 A) | U0 gate passed: the owner approved the parity matrix and the U0.10 baseline and created annotated tag `ref-u0` on `a5ec9a2` (the five-second starting ghost, rules 22, compiler 21). | Fixes the reference Unity parity is measured against; GAME-06 (three seconds) moves the current target afterwards and the tag keeps the evidence reproducible. |
| 2026-12-12 (Q39–Q41) | Q39 A: DOC-02, a PM turn correcting only the stale current-version figures in `AGENTS.md` (rules 22, compiler 21 per the U0.2 manifest). Q40 A: U0.10 web performance baseline joins the owner iPhone batch. Q41 A: U0.6 asset inventory queued for Graphics (ChatGPT/Codex). | U0.2 made the real versions checkable; U0.10 needs only owner time; U0.6 has no dependency and uses the free Codex seat. |
| 2026-12-12 (Q36–Q38) | Q36 A: no further Codex check of NET-01.2.5 (`9d67324`); Q26 stands. Q37 A: the [NET-01 plan](../archive/net-01-contracts.md) is archived and the PM fixes its links in ADR-0011, `NET_PROTOCOL_V1.md` and the NET-01.2 review (links only). Q38 A: U0.7 save schema reference joins the Next queue as row 7. | Spec and reference only, each fix has a regression trace with a negative control, and NET-02 is reviewed by Codex anyway; U0.7 is small and needs only U0.2. |
| 2026-12-12 (Q27–Q35) | Q27 A: U0.1 written in the queue-review session. [U0/U1 delivery plan](unity-u0-u1-delivery.md) approved with Q28–Q35 all A: GitHub-hosted macOS builds; Apple Developer Program at U5; Unity 6 LTS Personal; reference devices iPhone 15 and iPad Air on iOS 26, floor at U5; project in `unity/`; Unity role by the PM in U1.1; web saves documented only; ORG/Valor deferred. | No spending in U0/U1; one repository and one turn system; device floor needs U1 numbers first. |
| 2026-12-12 (Q26) | Q26: NET-01.2.4 found a new P1 (checkpoint replay hangs after an early client finish) and a P2 (ability missing from the consistency check); one targeted Netcode fix, NET-01.2.5, after U0.1, with no Codex recheck. | The fix is small in the TypeScript reference and cheapest before a C# receiver is written from the spec; the probe and its negative control are the evidence. |
| 2026-12-12 (Q25) | Q25 B: NET-01.2 settled as corrected by NET-01.2.3 after the two-round review limit; Codex checks it once (NET-01.2.4), not blocking U0.1 or NET-02. U0.1 moves ahead of that check. | Both review rounds found real P1 defects, so one more independent look is cheap insurance; NET-02 waits on U1 anyway. |
| 2026-12-12 (Q21a, Q22) | Q21a A: a failed physical check on existing graphics or UX/UI gets a defect or regression fix in the web client, never a redesign. Q22 A: the PM writes the U0/U1 delivery plan (U0.1, queued after NET-01.3). | Keep the web client working until cutover without duplicating presentation work; start the Unity gates that all presentation work now waits on. |
| 2026-12-12 (later) | Supersede Q18 A: all new graphics and UX/UI improvements after U6, under Unity only. Existing presentation migrates for parity; GFX-01 and UX-14.1–14.4 deferred. | Owner wants to avoid duplicate development in the temporary web engine. |
| 2026-12-12 | NET-01 plan approved. Q-NET-6 A (Netcode may edit `fixtures/net/**`, `tools/duel-audit/`, `tests/unit/net-*.test.ts`), Q-NET-7 bake-off thresholds as drafted, Q-NET-8 A (corpus ≤ 5 MB). Q20: preferred agents are Claude Code for architecture, C#, netcode and backend work, and ChatGPT/Codex for graphics, rendering, art direction and UX/UI; each reviews the other. The split carries into the Unity packages (U1–U4); any agent may still take a free seat. | Owner accepted the PM recommendations and a proposed division of agent strengths. |
| 2026-12-10 | Q-NET-1–5 all yes: hybrid with a Photon Quantum bake-off; no cross-play (web stays live separately until cutover); .NET LTS on Linux; floats unless p99 corrections reach 1 cm; NET-01.1–01.3 start in the web project. | Owner chose no cross-play and deferred the rest to the recommendations. |
| 2026-12-09 | Owner asked to plan the inputs-plus-checkpoints hybrid for Unity (NET). | RoadsterRace's inputs are sparse (lines before the race, few presses), so sending inputs and simulating locally is cheaper and shows rivals exactly; checkpoints keep the server authoritative. |

### Not yet specified

- Unity version (Q30: Unity 6 LTS, exact pin in ADR-0012) and Mac/CI access (Q28: GitHub-hosted macOS) affect NET-02.1 and NET-02.3; the device floor is set at U5 (Q31).
- Photon pricing beyond the free development tier only matters if B wins.
- Matchmaking beyond room codes (public queues) is out of scope until requested.
