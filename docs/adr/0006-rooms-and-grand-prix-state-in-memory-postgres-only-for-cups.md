# ADR 0006: Rooms and Grand Prix state in memory; Postgres only for cups

Status: Accepted (owner Q8) · Date: 2026-11-28

## Context
Races last minutes; the database must stay out of the tick.

## Decision
Room, race and series state stay in process memory; a restart ends them (graceful drain planned). Weekend Cup keeps Neon.

## Alternatives considered
Persist rooms or GP standings.

## Consequences
Revisit if restarts are observed mid-Grand Prix.
