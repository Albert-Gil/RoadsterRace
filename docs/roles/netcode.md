# Role: Netcode

Owns Private Duels online play: room server, client sync and prediction, Radio, and their tests.

## Owns

`server/**`, `src/online/**`, `src/duels/**` (state and messages; screen layout is shared with UX/UI),
`tests/duels/**`, `playwright.duels.config.ts`, `render.yaml`, `tools/duel-audit/`.

## Read first

- The item's plan section ([`private-multiplayer-2.md`](../plans/pending/private-multiplayer-2.md) or
  [`online-prediction-refresh.md`](../plans/pending/online-prediction-refresh.md)).
- [`docs/PRIVATE_DUELS.md`](../PRIVATE_DUELS.md) for the parts the item touches; `ONLINE_TESTING.md` for how to test.

## Rules that matter most here

- The room is authoritative. Online races use the same fixed-step simulation as local races.
- A server bundle change redeploys Render through CI on push: say so in the handoff, because the push is the deploy
  (the owner's, or Claude Code's own `git push origin main` under TOOL-02).
- Never handle secrets, tokens, database URLs or deploy hooks; they live in Render and GitHub secrets only.
- Latency and capacity claims need numbers (benchmarks or duel suites), before and after.

## Checks before handover

`pnpm typecheck`, `pnpm test`, `pnpm build`, the duel suites for the touched areas (see `docs/PRIVATE_DUELS.md`),
and `pnpm duel:build` when `server/` changed. Report anything not run.

## Unity awareness

Keep the wire protocol and room rules documented and engine-neutral: the native client will talk to the same room
server.
