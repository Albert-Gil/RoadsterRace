# Roadster Race

## Working agreement for every coding agent (Claude Code, ChatGPT/Codex, Cursor)

These rules apply to every agent; the product rules below them still apply in full.

- **Source of truth:** GitHub `Albert-Gil/RoadsterRace`, branch `main` only (owner decision). Agents **take turns**: before
  editing, read [`AI_HANDOFF.md`](AI_HANDOFF.md); if another agent holds the turn, do not edit. Take the turn by updating
  its header, and end every turn with a handoff entry. No concurrent edits, no long-lived branches.
- **A claim counts only once GitHub shows it** (review `docs/reviews/2026-11-29-codex-b05-barriers.md`, finding 1). Every
  turn, documentation and review turns included: fetch `main`, read the holder in the remote `AI_HANDOFF.md`, commit the
  claim alone on that exact head, publish it with a normal (non-force) push, and confirm on GitHub that you are the
  holder before editing or reviewing anything. If the push is rejected, fetch and reread the holder before retrying.
  Claude Code may run exactly `git push origin main` (TOOL-02, owner 2026-12-13); any agent that cannot publish its own
  claim gives the owner the claim bundle first and waits until GitHub shows it. A push to `main` deploys GitHub Pages
  (and Render for `server/` changes): push only after the item's checks pass and say in the handoff what it deploys.
  Release the same way: push the release commit and confirm the holder reads `none`.
- **Read-only dashboard refresh (owner 2026-12-20):** A status-only dashboard refresh may read the published holder,
  GitHub `main` and its project records, local files and read-only GitHub status without claiming or releasing a turn,
  even while another agent holds it. It must not edit project records, run a formal review, commit, push or change
  GitHub. Identify the source, revision and refresh time; flag stale, unavailable, local-only or conflicting data.
  Any implementation, documentation change or formal review still requires the published claim and usual gates.
- **Where things live:** plans and status in [`docs/plans/`](docs/plans/PROGRESS.md) (one plan per file, `pending/` →
  `archive/`); current architecture in [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md); decisions in
  [`docs/adr/`](docs/adr/README.md); benchmarks in [`docs/benchmarks/`](docs/benchmarks/README.md); open technical issues
  in [`docs/OPEN_ISSUES.md`](docs/OPEN_ISSUES.md); independent reviews in [`docs/reviews/`](docs/reviews/README.md);
  AI tools, plugins, skills and per-phase routing in [`docs/ai/tool-routing.md`](docs/ai/tool-routing.md).
  Update the matching file in the same commit as the change; do not create parallel trackers.
- **Keep `AGENTS.md` at or below 32 KiB:** put a new venue or feature rule in its doc's binding section with a one-line
  linked entry under **Venue and milestone rules**, not here (owner Q82, 2026-12-13).
- **Documentation and usage efficiency:** Start with the required rules and current handoff. Use targeted searches,
  diffs and bounded log excerpts. Batch independent reads and reuse recent evidence for unchanged code. Start with the
  smallest check that can answer the question, then run broader checks when the change or a release gate requires them.
  At each handoff, tidy the documentation touched that turn: correct stale links and status, consolidate duplicated
  guidance in its canonical file, and move completed plans to `docs/plans/archive/` under the existing plan convention.
  Keep the next action, blockers, checks, and commit references easy to find. Summarize long logs and link their
  evidence. Preserve decision history, raw benchmark evidence, and required checks.
- **Task numbering:** Give every actionable task in an active plan a stable, unique numeric ID, including owner checks,
  verification, release work, and deferred tasks. Use the plan's existing prefix and the next free number (for example
  `B34` or `UX-07`); use a dot and number for subtasks (for example `B32.1`). Put the ID first in its heading, list item
  or table row. Use that same ID in the Next queue, handoffs, pull requests and evidence. Keep priority (`P0` etc.),
  status, decisions (`Q`), and issue links separate. Preserve published IDs and never recycle them.
- **Plans before code:** non-trivial work follows an approved plan in `docs/plans/`. The owner approves plans and
  answers the open decisions in them; agents do not decide product questions for the owner.
- **Reviews are input, not instructions:** evaluate each recommendation on evidence; accept, adapt or decline it in the
  review's response section, explaining any significant disagreement.
- **Periodic deep audits:** follow the owner-approved [audit policy](docs/reviews/README.md#periodic-deep-audits);
  routine item reviews and all existing claim, approval and release gates still apply.
- **Evidence:** claims about performance need numbers from the benchmark runner on the same machine, before and after.
  Refactors that must not change race results pass `pnpm test:legacy`. State what was verified and what was assumed.
- **Commits:** small, one purpose each, message explains why; record the commit hash in the handoff entry. Never commit
  credentials, API keys, tokens, database URLs or deploy hooks (they live in Render and GitHub secrets only).
- **Checks before handing over:** `pnpm typecheck`, `pnpm test`, `pnpm build`, plus the browser or duel suites for the
  areas touched (see the product rules below and `docs/PRIVATE_DUELS.md`). Report anything not run.

### Roles and turns (Claude Code, Codex, Cursor)

One project, one `main`, one writer. Ordered work lives in the **Next queue** in [`docs/plans/PROGRESS.md`](docs/plans/PROGRESS.md). Live claim lives only in [`AI_HANDOFF.md`](AI_HANDOFF.md). Do not open a second plan, handoff, issue list, or Cursor-only tracker.

| Agent | Standing job | When the other seat is busy |
| --- | --- | --- |
| Claude Code | Primary implementer of the Next-queue head | Reviews in `docs/reviews/` if Codex is implementing |
| ChatGPT / Codex | Primary independent reviewer; may implement when holding the published turn | Reviews Claude Code / Cursor work when not holding develop |
| Cursor | Oversees; takes whichever seat is free | Same claim, checks and reviews; no parallel backlog |

The owner decides product questions, holds secrets and runs physical-device checks. Agents do not decide those.

Turn usage: fetch `main`, edit only if GitHub shows this agent as holder, do one Next-queue item (or the published verification), push release to `none`, and write a short handoff entry with commit hashes, checks run/not run, unresolved OI/owner Q ids, and **one** next action with a command or doc link. The non-holder reviews in `docs/reviews/` (accept, adapt or decline in the response section). Product questions (Q10, Q11, Q14, camera zoom, public Radio, paid hosting) return to the owner.

### Specialist roles

Each turn is taken in one role: PM, Developer, Graphics, UX/UI, Netcode or Reviewer ([`docs/roles/`](docs/roles/README.md)).
The role sets which files the turn may edit and which docs it reads first; it does not change the turn, claim, plan or
check rules above. Any agent may hold any role; Codex is the default Reviewer. Read your role file and the docs it
lists, and search the rest only when needed.

## Product and engineering rules

- Long-term product direction (owner 2026-12-01): Unity native iPhone/iPad first, Android export second. Babylon/Vite and Capacitor are temporary test clients; retire them after verified native cutover, not before. No permanent playable web client. Follow the [native migration plan](docs/plans/pending/native-unity-migration.md); current prototype rules and release gates remain binding until explicitly superseded.

Build on the approved browser prototype and local multiplayer: two to four sequential drawing turns, a shared race, independent corner thrust/hop controls, and finishing order. Preserve solo play. Public GitHub Pages hosting for testing, manual hop and the authored automatic Santa Monica ramp are authorized; the authored Launchsite manual-hop lanes (the service lane and, since v10, the hairpin wing and the rocket yard's low tip) are authorized; the authored Grand Canyon natural-crest crossing and hidden manual-hop trail are authorized; LA nights and its authored channel jump and hidden backlot Hop lane are authorized. Snowy Tahoe and its three authored main-road snow takeoffs are authorized. Snowy Tahoe and its authored forestry Hop trail are authorized. Capitan Yosemite and its authored main-road creek crest and hidden fallen-cedar Hop trail are authorized. Open-terrain inside cuts are allowed; additional authored obstacle or water shortcuts, leaderboards, accounts and promotion remain later work.

- Stack: TypeScript, Babylon.js, WebGL 2, Vite; DOM/CSS controls.
- Keep `src/core` independent of rendering, DOM, assets, and theme settings.
- Presentation settings live in `src/presentation/themes.ts`; assets have stable roles.
- Preserve timing through route compilation. All players/strokes use the same pace mapping.
- Simulation uses a 60 Hz fixed step. Visual quality and theme must not change results.
- Touch ownership lasts until release/cancel; never route solely through the primary pointer.
- Use the pinned pnpm toolchain and lockfile. Run `pnpm typecheck`, `pnpm test`, and `pnpm build` after meaningful changes. Run relevant browser tests for input/session/presentation changes.
- After changing tuning constants or versions, run `pnpm docs:rules` (docs/CURRENT_RULES.md is generated and test-checked). Changes that must not alter race results (refactors, presentation) must pass `pnpm test:legacy` against HEAD.
- Document physical Safari verification as pending until a real device has been tested. Automated mobile emulation is supplemental evidence.
- Preserve planning decisions and evidence. Owner-authorized cleanup may remove superseded or duplicate planning files after transferring remaining work to the canonical roadmap, fixing references and linking immutable history. Never put secrets or generated dependencies in version control.
- Local preview and the public Albert-Gil/RoadsterRace GitHub Pages testing site are authorized. External posts/promotion and additional hosting services remain outside the milestone. Deploy only verified main builds of dist/; keep assets/Home beneath the configured base path. No service worker/offline caching during testing. Physical hosted Safari checks remain pending until performed on hardware.
- Circuits must include authored inner barriers or solid obstacle areas that prevent excessive corner cutting while preserving deliberate runoff. Visible obstacles and collision footprints must agree. Hop mechanics must respect protected infield areas and ordered course progression; crossings over protected obstacles or water require explicit track design (an authored jump or Hop lane). Open-terrain cuts may skip bends.

- Race distance is selectable from one to six laps. Reuse one compiled line/pace across laps; scope session bests by circuit ID/version and lap count.
- Driver names and selected paint are presentation preferences. Preserve them across themes and rematches, render names as text, and keep player numbers visible when names/paints repeat. The six paint definitions live centrally in themes.ts.
- Drift coaching pop-ups and post-race driving advice are intentionally omitted. Keep necessary lap, finish, contact and recovery feedback concise.

- Playable courses are registered in src/content/circuits.ts. Use the selected TrackDefinition for drawing, simulation, projection and timing; keep scenery selection outside src/core. Course changes must discard all plans, readiness and race state while preserving driver preferences and lap count, and must dispose old scene resources.

- Local multiplayer includes physical car-to-car contact in individual races and tournaments. Use a non-overlapping, barrier-clear starting grid. Resolve all cars together before crediting progress/checkpoints/finishes; overlap correction must not award distance. Recovering cars wait for an unoccupied safe position; finished cars leave active contact.
- Races with multiple physical cars, including Solo Race against CPU drivers, begin with three seconds of ghosting (GAME-06, owner 2026-12-14, contact rules v3), measured by the fixed simulation clock. Disable only car-to-car contact/impulses/scrapes during that period; barriers and surface physics remain active. Pause freezes the remaining time; every new race, rematch and tournament round starts a fresh ghost period. Time Trial has one physical car and no starting contact-ghost period. The duration is centralized in CONTACT_RULES.
- Tournament rounds award 10/6/4/0 points. Hundredth-place ties share rank points and skip subsequent places; equal championship totals share the title. Commit each complete round exactly once. Preserve completed rounds across reloads, restart an interrupted round with fresh drawings, and validate saved circuit/rules/compiler versions.
- Player-facing venue names are Newport Island, Launchsite, Golden Gate, Santa Monica, Grand Canyon, LA nights, Snowy Tahoe and Capitan Yosemite. Newport Island was Newport, and before that Coastal Launch: keep its coastal-launch identifier and layout (an easy CLUB / 2 course); its v6 dresses the protected apex parcel as a tropical garden. newport and newport-island are URL aliases. Preserve the legacy orbital-launchyard identifier for preference/link compatibility; launchsite is a URL alias. Golden Gate is original stylized Bay Area scenery, with flat physical road and supported city blocks, a road-width suspension bridge and protected solid footprints.

- Drawing starts anywhere across the authoritative full-width start/finish gate, within its 30 m approach, up to 8 m past it or 8 m beyond either gate end (GATE_RULES). The complete 38 by 32 m touchdown rectangle is displayed and included in fixed-camera fitting on every course; the actual lap gate remains road-width. Preserve timestamped raw lead-ins/overshoots for display, but exclude them from geometry, pace, drawing duration and lap validation. Interpolate gate crossings. Every accepted lap connection must share a forward anchor, preserve pace and pass full vehicle-clearance validation before confirmation.
- The first valid forward finish crossing after a full lap ends the counted drawing, including a crossing on the runoff up to 24 m beside the gate. Lifting up to 40 m before the line closes the lap onto the gate at the recent pace. Permit release anywhere afterward; ignore all subsequent movement and pauses, with no overshoot-distance limit. Incomplete and wrong-way laps remain invalid. Pauses inside the lap never reject a drawing; a resting finger counts as at most 0.4 s.
- Phase-specific route widths live in themes.ts: planning 10/14 CSS px (color/outline), racing 8/11 px. Keep the planning vehicle clear of the full touch gate.
- Maximize the phone drawing surface: render scenery edge to edge and fit every interactive phase into the same safe course rectangle. Do not restore large header/footer bands, drawing instructions, pace legends or preview statistics. Use compact, accessible 44+ px controls (side rail in landscape, bottom rail in narrow portrait), keep numbered multiplayer identity and concise validation errors. Explanatory copy and the practice line belong only to the Tutorial.
- Narrow bridge rails/supports are explicit, bridge-tagged exceptions to ordinary 5–7 m runoff. The deck is road-width only; visible rail geometry must exactly follow authoritative footprints. Do not reintroduce a shoulder/apron across water. City building footprints must be supported by authored land and protected areas; preserve a flat physical road.

- Never let the page zoom: keep the zoom guard, `touch-action: manipulation` on the page and `none` on drawing/race controls, and 16 px or larger text in form fields.

- Newly created Full Tours include all registered circuits. Existing saved schedules remain unchanged. Historic v7-to-v8 migration applies only to those unchanged versions; it is not permission to migrate championships to v15. Current handling uses rules v22; reject incompatible saves and preserve ordinary driver preferences.

- All eight circuits use 16 m roads, including bridge/pier decks and the authored ramp, gap corridor and landing. Shared bounded road edges drive rendering and framing. Inside corners must not fold or pinch; validate full vehicle clearance, supported surfaces and protected runoff after layout changes.
- Use fixed whole-course framing in drawing, preview, countdown and racing. Fit actual road/gate/jump bounds inside the control/safe-area rectangle. Reserve approximately 20 CSS px around the limiting phone course edge so off-road touches can remain on screen, and about 6 px on larger layouts. Do not fit the broad sand apron or introduce automatic drawing/racing pan or zoom. Cancel a stroke before orientation reframing.
- Modes are Solo Race (one human plus three CPU drivers), Multiplayer (2–4 local humans), and Time Trial (one physical car). Human controls/drawing ownership are independent of car count. Solo and multiplayer support single races and tournaments, chosen first in race setup (01 / RACE FORMAT, above the circuit cards); setup sections are numbered in screen order. Time Trial ranks fastest laps.
- Compiler v18 prepares counted drawing samples at at most 1 m spacing after backward-hook cleanup and measures exact distance/time window endpoints. Keep pace normalized by world circuit length, independent of camera/FOV, CSS pixels and device density. Preserve all monotonic pointer/coalesced timestamps, including pauses and release; bound a resting finger inside 0.35 m to 0.4 s independently of event rate. Live colors and confirmed routes share preparation; raw lead-ins/tails remain available for display. Render live lines at most once per frame without dropping captured timing. Saturated tire demand loses at most 14% lateral grip smoothly; clean grip, sand drag and speed caps stay unchanged, with no timed drift debuff. See docs/DRIVING_CONSISTENCY.md.
- Time Trial ghosts are versioned cosmetic recordings of actual fixed-step motion. They never enter physics, contacts, occupancy, sound or standings. Save fastest-lap records/replays in IndexedDB, retain in-memory operation on storage failure, and freeze the chosen replay for each lap.

- Live thrust pads are 73.6 CSS px on phones; on large touch screens all race and planning controls scale with the short side of the screen (src/app/ui-scale.ts, up to 1.6×; mouse layouts stay at 1×). Hide floating car/player tags during racing; retain player numbers and paints in controls, setup and results. Pause must offer an explicit Home action, preserving tournament exit/save safeguards.
- Multi-car races start side by side in one row, every car the same distance behind the line (owner request 2026-11-01), so no slot starts behind another. Cars keep the lateral order of their accepted gate anchors (ties follow the tournament rotation) and stay as close to them as a car-width gap allows, remaining non-overlapping, road-supported and barrier-clear; if the row is not clear the whole row moves back together (staggered rows only as a last resort). Rules stay 18 by owner choice: single-car records are unaffected. Aim ahead through the gate rather than chasing the exact first route point; grid travel cannot award course progress. Preview and simulation must use the same grid allocation, including tournament rotations.

- Keep circuit selection cards minimal: name, map, difficulty and length, with no descriptive notes or feature captions. Shortcuts are discoverable through their physical scenery, without Hop/Jump signs, activation paint, shortcut hazard highlights, special ramp chevrons or preview badges. Preserve actual obstacles, supports, neutral road edges and validation; errors must not refer to nonexistent marked lanes.

- Elevated road sections own support widths (including optional continuous distance/width profiles), height profiles and ordered progression. Rendering and physical support use the same width profile; join connected shoulders continuously rather than adding abrupt collars. Drawing intersects the expected connected section, including the invisible approved flight guide; smoothing, joining, checkpoints and recovery must preserve that association. Never choose the upper/lower crossing by nearest horizontal position alone. Grounded slopes change elevation/pitch, not horizontal tire forces or course-distance conventions.
- Grand Canyon packed dirt uses 38.4 lateral grip (80% of asphalt) with no on-lane sand drag; outside the lane use ordinary loose-terrain blending. CPU pace planning uses actual surface grip. Dirt feedback uses restrained dust and quieter granular audio rather than continuous asphalt squeal.
- Racing-phase camera exception (owner 2026-12-08, CAM-01.2, [plan](docs/plans/pending/race-camera-zoom.md)): drawing, preview, countdown and Results keep the fixed course fit above. While racing only, the presentation-only race camera (`src/presentation/race-camera.ts`) follows a device's single player (pinch, wheel and +/- zoom, 73 m to the whole course; default 86 m, wider on circuits over 500 m up to 107.5 m, owner 2026-12-09) or frames every racing car on a shared device, using the fixed fit's orientation and safe rectangle; Settings › Race camera › Whole course keeps the fixed view. It never changes rules, timing, routes or the room protocol. Automated browsers default to Whole course unless a test stores Follow.

- Local multiplayer seats run counterclockwise: P1 bottom left, P2 bottom right, P3 top right, P4 top left (Players 3/4 face the opposite seats). Keyboard alternatives are unchanged.
- Accept lines as drawn (compiler v18, rules v18). A lap drawn from the gate in the circuit direction is accepted if it covers at least 72% of the circuit (centerline stations within 0.75 road widths of the asphalt, or spanned by an authored branch the line takes) and is one lap. Never reject a line for barriers, water, unsupported or off-trail terrain, distance from the road, a sloppy jump or a partial Hop lane; consecutive touch samples more than two road widths apart still mean lost contact. Off-road stretches are raced on sand/dirt with the normal grip and drag penalties.
- Stretches of the line the car cannot drive (vehicle capsule meets a barrier, or the car is off support outside an approved jump) become route hazards (src/core/hazards.ts). The car crashes or falls there; recovery at or within 12 m before a hazard places it just past the hazard, held for 1 s plus the skipped circuit distance / 20 m/s (RULES.hazardPenaltySpeed), so crashing through never pays. A second recovery within 15 m of the previous one also moves the car forward to the next clear, supported point, so no line can trap a car. Elsewhere recovery returns to the last safe position. Lines that were valid before have no hazards and race identically.
- Authored jumps are approved when the line enters the ramp or crest corridor and leaves beyond the landing inside it, moving forward; Hop lanes are approved when the line crosses the named obstacle moving forward with the whole car inside the lane. Unapproved attempts are accepted and simply get no exemption. The preview marks the first hazard and says how many there are; it never blocks racing.
- Off-road excursions far from the circuit are kept as drawn: loop and backward-hook cleanup ignores points more than one road width from the course.
- Home is one tap away on every screen, exactly once: the header on setup and handoff; Save and exit on the tour intro; the planning rail while drawing (Exit in tours and the tutorial); the ready, results and tutorial-intro panels; the Pause menu during a race. Tournament exits keep their save safeguard.
- Home shows key art (`public/assets/hero/`, listed in `heroImages` in themes.ts, wide and tall crops): a new picture at random on each arrival at Home, never the previous one, unchanged while the player stays there (Settings, Touch test and the discard prompt belong to Home). Key art shows the game's own roadster, never Tesla/SpaceX branding, and never hidden shortcuts; record its provenance in docs/ASSET_RIGHTS.md. No 3D menu car or second scene.
- Settings (the gear on Home and race setup only, so a renderer reload never loses a race) holds Sound, Touch test, Graphics and Renderer; the Pause menu also offers Sound. There is no header during drawing, ready or racing.
- Single-race results offer Restart (same lines), Draw new lines and Home as direct actions. Tournament result navigation continues to preserve completed rounds and save safeguards.

- The cumulative 32.25% car enlargement applies to every registered course, grid, swept contact, barrier clearance, support check and replay silhouette. Rules 18 and compiler 18 invalidate incompatible records/tours while keeping names, paints and laps. The visual root retains the established readability allowance relative to the larger physical envelope. Starting ghosting lasts exactly three fixed-clock seconds (`CONTACT_RULES`) in all multi-car modes, freezes on pause and restarts for rematches/rounds; barriers and terrain remain solid. Time Trial and Tutorial have one physical car and no starting contact ghosting.

- Stainless steel gray (`glacier`) is the first paint swatch and fresh-profile/default 3D car finish; preserve explicitly saved paint choices. Keep the standard red interface and solo (single-car) Thrust/Hop controls independent of car paint. With two or more cars, each racer's Thrust/Hop pads take that driver's car paint (`--player-N`, computed contrast ink) as their background, so a corner pad always matches the car it drives (the full paint when ready and on the ready screen, a darker shade of it with white text while recharging); player numbers and names on the pads still identify seats when paints coincide. Keep baked Home key art separate from car-paint settings; steel-car artwork can replace those files independently.

- Nearest-road searches without a progress hint (terrain height, surface grip) use the exact segment grid in core/nearest.ts: candidates are scored in course order, so results are identical to the full scan (tests/unit/nearest.test.ts, `pnpm test:legacy`). Keep any further physics speed-ups exact.

- Circuit craft uses venue-specific native furniture inside existing protected parcels, a maximum 1.5 m cluster radius and available parcel height. Soft verge crowns/ground rosettes preserve full support, 2 m road clearance, gate and hidden-lane exclusions. Santa Monica's timber takeoff top follows its unchanged physical ramp and never fills the water gap; the landing bulkhead reuses its authoritative mesh. Keep matching batch attributes (including UVs). CPU controller compatibility is independently versioned by COMPUTER_VERSION (currently 4); Solo tour saves require that version, while unchanged human physics/track versions preserve Time Trial records and Multiplayer saves. CPU planned-grip caches must remain conservative; actual forces always use real surface queries. See docs/CIRCUIT_CRAFT_AND_RIVALS.md.

- The larger-ability pass uses 73.6 px Thrust (+15%) and 66 px Hop (+50%), before existing large-touch-screen scaling. Preserve separate pointer ownership and keep both controls, HUD and Pause outside the fixed course rectangle, including 667×320 and 320×568 four-player layouts. Short landscapes use a compact top HUD; small portraits separate the HUD/Pause from the corner pairs.

- Rules and compiler v21 reduce paved-road peak lateral grip to 45 m/s², raise the fastest drawn pace to 30.5 m/s and the absolute cap to 43 m/s. Dirt, snow and loose-terrain grip keep their own values. Drawing view is a local preference (Auto, By sector, Whole circuit). Only Auto uses the device defaults in [PHONE_SECTOR_DRAWING](docs/PHONE_SECTOR_DRAWING.md#binding-rules-moved-from-agentsmd-2026-12-13). Sector headings and restart controls occupy separate areas in portrait.

Rules v22 supersede the previous saturated-drift tuning. Grounded tire saturation reduces lateral grip by up to 20% and adds speed scrub at 0.12/s times squared saturation. Clean grip, airborne forces, surface profiles and compiler v21 stay as in v21.

## Venue and milestone rules

These venue, feature and milestone rules are binding. They live with their docs (moved word for word on 2026-12-10,
DOC-01, and 2026-12-13, DOC-03, in each doc's **Binding rules (moved from AGENTS.md, 2026-12-13)** section); read the
matching file before working on that venue or system.

- San Diego Fleet (Fleet v1–v6, production kit, ramps, decks, equipment): [docs/FLEET_RULES.md](docs/FLEET_RULES.md).
- LAX (first playable circuit through v6 and layering): [docs/LAX.md](docs/LAX.md#binding-rules-moved-from-agentsmd-2026-12-10).
- Recovery abilities: every car recovery refills both Hop and Thrust (rules 20 and later). Details: [docs/RECOVERY_ABILITIES.md](docs/RECOVERY_ABILITIES.md#binding-rules-moved-from-agentsmd-2026-12-10).
- Grand Canyon: ten active venues; `grand-canyon` is a navigation-only alias for `canyon-south-rim`, shown as Grand Canyon. Retirement rules: [docs/GRAND_CANYON_RETIREMENT.md](docs/GRAND_CANYON_RETIREMENT.md#binding-rules-moved-from-agentsmd-2026-12-10); South Rim v2/v3 Juniper Saddle: [docs/GRAND_CANYON.md](docs/GRAND_CANYON.md#binding-rules-moved-from-agentsmd-2026-12-10).
- Santa Monica jump and v4 beach: [SANTA_MONICA](docs/SANTA_MONICA.md).
- Attractions (Santa Monica rides, Launchsite rockets, Tahoe resort, LA towers, bridge hangers): [ATTRACTIONS](docs/ATTRACTIONS.md).
- Launchsite v4 rocks and service lane, v12 ships: [ORBITAL_MILESTONE](docs/ORBITAL_MILESTONE.md).
- Shortcut review and blockers (Golden Gate v4, Launchsite v10 rocket yard): [SHORTCUT_REVIEW](docs/SHORTCUT_REVIEW.md).
- Grand Canyon v5 and South Rim v1: [GRAND_CANYON](docs/GRAND_CANYON.md).
- LA nights v4 and Hop obstacles (also Launchsite v9): [LA_NIGHTS](docs/LA_NIGHTS.md).
- Snowy Tahoe v5–v6: [SNOWY_TAHOE](docs/SNOWY_TAHOE.md).
- Capitan Yosemite v1–v5, water, canoes: [CAPITAN_YOSEMITE](docs/CAPITAN_YOSEMITE.md).
- Newport Island v7–v8, 2026-11-04 expansion: [VENUE_EXPANSION](docs/VENUE_EXPANSION.md).
- Scenery composition, LA nights v5: [SCENERY_COMPOSITION](docs/SCENERY_COMPOSITION.md).
- Venue signatures: [VENUE_SIGNATURES](docs/VENUE_SIGNATURES.md).
- Launchsite v11, Golden Gate v8 Hop, compiler v19: [PLAYABILITY_FOLLOWUP](docs/PLAYABILITY_FOLLOWUP.md).
- Presentation polish: [PRESENTATION_UPGRADE](docs/PRESENTATION_UPGRADE.md).
- Visual passes 3–7: [3](docs/VISUAL_PASS_3.md), [4](docs/VISUAL_PASS_4.md), [5](docs/VISUAL_PASS_5.md), [6](docs/VISUAL_PASS_6.md), [7](docs/VISUAL_PASS_7.md).
- Phone sector drawing: [PHONE_SECTOR_DRAWING](docs/PHONE_SECTOR_DRAWING.md).
- Curated challenges: [CHALLENGES](docs/CHALLENGES.md).
- Tutorial: [TUTORIAL](docs/TUTORIAL.md).
- Hop, flight, gravity, ability pads: [HOP](docs/HOP.md).
- Graphics (90/150 draw calls, tiers, models, landscape, shadows): [GRAPHICS](docs/GRAPHICS.md).
- Car model, nozzles, shadow proxy: [VEHICLE_REFINEMENT](docs/VEHICLE_REFINEMENT.md).
- Collection and cup presets: [PROGRESSION](docs/PROGRESSION.md).
- Sound and menu music: [AUDIO_INTEGRATION](docs/AUDIO_INTEGRATION.md).
- iOS test app: [IOS_APP](docs/IOS_APP.md).
- CPU drivers: [CIRCUIT_CRAFT_AND_RIVALS](docs/CIRCUIT_CRAFT_AND_RIVALS.md).
- Private Duels: [PRIVATE_DUELS](docs/PRIVATE_DUELS.md).
