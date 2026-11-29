# ADR 0004: One championship engine for local and online Grand Prix

Status: Accepted (planned, Phase 5) · Date: 2026-11-28

## Context
No online Grand Prix exists; the local Tournament core is pure and small but limited to 2–4 index-keyed drivers who all finish.

## Decision
Generalize `src/core/tournament.ts` (stable driver ids, 2–8 drivers, DNF) and run it in the room server; one points module for local, online and cup tables.

## Alternatives considered
A separate online GP module.

## Consequences
Local saves need a v1→v2 reader; points tables documented in one place.
