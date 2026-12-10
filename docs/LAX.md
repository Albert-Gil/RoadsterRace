# LAX — portrait airport circuit

Owner-approved setting and sketch, 2026-11-07. Verified locally first. The owner
subsequently authorized commit and push on the same date; Pages publication remains
conditional on successful main-branch verification.

## Course

`lax`, track version **6**, **1,312.5 m**, 16 m reference road, dry-asphalt handling.
Since v6 the **entire 44 m width of both runways** has the same road grip as the
reference road (`pavedAreas`). Before, only the 16 m reference road gripped, so a car
far from the centre line on identical-looking runway tarmac slowed as if in sand.
Runway grip changes no support, barrier, progression, CPU or camera rule; the grey
apron concrete and other ground beyond the runways remain loose runoff.
The owner's latest rectangular-layout request supersedes the earlier 770.1 m
square plan. The course is approximately 190 × 320 m including the gate and apron
boundaries, with longer public-street/runway legs and two deeper S-lobes on the
connecting apron. Continuous geometric runway straights are approximately 242 m,
over twice their former length. Apron bends use 20 m radii; the street returns
retain 16 m radii rather than stretching sampled corners into narrow shapes.

Portrait uses a fixed 68° elevated view aligned to the long axis. Measured on a
390×844 touch layout, the driving surface occupies **73.5% of usable height**, up
from **44.0%**. Median projected road width remains close: **28.0 CSS px** versus
29.2 before. Landscape retains a fixed 60° view with automatic initial orientation
selection. Drawing, preview and racing always share the same stationary projection.

The western runway travels north, linked taxiway bends cross the northern apron,
the eastern runway travels south, and two tight southern connectors enter and
leave the terminal horseshoe. There are exactly **two 44 m-wide runways**, one on
each side, replacing the four narrow strips. Each is 450 m long, extending beyond
the raced sector. The reference line uses the inboard part of that continuous
runway surface; there is no separate asphalt ribbon on top. Threshold bars, runway
numbers, centre dashes and edge stripes belong to the full-width runway.

The connecting apron retains its grey concrete. Continuous red/white concrete
barriers define both sides of the route, with 0.7 m flat white edge stripes and
full-length 0.95 m red/white kerbs. The barriers stand 1.35 m high and 0.8 m wide,
retaining at least 5.2 m between asphalt edge and their near face. Their authoritative
footprints form continuous ribbons, divided into small collision parcels that
share exact cross-sections. All artwork remains in the existing native batches.
The ordinary yellow taxi guide remains. Two parked airliners and two service-equipment
bays sit on alternate sides of the bends, with matching physical footprints and
at least five metres beyond the racing surface. Outer aircraft, maintenance
hangars and service vehicles move clear of the broad runways.

Both public streets visibly continue south beyond the racing turns. Curved concrete
closures follow the outside of the turn,
blocking the unused road while retaining runoff. They make physical contact
before a straight-ahead car loses road support. The closed street tails are
background scenery, not extra race progression or new shortcuts, and are excluded
from camera fitting. Their joins are cut around the existing bends rather than
stacking intersecting decks or walls through the racing surface.

Seven original terminal groups surround the longer horseshoe, with gate airliners, jet
bridges, covered entrances, skylights, baggage dollies and tow tractors. The infield
contains a Theme Building-inspired four-arch restaurant and a tall control tower.
The terminal halls are longer, with matching protected footprints. Parking,
planting, the northern garden and apron equipment follow the new dimensions.
Public streets stand at 3 m, with covered terminal entrances and matching raised
foundations. The two street/airfield transfers include physical launch crests.
Grounded slopes change height and pitch, not horizontal forces. Aircraft, service
equipment and taller structures remain clear of the road and complete start area.

This is a fictional racing interpretation with **seven** terminal groups requested
by the owner. It is not an exact operating-airport map. Fictional liveries and
markings are original; airport buildings are visual references, not affiliations.

## Jumps and shortcuts

- Two automatic crests move to the public-street/airfield transfers. The arrivals
  approach rises to a 6.2 m lip and receives onto the 3 m horseshoe; the opposite
  connector rises from 3 to 4.2 m before receiving onto the runway. Each final
  incline is 8 m long, with ordinary structural edge plates and ribs. Initial
  launch remains `6.5 + 0.09 × forward speed` m/s with 36 m/s² gravity. Normal
  approaches jump without Hop or Thrust. Receiving pavement is physically
  continuous: these are crests, not disguised water gaps, and very slow cars can
  descend their real grades.
- One hidden `center-way` elevated cross-connection cuts the horseshoe. Its 16 m
  lane at z=108 crosses ordinary service equipment 1.8 m above the 3 m deck. Only a compiled
  forward traversal exempts that named obstacle from the usual protected-area
  collision rule; a real manual Hop with full vehicle clearance is required.
- The open northern apron allows ordinary inside cuts through the linked taxiway
  bends. Terminal buildings, parking structures, planted parcels and departure
  guardrails remain protected. There are no shortcut signs, activation markings,
  preview badges or automatic Hop commands.

The normal reference line is hazard-free. Computer drivers use the main route,
shared handling and legal abilities; they receive no special landing assistance.
The full drawing touchdown area remains clear on the western straight. All
interactive phases use one fixed, height-aware whole-course camera.

## Integration and compatibility

Solo/CPU, local Multiplayer, Time Trial, 1–6 laps, Custom Tours and newly created
Full Tours discover LAX through the normal registry. Existing saved schedules are
not rewritten. Current rules are 20 (including the independently requested
post-recovery ability refill); compiler remains 20. Existing course geometry and
track versions are unchanged. The v5 track version invalidates only incompatible
LAX plans/records/tours through the existing compatibility checks. Compiler and
global physics remain at 20; no shared handling or ability tuning was changed.

LAX is initially an additional local venue. The original Grand Canyon and the
four-round Frontier Cup/Frontier Champion remain playable. The planned ten-venue
retirement/rename is recorded separately in CIRCUIT_REPLACEMENT_PLAN.md and is not
silently applied while the new venue is being reviewed. Historical medals, challenge
stamps, paints and preferences are preserved.

## Artwork and performance

All airport geometry is original procedural source in `src/presentation/lax.ts`.
Terminal/aircraft placements and physical obstacles are authored together in
`src/core/tracks/lax.ts`. Appearance, materials and fixed-camera elevation live in
`src/presentation/themes.ts` (`laxAppearance` and the airport venue roles).

Eight static, vertex-coloured batches share the existing renderer and shadow
cache. There are no individual runway lights, reflection cameras, extra render
passes, moving physical aircraft or external model downloads. Native geometry is
bounded by the existing 120,000-triangle ceiling. Preserve the 90 Time Trial/150
four-car scene draw-call limits; test effects while active.

## Visual references

- [Official LAX terminal map](https://www.flylax.com/lax-terminal-maps)
- [Official LAX airfield reference](https://www.flylax.com/sites/lax/files/documents/FS%20-%20Airfield%20Feb_2021.pdf)
- [Official Theme Building reference](https://www.flylax.com/sites/lax/files/documents/FS%20-%20Theme%20Building.pdf)
- [Terminal 2 roadway information: Center Way shortcut](https://www.flylax.com/terminals/terminal2)
- [Terminal 6 roadway information: terminal cross-connection](https://www.flylax.com/terminals/terminal6)

Physical iPhone/iPad Safari drawing comfort, sound and sustained performance remain
pending real hardware verification. Automated phone tests supplement that gate.

The first-version results remain in `LAX_TEST_REPORT.md`; compact-layout/GitHub
verification is in `LAX_V2_TEST_REPORT.md`. The two-runway, apron and street changes
are recorded in `LAX_V3_TEST_REPORT.md`. The stronger apron boundaries and visibility
checks are recorded in `LAX_V4_TEST_REPORT.md`. Rectangular-layout measurements and
verification are in `LAX_V5_TEST_REPORT.md`.

## Binding rules (moved from AGENTS.md, 2026-12-10)

These rules were moved word for word from `AGENTS.md` (DOC-01) and remain binding for every agent.

## LAX first playable circuit

- The owner authorized LAX on 2026-11-07 using their horseshoe/runway sketch: seven original terminal groups, straight racing strips on either side, elevated terminal departures roads, two authored automatic service-road crests and the hidden Center Way manual-Hop connection. LAX uses existing dry-asphalt forces and ability tuning. Its low named service obstacle is jumpable only through a compiled forward lane; terminal parcels, parking, buildings and guardrails remain protected. No shortcut hints, per-prop lights or new render passes.
- (Superseded 2026-11-07 by the Grand Canyon retirement above.) Preserve saved schedules, physical IDs and historical medals. Do not redirect old race records.
- Airport support heights/widths, crests and obstacle placements are authoritative core data. Render the same surfaces and use section-aware drawing; off-road geometry must not float over a flat apron. Keep the 38 × 32 m touchdown area clear, 16 m roads, fixed phase-consistent framing and the existing 90/150 draw-call budgets. Original airport art shares eight static batches and the existing sky/material system. Physical Safari remains pending. No commit, push or deployment is authorized by the LAX implementation request.
- The owner subsequently authorized committing and pushing the verified LAX update and recovery refills on 2026-11-07. This supersedes the local-only publication restriction for this update. Keep the verified-main Pages deployment gate; exclude source packs, personal output folders and generated review media from the commit.
- LAX v2 follows the owner's annotated airport map: keep its 770.1 m course compact (about 180 × 168 m of driving envelope). The two long racing straights are sectors of the primary runways, which visibly extend beyond the raced portions. Public terminal streets form the raised 3 m horseshoe; the far-end tarmac stays concrete with an ordinary taxi guide. Both automatic crests sit at the street/airfield transfers and use continuous physical receiving pavement, with 6.2/4.2 m lips and unchanged 6.5 + 0.09 × forward-speed launch tuning. Keep seven close terminal groups, a clear full touchdown rectangle, and the unmarked Center Way Hop connection. LAX track 2 changes no global physics/compiler (20) or other course versions. Preserve the full original ten-course registry during review.
- LAX v3 supersedes the four-strip presentation with exactly two continuous 44 m-wide runways, keeping the existing 16 m reference racing corridor, start gate, 770.1 m centreline and automatic/Hop geometry unchanged. The apron circuit is painted on its existing grey concrete with white edges and selective kerbs; do not add a separate dark asphalt strip. Its two airliners and two equipment bays have dimension-matched protected footprints with at least 5 m runoff. All outer aircraft, hangars and vehicles stay clear of the consolidated runways. Public streets continue past the two racing turns as closed background roads: curved physical barriers retain approximately 5 m runoff and stop cars before support ends. Join their artwork around existing road geometry, without intersecting walls/overlapping tops; do not add these closed tails or runway scenery ends to the fixed camera fit. Preserve eight native batches, existing lighting/passes, physics/compiler 20 and all other venue versions. Keep this refinement local unless separately asked to publish it.
- LAX v4 strengthens the runway-to-runway apron route with two continuous red/white concrete barrier ribbons (1.35 m high, 0.8 m wide, at least 5.2 m beyond the 16 m road edge), 0.7 m flat white edge paint and full-length 0.95 m kerbs. Keep the tarmac grey. Visible barrier bodies and collision footprints share geometry, height and exact adjacent cross-sections; use small broad-phase parcels rather than a single giant polygon or per-object meshes. Protect runway mouths, the full start rectangle, nearby aircraft and the existing jumps/Hop lane. Include real barrier bases/tops in the single fixed overview fit so they remain visible in the safe course rectangle; drawing/racing projections must remain identical. Do not add a Hop envelope above wall tops or fit distant runway ends. No extra light, material, reflection camera or pass. Only LAX track version changes to 4; physics/compiler 20 and other venue versions remain unchanged. Keep local until publication is requested.
- LAX v5 supersedes the earlier square/770 m target at the owner's request: a 1,312.5 m rectangular course, approximately 242 m continuous runway straights, two deeper apron S-lobes with 20 m corner radii, and a longer terminal horseshoe with 16 m return radii. Keep 16 m road/gate width, both 44 m-wide runways (450 m long), grey apron, continuous 5.2 m-setback barriers, seven terminal groups and closed public-street continuations. Relocate buildings, full footprints, planting, parking, crests and the hidden Center Way Hop together; retain both automatic launches' local geometry/coefficients and manual Hop tuning. Portrait's fixed overview uses 68° elevation along the long axis; landscape remains at 60°. Fit real road/gate/flight/barrier bounds identically through all interactive phases, without fitting distant runway ends or adding live pan/zoom. Track version 5 invalidates old LAX plans/records/tours only; global physics/compiler remain 20 and other courses/versions remain unchanged. The owner explicitly authorized committing and pushing the complete verified LAX v3–v5 refinement; this supersedes the earlier local-only restriction. Retain verified-main Pages deployment gates and exclude source packs/personal output/artifacts.
- LAX v6: the full 44 m width of both visible runways has ordinary road grip (`TrackDefinition.pavedAreas`, polygons). Previously only the 16 m reference road gripped, so a car on visibly identical runway tarmac slowed as if in sand. Paved areas change grip only: support, barriers, progression, CPU lines and camera are unchanged. Apron concrete and other off-road ground stay loose.
- LAX layering (2026-11-08): keep visible layers at least ~10 cm apart where surfaces curve or climb, because non-planar quads triangulate differently (deck shoulders sit 12 cm below the asphalt). Never place flush slabs under the runways (apron/cargo slabs and joints stop at |x| = 74 m), and do not use material zOffset on LAX batches, which breaks runway markings at grazing angles. The scene upgrade (grass, runway touchdown/rubber/chevrons, lane dividers, stand lead-ins, rooftops, parked cars) is presentation only; see docs/LAX_VISUAL_UPGRADE.md.
