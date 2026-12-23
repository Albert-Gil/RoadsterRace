# Specialist roles

Every turn is taken in **one role**. The role decides which files the turn may edit and which docs it reads. It does
not change the working agreement in [`AGENTS.md`](../../AGENTS.md): one `main`, one writer, a published claim in
[`AI_HANDOFF.md`](../../AI_HANDOFF.md), one Next-queue item per turn, plans before code, owner decides product
questions. Any agent (Claude Code, Codex, Cursor) can hold any role; Codex is the default Reviewer.

Roles exist to keep each session small and focused: read your role file plus the docs it lists, search the rest only
when needed. Role knowledge lives in these files and in the canonical docs, not in long chats. Start a new session
for each item; close it after the handoff.

Every role loads its skills and plugins before planning: [Load skills first](../ai/tool-routing.md#load-skills-first).

## Roster

| Role | File | Owns (may edit) | Canonical docs |
| --- | --- | --- | --- |
| PM / tech lead | [pm.md](pm.md) | `docs/plans/**`, `docs/OPEN_ISSUES.md` triage, ADR drafts in `docs/adr/` | `docs/plans/PROGRESS.md`, active plans |
| Developer (gameplay) | [developer.md](developer.md) | `src/core`, `src/drawing`, `src/input`, `src/cup`, `src/content`, `src/app`, `src/main.ts`, `tools/`, `tests/unit`, `capacitor.config.ts`, `ios/` | `docs/ARCHITECTURE.md`, `docs/CURRENT_RULES.md`, `docs/IOS_APP.md` |
| Graphics / art | [graphics.md](graphics.md) | `src/presentation/**`, `public/` assets, bake tools, `docs/ASSET_RIGHTS.md` | `docs/ART_DIRECTION.md`, `docs/GRAPHICS.md`, `docs/VISUAL_GUIDE.md` |
| UX/UI | [ux-ui.md](ux-ui.md) | `src/ui/**`, `src/style.css`, `tests/browser` UI specs | `docs/plans/pending/responsive-ui.md`, `docs/TUTORIAL.md` |
| Netcode | [netcode.md](netcode.md) | `server/**`, `src/online/**`, `src/duels/**`, `tests/duels/**`, `render.yaml`, `playwright.duels.config.ts` | `docs/PRIVATE_DUELS.md`, `docs/MULTIPLAYER.md`, `docs/ONLINE_TESTING.md` |
| Reviewer | [reviewer.md](reviewer.md) | `docs/reviews/**` only | `docs/reviews/README.md` |
| Unity | [unity.md](unity.md) | `unity/**`, `.github/workflows/unity-ios.yml`, scoped ignores per plan | [ADR-0012](../adr/0012-unity-ios-baseline.md), [U0/U1](../plans/pending/unity-u0-u1-delivery.md), [U3](../plans/pending/unity-u3-delivery.md) |

In U3, UX/UI, Graphics and Developer also own named Unity folders ([ownership table](../plans/pending/unity-u3-delivery.md#file-ownership-q200-a), Q200 A).

Shared hotspots: `src/main.ts` (Developer) and `src/style.css` (UX/UI) are large. Other roles edit them only where
their item requires it and say so in the plan. Never read them whole: search for the symbol you need.

If an item needs files from two roles, the PM splits it into two items, or the plan names the one role that leads and
lists the other role's files it will touch.

## How to start a role session

### Claude Code (terminal, in the repo folder)

```
claude --agent pm
claude --agent developer
claude --agent graphics
claude --agent ux-ui
claude --agent netcode
claude --agent unity
```

### Claude Code (app or web, where `--agent` is not available)

First message:

```
Work as the <ROLE> role: read .claude/agents/<role>.md and docs/roles/<role>.md and follow them.
Item: <ID from the Next queue>. Start by reading AI_HANDOFF.md (Turn table and newest entry) and the item's plan
section, then propose a plan. Do not edit files until I approve.
```

### Codex (CLI, IDE or app, in the repo folder)

Review turn:

```
Take the Reviewer role: read AGENTS.md (working agreement), docs/roles/reviewer.md and the newest AI_HANDOFF.md entry.
Review <commit range or item ID> and write the review in docs/reviews/ following docs/reviews/README.md.
Do not change source files.
```

Implementation turn (when Claude Code is out of usage and the owner reassigns an item):

```
Take the <ROLE> role: read AGENTS.md (working agreement) and docs/roles/<role>.md.
Item: <ID>, reassigned to Codex by the owner. Claim the turn as AGENTS.md describes, propose a plan and wait for my
approval, implement only in the role's files, run the checks, write the handoff entry and release the turn.
```

## Cadence

1. **Weekly, PM (20–30 min):** review handoffs and reviews, propose the next 3–5 Next-queue items with role and exit
   gate, list owner questions. Owner approves or reorders.
2. **Per item:** owner opens a session in the item's role → plan → owner approves → implement → checks → handoff →
   commits → Claude Code pushes `main` with exactly `git push origin main` (TOOL-02); other agents hand commits to
   the owner as bundles, and the owner pushes.
3. **Review:** Codex Reviewer reviews the item's commit range in `docs/reviews/`. At most two review rounds; then the
   owner decides.

## Adding or changing a role

Add a role only when there is ongoing work for it. Copy an existing role file, add a row above and a thin
`.claude/agents/<role>.md` launcher. Keep each role file under about 80 lines; move detail into canonical docs.
