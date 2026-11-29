# ADR 0005: Roadster Radio on LiveKit Cloud behind an adapter, lobby-only, server-enforced

Status: Accepted (owner Q4; planned, Phase 6) · Date: 2026-11-28

## Context
Voice for up to 8 people per room, only outside gameplay; Render cannot host UDP media; P2P mesh is too heavy for phones at 8.

## Decision
LiveKit Cloud free Build plan; `server/voice.ts` mints short-lived tokens scoped to room, seat and voice window (microphone-only publish); voice client is a lazy chunk behind a small media adapter; failures never affect play.

**Phase policy under owner decision (plan §16 Q12, Q13; review finding 8, 2026-11-29).** The title's "lobby-only" and the earlier "lobby/results" wording disagree with plan §5.1 and §8; neither is final until the owner answers Q12. Whatever is chosen is one predicate in the room: grants stop synchronously at the boundary, normal clients stop capture and listening, and the server then removes the window's participants through the provider (connected, departed and never-connected grants). The guarantee when removal fails is Q13. Radio stays off if that guarantee is not met; the game clock never waits on the provider.

## Alternatives considered
P2P mesh; self-hosted SFU; Cloudflare Realtime (fallback if usage passes the free tier).

## Consequences
Owner creates the account; secrets live only in Render.
