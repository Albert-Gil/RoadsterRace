# Benchmarks

Reproducible measurements that back performance decisions. Any agent proposing an optimization runs the same
benchmark on the same machine before and after, and puts both numbers in the commit or review.

| What | Command (repository root) | Notes |
| --- | --- | --- |
| Simulation step and frame bytes per room (4 cars, 1–16 rooms) | `node --experimental-transform-types tools/benchmark-private-duels.mjs` | Original room benchmark |
| Baseline vs candidate: simulation, line locking, real server with SDK clients, browser playback | see "Reproduction" in [`../PRIVATE_DUELS_PERFORMANCE_AUDIT.md`](../PRIVATE_DUELS_PERFORMANCE_AUDIT.md) (`tools/duel-audit/*`) | Needs a baseline checkout in a worktree |
| Step time, contacts and frame bytes for 2–8 seats (optionally against a baseline checkout) | `node --experimental-transform-types tools/duel-audit/bench-seats.mjs --seats 2-8 [--start pack,spread] [--base ../RoadsterRace-base]` | Maintained runner (plan B01); headers record each build's abbreviated and full commit, dirty flag, runner SHA-256 and a portable SHA-256 of `src/` (`/`-separated relative paths with a leading `/`, CRLF read as LF in text files, so Windows and Linux checkouts agree); results in `2026-11-29-baseline.md`, B05 records |
| Private Race motion, shared path reconstruction and 20/30 Hz cadence | [Reproduction and results](2026-12-02-private-race-motion.md) | 4 seats and concurrent Newport rooms |
| Real server + SDK clients, any matrix | `DUEL_AUDIT_MATRIX="coastal-launch:4,lax:4" node tools/duel-audit/run-duel-profile.mjs`, then `node tools/duel-audit/summarize-room-profile.mjs duel-server.jsonl duel-clients.jsonl` | Step, fan-out per recipient, receive gaps, RTT, event-loop lag |
| Reconnect across lobby, drawing, racing and Results | `node --experimental-transform-types tools/duel-audit/bench-reconnect.mjs [--away]` | Loopback SDK, 50 token reconnects per phase by default. `--away` checks a seat-key rejoin after five real minutes (one lobby trial unless `DUEL_RECONNECT_PHASES` is set). [Non-lobby sample](2026-12-02-b26-away-nonlobby.md). Optional `DUEL_RECONNECT_RTT_MS` / `DUEL_RECONNECT_JITTER_MS` route clients through the latency proxy ([WAN profiles](2026-12-02-b26-wan-reconnect.md)). See the [B26 local record](2026-12-01-b26-reconnect.md) for setup and scope. |
| Process SIGTERM drain (B-restart) | `DUEL_RESTART_LOG=artifacts/b26-restart.jsonl node --experimental-transform-types tools/duel-audit/bench-restart.mjs` | Spawns built `duel:serve`, signals SIGTERM with lobby + racing rooms. See [B26 restart](2026-12-02-b26-restart.md). |
| Room soak (B-soak) | `DUEL_SOAK_LOG=artifacts/b26-soak.jsonl DUEL_SOAK_MS=14400000 node --experimental-transform-types tools/duel-audit/bench-soak.mjs` | Default 4 h create/race/destroy with RSS/FD samples. [Official Linux result](b26-3-official-linux.md) and [Windows history](2026-12-03-b26-soak-windows.md). |
| B14 Gate A review | [Historical Render preflight](2026-12-03-b14-gate-a-review.md) | Each topology has three repetitions. Raw client and provider evidence archived. Gate B remains open. |
| Grand Canyon four-seat incident (B33.4) | [Render incident and local projection comparison](2026-12-03-grand-canyon-online.md) | Production CPU, backlog, and same-machine four- and six-seat benchmark |
| CPU profile of a race | `node --cpu-prof --import tsx docs/plans/pending/private-multiplayer-2-evidence/profile-race.ts <circuit>` | Open the `.cpuprofile` in Chrome DevTools |
| CPU profile of the room step, 2–8 seats, summarized | `node --cpu-prof --cpu-prof-dir=<dir> --experimental-transform-types tools/duel-audit/bench-seats.mjs --circuits <id> --seats 6 --reps 1`, then `node tools/duel-audit/summarize-cpu-profile.mjs <dir>/*.cpuprofile --within race` | Self time by function and file; `--without warmUp,prepareRoutes,packTick` keeps measured steps only; `--inclusive f,g` gives caller totals with stated denominators, and `--inclusive "f|g"` counts a sample once when either is on the stack; `--wrapper <name>` sets the race wrapper (`contactRace` for the probe; `ofRace` is null when absent) (B05; `2026-11-29-b05-profile.md`, `2026-11-29-b05-branch.md`) |
| Centre-line query work per surface sample: rings, candidates and projections for the original, reuse and seeded queries | `node --experimental-transform-types tools/duel-audit/count-centre-line-candidates.mjs` | Counts on six-seat pack races and checks that every variant returns the same distance (B05 change 3; `2026-11-29-b05-centre-line.md`) |
| Car-to-car workload before a broad phase: pack, varied and controlled spread starts | `node --experimental-transform-types tools/duel-audit/probe-car-contacts.mjs --circuits golden-gate,la-nights,coastal-launch --seats 6,8 --starts pack,varied,spread` | Nearest-car distance, close pairs, impacts, scrapes and step time after ghosting; `--count` adds the solver's own counters (occupancy, eligible, rejected, swept, narrow, accepted; time without it), `--mode all-pairs|boxes` picks the broad phase; profile with `--cpu-prof` and `--within stepRacersUsing --without warmUp --wrapper contactRace --inclusive "vehicleContact\|sweptContact"` (plan §9 O6)  |
| Draw calls per car in the browser | `node tools/duel-audit/probe-car-draw-calls.mjs` with `pnpm dev` running | Relative numbers only on software WebGL |
| On a real device | Settings → Graphics: last online and last local race notes (frame times, what was not counted, Auto tier history) | Read after playing (plan B28b; procedure in `AI_HANDOFF.md`) |
| Live server | `https://roadster-race-duels.onrender.com/stats` | Step median/p95/max per circuit per minute, `behindMs`, rooms, cold start |
| Presentation frame time | `tools/benchmark-presentation.mjs` | Owner PC benchmark (pending, `OPEN_ISSUES.md` OI-3) |

Rules:
- Record machine (CPU, cores, OS, Node, browser), commit hashes, and the exact command with every result.
- Compare ratios across machines, not absolute times. Report median, p95 and p99 (and max when it matters).
- Keep raw results out of git unless they back a decision; then commit a short Markdown summary here
  (`YYYY-MM-DD-<topic>.md`) with the numbers and commands.
