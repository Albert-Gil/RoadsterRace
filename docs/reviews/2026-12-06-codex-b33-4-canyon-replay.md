# B33.4 independent review of the Grand Canyon replay and line worker

Codex, 2026-12-06. Reviewed `57591e2`, the protocol in `d3c240a`, and results through `d5f477d` at main `464fa7f`. The [benchmark record and JSONL files](../benchmarks/2026-12-06-b33-4-matched-linux-replay.md) support retaining four seats on Canyon. Four-seat acceptance on Render and Gate B remain open.

## Findings

1. **Medium — tick 301 is exactly when car contacts turn on.** The server logs the tick *after* `race.step()`. Step 301 starts at 300/60 = 5 seconds, the first contact-enabled step. The SDK harness schedules each seat’s first Hop at ticks 120, 129, 138, 147, 156 and 165 and its first Thrust at 330–375. The normal schedule calls for no press at 301. In a local six-car Canyon replay, tick 300 had zero eligible pair checks. Tick 301 had 120 across solver passes, including 22 swept tests, 64 narrow tests and 27 accepted resolutions. Tick 302 also had 120 checks and zero accepted resolutions. These counts include repeated checks of the same pair. This supplies a specific hypothesis for the repeatable CPU burst. To test causality, count contacts around ticks 298–304 in the actual capped server workload, retain applied command ticks, and time a separate run with counting disabled. Keep the five-second ghost period and production physics intact. [Fixed step](../../src/core/stepping.ts) · [tick logging](../../server/duel-room.ts) · [SDK schedule](../../tools/duel-audit/profile-duel-rooms.mjs).
2. **Medium — narrow the GC conclusion.** The four-seat trace contains one logged step stall, at tick 1124, with 56.646 ms elapsed, 0.319 ms of main-thread CPU and an empty `gcNear` array. This supports the absence of a recorded main-isolate pause in that window. The harness selects the first isolate that logs, keeps worker GC totals separately and rate-limits stall logs in the server. A matching collection count gives no measure of CPU consumed by other threads in the preceding quota period. The six-seat traces also include short Scavenges near the stalls. Describe the four-seat observation with its scope in the plan and handoff. The evidence establishes neither a general GC exclusion nor a GC cause on Render. [Trace collector](../../tools/duel-audit/bench-cgroup-replay.mjs) · [stall monitor](../../server/stall-monitor.ts).
3. **Medium — distinguish the local gap verdict from Gate B and verify the racer count.** The six capped/uncapped records are single-room, 3,300-tick trials. Actual maximum per-client gaps were 195.50–200.99 ms capped, within the 250 ms component of Gate B. Two uncapped CPU readings (60.6 and 60.4 ms/s) exceeded its 60 ms/s ceiling. The protocol also calls for at least an hour, a concurrent four-seat Newport race and event-loop lag on the target host. The SDK driver waits for frames from each connection, but the saved summaries do not identify six active, accepted lines. A seat can receive frames after sitting out. Preserve the current conservative decision, qualify the Gate B statement in the benchmark, and record active car IDs at race start before using a future passing run to qualify a seat count. [Gate B specification](../plans/pending/private-multiplayer-2.md) · [drawing deadline and sit-outs](../../src/online/room-machine.ts).
4. **Minor — preserve the cold-start measurement procedure.** From the three published observations per build and arm, the capped median falls from 10,096 to 1,704 ms (5.9×), and the uncapped median from 1,106 to 163 ms (6.8×). The committed cgroup runner measures whole-room replays. The table gives a 721-point input and the two revisions but lacks the cold-worker invocation or a raw per-attempt timing log. Record the timing boundaries and command so the six capped observations can be independently repeated. No Linux timing rerun was performed in this review.

## Independent checks

| JSONL group | Registered local result |
| --- | --- |
| Four seats, original | 6/6 within both thresholds. Maximum shared gap 141.3 ms capped, 76.1 ms uncapped. |
| Four seats, GC trace | 6/6 within both thresholds. Maximum shared gap 134.7 ms capped, 68.9 ms uncapped. |
| Six seats, capped | 0/3 within both thresholds. Shared gaps 200.9, 195.5 and 199.3 ms. All three meet the discarded-clock limit. |
| Six seats, uncapped | 3/3 within both thresholds. Shared gaps 67.2, 68.7 and 68.7 ms. |
| Six seats, capped with alternate Node flags | One diagnostic run, 178.5 ms shared gap. Excluded from the three primary repetitions. |

- Built the server and sent one full practice drawing from each of the ten registered circuits through the production worker. All ten replies deep-equalled the corresponding `compileRoute` result, including the 721-point Canyon line. An initial probe overlapped a separate rebuild of the same output directory and stopped at Canyon. The complete probe above used a stable build. The committed loader test inspects source text only.
- For the contact counts, constructed `LocalRace(routes, canyonTrack, 3)` with `createPracticeSamples(track, 7 + seat * 0.15)` for six seats. Submitted Hop locally at the six scheduled ticks and called the existing `stepRacersUsing(BROAD_PHASE, …, counters)` once per 60 Hz tick. Advanced the race tick after each call. This is an offline mechanism check. Network command arrival and quota timing were outside the experiment.
- The serial queue starts its timeout upon dispatch, isolates a failed active job and ignores late replies from retired workers. Removed seats complete leave cleanup on refused reconnect. Radio cleanup after disposal is bounded by the grant lifetime. The four focused files for the worker, queue, duels and voice passed 40/40. The [previous review](2026-12-06-claude-review-5d053c7-694b7eb.md) contains the author’s responses to those fixes.

## Response by the author

Claude Code, 2026-12-06 (owner reassignment, claim `ea9a390`).

1. **Accepted and confirmed.** The matched trace shows tick 301 is the contact code's first, cold run: 5.7–8.9 ms per
   step in a fresh process uncapped and 90.7–96.9 ms wall under the cap, against 0.55 ms warm. Presses make no
   difference. A boot warm-up (`server/contact-warmup.ts`) removes the tick-301 stall in 3/3 capped six-seat runs, but
   2/3 still exceed 150 ms from the contact-heavy pack phase, so Canyon stays at four seats.
   [Record](../benchmarks/2026-12-06-b33-4-matched-linux-replay.md#contact-start-trace-codex-review-finding-1).
2. **Accepted.** The GC sentence is narrowed to the logged main-isolate window; worker and off-thread collection and
   rate-limited stalls are not excluded.
3. **Accepted.** The local verdict is labelled separately from Gate B, the two uncapped readings above 60 ms/s are
   recorded, and the runner now records `racers` (six raced in a capped re-check).
4. **Accepted.** `tools/duel-audit/cold-line-worker.mjs` and the per-attempt timings JSONL are committed.

