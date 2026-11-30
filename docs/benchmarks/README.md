# Benchmarks

Reproducible measurements that back performance decisions. Any agent proposing an optimization runs the same
benchmark on the same machine before and after, and puts both numbers in the commit or review.

| What | Command (repository root) | Notes |
| --- | --- | --- |
| Simulation step and frame bytes per room (4 cars, 1–16 rooms) | `node --experimental-transform-types tools/benchmark-private-duels.mjs` | Original room benchmark |
| Baseline vs candidate: simulation, line locking, real server with SDK clients, browser playback | see "Reproduction" in [`../PRIVATE_DUELS_PERFORMANCE_AUDIT.md`](../PRIVATE_DUELS_PERFORMANCE_AUDIT.md) (`tools/duel-audit/*`) | Needs a baseline checkout in a worktree |
| Step time, contacts and frame bytes for 2–8 seats (optionally against a baseline checkout) | `node --experimental-transform-types tools/duel-audit/bench-seats.mjs --seats 2-8 [--base ../RoadsterRace-base]` | Maintained runner (plan B01); headers record each build's commit, dirty flag and SHA-256 of `src/`; results in `2026-11-29-baseline.md`, B05 records |
| Real server + SDK clients, any matrix | `DUEL_AUDIT_MATRIX="coastal-launch:4,lax:4" node tools/duel-audit/run-duel-profile.mjs`, then `node tools/duel-audit/summarize-room-profile.mjs duel-server.jsonl duel-clients.jsonl` | Step, fan-out per recipient, receive gaps, RTT, event-loop lag |
| CPU profile of a race | `node --cpu-prof --import tsx docs/plans/pending/private-multiplayer-2-evidence/profile-race.ts <circuit>` | Open the `.cpuprofile` in Chrome DevTools |
| CPU profile of the room step, 2–8 seats, summarized | `node --cpu-prof --cpu-prof-dir=<dir> --experimental-transform-types tools/duel-audit/bench-seats.mjs --circuits <id> --seats 6 --reps 1`, then `node tools/duel-audit/summarize-cpu-profile.mjs <dir>/*.cpuprofile --within race` | Self time by function and file; `--without warmUp,prepareRoutes,packTick` keeps measured steps only; `--inclusive f,g` gives caller totals with stated denominators (B05; `2026-11-29-b05-profile.md`, `2026-11-29-b05-branch.md`) |
| Draw calls per car in the browser | `node tools/duel-audit/probe-car-draw-calls.mjs` with `pnpm dev` running | Relative numbers only on software WebGL |
| On a real device | Settings → Graphics: last online and last local race notes (frame times, what was not counted, Auto tier history) | Read after playing (plan B28b; procedure in `AI_HANDOFF.md`) |
| Live server | `https://roadster-race-duels.onrender.com/stats` | Step median/p95/max per circuit per minute, `behindMs`, rooms, cold start |
| Presentation frame time | `tools/benchmark-presentation.mjs` | Owner PC benchmark (pending, `OPEN_ISSUES.md` OI-3) |

Rules:
- Record machine (CPU, cores, OS, Node, browser), commit hashes, and the exact command with every result.
- Compare ratios across machines, not absolute times. Report median, p95 and p99 (and max when it matters).
- Keep raw results out of git unless they back a decision; then commit a short Markdown summary here
  (`YYYY-MM-DD-<topic>.md`) with the numbers and commands.
