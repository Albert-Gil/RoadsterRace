# ADR 0010: Stay on Render Free; larger rooms only on light circuits

Status: Accepted (owner Q3) · Date: 2026-11-28

## Context
Render Free gives 0.1 CPU; a 6-car LAX room needs ~17 % of a core on the reference machine.

## Decision
Rooms above four seats only where `weight × seats / 4 ≤ DUEL_SEAT_BUDGET` and at most `DUEL_LARGE_ROOMS` (1) such room. Candidates to measure: Newport Island and Golden Gate, then LA Nights (its six-seat cost is inferred from a weight, not measured, so it is a measurement candidate, not pre-approved). A circuit gets six seats only after plan §12 gate B passes on measured process CPU with a second four-seat room racing; until then production stays at four seats (review finding 3, 2026-11-29).

## Alternatives considered
Paid instance now.

## Consequences
Revisit at the plan §10 S1 trigger, with the owner. If no circuit passes gate B on Free, that is owner decision Q10 (plan §16).
