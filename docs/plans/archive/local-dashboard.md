# DASH-01 · Local project dashboard

**DASH-01.1 · Retired 2026-12-21 (owner instruction):** `tools/dashboard/` was deleted; nothing else ran it (no package script, CI job or test include). Git history keeps the code. The AGENTS.md read-only dashboard refresh rule (status reads in chat) is unaffected.

Status: approved by owner 2026-12-18, prioritized ahead of NET-02.2a.5. This is local coordination tooling, not a permanent web game investment.

## DASH-01 · Deliver and verify

Developer (Codex): build a loopback-only, read-only project dashboard that derives queue, handoff, roadmap, issues and review context from local records and fetches public GitHub issues and pull requests. Preserve unavailable/ambiguous information; cache successful GitHub data outside authoritative records and mark stale on failure. Show role/model recommendations separately from sourced preferences; no parallel editing under the working agreement. Test extraction, ordering and refresh failures; run required project checks. Document operation and limitations. No game, track, fixture, server contract or planning changes from dashboard refresh.

Acceptance: responsive local interface, explicit refresh status/time/errors, linked sources, useful next-action and plan context, tests and documented startup/shutdown. Release with a handoff and resume NET-02.2a.5. Dashboard deployment changes only tooling; Pages workflow may run on its commit, with no server contract change expected.

## DASH-01 verification · 2026-12-18

Implemented the local loopback dashboard in `tools/dashboard/`. Focused extraction, ordering and refresh tests: 4 passed. Desktop 1280 px and mobile 375 px Chrome checks: refreshed successfully, no horizontal overflow. Read-only GitHub CLI fallback returned open issues and pull requests; offline cache behavior was unit tested. `pnpm typecheck`, `pnpm build`, and `pnpm test` passed (1,792 passed, 19 skipped). The sandbox initially could not download pnpm; authorized network retry passed. Playwright bundled Chromium was unavailable; installed Chrome was used. No physical mobile, game browser or duel suite run; this is separate local tooling, not game or server behavior.
