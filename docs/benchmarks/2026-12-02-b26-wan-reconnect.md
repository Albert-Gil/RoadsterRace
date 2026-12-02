# B26 WAN / latency-proxy reconnect profiles

## Scope

The existing Colyseus SDK reconnect runner (`tools/duel-audit/bench-reconnect.mjs`) routed guest/host sockets through `tests/duels/latency-proxy.ts` at the plan profiles **0 / 50 / 150±40 / 250 ms**. Token reconnects covered lobby, drawing, racing and Results. Pass floor stayed **≥ 98 % per phase**; only the transport wait budget scaled with RTT (`base + ceil(8×rtt + 4×jitter)`), recorded in each run header as `waitBudgetBaseMs`.

This is the B26 network slice for B-reconnect. It is not a physical cellular/WAN path, browser UI, Away hold, SIGTERM drain or 4 h soak. Owner device / Safari / app-close remain OI-3.

## Reproduce

```bash
corepack pnpm duel:build
PORT=2701 CUP_MEMORY=1 VOICE_PROVIDER=off corepack pnpm duel:serve
```

```bash
export DUEL_AUDIT_PORT=2701
# Primary Gate B network slice (defaults 5×10 = 50 trials/phase)
DUEL_RECONNECT_RTT_MS=150 DUEL_RECONNECT_JITTER_MS=40 \
  DUEL_RECONNECT_LOG=artifacts/b26-wan-150j40.jsonl \
  node --experimental-transform-types tools/duel-audit/bench-reconnect.mjs

# Companion profiles (this record used 5×5 = 25 trials/phase)
for pair in 0:0 50:0 250:0; do
  rtt=${pair%:*}; jit=${pair#*:}
  DUEL_RECONNECT_RTT_MS=$rtt DUEL_RECONNECT_JITTER_MS=$jit \
    DUEL_RECONNECT_ROOMS=5 DUEL_RECONNECT_TRIALS_PER_ROOM=5 \
    DUEL_RECONNECT_LOG=artifacts/b26-wan-$rtt${jit:+j$jit}.jsonl \
    node --experimental-transform-types tools/duel-audit/bench-reconnect.mjs
done
```

`DUEL_RECONNECT_PHASES=lobby,racing` can narrow measurement; progression through unmeasured phases still runs when later phases are selected. Keep `VOICE_PROVIDER=off` and production `DUEL_MAX_SEATS` default 4.

## Build identity

Linux `Ubuntu 24.04.5 LTS` (`6.12.113+`), `x86_64` Intel Xeon (4 logical processors), Node `v22.23.5`, pinned pnpm `11.25.0`. Claim HEAD `93e7546` on `main`. Isolated serve: `PORT=2701`, `VOICE_PROVIDER=off`, `CUP_MEMORY=1`, `/health` reported `voice=off`, `maxSeats=4`, `protocol=10`, `physics=22`, `compiler=21`, `tracks.coastal-launch=8`, `contract=f0621b14b02325a8496c6b38a5cc9561`. Bundled server SHA-256: `d34e0d4b118bd749ef20770d559718c3d84f26dd9fa055c876aa15463a23bc19`.

## Results

All profile runs exited 0. Primary **150±40** matrix **200/200** attempted and passed. Companion profiles **100/100** each (25×4 phases).

| Profile | Phase | Passed / planned | Median resume (ms) | p95 (ms) | p99 (ms) | Max (ms) |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 0 ms (direct) | Lobby | 25/25 | 8.15 | 9.53 | 9.97 | 9.97 |
| 0 ms (direct) | Drawing | 25/25 | 8.13 | 9.80 | 12.37 | 12.37 |
| 0 ms (direct) | Racing | 25/25 | 8.03 | 9.43 | 10.21 | 10.21 |
| 0 ms (direct) | Results | 25/25 | 8.11 | 9.70 | 12.46 | 12.46 |
| 50 ms | Lobby | 25/25 | 198.93 | 204.37 | 204.98 | 204.98 |
| 50 ms | Drawing | 25/25 | 198.26 | 202.32 | 203.56 | 203.56 |
| 50 ms | Racing | 25/25 | 203.08 | 205.95 | 207.72 | 207.72 |
| 50 ms | Results | 25/25 | 201.41 | 205.21 | 205.31 | 205.31 |
| **150±40 ms** | Lobby | **50/50** | 499.01 | 586.12 | 603.60 | 603.60 |
| **150±40 ms** | Drawing | **50/50** | 526.43 | 591.22 | 623.40 | 623.40 |
| **150±40 ms** | Racing | **50/50** | 511.52 | 623.62 | 637.69 | 637.69 |
| **150±40 ms** | Results | **50/50** | 514.28 | 613.05 | 660.12 | 660.12 |
| 250 ms | Lobby | 25/25 | 800.31 | 806.41 | 809.74 | 809.74 |
| 250 ms | Drawing | 25/25 | 801.74 | 808.06 | 809.52 | 809.52 |
| 250 ms | Racing | 25/25 | 801.60 | 806.54 | 807.98 | 807.98 |
| 250 ms | Results | 25/25 | 803.43 | 807.17 | 809.55 | 809.55 |

Raw captures: [0](results/2026-12-02-b26-wan-0.jsonl), [50](results/2026-12-02-b26-wan-50.jsonl), [150±40](results/2026-12-02-b26-wan-150j40.jsonl), [250](results/2026-12-02-b26-wan-250.jsonl).

Run headers (`at`, UTC → America/Los_Angeles):

- 150±40: 2026-12-02T04:52:54.828Z (2026-12-01 20:52:54 America/Los_Angeles), `waitBudgetBaseMs=6360`
- 0: 2026-12-02T04:56:55.305Z (2026-12-01 20:56:55 America/Los_Angeles)
- 50: 2026-12-02T04:59:03.717Z (2026-12-01 20:59:03 America/Los_Angeles)
- 250: 2026-12-02T05:01:32.393Z (2026-12-01 21:01:32 America/Los_Angeles), `waitBudgetBaseMs=7000`

## Notes

- Resume medians track roughly ~3–4× injected RTT (reconnect + seat/view sync over the proxy), not application failure.
- No phase required a pass-criteria change; no trial timed out under the scaled wait budget.
- Public Radio and production seat flags were untouched for these runs.

## Still open for B26

- 4 h B-soak — **deferred by owner** (runner on `main`)
- Owner physical Safari / cellular / app-close on hardware (OI-3)
- B32 skipped this turn (separate Next-queue item)
