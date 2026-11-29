# Independent reviews

Reviews of plans, designs or changes written by one agent (or a person) about another agent's work. A review is
engineering input: the receiving agent evaluates each point on evidence and answers it; nothing is applied
automatically.

File name: `YYYY-MM-DD-<reviewer>-<subject>.md` (for example `2026-11-29-codex-private-multiplayer-2-plan.md`).

```
# Review: <subject> (<commit or plan section reviewed>)
Reviewer: <agent/person> · Date: <YYYY-MM-DD>

## Findings
1. <finding> — severity (blocker/major/minor), evidence (file:line, numbers, command), recommendation.

## Response (by the author of the reviewed work)
1. Accepted / Adapted / Declined — reason; commit or plan change that addresses it.
```

Keep one file per review round; a later round is a new file that links the earlier one. Summarize accepted changes in
the plan's decision log or an ADR; record significant disagreements in `AI_HANDOFF.md` so the owner can decide.
