# ADR 0010: Stay on Render Free; larger rooms only on light circuits

Status: Accepted (owner Q3) · Date: 2026-11-28

## Context
Render Free gives 0.1 CPU; a 6-car LAX room needs ~17 % of a core on the reference machine.

## Decision
Rooms above four seats only where `weight × seats / 4 ≤ DUEL_SEAT_BUDGET` (initially Newport Island, Golden Gate, LA Nights) and at most `DUEL_LARGE_ROOMS` (1) such room.

## Alternatives considered
Paid instance now.

## Consequences
Revisit at the plan §10 S1 trigger, with the owner.
