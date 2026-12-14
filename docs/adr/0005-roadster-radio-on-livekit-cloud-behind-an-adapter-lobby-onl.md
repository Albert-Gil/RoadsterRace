# ADR 0005: Roadster Radio on LiveKit Cloud behind an adapter, lobby and Results, server-enforced

Status: Accepted (owner Q4; updated Q12/Q13 2026-12-01; release validation pending) · Date: 2026-11-28

## Context
Voice for up to 8 people per room, only outside gameplay; Render cannot host UDP media; P2P mesh is too heavy for phones at 8.

## Decision
LiveKit Cloud free Build plan; `server/voice.ts` mints short-lived tokens scoped to room, seat and voice window (microphone-only publish); voice client is a lazy chunk behind a small media adapter; failures never affect play.

**Current owner policy (Q12/Q13, 2026-12-01):** automatic muted entry in lobby and Results only. No voice during drawing/staging/countdown/racing. Official clients stop capture/playback immediately at the boundary; grants stop synchronously and server removal retries cover connected, departed and unused grants. An already-connected modified client may remain until removal succeeds; keep Radio off for that room until cleanup is confirmed. Token expiry alone does not end active media. The game clock never waits on the provider. Public activation requires recorded release evidence.

## Alternatives considered
P2P mesh; self-hosted SFU; Cloudflare Realtime (fallback if usage passes the free tier).

## Consequences
Owner creates the account; secrets live only in Render.
