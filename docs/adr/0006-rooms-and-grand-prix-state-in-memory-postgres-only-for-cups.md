# ADR 0006: Rooms and Grand Prix state in memory; Postgres only for cups

Status: Accepted (owner Q8) · Date: 2026-11-28

## Context
Races last minutes; the database must stay out of the tick.

## Decision
Room, race and series state stay in process memory; a restart ends them (graceful drain planned). Weekend Cup keeps Neon.

## Alternatives considered
Persist rooms or GP standings.

## Consequences
Revisit if restarts are observed mid-Grand Prix. Clarified 2026-11-29 (review finding 10): one authoritative process per room; a restart ends its rooms after a bounded drain (Render: 30 s default, up to 300 s) with a clear room-ended message. Routing or shared presence (plan §10 S3) would locate live rooms but not restore lost ones; restoring across process loss needs a recovery design and a new owner decision.
