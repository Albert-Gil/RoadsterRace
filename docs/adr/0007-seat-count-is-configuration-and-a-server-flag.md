# ADR 0007: Seat count is configuration and a server flag

Status: Accepted (planned, Phases 1–2, 9) · Date: 2026-11-28

## Context
Four-player limits are hard-coded in seven places [plan §1].

## Decision
`SEAT_LIMITS` (min 2, architectural max 8); offered max from `DUEL_MAX_SEATS` (4 → 6 → 8 after each benchmark gate), advertised per circuit in `/health`.

## Alternatives considered
Hard-coded 6.

## Consequences
Seven and eight seats need no redesign, only the gate.
