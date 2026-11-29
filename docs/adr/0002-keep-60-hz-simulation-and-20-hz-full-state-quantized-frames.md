# ADR 0002: Keep 60 Hz simulation and 20 Hz full-state quantized frames

Status: Accepted (existing) · Date: 2026-11-28

## Context
Frames carry 24 quantized integers per car; an 8-car frame is ~507 B (~80 kbit/s per client) [plan §4.1].

## Decision
No delta encoding or custom binary codec until egress per room exceeds 150 KB/s or mobile data use is a measured problem.

## Alternatives considered
Delta frames, adaptive rates, custom binary.

## Consequences
Simple resync and reconnection; bandwidth grows ~n² per room, acceptable up to 8 seats.
