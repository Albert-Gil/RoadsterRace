# Benchmarks

Reproducible measurements that back performance decisions. Any agent proposing an optimization runs the same
benchmark on the same machine before and after, and puts both numbers in the commit or review.

| What | Command (repository root) | Notes |
| --- | --- | --- |
| Simulation step and frame bytes per room (4 cars, 1–16 rooms) | `node --experimental-transform-types tools/benchmark-private-duels.mjs` | Original room benchmark |
| Baseline vs candidate: simulation, line locking, real server with SDK clients, browser playback | see "Reproduction" in [`../PRIVATE_DUELS_PERFORMANCE_AUDIT.md`](../PRIVATE_DUELS_PERFORMANCE_AUDIT.md) (`tools/duel-audit/*`) | Needs a baseline checkout in a worktree |
| Step time, contacts and frame bytes for 1–8 cars on any circuit | `npx tsx docs/plans/pending/private-multiplayer-2-evidence/seat-scaling.ts <circuits> 1800` | Scratch probe; replaced by Phase 0 runner (plan B01) |
| CPU profile of a race | `node --cpu-prof --import tsx docs/plans/pending/private-multiplayer-2-evidence/profile-race.ts <circuit>` | Open the `.cpuprofile` in Chrome DevTools |
| Draw calls per car in the browser | `docs/plans/pending/private-multiplayer-2-evidence/car-draw-calls.mjs` with `pnpm dev` running | Relative numbers only on software WebGL |
| Live server | `https://roadster-race-duels.onrender.com/stats` | Step median/p95/max per circuit per minute, `behindMs`, rooms, cold start |
| Presentation frame time | `tools/benchmark-presentation.mjs` | Owner PC benchmark (pending, `OPEN_ISSUES.md` OI-3) |

Rules:
- Record machine (CPU, cores, OS, Node, browser), commit hashes, and the exact command with every result.
- Compare ratios across machines, not absolute times. Report median, p95 and p99 (and max when it matters).
- Keep raw results out of git unless they back a decision; then commit a short Markdown summary here
  (`YYYY-MM-DD-<topic>.md`) with the numbers and commands.
