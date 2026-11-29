# ADR 0003: Optimize static track queries before car-to-car broad phase

Status: Accepted (planned, Phase 1) · Date: 2026-11-28

## Context
Profile of a 6-car LAX race: road location, polyline projection and barrier scans ~70 % of step time; car contacts ~3 % [plan §4.2].

## Decision
Add a per-track spatial index that preserves candidate order, proven byte-identical with `pnpm test:legacy`. Defer sweep-and-prune until contacts exceed 15 % of the step at 8 cars.

Clarified 2026-11-29 (review finding 4): `src/core/nearest.ts` and `src/core/elevation.ts` already have a 16 m segment grid and progress bins, so the work extends them (first candidate: planar-bounds rejection in `barrierContact`, compared with an indexed barrier lookup) and starts from a same-machine profile of the six-seat candidates (Newport Island, Golden Gate, LA Nights), with LAX and Tahoe as stress controls. The LAX profile above is a stress case, not the priority order.

## Alternatives considered
Car-car broad phase now.

## Consequences
Benefits every seat count and the Weekend Cup verifier.
