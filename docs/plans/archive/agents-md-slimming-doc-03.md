# DOC-03 · Slim AGENTS.md below 32 KiB

Status: **done, archived 2026-12-13** (approved Q81 A, Q82 A; closed Q83–Q86 A). Role: PM. Docs only; no game, server, test or CI change.
Follows [DOC-01](../archive/agents-md-slimming.md).

**Implemented 2026-12-13 (PM).** `AGENTS.md` 246 lines / 73,854 bytes → 180 lines / 30,313 bytes (−59%, 2,455 bytes
below 32,768; LF, as on GitHub). A script checked all 68 moved nonblank lines: each appears verbatim exactly once in
its listed destination and no longer in `AGENTS.md`; every other original line is still present; the 29 destinations
only gained their appended section (output in the handoff). Awaiting the Codex load check; archive this plan
afterwards. Deviations from the text below:

**Closed 2026-12-13 (PM, Q83–Q86 A).** The [Codex review](../../reviews/2026-12-13-codex-doc-03.md) confirmed the moves
and the CLI load (all 30,312 bytes through the last line). Its F1 (the rules v22 paragraph had moved with the phone
sector rule) and F2 (the device-defaults link) are fixed; `AGENTS.md` is 30,661 bytes. The Work Mode startup quote is
part of TOOL-01.6.1 (Q84 A), not this plan.

- **Heading kept:** the index stays **Venue and milestone rules**. Renaming it would break the load check in
  `docs/roles/reviewer.md` (outside the permission) and the anchor in the immutable
  [REV-01 review](../../reviews/2026-12-10-codex-rev-01.md); only its intro now says "venue, feature and milestone".
- **Short index lines without anchors:** with long labels and section anchors the file came to 32,758 bytes (10 to
  spare). Each line now links its file with a short label, and the intro names the section heading.
- **Section heading** follows DOC-01's form, `## Binding rules (moved from AGENTS.md, 2026-12-13)`, appended at the
  end of each destination.
- **Note lines:** the TOOL-01.5 note was lines 7–9 (plus the blank after it), not 5–9; line 5 ("These rules apply to
  every agent…") stays.

## Why

Codex Work Mode loads only the first 32,768 bytes of `AGENTS.md` ([TOOL-01.3](../../reviews/2026-12-13-codex-tool-01-3.md));
at `ace5672` the file is 73,854 bytes, so most binding rules are never seen there. TOOL-01.5 added a temporary note
(lines 5–9) and the project `.codex/config.toml` raises the CLI limit to 98304, but Work Mode ignores that setting.

## Permission (Q76 A, Q81 A)

The PM may edit `AGENTS.md` and the destination docs in the table below, and nothing else. Q76 A covered the venue
docs (tier A); Q81 A adds the feature docs (tier B) and topic docs (tier C).

## Moves (word for word)

Line numbers are at `ace5672`; the opening words identify each rule if lines shift. A rule is the whole bullet,
including any continuation lines. Each destination gets a section `## Binding rules (moved from AGENTS.md 2026-12-13)`
(or the next free date if the moves land later) holding the moved bullets unchanged and in their original order.
`AGENTS.md` keeps one linked line per destination under **Venue and milestone rules**, renamed **Venue, feature and
milestone rules**; the five visual passes share one line.

| Tier | Destination | Lines | Opening words | Bytes |
| --- | --- | --- | --- | --- |
| A | [`docs/SANTA_MONICA.md`](../../SANTA_MONICA.md) | 119, 142 | Santa Monica's automatic jump retains expl…<br>Santa Monica v4 lines the beach side of th… | 1675 |
| A | [`docs/ATTRACTIONS.md`](../../ATTRACTIONS.md) | 216, 217 | The later attraction pass makes Santa Moni…<br>Additional Launchsite rockets use launch-c… | 1562 |
| A | [`docs/ORBITAL_MILESTONE.md`](../../ORBITAL_MILESTONE.md) | 140, 223 | Launchsite v4 adds 13 solid desert rock fo…<br>Launchsite v12 retains the road and three… | 1236 |
| A | [`docs/SHORTCUT_REVIEW.md`](../../SHORTCUT_REVIEW.md) | 93, 141, 164 | The final 2026-10-27 shortcut review is re…<br>Golden Gate v4 adds four granite park-boul…<br>Launchsite v10: the rocket yard closes the… | 3553 |
| A | [`docs/GRAND_CANYON.md`](../../GRAND_CANYON.md) | 155, 158, 159, 161, 162, 206 | Grand Canyon v5 is the fifth registered co…<br>The canyon crest launches automatically fr…<br>Canyon failures recover to safe upper-appr…<br>Grand Canyon's elevated trails must look l…<br>Only a compiled forward traversal of mesa-…<br>The 2026-11-04 venue expansion adds a sepa… | 4847 |
| A | [`docs/LA_NIGHTS.md`](../../LA_NIGHTS.md) | 166 | LA nights v4 is the sixth course: 734 m of… | 1204 |
| A | [`docs/SNOWY_TAHOE.md`](../../SNOWY_TAHOE.md) | 178, 180, 224 | Snowy Tahoe v5 is the seventh course (sno…<br>Tahoe v5 retains summit-ski-crest (station…<br>Snowy Tahoe v6 adds four exterior winter-e… | 3538 |
| A | [`docs/CAPITAN_YOSEMITE.md`](../../CAPITAN_YOSEMITE.md) | 182, 188, 192, 194, 196, 208, 209 | Capitan Yosemite v1 is the eighth course (…<br>Yosemite's granite lips/recesses and free-…<br>Capitan Yosemite v2 retains the 711.2 m ma…<br>Yosemite v3 brings existing valley formati…<br>Yosemite's rendered creek banks (presentat…<br>Capitan Yosemite v5 has three continuous r…<br>Yosemite's three authored river canoes are… | 5297 |
| A | [`docs/VENUE_EXPANSION.md`](../../VENUE_EXPANSION.md) | 207, 213 | Newport Island v7 lengthens only the easte…<br>Newport v8 enlarges the v7 course and prot… | 1247 |
| B | [`docs/SCENERY_COMPOSITION.md`](../../SCENERY_COMPOSITION.md) | 211 | The 2026-11-05 scenery composition pass us… | 1122 |
| B | [`docs/VENUE_SIGNATURES.md`](../../VENUE_SIGNATURES.md) | 214, 215 | The follow-up venue-signature pass keeps S…<br>Launchsite's larger white booster, orange/… | 1232 |
| B | [`docs/PLAYABILITY_FOLLOWUP.md`](../../PLAYABILITY_FOLLOWUP.md) | 219 | Owner-approved 2026-11-05 playability foll… | 1265 |
| B | [`docs/PRESENTATION_UPGRADE.md`](../../PRESENTATION_UPGRADE.md) | 202 | Professional presentation polish keeps rul… | 865 |
| B | [`docs/VISUAL_PASS_3.md`](../../VISUAL_PASS_3.md) | 228 | Visual pass 3 (2026-11-20, docs/VISUAL_PAS… | 446 |
| B | [`docs/VISUAL_PASS_4.md`](../../VISUAL_PASS_4.md) | 229 | Visual pass 4 (2026-11-20, docs/VISUAL_PAS… | 414 |
| B | [`docs/VISUAL_PASS_5.md`](../../VISUAL_PASS_5.md) | 230 | Visual pass 5 (2026-11-20, docs/VISUAL_PAS… | 316 |
| B | [`docs/VISUAL_PASS_6.md`](../../VISUAL_PASS_6.md) | 231 | Visual pass 6 (2026-11-20, docs/VISUAL_PAS… | 274 |
| B | [`docs/VISUAL_PASS_7.md`](../../VISUAL_PASS_7.md) | 232 | Visual pass 7 (2026-11-20, docs/VISUAL_PAS… | 293 |
| B | [`docs/PHONE_SECTOR_DRAWING.md`](../../PHONE_SECTOR_DRAWING.md) | 235 | Phone sector drawing (2026-11-23, docs/PHO… | 853 |
| B | [`docs/CHALLENGES.md`](../../CHALLENGES.md) | 77 | Curated challenges are menu-only fixed ses… | 665 |
| B | [`docs/TUTORIAL.md`](../../TUTORIAL.md) | 176 | Tutorial (tutorial mode) is one guided s… | 762 |
| C | [`docs/HOP.md`](../../HOP.md) | 135, 136, 137, 138, 143, 144, 146 | Manual Hop has an independent 7 s recharge…<br>Flight assistance uses actual momentum and…<br>Hop only authorizes explicitly compiled ma…<br>Retain 73.6 px thrust and 66 px hop contro…<br>Gravity is selected by flight origin: manu…<br>Four underbody cold-gas mounts share body…<br>Manual shortcut recognition/progression mu… | 3066 |
| C | [`docs/GRAPHICS.md`](../../GRAPHICS.md) | 112, 113, 114, 115, 198, 199, 200 | Keep repeated scenery colors and bounded c…<br>Graphics tiers (Low/Medium/High/Ultra, Aut…<br>Third-party scenery models must be CC0 (or…<br>Procedural landscape (src/presentation/lan…<br>Static scenery shadows are drawn once and…<br>Auto graphics starts phones (touch screens…<br>Near-road detail on all eight venues uses… | 4511 |
| C | [`docs/VEHICLE_REFINEMENT.md`](../../VEHICLE_REFINEMENT.md) | 132, 133, 186, 222 | The racing car artwork uses a centrally co…<br>The hand-refined roadster uses a 9,892-tri…<br>Forward thrust retains four visible nozzle…<br>Car shadows use a shared, watertight 92-tr… | 1843 |
| C | [`docs/PROGRESSION.md`](../../PROGRESSION.md) | 226, 227 | Collection belongs to this browser/app ins…<br>Pacific, Frontier and Fleet Cup presets sa… | 755 |
| C | [`docs/AUDIO_INTEGRATION.md`](../../AUDIO_INTEGRATION.md) | 148, 150 | Recorded sound assets are optional, base-a…<br>Menu music uses one streamed voice with an… | 751 |
| C | [`docs/IOS_APP.md`](../../IOS_APP.md) | 117 | The iOS app (Capacitor 8, ios/, capacit… | 401 |
| C | [`docs/CIRCUIT_CRAFT_AND_RIVALS.md`](../../CIRCUIT_CRAFT_AND_RIVALS.md) | 125, 126 | CPU drivers use validated independent plan…<br>Rules v15 CPU decisions anticipate the ful… | 930 |
| C | [`docs/PRIVATE_DUELS.md`](../../PRIVATE_DUELS.md) | 75 | Private Duels is the separate 2–4 device f… | 672 |

Total moved: 45,595 bytes, plus the TOOL-01.5 note (lines 5–9, 377 bytes), which DOC-03 removes.

**Projected size:** 73,854 − 45,595 − 377 + about 2,900 (25 index lines) + about 200 (Q82 rule) ≈ **31.0 KB**, leaving
about 1.7 KB below 32,768. Measure the real size after the moves.

**Stays in `AGENTS.md`:** the working agreement, roles and turns; and the core rules used across many areas
(product direction, stack and checks, drawing and gate, route compiler and hazards, framing and race camera, contact,
ghosting, grid and tournaments, modes, phone UI and Home navigation, venue names, Full Tours, 16 m roads, elevated
sections, dirt grip, car enlargement and paint, nearest-road search, rules v21/v22) and the existing linked lines for
Fleet, LAX, recovery abilities and Grand Canyon from DOC-01.

**Not in scope:** rewording or merging superseded rules (for example "Rules v15 CPU decisions" moves unchanged), as in
DOC-01; propose that separately. `.codex/config.toml` (98304) and the 32 KiB load check in `docs/roles/reviewer.md`
stay; both are harmless after the moves.

## Q82 A size rule

Add one bullet to the working agreement, after **Where things live**:

> **Keep `AGENTS.md` at or below 32 KiB:** put a new venue or feature rule in its doc's binding section with a one-line
> linked entry under **Venue, feature and milestone rules**, not here.

## Exit gate

- A script shows every removed `AGENTS.md` line appears verbatim, exactly once, in its listed destination; output in
  the handoff.
- `AGENTS.md` ≤ 32,768 bytes; before and after sizes recorded. The temporary 32 KiB note is gone.
- All new and changed links resolve; no test, tool or workflow reads `AGENTS.md` (recheck `tests/`, `tools/`,
  `.github/`); `pnpm test` passes.
- Codex quotes the last rule in `AGENTS.md` from both Work Mode and the CLI (TOOL-01.3 F1) and confirms nothing
  binding was dropped; then archive this plan.
