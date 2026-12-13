# TOOL-01.1 · AI tooling and skill routing proposal

Status: **approved (owner 2026-12-13); Q66–Q71 all A** (see [owner decisions](#owner-decisions-2026-12-13-q66q71)).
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

## Registry

Kept to what the routing matrix uses. "Have" means present on the owner's machine on 2026-12-13.

| Name | Source | Install | Config location | Discovery | Maintenance | Licence | Cost | Permissions | Security |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| `unity` plugin (Claude Code) — **primary** | [unity-agent-plugin](https://github.com/Unity-Technologies/unity-agent-plugin), listed in [claude-plugins-official](https://github.com/anthropics/claude-plugins-official) | Have (`unity@synced`); otherwise `claude plugin install unity@claude-plugins-official` | user plugins | `/unity:using-unity` index of 35 skills; automatic by description | v0.1.10-beta 2026-11-16, pushed 2026-12-11 | Unity Companion License | Free | Editor control and C# eval through the Unity CLI | Only hook is a SessionStart `echo`; commit before Editor edits |
| `unity` plugin (Codex) — **primary** | same repo; [Codex docs](https://docs.unity.com/en-us/ai/unity-plugin/codex) | `codex plugin marketplace add Unity-Technologies/unity-agent-plugin`, `codex plugin add unity@unity-agent-plugin` | Codex account | `/unity:` menu; automatic | same | same | Free | same | Not installed yet |
| Unity skills | [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills) | Have (38 in `~/.agents/skills`) | `~/.agents/skills` | Automatic by description | pushed 2026-12-10, no releases | Unity Companion License | Free | Some run the CLI | SHA-pinned installs per its SECURITY.md; overlaps the plugin |
| Unity CLI | [docs](https://docs.unity.com/en-us/unity-cli/use-unity-cli) | `winget install Unity.CLI`, `unity auth login` | user | Shell: `unity command`, `unity eval`; optional `unity mcp` | 1.3.0, 2026-12-03 | *unconfirmed* | Free | Builds, tests, Editor, C# eval | Localhost only |
| `com.unity.pipeline` | [docs](https://docs.unity.com/en-us/unity-cli/unity-pipeline/unity-pipeline-package) | `unity pipeline install` | `unity/Packages/manifest.json` (Unity role) | Used by the CLI and skills | with the CLI | *unconfirmed* | Free | Localhost server in the Editor | Whether it ships in player builds is *unconfirmed* |
| Codex plugin for Claude Code | [openai/codex-plugin-cc](https://github.com/openai/codex-plugin-cc) | Have (project scope) | `.claude/settings.json` | `/codex:review` | 1.0.6 | see repo | ChatGPT plan | Runs Codex | Rules in `CLAUDE.md` already limit it |
| `csharp-lsp` (Claude Code) | [claude-plugins-official](https://github.com/anthropics/claude-plugins-official) `plugins/csharp-lsp` | `claude plugin install csharp-lsp@claude-plugins-official`; needs `csharp-ls` | user | LSP for `.cs` | 1.0.0 | Apache-2.0 | Free | Local language server | From U2 only |
| GitHub MCP | [github/github-mcp-server](https://github.com/github/github-mcp-server) | Have in Claude Code (`github@synced`) | user | MCP | v2.3.0, 2026-11-24 | MIT | Free | PRs, issues, repo | Needs a token; push stays blocked by settings and hook |
| Playwright | [microsoft/playwright-mcp](https://github.com/microsoft/playwright-mcp) | Codex: have as skill (`~/.codex/skills/playwright`) | user | skill or MCP | v0.0.87, 2026-12-10 | Apache-2.0 | Free | Browser control | Web client only; the repo's own Playwright suites stay the gate |
| Xcode tooling (Mac fallback) | `xcode@claude-plugins-official`; [getsentry/MobileBuildMCP](https://github.com/getsentry/MobileBuildMCP) | On the Mac only | Mac user | MCP / plugin | MobileBuildMCP v2.7.1, 2026-09-23 | MIT (MobileBuildMCP) | Free | xcodebuild, simulators | Not before U5 |
| Community Unity MCP — **fallback only** | [CoplayDev/unity-mcp](https://github.com/CoplayDev/unity-mcp) | UPM git URL + server | user | MCP | v10.3.0, 2026-10-04 | MIT | Free | Full Editor | Third party; use only if the CLI route fails |
| Not used | Unity AI Assistant MCP ([guide](https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.8/manual/integration/unity-mcp-get-started.html)); [IvanMurzak/Unity-MCP](https://github.com/IvanMurzak/Unity-MCP); [CoderGamester/mcp-unity](https://github.com/CoderGamester/mcp-unity); [context7](https://github.com/upstash/context7); [OpenAI Docs MCP](https://developers.openai.com/learn/docs-mcp) | — | — | — | — | — | — | — | Seat or cloud link, unneeded overlap, or queries leave the machine |

## Routing matrix

Agents follow the role and preferred agent in the [Next queue](../PROGRESS.md#next-queue); this table adds tools. The
repo's own checks (`pnpm typecheck`, `pnpm test`, `pnpm build`, browser and duel suites, Unity build script) remain
the gates in every phase; tools never replace them. The `explore` and `test-runner` helpers stay the default for
Claude Code.

| Phase / IDs | Role (agent) | Primary tools | Fallback |
| --- | --- | --- | --- |
| U0.3, U0.7 | Developer (Claude Code) | repo tools, Vitest, `test-runner` | none needed |
| U0.6 | Graphics (Codex) | repo search; no Unity tools yet | Claude Code `explore` |
| U0.8, U0.12, U1.1, U1.9, TOOL-01 | PM (Claude Code) | docs only | — |
| U0.9 | Netcode (Claude Code) | Vitest, server handlers | — |
| U0.10, U1.7 | Owner | device diagnostics, U1.3 export | — |
| U0.11, U1.8, all reviews | Reviewer (Codex) | `AGENTS.md` (full, after Q66), `/codex:review` pre-check | Claude Code reviewer turn |
| U1.2, U1.2.1, U1.3, U1.4 | Unity (Claude Code) | `unity` plugin: `unity-cli`, `new-unity-project`, `unity-pipeline`, `project-auditor-fixes`; Unity CLI for batch builds and tests | Editor by hand; CoplayDev MCP; Xcode tooling on the Mac |
| U1.5 | Graphics (Codex) | `urp-postprocessing`, `light-scene`, `migrate-birp-to-urp` (reference) | Claude Code with the same plugin |
| U1.6, U2 | Netcode, Developer (Claude Code) | pure C# + `dotnet test`; `csharp-lsp` | Unity CLI test runner |
| U3 | Unity, UX/UI (Codex), Graphics (Codex) | `create-ui`, `optimize-text-mesh-pro`, `optimize-audio`, `route-audio-to-mixer-groups`, `localize-unity-project` if Q decides; parity only, no redesign | Editor by hand |
| U4 (NET-02 onward) | Netcode (Claude Code) | pure C#, `csharp-lsp`; Unity's `build-multiplayer-game` as reference only (our design is custom) | — |
| U5 | Unity + Owner | Xcode tooling on the Mac; `manage-cloud-build` only if the owner approves Unity Build Automation cost | owner's Mac |
| U6 | Developer, PM | repo tools | — |
| U7 | Unity | Unity CLI Android build | Editor by hand |
| GFX-01, UX-14.1–14.4 | Graphics, UX/UI (Codex) | **after U6, Unity only**: `light-scene`, `urp-postprocessing`, `shader-graph-create-custom-node`, `create-ui`; third-party design-review plugins decided when UX-14 is queued | — |
| GAME-01–05, VEH-01–06 | as planned | no new tools until queued; VEH-06 uses `import-and-optimize-cad-models` only if source art needs it | — |
| COM-01–06 | Owner-gated | `instrument-game-telemetry` (COM-01), `implement-in-app-purchases`, `levelplay-unity-integration` (COM-02), `build-live-game` (COM-03), all only after an owner decision | — |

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
| TOOL-01.2 | PM (Claude Code) | M1, M5, M6 | `.codex/config.toml`, `.claude/settings.json`, `.claude/agents/*.md` (one routing line each), `AGENTS.md` (one link), `docs/ai/tool-routing.md` | `claude plugin list` and a fresh Codex session show the expected set; links resolve; no secret, token or MCP URL with credentials in git |
| TOOL-01.3 | Reviewer (Codex) | Discovery check and review | `docs/reviews/` | Codex reports how many bytes of `AGENTS.md` it loads, quotes the last rule it can see, lists its visible skills; review answered |
| TOOL-01.4 | Unity (Claude Code) | `com.unity.pipeline` in `unity/`, CLI smoke run (`unity command` lists the project) | `unity/Packages/**` | U1.2 build script still produces the unsigned IPA; package absent from player build or owner accepts it |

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
