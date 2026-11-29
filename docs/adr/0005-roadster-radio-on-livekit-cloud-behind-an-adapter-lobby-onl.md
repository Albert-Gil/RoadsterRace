# ADR 0005: Roadster Radio on LiveKit Cloud behind an adapter, lobby-only, server-enforced

Status: Accepted (owner Q4; planned, Phase 6) · Date: 2026-11-28

## Context
Voice for up to 8 people per room, only outside gameplay; Render cannot host UDP media; P2P mesh is too heavy for phones at 8.

## Decision
LiveKit Cloud free Build plan; `server/voice.ts` mints short-lived room-scoped tokens and revokes publishing when a room leaves lobby/results; voice client is a lazy chunk; failures never affect play.

## Alternatives considered
P2P mesh; self-hosted SFU; Cloudflare Realtime (fallback if usage passes the free tier).

## Consequences
Owner creates the account; secrets live only in Render.
