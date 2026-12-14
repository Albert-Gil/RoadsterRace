# Capitan Yosemite — first playable circuit

An original, fictional Yosemite-inspired venue. Its layout is not a reproduction
of park roads or an actual racing circuit.

## Driving and geometry

- ID `capitan-yosemite`, track **1**, aliases `yosemite` and `el-capitan`.
- **711.2 m**, **16 m** road, difficulty **SPORT / 3**.
- Compacted earth uses the existing packed-dirt profile: **38.4 m/s²** grip,
  no on-lane sand drag and the unchanged **42 m/s** absolute speed cap.
- The start/finish and its complete drawing approach remain flat. The main road
  climbs to **28 m**, then descends into the valley. Slope changes elevation and
  visual attitude without changing horizontal force rules.
- A continuous authoritative core heightfield supplies input projection, road
  elevation, support, recovery, body grounding and the visible landscape.

## Main-road creek jump

`valley-creek-crest` is required on the normal route. The packed-earth approach
rises naturally by about **1.2 m** over 12 m; there is no constructed ramp.
At x=10, z=-70, a forward crossing launches automatically over an **8 m** opening,
with a **16 m** corridor and a long straight receiving area.

- Vertical launch velocity: `10 + forward speed × 0.10` m/s.
- Automatic-flight gravity: existing **36 m/s²**.
- Takeoff elevation is sampled from the actual authored lip; landing uses the
  actual local terrain. Grand Canyon retains its explicit receiving level, so
  its upper jump still cannot land on the lower road.
- Existing flight assistance, airborne Thrust, manual Hop and height-aware contacts
  apply. A manual Hop never stacks another automatic takeoff impulse.
- Normal approaches at 20/30/42 m/s clear the creek. Slow or disrupted approaches
  can fall, splash and recover without free progress.
- Every CPU difficulty takes this main-road crossing using ordinary shared physics.

The rendered road is split at the authoritative water boundaries; no hidden road
skin or bridge covers the creek. Planning retains a continuous drawing guide.

## Discoverable timber trail

An unmarked forestry trail bypasses part of the western return. Its 16 m corridor
contains one fallen cedar (1.8 m high) with modest protected granite ends. Only a
compiled forward traversal grants clearance over that named obstacle. Other
protected groves, buildings and cliffs remain solid during flight. CPUs retain
the ordinary western route. No signs, preview badges or special activation paint
reveal this branch.

## Presentation

Weathered granite, rounded monolith tops, mixed-height pines, protected valley
groves, ranger lodges, picnic areas, a flowing creek, waterfall and bounded mist
are original procedural assets. Rock stays inside authored footprints/heights;
loose trees remain outside the planning corridor, and planted groves stay within
their protected parcels. Heavy terrain/forest generation lives in a lazy chunk.

Colors, density and the per-venue camera preference live in `yosemiteAppearance`
and the normal biome settings in `src/presentation/themes.ts`. Actual terrain and
collision data live in `src/core/tracks/yosemite*.ts`. Fixed framing is shared by
drawing, preview, countdown and racing. Reduced motion freezes flow and hides mist.

The circuit supports Solo Race, local Multiplayer and Time Trial, 1–6 laps,
Custom Tours and new eight-circuit Full Tours. Previously saved schedules retain
their exact rounds. Existing seven track versions, rules **16** and compiler **16**
remain unchanged. Existing sound assets and driver preferences are preserved.

Review: `http://127.0.0.1:5181/?circuit=capitan-yosemite`.
Screenshots, actual gameplay and verification: `artifacts/yosemite/`.
Physical iPhone/iPad Safari verification remains pending hardware testing.
No commit, push or deployment is included in this update.

## Binding rules (moved from AGENTS.md, 2026-12-13)

These rules were moved word for word from `AGENTS.md` (DOC-03) and remain binding for every agent.

- Capitan Yosemite v1 is the eighth course (capitan-yosemite; yosemite and el-capitan aliases), 711.2 m of 16 m packed earth with the existing dirt grip and a 28 m climb. Its required valley-creek-crest uses an approximately 1.2 m natural approach lip, an 8 m unsupported creek opening and a 16 m approved flight corridor. Launch velocity is 10 + 0.10 times forward speed; terrain crests land on actual local height, while the Canyon overpass retains its explicit receiving level. All CPU difficulties take this normal-road jump; the optional ranger-timber-trail remains human-chosen and unmarked. Only its named fallen cedar is jumpable within the compiled corridor. Granite, protected groves and ranger structures match their footprints; scenery follows the authoritative heightfield. Keep the entire course drawable, including behind the granite landmark, with fixed phone framing and surface-fitted tyres/shadows. New Full Tours append it; never rewrite saved schedules. Rules and compiler are 18 for the enlarged-car update, and the previous seven track versions stay unchanged.
- Yosemite's granite lips/recesses and free-falling water share yosemite-waterfall-shape.ts through yosemiteGranitePoint; keep rock vertices and the cosmetic plunge basin inside existing protected footprints/heights. Water must read as a drop through air, with downward flow, localized impact spray and a basin, rather than flat strips following the cliff. It grants no new driving support or water shortcut. Native ranger/cedar dressing stays batched and footprint-contained. The meadow and dirt fringe use one shared colour function; materials marked absoluteVertexColors must not be tinted a second time on theme changes. Preserve the road, creek opening, hidden lane and overview drawability during art-only refinements.
- Capitan Yosemite v2 retains the 711.2 m main road, 28 m climb, creek crest and hidden cedar Hop trail. Fifty authored granite formations (44 added) compose a Yosemite-inspired valley; their native skins and talus remain inside authoritative rock footprints/heights and batch into one mesh. New formations leave more than 34 m to the main/alternate centerlines, preserving the frozen v1 height/support fingerprint across the 24 m planning corridor. The meandering creek shares core/rendered banks and preserves the straight 8 m race opening. Branching conifer templates, undergrowth and park furniture remain batched and clear of driving sight lines. Distant valley scenery must never widen the interactive camera fit. Track v2 invalidates old Yosemite records/tours; rules/compiler 18 and other track versions remain unchanged. See docs/YOSEMITE_VALLEY_UPGRADE.md.
- Yosemite v3 brings existing valley formations to approximately 6 m of road/branch runoff with matching collision footprints. Its full 16 m road and height profile remain unchanged; nearby rock foundations blend over only 2 m so they cannot spread beneath the lane or shrink phone framing. Authored near-course conifers may replace the old 24 m loose-scatter setback when they satisfy a height-aware sightline buffer (14 m plus 0.45 times tree height from every driving corridor), remain outside the start-touch zone and leave the whole road visible. The owner's closer-detail direction also permits low, soft roadside vegetation below 0.7 m at least 2 m beyond the road edge, kept away from jump/Hop corridors and the full gate. These are explicit authored exceptions; generic loose scatter keeps its 24 m rule. Solid rocks still require authoritative footprints; furniture and equipment stay inside existing protected parcels. Do not zoom out to fit this scenery. See docs/YOSEMITE_ROADSIDE.md.
- Yosemite's rendered creek banks (presentation/yosemite-creek-bank.ts) follow the signed distance to the authoritative creek banks with a straight slope, so the water edge no longer steps along the 4 m terrain grid; the core heightfield, water opening, support and records are unchanged, and ground farther than 9 m from the banks is exactly the core terrain. Trees and undergrowth stand on the same rendered ground.
- Capitan Yosemite v5 has three continuous rivers with interior headwaters and outlets beyond the authored map, six larger falls and seven receiving/headwater pools. Every waterfall impact must lie inside its named water footprint at its actual level; no fall may end on bare ground. Keep the shared water geometry in core/tracks/yosemite-water.ts authoritative for support, beds, visible banks and pools. Raised plunge lakes stay inside their protected granite parcels. Preserve the three road crossings, road/branch height-and-support fixture, cedar Hop trail, fixed camera and bounded rendering batches. River UVs follow downstream distance. See docs/YOSEMITE_WATERWAYS.md.
- Yosemite's three authored river canoes are cosmetic water scenery, entirely inside Bridalveil Creek and clear of solid footprints and automatic-flight corridors. Keep their open hulls, paddlers, paddle motion and bobbing in one opaque dynamic batch with the existing detail material; they receive no input, collision, shadow casting, standings or recovery ownership. Appearance lives in yosemiteAppearance.riverLife. Reduced motion freezes their pose. Preserve physics/compiler/track versions and unchanged handling fixtures.
