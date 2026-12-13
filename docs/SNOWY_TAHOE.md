# Snowy Tahoe and venue refinement — 2026-10-28

**Historical first playable (v1).** The current elevated/weather v2 is documented in [TAHOE_ALPINE_UPGRADE.md](TAHOE_ALPINE_UPGRADE.md).

Snowy Tahoe is the seventh playable course (`snowy-tahoe`, track version 1).
`?circuit=tahoe` and `?circuit=lake-tahoe` are link aliases. It is a fictional
Lake Tahoe-inspired winter venue rather than a reproduction of a real road.

## First playable scope

The 554.8 m loop (difficulty 3/5) combines a long start straight, forest sweepers, an open eastern
return and an alpine lodge. The nominal road is 16 metres wide, with rounded,
bounded inside corners. The physical road is flat in this first version; the
surrounding snow hills rise outside the planning corridor. The lake lies outside
the race route, beyond the supported land. This milestone adds no automatic jump
or changing weather.

The unmarked forestry trail provides an optional manual-Hop alternative over
fallen timber, saving approximately 44.5 m against the main road. Only its named centre obstacle receives the compiled forward
Hop exemption. Granite ends, the forest reserve and the lodge stay protected.
CPU drivers use the normal road. There are no shortcut signs, activation paint,
preview badges or card descriptions.

| Surface | Lateral grip | Off-lane drag |
|---|---:|---:|
| Packed snow | 33.6 m/s² (70% of asphalt) | None |
| Deep powder | Blends to 7.5 m/s² | Blends to 1.1/s |

Acceleration, braking, steering response, shared drawing-pace mapping, speed caps,
Thrust, Hop and contacts are unchanged. `core/surfaces.ts` supplies both simulation
and CPU planning. Snow has a white powder effect and a quieter granular mix rather
than asphalt squeal; audio files remain optional with existing fallbacks.

Solo Race, local two-to-four-player Multiplayer, Time Trial/ghosts, one-to-six
laps, Full Tours and Custom Tours use the existing shared systems. Newly created
Full Tours append Snowy Tahoe; existing saved schedules are not rewritten.
Old venue versions remain unchanged, as do rules 15/compiler 16: this is an
additive surface/course, with exact regression checks for the six old venues.

## Presentation

`themes.ts` centralizes snow, packed-trail, powder, timber, fir, lake and lodge
colors. Original native scenery uses a shared snow terrain, packed trail and
compressed wheel paths; merged snow-laden fir crowns; a timber lodge with a
snow roof and warm windows; grounded logs and actual-footprint granite ends.
The forest generator loads lazily after the first frame, with pending-data readiness and a flat loading fallback. The existing CC0 sky and audio roles are reused. See `ASSET_RIGHTS.md`.

The six existing circuits receive a presentation-only pass:

- Newport Island: garden walks, furniture and layered pit entrances.
- Launchsite: connecting tank-farm pipes, saddles and service foundations.
- Golden Gate: bridge bearings, recessed storefronts, canopies and facade bands.
- Santa Monica: diagonal pier bracing and layered beachfront entrances.
- Grand Canyon: mineral variation and more grounded hillside shading.
- LA nights: layered backlot entrances, warmer/cooler facades and restrained road reflections.

Geometry, approved cut protections, support surfaces and race handling on these
six courses are preserved. Static additions reuse material batches. The same
whole-course framing applies during drawing and racing.

## Local review

Open the running preview at `http://127.0.0.1:5181/?circuit=snowy-tahoe`.
Comparison captures and verification evidence are under `artifacts/snowy-tahoe/`
(generated and ignored by Git). The final local report is `SNOWY_TAHOE_TEST_REPORT.md`.

Physical iPhone/iPad Safari comfort, thermals and sustained performance remain
pending hardware testing. Online multiplayer is still a separate future proposal.
No commit, push or deployment is part of this implementation request.

## Binding rules (moved from AGENTS.md, 2026-12-13)

These rules were moved word for word from `AGENTS.md` (DOC-03) and remain binding for every agent.

- Snowy Tahoe v5 is the seventh course (`snowy-tahoe`; `tahoe` and `lake-tahoe` aliases). Its 16 m packed-snow road climbs 60 m (peak 90% / 42-degree ascent), then descends (peak 67% / 34 degrees), with a level gate and forestry Hop lane. `TerrainSurface` is authoritative continuous ground: core heightfield samples plus a road-height profile drive support, drawing intersections, route elevation, car pitch/shadows and rendering. Runoff follows the hillside; slopes do not add horizontal tire forces or change speed caps. Terrain-anchored building/rock bases are resolved from authored ground before its grid is baked. Snow grip is 26.4 (55% of asphalt, below Grand Canyon dirt) with no packed-lane drag; powder blends to 7.5 grip/1.1 drag. Only the named fallen-timber obstacle in a compiled forward forestry-trail traversal is jumpable; CPU drivers use the bypass. Lift chairs and snowfall are bounded presentation-only meshes, with reduced-motion support; weather never changes grip, pace, physics or saved results. Snow alpha overlays opt out of the pre-pass. Grounded contacts compare heights at the shared contact position on the slope; airborne cars retain height separation. CPU traffic on this continuous hillside must not mistake grounded elevation differences for an overpass. Terrain drawing rays must bracket the first surface hit, and overview candidates must keep the lower road visible. Preserve village, lift and granite footprints and the fixed whole-course camera. The main-road summit-ski-crest at station 364 m has a natural 0.8 m snow cornice, automatic forward takeoff (8 + 0.10 times forward speed, minimum 6 m/s), and continuous supported downhill landing. It is not a branch or water exemption. CPU reference pace is 24 m/s with normal difficulty scaling and braking. Ski flight uses gravity 36 and nearby-route guidance; manual Hop cannot stack its impulse, and automatic ski takeoff has no cold-gas exhaust. Physical terrain height must ignore stale route progress during flight. Track v5/rules 18 invalidate incompatible records/tours without erasing driver preferences; compiler 18 and the other six track versions/geometry remain.
- Tahoe v5 retains summit-ski-crest (station 364 m) and adds valley-snow-roll (36 m, 1.1 m rise) and lakeside-snow-roll (146 m, 0.9 m rise), automatic 5.5 + 0.08 times forward speed takeoffs with 21 m/s CPU reference pace. All use continuous supported snow, not ramps or water exemptions. The forestry-trail branch owns a flat 0 m height. Grounded visual vehicles fit all four actual tyres to rendered snow triangles with pitch, roll and bounded visual suspension; airborne cars retain simulated elevation. Contact shadows project onto the real surface and trails/ghosts follow it. These visual adjustments never change physics, recorded timing or control ownership. Keep the three takeoffs and natural groomed snow unmarked.
- Snowy Tahoe v6 adds four exterior winter-equipment pockets with matching solid footprints. Append these barriers only after building the existing terrain: the full v5 heightfield and all road/flight geometry must remain unchanged. Two plows and four cars fit the terrain within those pockets and merge into the existing scenery batch. Replace 160 far trees with 160 authored roadside firs, retaining the same 499-tree total; this is an owner-approved near-planting exception with full crown/height-aware sightline checks, at least 5 m road runoff, and clearance from the gate, forestry trail, buildings and equipment. See docs/SCALE_AND_SNOW.md.
