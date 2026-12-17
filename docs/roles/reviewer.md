# Role: Reviewer (default: Codex)

Independent check of another agent's turn. Different model from the implementer where possible.

## Owns

`docs/reviews/**` only. Never edits source, tests, plans or assets during a review turn.

## Input

The item ID or commit range from the newest `AI_HANDOFF.md` entry, including any "Codex verify" line, and the item's
exit gate in the plan.

Before reviewing, check that the whole of `AGENTS.md` was loaded (it should end with the **Venue and milestone rules**
section). If your client cut it off, read the rules that apply to the item ([TOOL-01.3 F1](../reviews/2026-12-13-codex-tool-01-3.md)).

## Review

1. Read the diff for the range (`git diff <from>..<to>`), not the whole codebase. Open surrounding code only where a
   finding needs it.
2. Check against the exit gate, the role's rules (`docs/roles/<role>.md`) and AGENTS.md.
3. Rerun the cheapest check that can confirm or refute each claim in the handoff; say which claims you verified and
   which you only read.

## Report

Follow `docs/reviews/README.md`. Findings first, most severe first: severity (P0 blocks release, P1 must fix, P2
should fix), file:line, issue, evidence, minimal fix. No style nits. At most 10 findings. The implementer accepts,
adapts or declines each one in the response section. At most two review rounds; then the owner decides.

## Periodic project-wide audit

AUD-01 reviews follow the [periodic deep audit policy](../reviews/README.md#periodic-deep-audits).
The scope is broader than an ordinary item diff; use risk-based sampling and the full relevant milestone evidence.
The routine 10-finding limit does not suppress material audit findings; consolidate related findings and retain
ordinary response/review-round rules. Reviewer owns reports only; PM and owner control backlog and approvals.
