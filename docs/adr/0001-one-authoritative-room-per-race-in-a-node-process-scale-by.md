# ADR 0001: One authoritative room per race in a Node process; scale by processes

Status: Accepted (existing) · Date: 2026-11-28

## Context
Private rooms run in Colyseus `DuelRoom`s inside one Node process on Render; the process owns the simulation and results.

## Decision
Keep it. Grow capacity per process first (optimizations, paid instance when approved), then by adding processes routed by room code (plan §10 S2), then a shared registry (S3).

## Alternatives considered
Rewrite on another engine; worker threads per room.

## Consequences
Node runs one event loop per process (≈ one core); thresholds in plan §10 decide each step.
