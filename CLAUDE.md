@AGENTS.md

Claude Code reads this file; the shared rules for every agent are in AGENTS.md (imported above). Keep
Claude-specific notes here only if they do not apply to other agents.

## Claude Code specifics

- Role sessions: `claude --agent <pm|developer|graphics|ux-ui|netcode>` (definitions in `.claude/agents/`, role
  rules in `docs/roles/`). In the app or web, start with "Work as the <role> role" (see `docs/roles/README.md`).
- Helpers: use `explore` (read-only search, Haiku) and `test-runner` (runs checks, reports) to keep their output out
  of the main conversation. Do not create agent teams; do not run more than two helpers per item.
- Allowed: exactly `git push origin main` (TOOL-02, [plan](docs/plans/pending/git-push-permission.md)); it deploys Pages.
  Everything else (force, delete, tags, other branches, release, publish, deploy hooks) is blocked by `.claude/settings.json`
  and `.claude/hooks/block-dangerous.mjs`.
- If the Codex plugin is installed: `/codex:review` (read-only) is the optional Claude-side pre-check before the handoff;
  the formal review is still a Codex turn in `docs/reviews/`. Never run `/codex:rescue` or the `codex-rescue` agent
  unless the owner asks in this session.
