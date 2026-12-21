# Grand Canyon

Current local terrain revision, 2026-10-27. No commit, push or deployment is included in this revision.

## Driving and tuning

The fifth venue is an original 595.0 m figure-eight-style dirt course, difficulty 3/5. The road is 16 m wide. Track version 5 retains the opened 19 m-radius corners, extending the outer turns slightly to preserve a 70 m straight approach and 80 m receiving runout around its wider natural crossing. Supported shoulders are 30 m through bends; the upper approach joins at 30 m, broadens to 36 m and narrows gradually to 24 m at the lip. The landing ledge widens continuously from 16 to 30 m into the next turn. Start/finish retains the full-width gate, new 30 m drawing approach and discarded finish overshoot. The full 38 by 32 m touchdown rectangle is visible and accepted.

Follow the western sweepers up to the ledge. The natural crest automatically launches over the lower return road. The receiving mesa leads around the eastern turns and back down to the crossing. There is no road or bridge across the upper opening. The flat lower road remains independently driveable/drawable on the later visit.

| Setting | Value |
|---|---:|
| Packed-dirt lateral grip | 38.4 m/s² (80% of asphalt) |
| On-lane sand drag | None |
| Horizontal speed cap | Unchanged, 42 m/s |
| Takeoff / receiving elevation | 8 m / 6 m |
| Unsupported opening | 30 m |
| Straight upper approach / receiving corridor | 70 m / 80 m |
| Natural-crest upward velocity | 29 + 0.05 × forward speed (m/s) |
| Automatic-flight gravity | 36 m/s² |
| Hidden manual-hop obstacle | 3 m high, irregular rock footprint approximately 4 m deep |
| Hidden trail distance saving | Approximately 27 m |

At 20 / 30 / 42 m/s, an aligned car travels approximately 35 / 53 / 75 m horizontally before descending to the receiving elevation. All three and ±20° body yaw with modest sideways drift pass the full-vehicle landing checks. These are trajectory values, not guaranteed landings: disrupted or slow approaches and contacts can still fail. Thrust is available in flight. Manual Hop remains 34 m/s upward velocity with 72 m/s² gravity and independent seven-second recharge. It cannot stack a crest impulse; a manual Hop too early or too slowly can fall short of this larger opening.

Hills alter height and pitch without adding slope acceleration or changing horizontal course-distance conventions. Outside the supported packed lane, normal loose-terrain grip/response/drag apply. Lane dust is restrained, and granular sound is quieter than full off-road feedback. Supplied sound files and menu music are retained.

The unmarked eastern service trail has tangent, 12 m-radius joins and an irregular row of weathered boulders with overlapping protected end piles. The former straight service-wall outline is removed. Only a compiled forward traversal permits actual-height clearance over its named centre obstacle. Other protected rocks and same-level rails remain solid during Hop. CPUs use the normal trail and plan at least 22 m/s through the mandatory crest approach, using the same physics and legal abilities as humans.

## Natural trail appearance

Layered hillsides flare outward toward the canyon floor; broad, uneven scree toes replace the upright platform sides. Inside expansion is bounded by local corner curvature so the hill cannot fold over itself. Jump-facing cliff slopes extend six metres from their lips toward the opening, narrowing it to an 18 m-wide clear floor corridor around the 16 m lower road. Their physical height varies across their authored footprint and is evaluated over the full capsule. Below-ground toes create no phantom wall. General hillside slopes remain cosmetic geology, not additional driving supports.

Shared irregular rims join the multi-row shoulders to the hillsides. Compacted dirt has ragged edges and a feathered colour transition, with narrower wandering tire paths. The narrow receiving corridor stays within its physical support. Ground sediment and contact shade follow the new hill toes. All elevation, flight tuning, handling and audio remain unchanged.

## Architecture

- `core/elevation.ts`: section lookup, height/grade, ordered road association, support and inverse drawing-ray intersection. A bounded progress search distinguishes both visits to the x/z crossing. Immutable track lookups use cached progress bins.
- `core/tracks/grand-canyon.ts`: ordered height profiles, trail support widths, cliff faces/rails, the natural crest and manual branch. Flight metadata is separate from Santa Monica's ramp tuning.
- `core/support.ts`, `barriers.ts`, `simulation.ts`: full-car support/clearance, approved crossing, height-aware swept impacts, intended receiving surface and recovery. The lower road can never become the upper flight's landing or recovery destination.
- `route.ts` / `route-cleanup.ts`: original and processed samples retain ordered section association; cleanup, lap joining and resampling are clearance-checked at their intended levels. The airborne planning guide is invisible.
- `presentation/canyon.ts`: original procedural dirt roads, earthen shoulders/banks, layered sandstone and scrub. It never supplies simulation decisions. Roads/lines/effects use authored elevations, and the fixed camera reserves both automatic and manual flight heights.

Legitimate vertically separated traffic has no contact; overlapping vehicle-height envelopes retain normal shared contact rules. Recovery returns to the last safe pre-branch section/elevation, waits for same-height occupancy to clear, gives no forward credit and uses dust/impact feedback rather than a water splash. Ghosts remain recorded cosmetic motion and include elevation without entering contacts, audio or occupancy.

## Sessions and compatibility

Grand Canyon is available in Solo Race, Multiplayer and Time Trial, with 1–6 laps. New Full Tours include it as round five; Custom Tours can select it. Saved schedules are never rewritten. Track v5, compiler v15 and vehicle rules v14 reject incompatible tours/records while retaining ordinary driver names, paints and lap preferences.

Run locally with `pnpm dev`, then open `http://localhost:5173/?circuit=grand-canyon`. The production build supports `/RoadsterRace/?circuit=grand-canyon`; publication uses the verified-main GitHub Pages workflow.

## Evidence

See `GRAND_CANYON_VERIFICATION.md` for the final checks, captures and limitations. Physical iPhone/iPad Safari comfort, performance and audio remain pending hardware testing. Automated Chrome touch emulation is supplemental evidence.

## Binding rules (moved from AGENTS.md, 2026-12-10)

These rules were moved word for word from `AGENTS.md` (DOC-01) and remain binding for every agent.

- Grand Canyon v2/v3 (`canyon-south-rim`): Juniper Saddle peels off the climbing west road and rejoins the eastbound straight at shallow angles. Its old 70–75° entry/exit kinks threw cars at race pace off the narrow branch support. v3 tops the west climb out in the hairpin (10.4 m at 169 m), so the trail's level top, its rock (64% along) and its merge are flush with the neighbouring road. A trail running beside a higher road is hidden under that road's rendered bank and leaves a hidden height step. Branch heights are linear in course progress (core/elevation.ts segments), so shape the main-road profile rather than the branch. The crest crossing and Redwall Traverse are unchanged.

## Binding rules (moved from AGENTS.md, 2026-12-13)

These rules were moved word for word from `AGENTS.md` (DOC-03) and remain binding for every agent.

- Grand Canyon v5 is the fifth registered course: 595.0 m of 16 m packed-dirt road with real authored sections/elevations, a required natural-crest crossing and one unmarked manual-hop trail. It retains opened bends and natural shortcut rock piles. Support-width profiles join the western shoulder into the approach (30 to 36 to 24 m) and widen the landing ledge continuously from 16 to 30 m before the eastern turn. The airborne corridor remains 16 m wide. The opening is 30 m between x=-15 and x=15; authored sloping cliff toes stop at x=-9 and x=9, leaving the lower road clear. Preserve 70 m of straight approach and 80 m of receiving road. Current physics is v22 and compiler v21; reject incompatible records/tours without erasing ordinary preferences.
- The canyon crest launches automatically from 8 m with 29 + 0.05 × forward speed vertical velocity and 36 m/s² gravity, across a 30 m unsupported opening to the 6 m receiving mesa. Its launch assistance is authored independently of the visual 20% final grade. This is natural terrain, with no bridge deck across the gap. Owner 2026-12-09: a visual-only built launch ramp (`presentation/launch-ramp.ts`, timber deck, hazard band and chevrons) now marks the approach of every automatic crest over a gap (Canyon and Capitan Yosemite's creeks) so players see that no Hop is needed; it lies flush on the authoritative approach, ends at the real support edge and adds no collision, support, physics or version change. The lower road is not a legal recovery or landing for the upper jump. Approved upper flight may clear real-height sloping cliff support faces; ordinary infields, same-level rails and unrelated lower-level hops remain protected. Sloped-face collision height is evaluated over the full vehicle capsule; below-road toes must not become invisible vertical walls.
- Canyon failures recover to safe upper-approach section/elevation without distance/checkpoint credit or water effects. Recovery occupancy and car contacts are height-aware. Render roads, lines, cars, shadows, marks and effects at authoritative elevations; fit the complete automatic/manual flight envelope into the same fixed camera, and keep scenery clear of lower-road drawing.
- Grand Canyon's elevated trails must look like hills, with broad sloping feet, uneven weathered rims and feathered dirt edges rather than vertical platform walls. Cosmetic talus can extend beyond the flat support, with curvature-bounded inside toes that never fold; it adds no driving support. At the overpass, the jump-facing slopes follow their authored slopedFace lip/toe geometry and must leave the lower road unobstructed. Dirt and shoulder heights stay authoritative. Inner mesa foundations extend to the canyon floor inside their footprints without raising the tops; shortcut rock piles stay grounded on their 6 m mesa, not on the canyon floor. Their visible rocks follow the irregular collision footprints; only the named centre pile is jumpable. Limited-space lane/end piles carry an explicit hop-lane runoff exception, extending no more than one car length past the lane edge and clear of the main road by at least a vehicle width. Preserve hidden shortcuts. Other visual benches begin outside the 24 m planning corridor and respect overview sight lines. Presentation changes alone must not alter handling or timing. Owner-requested exception (2026-11-08): the hollows between elevated canyon trails may carry junipers, sage, grass, deadwood and boulders inside the corridor, but only on unsupported lower bank slopes/floor (`pitDressing`), never on a trail top, and with every item's top at least 0.5 m below each trail top within 25 m (tests/unit/landscape-venues.test.ts).
- Only a compiled forward traversal of mesa-service-trail permits clearance above canyon-hop-rock (3 m high). Its neutral stone end wings are an explicit limited-space runoff exception protecting the branch edges; keep both normal/alternate road corridors clear. No signs, activation paint or preview badges. CPU drivers use the bypass and target at least 22 m/s on the mandatory crest approach using normal physics/legal abilities. Newly created Full Tours include all registered circuits; never rewrite saved schedules.
- The 2026-11-04 venue expansion adds a separate ninth course, Grand Canyon: South Rim (`canyon-south-rim`, v1). Preserve the original `grand-canyon` v5. South Rim has one required natural-crest airborne overpass (12 m takeoff, 10 m receiving mesa, 30 m opening), two unmarked manual-Hop rock trails and the ordinary packed-dirt profile. Use ordered upper/lower section ownership; only each lane's named rock is jumpable, CPU drivers use the bypasses, and ordinary contacts/failures still apply. New Full Tours append the course; never rewrite saved schedules. See docs/VENUE_EXPANSION.md for the replacement-candidate plan.

## Binding rules (moved from AGENTS.md, 2026-12-21)

Moved word for word from `AGENTS.md` on 2026-12-21 (DOC-04.4, owner Q168 A) to keep the always-loaded rules short. Still binding for every agent.

- Grand Canyon packed dirt uses 38.4 lateral grip (80% of asphalt) with no on-lane sand drag; outside the lane use ordinary loose-terrain blending. CPU pace planning uses actual surface grip. Dirt feedback uses restrained dust and quieter granular audio rather than continuous asphalt squeal.
