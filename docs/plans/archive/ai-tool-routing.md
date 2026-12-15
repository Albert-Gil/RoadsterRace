# TOOL-01.1 · AI tooling and skill routing proposal

Status: **approved (owner 2026-12-13); Q66–Q71 all A** (see [owner decisions](#owner-decisions-2026-12-13-q66q71)).
**TOOL-01.2 done 2026-12-13** (Q72–Q74 A; [result](#tool-012-result-2026-12-13)). TOOL-01.3 review done 2026-12-13
([findings F1–F3](../../reviews/2026-12-13-codex-tool-01-3.md)); **TOOL-01.5 done 2026-12-13**: all three accepted,
TOOL-01.3 closed.
**TOOL-01.4 done 2026-12-15** (Q138 A): CLI lists the project, the hosted unsigned IPA (run 49568724104, `03126d5`) has no package code, owner accepted the leftover names ([evidence](../../../unity/README.md#editor-control-from-the-cli-tool-014)). All TOOL-01 items are done; archive pending the owner's link-fix permission. DOC-03 done.
Research only: no configuration was changed, nothing was installed and nothing was authenticated (Q62–Q64 A). Facts
were checked on 2026-12-13 against the official sources linked in each row; anything not confirmed there is marked
*unconfirmed*.
Parent: [Next queue](../PROGRESS.md#next-queue). Follow-ups: TOOL-01.2 (PM implementation, one-off permission
for `AGENTS.md`, `CLAUDE.md`, `.claude/**`, `.codex/**`, `.agents/**`, `.mcp.json`, `docs/ai/**`, Q64 A),
TOOL-01.3 (Codex discovery check and review, Q63 A) and TOOL-01.4 (Unity, `com.unity.pipeline`, Q68 A).

## Goal

Every agent session, Claude Code or Codex, loads the full project rules, sees only the skills and plugins that help
RoadsterRace, and knows which tool to reach for at each migration phase. No new spending, no secrets in git, and no
change to the turn, claim, review or after-U6 rules.

## Findings

1. **Codex cuts `AGENTS.md` short.** Codex joins `AGENTS.md` files up to `project_doc_max_bytes`, default 32 KiB
   ([Codex AGENTS.md docs](https://learn.chatgpt.com/docs/agent-configuration/agents-md)). Ours is 73,454 bytes and
   `~/.codex/config.toml` does not raise the limit, so Codex probably sees the working agreement and early product
   rules but not the later venue, ability, CPU and graphics rules. Claude Code imports the whole file through
   `CLAUDE.md` (`@AGENTS.md`, [Claude Code memory](https://code.claude.com/docs/en/memory)). What Codex actually loads
   is *unconfirmed* until TOOL-01.3 measures it.
2. **Unity's official agent tooling is already partly here.** Unity publishes one agent plugin for Claude Code and
   Codex ([Unity-Technologies/unity-agent-plugin](https://github.com/Unity-Technologies/unity-agent-plugin); docs for
   [Claude Code](https://docs.unity.com/en-us/ai/unity-plugin/claude-code) and
   [Codex](https://docs.unity.com/en-us/ai/unity-plugin/codex)). It ships skills only, no MCP server, drives the Editor
   through the free [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli) and the
   [`com.unity.pipeline`](https://docs.unity.com/en-us/unity-cli/unity-pipeline/unity-pipeline-package) package, and
   needs Unity 6 or later and no Unity AI subscription. On this machine Claude Code already loads it as `unity@synced`
   (claude.ai sync), and 38 Unity skills from [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills)
   sit in `~/.agents/skills`, which Codex reads and which this Claude session also lists (mechanism *unconfirmed*: not
   in Claude Code's documented skill folders). Codex does not have the Unity plugin yet. The Unity CLI and
   `com.unity.pipeline` are not installed.
3. **Unity's in-Editor MCP is the wrong default.** The AI Assistant MCP server (`com.unity.ai.assistant`) needs a Unity
   Cloud-linked project and an AI seat or trial, and Unity directs users to the CLI instead
   ([replace the MCP server with the Unity CLI](https://docs.unity.com/en-us/unity-cli/replace-mcp-server-unity-cli)).
4. **Too many unrelated plugins load.** Claude Code loads 29 plugins synced from claude.ai in every RoadsterRace session
   (`claude plugin list`, 2026-12-13), among them Canva, marketing, Bright Data, Postiz, Supaflow, data and CAD
   conversion. Each adds skill descriptions to every session and can be picked by mistake. Codex's user skills
   include `cloudflare-deploy` and `vercel-deploy`, which conflict with the project's hosting and deploy rules.
5. **Plugins and MCP servers run with the user's privileges.** Claude Code plugins can run arbitrary code; hooks and MCP
   servers sit outside permission rules ([plugin security](https://code.claude.com/docs/en/plugins/security)).
   Project `.mcp.json` servers load without a prompt in `-p` runs ([MCP](https://code.claude.com/docs/en/mcp)). Codex
   loads a project `.codex/config.toml` only in trusted projects
   ([Codex config](https://learn.chatgpt.com/docs/config-file/config-basic)).

## How each agent finds things

| Step | Claude Code | Codex (CLI, IDE, app) | Who acts |
| --- | --- | --- | --- |
| Rules, automatic | `CLAUDE.md` imports `AGENTS.md`; subfolder `CLAUDE.md` on first touch ([memory](https://code.claude.com/docs/en/memory)) | `AGENTS.md` from repo root to working folder, up to `project_doc_max_bytes` ([AGENTS.md](https://learn.chatgpt.com/docs/agent-configuration/agents-md)) | Nobody: loads by itself |
| Settings, automatic | `.claude/settings.json` (project), `~/.claude/settings.json` (user); deny rules apply at once, allow rules and marketplaces after folder trust ([settings](https://code.claude.com/docs/en/settings)) | `~/.codex/config.toml`; project `.codex/config.toml` once the project is trusted | Owner trusts the folder once |
| Skill selection, automatic | By `description`, unless `disable-model-invocation: true` ([skills](https://code.claude.com/docs/en/skills)) | By `description`, unless `allow_implicit_invocation: false` ([skills](https://learn.chatgpt.com/docs/build-skills)) | Agent selects |
| Skill or agent invocation, explicit | `/plugin:skill`, `claude --agent <role>` | `$skill`, `/skills` | Owner or agent |
| Plugin install | `claude plugin install <p>@<m>`; project scope writes `enabledPlugins` ([install](https://code.claude.com/docs/en/plugins/install)) | `codex plugin marketplace add`, `codex plugin add` (account level; [plugins](https://learn.chatgpt.com/docs/plugins)) | **Owner** |
| MCP authentication | `/mcp`, `claude mcp login` | `codex mcp login` | **Owner** |
| Permissions and secrets | `.claude/settings.json` deny list, hooks | sandbox and approval settings | **Owner** approves; secrets never in git |

## Registry and routing matrix

Moved on 2026-12-13 (TOOL-01.2) to [`docs/ai/tool-routing.md`](../../ai/tool-routing.md#registry), the canonical copy, so it
stays current with the tool set. The research that produced them is in [Findings](#findings) above; the matrix at
approval time is in the history of this file (`408e12e`).

## Minimal install for U0/U1

| Step | What | Who | When |
| --- | --- | --- | --- |
| M1 | Raise Codex's instruction limit (Q66) | TOOL-01.2 (PM) writes it; owner trusts the project in Codex | TOOL-01.2 |
| M2 | Install the Unity CLI and sign in: `winget install Unity.CLI`, `unity auth login` | Owner | before U1.3 |
| M3 | Install Unity's plugin in Codex | Owner | before U1.5 |
| M4 | Add `com.unity.pipeline` to `unity/` (Q68) | Unity role, new row TOOL-01.4 | before U1.4 |
| M5 | Trim unrelated plugins and deploy skills from RoadsterRace sessions (Q69) | TOOL-01.2 writes project settings; owner changes claude.ai sync if needed | TOOL-01.2 |
| M6 | Write `docs/ai/tool-routing.md` (registry and matrix from this plan) and link it from `AGENTS.md` and the agent files | TOOL-01.2 | TOOL-01.2 |

Nothing else is installed for U0/U1. `csharp-lsp` waits for U2, Xcode tooling for U5, the COM skills for owner
decisions.

## Phased plan

| ID | Role | Deliverable | Files | Exit gate |
| --- | --- | --- | --- | --- |
| TOOL-01.2 | PM (Claude Code) | M1, M5, M6 (**done 2026-12-13**) | `.codex/config.toml`, `.claude/settings.json`, `.claude/agents/*.md` (one routing line each), `AGENTS.md` (one link), `docs/ai/tool-routing.md` | `claude plugin list` and a fresh Codex session show the expected set; links resolve; no secret, token or MCP URL with credentials in git |
| TOOL-01.3 | Reviewer (Codex) | Discovery check and review (**done 2026-12-13**, `8d82596`, `39cef53`; closed by TOOL-01.5) | `docs/reviews/` | Codex reports how many bytes of `AGENTS.md` it loads, quotes the last rule it can see, lists its visible skills; review answered (by TOOL-01.5) |
| TOOL-01.5 | PM (Claude Code) | (**done 2026-12-13**) Answer TOOL-01.3 F1–F3, all accepted: F1 a short warning near the top of `AGENTS.md` and in the Reviewer row telling clients that load only 32 KiB to read the remaining applicable rules, and `/codex:review` labelled as the optional Claude-side pre-check; F2 make the owner setup steps idempotent (skip existing entries, flag conflicts, unique backup only before a change); F3 Unity count 37 plus 1 other, local availability separate from Work Mode discovery; PowerShell cleanup of the duplicate `~/.codex/config.toml` entries in the handoff (Q77 A) | One-off permission (Q75 A): the review's response section, `docs/ai/tool-routing.md`, `AGENTS.md` (a few lines near the top), `docs/roles/reviewer.md`, `CLAUDE.md` (line 13), plus plan and queue files | Links in edited docs resolve; `pnpm typecheck`, `pnpm test`, `pnpm build` pass; owner's cleanup read-back shows one entry per skill; TOOL-01.3 closed; plan stays in `pending/` until TOOL-01.4 |
| TOOL-01.4 | Unity (Claude Code) | `com.unity.pipeline` in `unity/`, CLI smoke run (`unity command` lists the project) | `unity/Packages/**` | U1.2 build script still produces the unsigned IPA; package absent from player build or owner accepts it |

## TOOL-01.6 — Persistent Codex specialists

Approved by the owner on 2026-12-13 (Q78). The Codex PM may edit `.codex/agents/*.toml`,
`tools/launch-codex.ps1`, `docs/ai/tool-routing.md`, this plan, the roadmap and the handoff for this item.
For this Work turn, the owner also permits publishing the claim, work and release via the existing GitHub
connection using non-force updates of `main` based on the verified current head. Q66–Q77 remain in effect
outside that exception. TOOL-01.5 remains the completed response to TOOL-01.3.

| ID | Role | Work | Exit gate |
| --- | --- | --- | --- |
| TOOL-01.6 | PM (Codex) | **Implemented 2026-12-13.** Added seven project-scoped delegated specialists and a Windows PowerShell launcher for primary sessions. [Work initialization, model routing, capability discovery and troubleshooting](../../ai/tool-routing.md#launch-a-codex-specialist) are in the canonical routing doc. | Validate CLI model and effort catalog, TOML discovery, launcher defaults/overrides/errors and generated prompts without paid sessions where possible. Record live client limits, run repo checks, and confirm the GitHub release. |
| TOOL-01.6.1 | Reviewer (independent) | **Done 2026-12-13** ([review](../../reviews/2026-12-13-codex-tool-01-6-1.md), no findings; PM closed it, Q98 A; untested: interactive TUI rendering, model generation through the launcher, a live delegate). Check TOOL-01.6's role boundaries, native discovery and launch configuration. Use one already authorized task for any runtime smoke check where practical. | Reproduce deterministic checks, confirm the account/client-dependent checks separately, and record findings before closing this tooling follow-up. A fresh Codex Work Mode session quotes the last line of `AGENTS.md` from its startup instructions, before any read (the DOC-03 load check, Q84 A). |

Primary sessions use the canonical `docs/roles/` responsibilities and the GitHub turn agreement. Delegates
have no turn authority. Select GPT-6.2 Sol with High effort by default, GPT-6.3 Astra with Medium for Graphics,
and Astra Medium or High for explicitly approved task-specific routing. Scope the mandatory discovery loop
to available, approved skills and plugin/MCP capabilities. Record what was read and used. Preserve client
permissions, approved Unity priority, deploy exclusions and preferred platforms. DOC-03 owns instruction
slimming. TOOL-01.4 keeps its existing Unity trigger and scope.

## Owner actions

1. Answer Q66–Q71 below and approve or amend this plan.
2. After TOOL-01.2: open RoadsterRace in Codex and trust the project, so `.codex/config.toml` loads.
3. Before U1.3: install the Unity CLI and sign in (M2). Before U1.5: install Unity's Codex plugin (M3).
4. If Q69 needs it: turn off unrelated synced plugins in claude.ai.
5. If Q71 is B: create a read-only, repository-scoped GitHub token and add it only to user-level MCP config.

## Owner questions (answered: all A, see below)

- **Q66 Codex instruction limit.** A (recommended): TOOL-01.2 adds a project `.codex/config.toml` with
  `project_doc_max_bytes = 98304`, and the PM later proposes DOC-03 to slim `AGENTS.md` below 32 KiB by moving
  venue rules into their docs, as DOC-01 did. B: only the config change. C: only DOC-03.
- **Q67 Unity integration.** A (recommended): primary is Unity's official plugin plus Unity CLI and
  `com.unity.pipeline` for both agents; fallback CoplayDev/unity-mcp; the AI Assistant MCP is not used. B: something
  else.
- **Q68 Pipeline package.** A (recommended): new row TOOL-01.4 (Unity) adds `com.unity.pipeline` to `unity/` before
  U1.4. B: no package; agents use Unity CLI batch commands only.
- **Q69 Plugin and skill trim.** A (recommended): in RoadsterRace keep `codex`, `unity`, `github`,
  `code-review` and the Unity skills; disable the rest for this project and turn off Codex's `cloudflare-deploy` and
  `vercel-deploy` here. TOOL-01.2 tests whether project settings can disable synced plugins; if not, the owner does it
  in claude.ai. B: change nothing.
- **Q70 Duplicate Unity skills.** A (recommended): keep both sources for now (Codex needs `~/.agents/skills`), and
  TOOL-01.3 reports any wrong selection. B: remove `~/.agents/skills` copies and rely on the plugin in each agent.
- **Q71 GitHub MCP.** A (recommended): no token; agents keep using `git` and `gh` as now. B: owner adds a read-only,
  repository-scoped token at user level.

Note on Q69: `unity-perf@synced` (author "gqy", MIT, no repository given) and `mobile-app-design@synced` (UXKIN, MIT)
are third-party plugins without an official source, so this plan does not route work to them; the owner may keep
them under Q69 B.

## Owner decisions (2026-12-13, Q66–Q71)

All A; plan approved. Q66 TOOL-01.2 adds `project_doc_max_bytes = 98304` in a project `.codex/config.toml`, and the
PM later proposes DOC-03 to bring `AGENTS.md` below 32 KiB by moving venue rules into their docs. Q67 Unity's
official plugin with the Unity CLI and `com.unity.pipeline` is primary for both agents; CoplayDev/unity-mcp is the
fallback; the AI Assistant MCP is not used. Q68 new row TOOL-01.4 (Unity) adds `com.unity.pipeline` to `unity/`
before U1.4. Q69 keep `codex`, `unity`, `github`, `code-review` and the Unity skills in RoadsterRace; disable the
rest for this project and turn off Codex's `cloudflare-deploy` and `vercel-deploy` here (owner changes claude.ai sync
if project settings cannot). Q70 keep both Unity skill sources; TOOL-01.3 reports wrong selections. Q71 no GitHub
token; agents keep using `git` and `gh`.

## Owner decisions (2026-12-13, Q72–Q74)

All A, asked when TOOL-01.2 was planned. Q72 the Claude plugin disables go in the committed `.claude/settings.json`;
fall back to `.claude/settings.local.json` only if the test fails. Q73 the owner adds the `[[skills.config]]`
entries that turn off `cloudflare-deploy` and `vercel-deploy` to the user `~/.codex/config.toml` (snippet in
[`docs/ai/tool-routing.md`](../../ai/tool-routing.md#owner-actions)). Q74 claude.ai connectors (Gmail, Calendar and
others) are not plugins and stay as they are.

## Owner decisions (2026-12-13, Q75–Q77)

All A, asked in the planning refresh after TOOL-01.3. Q75 one-off permission for the PM to edit the TOOL-01.5 files
listed in the [phased plan](#phased-plan), as Q64 did for TOOL-01.2. Q76 DOC-03 joins the Next queue now, with
permission to edit `AGENTS.md` and the venue docs that receive moved rules; U0.9 returns to the waiting list.
Q77 the PM gives the owner PowerShell to remove the duplicate Codex deploy-skill entries in the TOOL-01.5 handoff.

## TOOL-01.2 result (2026-12-13)

- **M1:** `.codex/config.toml` sets `project_doc_max_bytes = 98304`. It loads only after the owner trusts the project in
  Codex; TOOL-01.3 measures what Codex then loads.
- **M5, Claude side:** `.claude/settings.json` sets 25 synced plugins to `false` and keeps `codex`, `unity`, `github`
  and `code-review`. Tested with a fresh `claude plugin list` from the repo root: the 25 show `disabled`, the four
  stay enabled or loaded, and the built-ins are unchanged. So project settings can disable synced plugins and no
  claude.ai sync change or `settings.local.json` is needed. It takes effect in the next session.
  *Not tested:* launching from a subfolder (some reports say project `enabledPlugins` is then ignored).
- **M5, Codex side:** owner action (Q73 A), not yet done.
- **M6:** [`docs/ai/tool-routing.md`](../../ai/tool-routing.md) holds the registry, routing matrix, trimmed set and
  owner actions; `AGENTS.md` links it once; each of the six role agent files has one routing line.
