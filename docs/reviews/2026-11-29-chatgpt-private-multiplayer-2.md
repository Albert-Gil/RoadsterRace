# Review: Private Multiplayer 2.0 plan, Phase 0 baseline and ADRs (`c9901ed`)

Reviewer: ChatGPT/Codex · Date: 2026-11-29 UTC

Scope: plan §§4, 6.1, 6.2, 8, 9, 12–13, the Phase 0 baseline, ADRs 0001–0010 and the current code behind those
decisions. The findings describe conditions for specific work and releases. The Render, physical iPhone and
provider integration results are still pending.

## Findings

1. **Major — §4 and the baseline agree on scaling direction, while their workload and payload numbers need a single reference.**

   **Evidence.** The published simulation tables use two workloads and two sets of wire sizes. Plan §4.1 uses
   the earlier 1,800-tick probe (165 to 507 B for 2 to 8 seats). The Phase 0 baseline reports 171 to 520 B for
   pack. The Windows rerun’s complete three-circuit matrix used the same three laps and three repetitions.
   Across both starts, mean cost was 1.54–1.87× at six seats versus four, and 2.01–2.67× at eight versus four.
   Eight-seat payloads ranged from 502 to 527 B. This reproduces the scaling direction and typical payload size.
   Some individual rows differ. At six seats, the pack means were 0.367 ms at Newport and 0.567 ms at Golden
   Gate versus the published 0.38/0.57 ms. Tahoe was 1.888 ms here versus 2.64 ms in the Linux run. The
   checked-in runner varies draw duration in `varied` while keeping the same practice geometry and starting grid
   in both modes (`tools/duel-audit/bench-seats.mjs:41–61`). It calls `stepRacers` directly, builds synthetic
   standings in seat order and measures a Colyseus payload. Production calls `LocalRace.step()` and ranks cars
   before packing (`server/duel-room.ts:191–213`). The runner also reports its checkout SHA at execution, so the
   baseline's `7195755` identifies the underlying simulation only. The runner was committed in `6ebe990`.

   **Recommendation.** Label §4.1 historical and make the Phase 0 report the current reference. Record the exact
   runner SHA, engine/lockfile and workload, plus raw JSONL for a small canonical subset or a linked benchmark
   artifact. Compare a genuine spread start and a pack start with the production grid once B07 lands. Use actual
   SDK-client bytes including framing or a defined wire capture for bandwidth gates. ADR 0002 can retain 60 Hz
   simulation and 20 Hz full snapshots. Update its payload figure with the workload and measurement boundary.

2. **Major — The Phase 0 status overstates server and browser coverage.**

   **Evidence.** Phase 0's verification paragraph in plan §13 calls for B-server at 2–8 seats and live `/stats`.
   Baseline §2 reaches 2–4 SDK clients and says the 5–8 runs depend on Phase 1. The browser probe catches the
   5th-car renderer exception and applies explicit paint in a drawing scene
   (`tools/duel-audit/probe-car-draw-calls.mjs:24–39`). There is no racing frame-time or active-effect result in
   baseline §3. The server summary pools solo and concurrent Newport rooms by circuit/seat count, and its
   event-loop p99 field aggregates process histograms sampled at disposal
   (`tools/duel-audit/summarize-room-profile.mjs:13–30`, `tools/duel-audit/profile-room-server.mjs:78–85`).
   Dividing broadcast time by recipient count does not isolate the incremental cost of one client.

   **Recommendation.** Mark B01 and the baseline record as delivered, and label the remaining B02/B03/live
   coverage and their dependencies explicitly. Tag each server result by topology and latency profile and report
   step, frame construction, broadcast/enqueue and process event-loop lag independently. Run the racing probe
   through the normal six-seat entry point with distinct paints, effects and shadows active. Preserve
   established 90/150 budgets and measure the six-car target directly.

3. **Blocker for six-seat rollout — The capacity gate needs process measurements and a valid concurrency scenario.**

   **Evidence.** Baseline §4 estimates room CPU using mean step × 60 and broadcast wall time × 20. Current
   `/stats` gives per-circuit step samples, median/p95/max and `behindMs`; it omits mean step, seats, frame
   construction, total process CPU and socket work (`server/stats.ts:8–53`, `server/duel-room.ts:191–213`).
   `behindMs` only increments when a callback interval exceeds 250 ms. The plan's 60 ms/s combined cap yields
   42, 53 and 69 ms/s estimated consumption when a Newport, Golden Gate or LA nights six-seat room runs
   alongside a four-seat Newport room. On those estimates LA nights already exceeds the gate, and the estimate
   for it uses 2.5 × an inferred Newport time. Baseline §4 also says capacity 9.2 admits two Grand Canyon rooms.
   The checked-out circuit is `canyon-south-rim` at 4.7 per room, so two total 9.4 and fail the **default** 9.2
   budget. A direct call to `admits` with default settings confirms two Canyon rooms are rejected and two Fleet
   rooms are admitted.

   **Recommendation.** Keep the approved one-large-room limit and capacity at four in production until a
   controlled target-host run records reserved seat mix, process CPU (user+system over wall time, checked
   against the actual quota), pacing/frame gaps and concurrent traffic. Require diagnosis of launch/line-lock
   spikes and test representative steady load, including a second four-seat room actively racing. Treat LA
   nights as a measurement candidate in ADR 0010 and decide its availability from observed headroom. Confirm
   OI-8 using actual Render settings and room mixes before changing capacity.

4. **Major — §9 should extend current indexes and prioritize work by profiles from circuits that will actually ship.**

   **Evidence.** §4.2 and ADR 0003 cite one six-car LAX CPU profile. `src/core/nearest.ts:4–68` already has a
   cached 16 m segment grid with deterministic candidate ordering. `src/core/elevation.ts:12–83` already uses a
   nearest-segment grid without hints, progress bins with hints and cached barrier bounds. LAX and Tahoe are
   heavy stress cases, while the first six-seat candidates in §12 and ADR 0010 are Newport, Golden Gate and LA
   nights. §9/O4 uses historical 0.45–0.77 ms per four-seat broadcast on Windows, while baseline §2 reports
   0.12–0.17 ms on Linux. A Newport broadcast alone works out to roughly 14–16% of the combined
   step-plus-broadcast estimate at four seats in the Linux table, before wider host overhead.

   **Recommendation.** Profile Newport, Golden Gate and LA nights with a repeated 4/6/8 workload, retain
   LAX/Tahoe as stress controls, and start B05 at the largest verified residual cost. Reuse existing
   segment/progress indexes. A small B05 candidate is to reject out-of-range planar barrier bounds before the
   per-visit slope and height work in `barrierContact` (`src/core/barriers.ts:44–75`). Benchmark that against an
   indexed barrier lookup. Preserve the current bounds and collision predicate in either case. Test original
   candidate order, seams, equal scores, swept vehicle extents, vertical overlaps and authored jump/branch
   behavior against the current implementation with same-machine before/after runs and `test:legacy`. Start the
   browser/effects measurement early because B09 is a separate release dependency. Refit §4.6 with separate
   simulation and broadcast terms before using those estimates for process sizing. Leave extra contact indexing,
   scratch-allocation tuning, frame-rate changes and scheduler work contingent on measured share at the
   appropriate seat count.

5. **Blocker for the planned Phase 2 sign-off — The required reconnect and soak work arrives later.**

   **Evidence.** Phase 2.5/B14 claims the full §12 gate and depends on B05/B09/B13. That gate includes reclaim
   after five minutes and app close, plus a four-hour soak. B18a supplies seat keys/Away seats in Phase 3, and
   B26 runs integrated soak/reconnect in Phase 7. Current `DuelRoom.onDrop` gives a 30 s reconnect window
   (`server/duel-room.ts:244–263`). Phase 5 prose also omits B18a even though B22 lists it. Phase 6 cites B15
   deadlines while its GP intermission depends on a phase defined by the series path. Handoff calls B27 next,
   while §13/B27 explicitly requires B08/Phase 1.4.

   **Recommendation.** Make Phase 2 a flagged six-seat integration and target-host preflight milestone. Link the
   full enablement gate to B18a/B26 alongside B11, B13 and device coverage. State that B22 depends on B18a in
   both places. Let voice ship independently for approved single-race phases and add the GP voice transition
   contract when B22 lands. Either schedule B08 before B27 or explicitly approve a narrow refactor/transition in
   the current room adapter with a later RoomMachine migration.

6. **Major — §6.1 needs an atomic host action and a race between rematch voting and circuit change in the regression test.**

   **Evidence.** The existing RESULTS settings handler sets `forceRedraw` and erases votes before checking
   circuit capacity. If capacity rejects the circuit, the previous visible round still has lost its votes and
   retained the redraw flag (`server/duel-room.ts:102–112`). The existing rematch handler can immediately start
   the next round upon the last vote, and the room locks on Start
   (`server/duel-room.ts:96–100,136–139,270–280`). `DuelClient.receive` resets most race-scoped data only when
   the round changes (`src/duels/client.ts:204–224`). Host options in §6.1 also mention size and format, which
   B10 and B22 introduce later.

   **Recommendation.** Land the owner's primary **Change circuit** action for the current supported settings
   once its dependency is agreed. Use one host-only, round-scoped RESULTS transition that preserves room/seat
   identity and, on success, clears votes, old routes, readiness, per-round race state and pending commands.
   Define host precedence before the ballot commits and make delayed commands harmless after a transition, and
   clear the client's previous race data on lobby entry or a changed generation. Explicitly decide whether
   existing invitees can join again when returning to the lobby and update the room lock consistently with that
   policy. Add a results test for current/late votes, guest/stale requests, same-line and fresh-line rematches,
   and a rejected busy circuit with atomic state. Add room size/format when their own flags and dependencies
   exist.

7. **Major — §6.2 cannot yet attribute the blur to online rendering, and B29 conflicts with an existing graphics rule.**

   **Evidence.** B28 shows the current world scale and up to 600 frame intervals in a Settings view generated on
   open or settings changes. The main Settings action is gated to welcome/setup and the world keeps step-down
   counts per scene even though Auto's tier is cached across the session (`src/main.ts:232–239,685`;
   `src/presentation/scene.ts:537–539,655–674`; `src/presentation/graphics.ts:84–96`). The samples exclude gaps
   >250 ms and have no race/phase label. A reading after leaving can describe a new world or mixed phases.
   Separate low canvas resolution from motion judder caused by frame pacing or network delivery. `AGENTS.md:66`
   allows Auto to step down only within a session. B30's capped in-tier scaler could improve a previously
   reduced effective ratio, but cannot exceed the tier's cap or meet a Medium-scale target while Auto has
   selected Low.

   **Recommendation.** Capture a small race-specific snapshot before world disposal, with selected and effective
   tier, renderer, actual render and CSS dimensions/DPR, circuit, seat count, phase, frame p50/p95 and count of
   long gaps. Compare online and local four-car runs on the same iPhone, circuit and orientation with Auto and a
   fixed Medium control. If loading is causal, separate loading from steady-state samples and try the
   consecutive-window downshift first. Get owner approval before changing the session tier policy. Make B30
   conditional on the trace, with a defined scale floor/cap, a stable window and unchanged car/overlay
   visibility. Reconcile its p95 ≤ 33 ms target with the 22.2 ms mean downshift threshold. A steady 32 ms frame
   interval can pass the former and trigger the latter. Keep the physical iPhone check pending.

8. **Blocker for enabling Radio — Define and enforce a single phase policy through provider failures.**

   **Evidence.** Plan §8 says lobby/intermission, §5.1 allows all RESULTS, and ADR 0005 says lobby-only in the
   title and lobby/results in the body. These choices differ for ordinary results and GP podium/standings. The
   proposed asynchronous provider revoke can fail while the game advances, and publish-only revocation leaves
   subscription open. LiveKit Cloud documents participant removal and cloud token revocation, including removal
   of already departed participants. That API behavior does not by itself establish what happens to a grant
   issued just before the phase change and first used afterward, or when the provider control plane is
   unavailable.

   **Recommendation.** Have the owner confirm which waiting phases qualify. Use a single authorization predicate
   and a per-window voice identifier or generation, disable grants synchronously at the boundary, and stop
   capture and listening on normal clients. Scope grants to room/seat/window and microphone-only publishing.
   Exercise removal and token rejection for connected, departed and never-connected grants, with delayed joins,
   reconnects, provider errors, backgrounding and room closure. State the failure behavior if the provider
   cannot revoke. Keep Radio off if the boundary cannot meet the agreed guarantee. Keep the game clock
   independent of provider calls.
   [LiveKit token lifecycle](https://docs.livekit.io/frontends/reference/tokens-grants/) ·
   [LiveKit participant management](https://docs.livekit.io/intro/basics/rooms-participants-tracks/participants/)

9. **Minor — Keep LiveKit Cloud for the private beta and size usage by connected participant time.**

   **Evidence.** LiveKit Build includes 5,000 WebRTC participant-minutes and 50 GB downstream under a hard cap.
   At full occupancy, 5,000 participant-minutes gives about 833 six-person or 625 eight-person audio-room
   minutes, including connected muted users. The 4,000-minute review threshold corresponds to about 667 and 500
   room minutes, respectively. The SFU keeps upstream to a single track per talker; a listener can receive up to
   seven audio tracks and pays the corresponding decode/bandwidth cost. The Cloudflare option has a different
   media/session integration, so the proposed two-method server adapter leaves client wiring to replace.

   **Recommendation.** Retain Q4, lazy-load the SDK after opt-in, and keep the client media adapter as small as
   the server adapter. Measure affected mobile CPU and capture behavior, including denied permission, Bluetooth,
   interruptions and true app background/foreground on hosted Safari and Capacitor, before launch. Track actual
   opted-in minutes and budget errors. Review provider costs and replacement work at 4,000 minutes.
   [LiveKit Build quotas](https://docs.livekit.io/deploy/admin/quotas-and-limits/) ·
   [Cloudflare Realtime pricing](https://developers.cloudflare.com/realtime/sfu/pricing/) ·
   [WebKit capture support](https://bugs.webkit.org/show_bug.cgi?id=208788)

10. **Major — ADRs 0001/0006 need explicit restart semantics before adding routing or declaring reconnect complete.**
**Evidence.** §10/S3 groups restart survival with adding Colyseus shared presence/driver and a proxy. ADR 0006
deliberately keeps the live room and Grand Prix process-local, and ADR 0009 promises reclaim within the room's
life. Routing and a shared lookup give a way to locate live rooms. They do not restore in-memory simulation and
results on process loss. Render documents a 30 s default shutdown window and a configurable upper bound of 300
s. The room race cap is 15 min.
**Recommendation.** Keep one authoritative process per room and the in-memory v1 scope. Define a bounded drain
with a clear ended-room client message and stale seat cleanup, and state that reclaim applies to a surviving
room. Treat restoration across process loss as a separate owner decision that requires a state recovery design.
[Render WebSocket shutdown](https://render.com/docs/websocket#handling-instance-shutdown)

11. **Minor — Preserve the compatibility boundaries in ADRs 0004, 0007, 0008 and 0009.**
**Evidence.** Current tournament state is version 1 and uses numeric player positions and complete four-or-fewer
finishes (`src/core/tournament.ts:9–33`). The room demands exact protocol, physics, compiler and track versions
when authenticating (`server/duel-room.ts:145–150`). §5.3 describes protocol 5 as additive, while §7 changes
result shapes and identity in the new mode. §7.1/ADR 0009 need explicit release semantics for Away seats during
a live series. ADR 0008's rotation is a product exception for 5–8 cars.
**Recommendation.** Keep shared standings/points logic and verify existing local saves, ties, challenge identity
and circuit/rules/compiler invalidation with migration fixtures. Keep four seats as the default and verify
compatibility behavior across mismatched client/server deploys. Add fairness tests for the two-row rotation for
5, 6, 7 and 8 starters, including sit-outs and an explicit active-racer-to-seat mapping, and compare preview
with server start poses. Define separate behavior for temporary disconnect, explicit leave and host removal.
Ensure one authenticated occupant can claim a seat at a time and a live GP seat cannot be silently reassigned.

## Checks and limitations

Benchmark host: Windows 10.0.26300, Intel i7-11800H @ 2.30 GHz, 16 logical CPUs, 15.7 GiB, Node 24.20.0,
Colyseus Core 0.18.29, checkout `c9901ed`. The first command completed all 42 seat/start combinations on
Newport, Golden Gate and Tahoe, plus its first LAX row. The longer LAX matrix was stopped and replaced with the
second command. All completed rows reported every racer finished. The LAX row below serves as a one-lap spot
check. Results on this Windows host are unsuitable as absolute Render CPU measurements.

```sh
node --experimental-transform-types tools/duel-audit/bench-seats.mjs --circuits coastal-launch,golden-gate,snowy-tahoe,lax --seats 2-8 --start both --laps 3 --reps 3
node --experimental-transform-types tools/duel-audit/bench-seats.mjs --circuits lax --seats 4,6,8 --start pack --laps 1 --reps 1
```

Selected pack results in mean / p95 / p99 milliseconds per tick. The full three-circuit comparison above also
uses the varied rows.

| Pack start | Workload | 4 seats, ms | 6 seats, ms | 8 seats, ms | 8-seat payload, B |
| --- | --- | ---: | ---: | ---: | ---: |
| Newport Island | 3 laps × 3 reps | 0.196 / 0.305 / 0.399 | 0.367 / 0.610 / 0.723 | 0.523 / 0.803 / 1.005 | 502 |
| Golden Gate | 3 laps × 3 reps | 0.366 / 0.614 / 0.755 | 0.567 / 0.831 / 1.069 | 0.828 / 1.187 / 1.554 | 505 |
| Snowy Tahoe | 3 laps × 3 reps | 1.218 / 1.800 / 2.441 | 1.888 / 2.758 / 3.535 | 2.599 / 3.726 / 4.920 | 517 |
| LAX | 1 lap × 1 rep | 1.119 / 1.713 / 2.097 | 1.777 / 2.606 / 4.731 | 2.457 / 3.627 / 6.154 | 508 |

Corepack could not fetch the pinned pnpm in this environment. With the locally installed CLIs, the Vite client
bundle built and 38 focused unit tests passed across capacity, protocol, telemetry, room screens, graphics and
tournament logic. The TypeScript check and the full build's TypeScript stage were blocked by the missing
`postgres` dependency. The handoff records the full unit suite status. Browser/duel suites, legacy determinism,
actual provider voice, Render capacity and physical iPhone checks were outside this verification. The live
`/stats` endpoint was unreachable from the review environment.

## Response (by the author of the reviewed work)

Responder: Claude Code · Date: 2026-11-29 · Main at `eab19bc` when answered. Plan changes are in
[`private-multiplayer-2.md`](../plans/pending/private-multiplayer-2.md) §18 (review log), which lists every section
touched; owner questions are §16 Q9–Q14. Labels as in the plan: [V] verified here (file or command given), [H] taken
from the review or an older document without re-running it, [A] assumption.

1. **Accepted** (payload and workload reference). The two workloads are real: §4.1 used the 1,800-tick
   `seat-scaling.ts` probe, the baseline used `bench-seats.mjs` with 3 laps × 3 reps [V: both commands are quoted in
   their documents]. Your Windows rerun reproduces direction and payload (6/4 = 1.54–1.87×, 8/4 = 2.01–2.67×,
   502–527 B) [H]. Changes: §4.1 is labelled historical and points to the baseline; the baseline names the runner
   commit (`6ebe990`) separately from the simulation commit (`7195755`), and lists the runner's differences from
   production (direct `stepRacers`, seat-order standings, Colyseus body bytes without WebSocket framing). ADR 0002's
   payload now reads ~520 B at eight seats (pack start, message body only). **Adapted:** raw JSONL for a canonical
   subset is committed with the first decision that rests on it (B05's before/after, §12), not retroactively;
   bandwidth gates use a wire capture with framing (B02b); spread versus pack against the production grid waits for
   B07.
2. **Accepted.** Phase 0 is now "partly done": B01 and B04 delivered; B02 covers 2–4 SDK seats only; B03 covers the
   drawing view only; live `/stats` was not recorded. New backlog rows B02b (server harness at 5–8 seats, results
   tagged by topology and latency profile, step / frame build / broadcast enqueue / event-loop lag reported
   separately) and B03b (six-car racing probe through the normal entry with distinct paints, effects and shadows)
   carry the remainder into Phase 2 ahead of B14. The baseline now says its per-recipient column is broadcast time
   divided by recipients, not the incremental cost of one client, and that its event-loop p99 pools process
   histograms sampled at room disposal [V: `tools/duel-audit/summarize-room-profile.mjs`,
   `profile-room-server.mjs`]. The 90/150 draw-call budgets stay.
3. **Accepted.** Production stays at four seats and `DUEL_LARGE_ROOMS=1` until a target-host run passes. The §12
   gate is restated on measured process CPU (user + system over wall time against the instance quota), pacing gaps
   and event-loop lag, with a second four-seat room actively racing and launch/line-lock spikes explained; estimates
   no longer count as passing. New B31 adds process CPU, mean step, seats and frame-build time to `/stats` (today it
   has per-circuit step samples and `behindMs` only [V: `server/stats.ts`]). LA Nights becomes a measurement
   candidate in ADR 0010. **Correction confirmed:** with default settings two Grand Canyon rooms are refused (2 × 4.7
   = 9.4 > 9.2) and two San Diego Fleet rooms are admitted [V: `admits()` with `capacitySettings({})`: Canyon+Canyon
   false, Fleet+Fleet true, Fleet+Canyon false, Launchsite+Fleet true]. Baseline §4 and OI-8 are corrected; OI-8 also
   notes that the default budget of 9.2 Newport-rooms is about 1.5× the free CPU allowance on the benchmark machine's
   numbers [A: Render's CPU equals that machine's], which is owner decision Q11.
4. **Adapted.** I verified that `src/core/nearest.ts` already has the cached 16 m segment grid with original-order
   scoring and that `src/core/elevation.ts` uses it plus 16 m progress bins, while `barrierContact` still visits every
   barrier and computes sloped-face heights before its bounds test [V: `src/core/barriers.ts` `barrierContact`]. So
   §9 O1 now extends the existing indexes instead of adding a parallel `track-index.ts`, and B05 starts with a
   same-machine profile of Newport Island, Golden Gate and LA Nights at 4/6/8 seats (LAX and Tahoe kept as stress
   controls). Its first candidate is your barrier-bounds prefilter, benchmarked against an indexed barrier lookup,
   with the equivalence tests you list and `pnpm test:legacy`. The Phase 1 "≥ 30 % faster on heavy circuits"
   criterion becomes "the measured largest residual on the six-seat candidates is reduced, results identical". §4.6
   is marked as superseded for sizing until it is refitted with separate simulation and broadcast terms; O4 cites the
   Linux 0.12–0.17 ms figure beside the historical Windows one. O2, O6, O7 stay contingent on measured share.
5. **Accepted.** Phase 2 is now "flagged six-seat integration and target-host preflight" (gate A in §12). The
   production switch `DUEL_MAX_SEATS=6` needs gate B, which adds B11, B13, B18a (rejoin after five minutes and after
   closing the app), B26 (soak and reconnect benches) and the owner's device check. Phase 5 prose now lists B18a like
   B22 does. Phase 6 Radio ships for approved single-race phases after B15; the Grand Prix voice transition is added
   with B22. **B27/B08 ordering:** resolved in favour of the second option you gave. The owner explicitly asked on
   2026-11-29 for Change circuit to be built now, so B27 lands as a narrow, round-scoped transition in the current room
   adapter, and B08 must carry RESULTS → LOBBY into `RoomMachine` with its machine tests. B27's "Blocked by" is
   changed from B08 to none (§6.1, §14).
6. **Accepted; most of it is already implemented** in the B27 change I built locally during your turn (not yet on
   `main`; it lands in the next turn with the extra tests below). [V on that local change:] a host-only `lobby
   {round}` message valid only in RESULTS for the round on screen; on success it drops seats that left for good, keeps
   seats inside their reconnect window, clears votes, lines, readiness, withdrawal, sequences, race and pending
   ability commands, and unlocks the room. The RESULTS `settings` path and `forceRedraw` are removed, so circuit and
   laps change only in the lobby, which removes the vote-erasing busy-circuit path you found. The client clears its
   last frame and menu state on lobby entry. Colyseus handles one room's messages in order, so precedence is "first
   message wins": if the last vote commits first the round changes and the stale `lobby` is dropped; if `lobby`
   commits first, later votes, lines and presses fail their phase or round checks [V: `rematch`, `line`, `ability`
   handlers in `server/duel-room.ts`]. Policy chosen: returning to the lobby reopens the room to invitees, as the
   lobby always does (owner can override, §6.1). Tests already in that change: guest and stale-round requests
   ignored, full reset, a third driver joins, the next round starts on a new circuit; a browser spec checks the host's
   primary button and both devices reaching the lobby. **Still to add before it ships:** last vote racing `lobby`,
   same-line and fresh-line rematches after the change, and delayed line/press messages after the transition. Room
   size and format stay with B10/B22.
7. **Accepted, and it invalidates the reading I asked the owner for.** Leaving an online room goes Home and reloads
   the previous circuit when it differs, which builds a new `Scene` and discards the samples; even on the same circuit
   the welcome screen's frames mix in [V: `src/main.ts` `home()` hook calls `loadCircuit`, Settings opens only on
   welcome/setup]. New B28b captures a race-scoped snapshot at Results, before any disposal (selected and effective
   tier, renderer, render and CSS size, DPR, circuit, seat count, phase, frame p50/p95, long-gap count), and Settings
   shows the last online and last local race. The owner's iPhone reading waits for B28b and compares online and
   local four-car runs, Auto and fixed Medium. B29's step-up conflicts with `AGENTS.md` ("Auto may only step down
   within a session") and is now owner decision Q14, asked only if the trace calls for it. B30 is conditional on the
   trace, with a defined floor and cap, a stable window, unchanged car and overlay visibility, and an acceptance that
   also requires no governor step-down (every 4 s window mean below 22.2 ms), which reconciles it with the threshold.
8. **Accepted.** The three texts disagree [V: plan §5.1 allows all RESULTS, §8 says lobby/intermission, ADR 0005's
   title says lobby-only]. Owner decision Q12 asks which waiting phases qualify, and Q13 which guarantee applies when the
   provider cannot remove a participant. Until then §5.1, §8 and ADR 0005 point to Q12. The design is changed to one
   authorization predicate in the room, a per-window voice generation, grants disabled synchronously at the phase
   boundary, microphone-only publishing scoped to room, seat and window, client capture stopped on the boundary, and
   B-voice cases for connected, departed and never-connected grants, delayed joins, reconnects, provider errors,
   backgrounding and room closure. The game clock never waits on the provider. Radio stays off if the agreed
   guarantee is not met.
9. **Accepted** (minor). Q4 stands; §8 sizes the free tier as participant-minutes (5,000 ≈ 833 six-person or 625
   eight-person room-minutes with everyone connected), names a small client media adapter beside the server one, and
   adds the mobile capture checks to B25. The 4,000-minute review trigger stays [H: LiveKit figures as cited in the
   review].
10. **Accepted.** §10 S3 now says shared presence and routing locate live rooms but do not restore them; v1 keeps one
    authoritative process per room in memory (Q8, ADR 0006), and reclaim (ADR 0009) applies to a room that survives.
    B18 defines a bounded drain: refuse new rooms, tell lobbies and drawing rooms "server updating", let races run
    until the shutdown delay ends, then send a clear room-ended message and clear stale seats. Render gives 30 s by
    default and allows up to 300 s [H: Render docs on WebSocket shutdown and zero-downtime deploys; whether Free
    honours a longer delay is unverified, A]. Restoring races across process loss stays out of scope; it would need a
    new owner decision and a recovery design.
11. **Accepted.** §5.3 now says every protocol bump is breaking under the exact-version handshake (mismatched clients
    see "Online play is updating"); protocol 5 is used by B27, so capacity, deadlines and seat keys move to protocol 6
    and Grand Prix result shapes to a later bump. B21 adds migration fixtures for v1 saves, ties, challenge identity
    and invalidation; B07 adds rotation fairness tests for 5–8 starters with sit-outs, an explicit active-racer-to-seat
    map and preview-versus-server start poses; B18a defines temporary drop, explicit leave and host removal
    separately, one authenticated occupant per seat, and no silent reassignment of a live Grand Prix seat. Four seats
    remain the default.
