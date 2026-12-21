# Professional miniature-world presentation — 2026-11-03

This upgrades the eight existing venues and interface. Physics, compiler, track
versions, support, barriers, drawing and race clocks remain unchanged. New modes,
abilities, shortcuts, accounts and online competition remain future work.
Commit and publication follow the owner's explicit request after local verification.

## Artwork

- Newport/Launchsite: irregular sand/dust fringes, varied coastal or dry plants,
  protected slatted furniture and grounded service equipment.
- Golden Gate/LA nights: restrained pavement seams and matte asphalt; keep the
  existing supported architecture and night bloom membership.
- Santa Monica: weathered wood grain/plank relief replaces the pier's concrete
  finish. Beach transitions complement the existing beach-life batch.
- Grand Canyon: sediment-coloured fringes conform to supported ledges. No new
  support is granted over cliffs, the crossing or the hidden trail.
- Tahoe: dedicated snow detail combines soft wind forms with groomed relief.
- Yosemite: irregular dirt/meadow fringes, feathered road colour, granite mineral
  weathering and varied conifer crowns within existing bounds.

Shared finish colours/widths and per-venue sun directions live in themes.ts.
venue-fringe.ts appends opaque supported colour geometry to the existing roadside
batch, with no new material or draw. It clears all gates, alternate lanes, jump
corridors and protected obstacles. Benches have separated slats at slightly lower
triangle cost. Existing static-shadow caching and worker generation remain enabled.
Fringe construction uses the existing exact nearest-segment index and build-local
shared-sample caches; this preserves byte-identical geometry without repeated
terrain/support searches.
New wood/snow tiles use the existing map worker/cache and shared GLSL/WGSL shaders.
No new light, shadow map, screen pass or runtime scenery download is introduced.

## Interface

Circuit cards add authentic 480×270 gameplay WebPs (60 KB/file maximum) alongside
maps, name, difficulty and length. Images lazy-load with base-aware URLs and
circuitArtRevision. A failed image leaves the full map. No live 3D card previews.

Regenerate with WEBGL_BACKEND=d3d11 node tools/capture-circuit-art.mjs on Windows,
with the development server on 5181. ART_URL and FFMPEG_PATH override the server
and encoder. The offline script captures the game's original scene and existing
licensed assets, hiding the planning gate. Source PNGs stay in ignored artifacts.

Landscape setup spacing/footer is compacted; scroll restoration remains intact.
Button motion lasts 160 ms and classification rows stagger by 40 ms. Reduced
motion disables these animations; actions are never delayed by animation.
Starting lights read the existing countdown clock, with no new timer. Results
show rank/time/gap and expandable lap splits, retaining Restart/New lines/Home.
Tournament point motion reads already-committed results. Time Trial only celebrates
a record actually accepted during that run; equal retries are not new records.

## Performance and verification

Baseline: frozen HEAD 5f2af38, served separately from the working copy.
Evidence: artifacts/pro-polish/. The four-car benchmark uses Medium, 844×390 at
2× device density, six-lap plans, a 10-second warm-up and three 60-second samples
per venue. It records frame intervals, drawable-scene latency, resources and phase.

Gates: 90 Time Trial / 150 four-car scene draws with active effects; no added lights,
screen passes, resolution reduction or scenery-driven camera changes. Investigate
repeatable median/p95 frame or warm drawable-time regressions above 5%. Repeat
noisy measurements and report them rather than suppressing them. Circuit changes
must dispose old scenes, textures and workers.

Automated figures are not physical iPhone FPS claims. iPhone/iPad Safari comfort,
sustained performance, heat and sound remain pending hardware testing.
Final results are recorded in PRESENTATION_UPGRADE_VERIFICATION.md.

## Binding rules (moved from AGENTS.md, 2026-12-13)

These rules were moved word for word from `AGENTS.md` (DOC-03) and remain binding for every agent.

- Professional presentation polish keeps rules/compiler/track versions and saved formats unchanged. venue-fringe.ts adds supported opaque colour skins to the existing roadside batch, excluding gates, solids, Hop branches and automatic-flight corridors. No decorative fringe may grant support or change rendered driving heights. Wood/snow detail tiles share the existing worker/cache and GLSL/WGSL paths. Keep all tiers, resolution limits, static-shadow caching and scenery workers. Circuit cards use offline gameplay WebPs (480×270, ≤60 KB each), lazy-load beneath the deployment base and fall back to the full map. Countdown lights read the original clock; results animation reads committed standings/points and never delays actions. Only a record accepted during the current Time Trial may trigger the new-record celebration. See docs/PRESENTATION_UPGRADE.md.

## Binding rules (moved from AGENTS.md, 2026-12-21)

Moved word for word from `AGENTS.md` on 2026-12-21 (DOC-04.4, owner Q168 A) to keep the always-loaded rules short. Still binding for every agent.

- Home shows key art (`public/assets/hero/`, listed in `heroImages` in themes.ts, wide and tall crops): a new picture at random on each arrival at Home, never the previous one, unchanged while the player stays there (Settings, Touch test and the discard prompt belong to Home). Key art shows the game's own roadster, never Tesla/SpaceX branding, and never hidden shortcuts; record its provenance in docs/ASSET_RIGHTS.md. No 3D menu car or second scene.

- Stainless steel gray (`glacier`) is the first paint swatch and fresh-profile/default 3D car finish; preserve explicitly saved paint choices. Keep the standard red interface and solo (single-car) Thrust/Hop controls independent of car paint. With two or more cars, each racer's Thrust/Hop pads take that driver's car paint (`--player-N`, computed contrast ink) as their background, so a corner pad always matches the car it drives (the full paint when ready and on the ready screen, a darker shade of it with white text while recharging); player numbers and names on the pads still identify seats when paints coincide. Keep baked Home key art separate from car-paint settings; steel-car artwork can replace those files independently.
