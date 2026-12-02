# B26 non-lobby Away sample

## Scope

Loopback SDK, Newport Island, two seats, Radio off, four-seat ceiling. The guest dropped without consent. After the seat became Away the runner held five real minutes (`holdMs` 300000), then reclaimed the seat with its key.

Drawing and racing do not stay in that phase for five minutes: the drawing deadline is 30 s and a one-lap Newport race finishes sooner. Success there is the same seat, room and driver count, a rotated key, and `away` cleared. Lobby and results must stay in phase. This sample does not replace the token **200/200**, lobby Away **1/1**, SIGTERM or WAN records, and it is not the 50-trial Gate B denominator. Two further results trials were not required.

Phone app-close is the owner **OI-3** confirmation already recorded on 2026-12-02 (America/Los_Angeles). A local Playwright run of `tests/duels/rejoin.spec.ts` (page close, then Rejoin) passed on the pre-protocol-11 tree and was not re-run.

## Reproduce

```bash
corepack pnpm duel:build
PORT=2701 CUP_MEMORY=1 VOICE_PROVIDER=off corepack pnpm duel:serve
```

```bash
export DUEL_AUDIT_PORT=2701
DUEL_RECONNECT_PHASES=drawing,racing,results DUEL_RECONNECT_AWAY_TRIALS=3 \
  DUEL_RECONNECT_LOG=artifacts/b26-away-nonlobby.jsonl \
  node --experimental-transform-types tools/duel-audit/bench-reconnect.mjs --away
```

Unset `DUEL_RECONNECT_PHASES` keeps the old one-lobby Away trial. Promote only rows with `holdMs` 300000.

## Build identity

Linux `6.12.113+`, `x86_64`, Node `v22.23.5`. Local `dist-server` included the idle-cap change and reported contract `a279cd231f885ce522ae6ed5bf8e3e0e`, protocol 10, physics 22, compiler 21, `voice=off`, `maxSeats=4`. Protocol 11 (host kick) landed after this capture.

## Results

7/7 captured trials passed. The runner was stopped after results 1/1, so the file has no summary lines. Raw capture: [JSONL](results/2026-12-02-b26-away-nonlobby.jsonl). Run header `at` 2026-12-02T09:14:28.639Z (2026-12-02 01:14:28 America/Los_Angeles).

| Drop phase | Passed | Resume phase | Median resume (ms) | Max resume (ms) |
| --- | ---: | --- | ---: | ---: |
| Drawing | 3/3 | lobby | 17.01 | 18.27 |
| Racing | 3/3 | results | 15.09 | 15.69 |
| Results | 1/1 | results | 14.65 | 14.65 |

Every `disconnectedMs` was 300000–300009. Each rejoin rotated the seat key.
