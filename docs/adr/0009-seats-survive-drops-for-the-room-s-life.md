# ADR 0009: Seats survive drops for the room's life

Status: Accepted (owner Q7; planned, Phase 3) · Date: 2026-11-28

## Context
Seats are kept 30 s; the token is per tab, so closing the app loses the seat.

## Decision
Server-issued seat key stored per room on the device; after 30 s a seat is Away (not removed) and can be reclaimed in one tap; Away drivers score DNF for missed races.

## Alternatives considered
30 s window only.

## Consequences
Away seats count against capacity; host may free them in the lobby. Clarified 2026-11-29 (review findings 10, 11): "the room's life" means while its process lives (ADR 0006); reclaim never crosses a restart. Temporary drop, explicit leave (Home) and host removal are distinct: only a drop makes a seat Away. One authenticated occupant per seat at a time; a live Grand Prix seat is never silently reassigned.
