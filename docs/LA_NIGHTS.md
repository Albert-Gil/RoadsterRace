# LA nights

Sixth circuit (`la-nights`, track version 1): a fictional LA street course with 734 metres of dry asphalt and 16-metre roads. The main route remains flat and uses existing handling. Current vehicle rules are v14 and route compiler v15. New Full Tours include all six venues; existing saved schedules are never rewritten.

## Racing choices

- Main route: downtown boulevard, channel detour, arts-district sweeper and studio return. Large protected blocks prevent excessive cuts while preserving normal runoff.
- Automatic channel jump: complete forward branch through an 8 m ramp, 1.2 m lip, 10 m water opening and at least 60 m of receiving straight. Existing launch tuning and guidance apply. Slow or disrupted attempts can splash and recover; no automatic rescue.
- Hidden backlot alley: a 16 m service lane with a 2.5 m solid divider and protected end wings. Only a compiled traversal (the line crosses the divider moving forward with the whole car inside the lane) permits manual Hop to clear that named obstacle. Human players activate Hop; computer drivers use the main route here. No shortcut signs, activation paint or preview badges.
- CPU ramp choices follow the existing difficulty strategy: Easy bypasses, Normal sends one opponent over the ramp and Hard sends two. All cars retain normal physics, legal ability commands and three-second starting ghosting.

## Original night artwork

Downtown blocks, original theater/hotel/garage signage, lit window grids, rooftop services and water tanks, palms, paved courtyards, parked service vehicles, an industrial channel and a distant skyline are authored locally. All building foundations are supported and inside protected areas. There is no third-party city model, commercial logo or new external asset dependency.

Night palette, exposure, light-pool opacity, car fill lighting and glow limits live in `nightAppearance` and the scene palettes in `src/presentation/themes.ts`. The small glow target includes only batched emissive buildings/signs/windows; it adds no per-window lights. Static box details are built directly into material groups instead of allocating thousands of scene nodes. Amber/cyan/magenta light pools and neutral lane boundaries preserve the red/amber/green racing-line meaning. Scene resources, including the glow layer, belong to the disposable venue scene.

Selection remains minimal: name, map, difficulty, length. Desktop selection uses three columns; narrower layouts use two. Both shortcuts are included in the existing fixed whole-course framing. No mid-race zooming or panning is added. Existing city ambience is reused through the replaceable audio roles.

## Testing and delivery

Run locally: `http://localhost:5173/?circuit=la-nights`.

Tests cover safe routes, unsupported cuts, complete branch validation, missed Hop impacts, 20/30/42 m/s ramp launches, 20/25/30 m/s manual-hop clearance, six laps on each route, all CPU difficulties and preserved tournament schedules. Browser checks cover real touch drawing in phone orientations and tablet, active-effect rendering budgets, actual jump/Hop races and production base-path loading.

Recorded outcomes and capture paths: [LA nights test report](LA_NIGHTS_TEST_REPORT.md).

Physical iPhone Safari readability, sustained performance and touch comfort remain pending hardware testing. This circuit is a local update; commit/push/deployment require a release request.

## Binding rules (moved from AGENTS.md, 2026-12-13)

These rules were moved word for word from `AGENTS.md` (DOC-03) and remain binding for every agent.

- LA nights v4 is the sixth course: 734 m of 16 m dry asphalt, original night-city scenery, an optional authored channel ramp and a hidden backlot manual-Hop lane. Its named Hop obstacle is four individual studio equipment cases on a low pallet (1.4 m high, 1.25 m deep), with low protected planter ends. Launchsite v9 uses a compact low utility conduit (1 m high, 0.85 m deep) with protected service-equipment beds at its ends. No rock rows or continuous rock walls belong in these two Hop lanes. Shared dimensions/part layouts live in core/tracks/hop-obstacles.ts; native props are rendered by presentation/hop-obstacles.ts, skipped by generic wall rendering, and use existing batched materials. Case gaps remain narrower than the car; validate the compound collider against the individual cases. Both lanes stay 16 m wide, unmarked, and retain their original progression/obstacle IDs. Only a compiled forward manual-Hop traversal clears the named centre; end parcels remain protected. Other approved cut blockers and Grand Canyon's natural rock Hop trail are unchanged. Channel support, flight rules, CPU bypass behavior and night bloom remain unchanged; no Hop signs, hazard paint or special lights.
