# TOOL-02 · Claude Code may push `main`

Status: **approved and implemented 2026-12-13 (TOOL-02.1–02.5 all done)** (Q102–Q106 session; owner choices below). Role: PM, one-off permission
for the tooling files (as Q64 did for TOOL-01.2). Owner request: Netcode handoff of 2026-12-13.

## Why and what changes

Until now Claude Code committed locally and handed bundles to the owner, who pushed (claim, work and release each
needed the owner). The owner wants Claude Code to publish its own claim and release commits.

Decision (owner, 2026-12-13): Claude Code may run exactly `git push origin main` (also written
`git -C <path> push origin main`). Nothing else about publishing changes.

## A push to `main` is a deploy

Record this in every handoff that pushes:

- `.github/workflows/pages.yml` runs on every push to `main` and deploys the public GitHub Pages site after its tests.
- `.github/workflows/ios.yml` runs on pushes to `main`.
- A `server/` change redeploys Render through CI ([netcode role](../../roles/netcode.md)).

The deploy rule in `AGENTS.md` ("deploy only verified main builds") therefore applies to every push. The agent pushes
only after the checks for its item have passed and says in the handoff what the push deploys.

## Exit gate

| Item | Rule | Where |
| --- | --- | --- |
| TOOL-02.1 | Plan and owner answers recorded | this file |
| TOOL-02.2 | Hook allows only the one push form; every other form stays blocked (24 cases tested: 4 allowed push forms, 14 blocked push forms, 6 other commands; listed in the handoff) | `.claude/hooks/block-dangerous.mjs` |
| TOOL-02.3 | Project deny rules for `git push` replaced by deny rules for force, delete and tag forms, plus an allow rule for the one form (owner: no confirmation prompt) | `.claude/settings.json` |
| TOOL-02.4 | Working agreement, `CLAUDE.md`, routing doc updated | `AGENTS.md`, `CLAUDE.md`, `docs/ai/tool-routing.md` |
| TOOL-02.5 | Role files and agent definitions that still said "never push" or "owner publishes" updated (owner permission "TOOL-02.5 yes", 2026-12-13; a search for the old wording finds only the line that says other agents still hand bundles to the owner) | six `.claude/agents/*.md`, `docs/roles/README.md`, `netcode.md`, `unity.md` |

## Stays blocked

Force pushes (`--force`, `-f`, `--force-with-lease`, `+ref`), branch deletion (`--delete`, `:ref`), tags (`--tags`,
`tag` refspecs), any branch other than `main`, `--all`, `--mirror`, `--no-verify`, `-c` config overrides,
`git reset --hard`, `git clean -f`, `gh pr merge`, `gh release`, `npm`/`pnpm publish` and Render deploy hooks.

## Owner steps (the project cannot change these)

- The `Bash(git push *)` and `Bash(git push)` deny rules and the auto-mode check that appear at the top of a Claude
  Code session come from the owner's user, organization or app settings. Until the owner removes them there, the
  project change has no effect in those sessions.
- GitHub branch protection on `main` (if any) is unchanged and still applies.

## Residual risk

The hook reads the command text. It cannot see pushes made through other tools (`gh api`, a script file, an editor).
Those were never blocked either; the owner's own deny rules and GitHub branch protection are the backstop.
