# Online prediction and server refresh

Status: **SYNC-01 and SYNC-02 implemented** (2026-12-02). SYNC-03–SYNC-04 remain approved and not started. Do not start them in the SYNC-02 turn. The snapshot rate in SYNC-03 is still measured before any code.

Q11, the same day: keep `DUEL_CAPACITY` 9.2 and watch `/stats` `behindMs`. Do not set it to 6. No Render change. Baseline: `docs/benchmarks/2026-11-29-baseline.md` §4.

## Finding

OI-3 passed on Albert’s device the same day. B28b sometimes drops Auto to Low, and the PC looked better, but he attributes the online jumpiness to trajectory prediction and a low server refresh, not client frame rate. That cause was previously discussed with ChatGPT. Auto may step down, and not below Low. iPhones must still be able to choose Medium or higher. Do not retune graphics tiers, the frame governor, or render scale as this fix. B29, B30 and Q14 stay the separate resolution follow-up.

## What the code does now

Verified on `main`:

- The room simulates at 60 Hz and broadcasts a full quantized state every third tick, 20 Hz (`server/duel-room.ts`, `(countdown || race.tick) % 3 === 0`). [ADR 0002](../../adr/0002-keep-60-hz-simulation-and-20-hz-full-state-quantized-frames.md) keeps that rate and rejects delta frames and adaptive rates. The plan’s sizing table is about 22 KB/s for four seats and 81 KB/s for eight seats at 20 Hz.
- Other cars render from `FramePlayback`: a 100 ms buffer interpolated by server tick, then at most 50 ms of extrapolation along the last segment (`OTHER_EXTRAPOLATE_MS`), then a hold (`src/duels/playback.ts`). Recovery still snaps. A real snapshot off that segment corrects by at most that one-broadcast coast.
- Your own car is moved along its line from the newest server pose by the frame age plus twice the measured one-way delay, capped at 200 ms (`OWN_AHEAD_CAP_MS` in `src/duels/own-car.ts`). Flight, recovery and the finish leave that lead. While the car is already grounded, a predicted distance the room has not reached is eased onto the next pose over that same 1.5× window. Landing back into the lead is still taken at once. A stopped target is waited for.
- Settings already offers Auto, Low, Medium, High and Ultra (`graphicsChoices`). `lowerLevel` stops at Low. Phone Auto still starts on Medium when the short side is under 600 CSS px. None of that changes in this plan.

## Tasks

### SYNC-01 — Own-car lead

**Implemented** 2026-12-02. The grounded lead eases a correction onto the next pose, starting with the first update after entering lead mode. A landing still takes the lead pose immediately. The server stays authoritative. The takeoff-lip hold, flight pose, recovery snap, finish buffer, section search, and 4 m lost-track rule are unchanged. No vehicle physics, pace, or results change.

### SYNC-02 — Other cars

**Implemented** 2026-12-02. Tick interpolation and the recovery snap stay. The extrapolation cap is **50 ms** (`OTHER_EXTRAPOLATE_MS`), one 20 Hz broadcast, then a hold. The previous 100 ms cap continued the last segment for a second broadcast, and the next real pose pulled the car back across that coast. The 100 ms buffer still advances a late or bunched packet. A packet up to one extra broadcast late still coasts, so the field does not freeze. No snapshot-rate change. No physics, pace, or results change.

### SYNC-03 — Snapshot rate

Send the same full-state frame more often than every third tick. Do not switch to delta frames or an adaptive rate. The Hertz is not chosen yet. Measure before coding it, on the existing duel harness, for a four-seat Newport room (production is four seats):

| Candidate | Interval | Egress vs 20 Hz, from the published 22 / 81 KB/s table |
| --- | --- | --- |
| 30 Hz | every 2nd tick | 1.5× (about 33 KB/s at 4 seats, 122 KB/s at 8) |
| 60 Hz | every tick | 3× (about 66 KB/s at 4 seats, 243 KB/s at 8) |

Eight seats at 60 Hz passes the ADR 0002 150 KB/s line where delta encoding would be reconsidered. That is a reason to measure 30 Hz first, not a decision to ship it. Record step time, frame-build time, broadcast time, `behindMs`, and wire bytes. Stop if the Free CPU budget or `behindMs` moves. A same-shape frame needs no protocol-number bump if an older client still interpolates by tick; confirm that with a test rather than assuming a new contract.

### SYNC-04 — Checks

Prediction-only and rate changes must not alter race results: `pnpm test:legacy`, plus `pnpm typecheck`, `pnpm test`, `pnpm build`, and the duel playback / own-car / latency tests. Acceptance on a physical iPhone is that online cars stop jumping while Auto is allowed to sit on Low. A smoother picture from a higher graphics tier does not pass SYNC-04.

## Out of scope

Graphics tier caps, governor windows, render scale, changing Q11 (`DUEL_CAPACITY` stays 9.2), the 4 h soak, B32, and the Speed Cup rename. No physics, compiler, or track-version change. Do not start this plan's code in the approval turn.
