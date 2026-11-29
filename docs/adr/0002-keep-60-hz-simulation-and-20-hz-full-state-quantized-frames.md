# ADR 0002: Keep 60 Hz simulation and 20 Hz full-state quantized frames

Status: Accepted (existing) · Date: 2026-11-28

## Context
Frames carry 24 quantized integers per car. An 8-car frame is ~520 B, ~83 kbit/s per client at 20 Hz (Phase 0 baseline §1: pack start, 171 B at 2 seats + ~58 B per seat; Colyseus message body from `getMessageBytes`, WebSocket framing excluded). The review rerun on Windows measured 502–527 B. Bandwidth gates use a wire capture with framing (plan B02b). Amended 2026-11-29 (review finding 1); the decision is unchanged.

## Decision
No delta encoding or custom binary codec until egress per room exceeds 150 KB/s or mobile data use is a measured problem.

## Alternatives considered
Delta frames, adaptive rates, custom binary.

## Consequences
Simple resync and reconnection; bandwidth grows ~n² per room, acceptable up to 8 seats.
