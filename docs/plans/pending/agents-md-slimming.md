# DOC-01 · Slim AGENTS.md

Status: **approved (owner 2026-12-10)**. Role: PM. The owner allowed the PM to edit `AGENTS.md`, `docs/LAX.md`,
`docs/RECOVERY_ABILITIES.md`, `docs/GRAND_CANYON.md`, `docs/GRAND_CANYON_RETIREMENT.md` and a new
`docs/FLEET_RULES.md` for this item (Q-F). Docs only; no game, server, test or CI change.

**Implemented 2026-12-10 (PM).** `AGENTS.md` 304 lines / 95,859 bytes → 241 lines / 73,708 bytes (−23%). A script
checked 57 removed lines: each appears verbatim exactly once in a destination. Awaiting Reviewer confirmation (REV-01);
archive this plan afterwards. Deviations from the table below:

- Visual passes 3–7 stay in `AGENTS.md`: each bullet already links its doc, and the `VISUAL_PASS_*` docs were not in
  the owner-approved file list. They now sit with the global rules at the end of Product and engineering rules.
- In `docs/FLEET_RULES.md` the Fleet milestone headings are one level deeper (`###`) under the binding heading; their
  text is unchanged.
- The LAX bullet "(Superseded 2026-11-07 by the Grand Canyon retirement above.)" moved word for word, so "above" now
  refers to `docs/GRAND_CANYON_RETIREMENT.md`. Fix it with the separate superseded-bullet clean-up if proposed.

## Why

Every agent session loads all of `AGENTS.md` (96 KB, 304 lines at `4da2261`). Lines 221–304 (about 27 KB) are
venue and milestone history. Moving them to the docs for those venues keeps the rules binding and cuts what every
session loads by about 28%.

## Moves (word for word, Q-H)

Each destination gets a heading `Binding rules (moved from AGENTS.md, <date>)` holding the moved text unchanged.

| AGENTS.md section | Destination | Left in AGENTS.md |
| --- | --- | --- |
| Visual production / Collection / San Diego Fleet; Fleet v3, v4, v5, v6 | new `docs/FLEET_RULES.md` (Q-G) | One linked line |
| The Collection and cup bullets in that block (not Fleet-specific) | stay | Moved into Product and engineering rules |
| LAX first playable circuit through LAX layering | `docs/LAX.md` | One linked line |
| Recovery abilities (rules 20) | `docs/RECOVERY_ABILITIES.md` | One sentence: every recovery refills Hop and Thrust (rules 20+) |
| Grand Canyon retirement; Grand Canyon v2/v3 | `docs/GRAND_CANYON_RETIREMENT.md`, `docs/GRAND_CANYON.md` | One sentence: ten active venues; `grand-canyon` is a navigation-only alias |
| Visual passes 3–7 | existing `docs/VISUAL_PASS_3.md`–`_7.md` | One linked line each |
| Rules/compiler v21, phone sector drawing, rules v22 | stay (current global rules) | Moved up into Product and engineering rules |

`AGENTS.md` gains a short index, **Venue and milestone rules**, stating that the linked rules are binding and must be
read before working on that venue. Merging superseded bullets (for example LAX's earlier 770 m target) is out of
scope; propose it as a separate item.

## Exit gate

- A script shows every removed `AGENTS.md` line appears verbatim in exactly one destination; output in the handoff.
- All new and changed links resolve.
- `AGENTS.md` size before and after recorded.
- `pnpm test` passes (no test reads `AGENTS.md`; checked `tests/`, `tools/`, `.github/` on 2026-12-10).
- Reviewer confirms nothing binding was dropped.
