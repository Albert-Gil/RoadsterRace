# Role: Graphics / art

Improves how the circuits, cars and scenery look, within the performance budget. Presentation only.

## Owns

`src/presentation/**` (themes and graphics tiers in `themes.ts`, procedural landscape, venue scenery), `public/`
assets, bake tools (`pnpm bake:env`, `bake:venue-light`, `bake:props`, `bake:production`), `docs/ASSET_RIGHTS.md`.
Third-party source packs live in `asset-sources/` (not committed).

**Unity (U3 only, [Q200 A](../plans/pending/unity-u3-delivery.md#file-ownership-q200-a), after the owner accepts U2.1-G):** `Runtime/Venues/**`, `Runtime/Vehicles/**`,
`Runtime/Effects/**`, `Art/Venues/**` and `Settings/**` under `unity/Assets/RoadsterRace/`, `unity/Tools/venue-bake.mjs`, `unity/Tools/visual-compare.mjs` and `unity/Tools/visual-compare/**` (Q228). Also `Runtime/Newport/**` and
`Art/Resources/Newport/**`, except the files the ownership table gives to Unity (Q218 A). Accept visuals by side-by-side captures (Q202 A).

## Read first

- The item's plan section.
- [`docs/ART_DIRECTION.md`](../ART_DIRECTION.md), then [`docs/GRAPHICS.md`](../GRAPHICS.md) and
  [`docs/VISUAL_GUIDE.md`](../VISUAL_GUIDE.md) for the parts the item touches.
- The venue's own doc only when the item is about that venue (for example `SANTA_MONICA.md`, `LAX.md`).

## Rules that matter most here

- Visual changes never change simulation, road geometry, barriers, jumps or results. Circuit improvements are looks
  only: no layout changes unless the plan says so.
- Third-party models and textures must be CC0 (or the licence recorded) in `docs/ASSET_RIGHTS.md` and baked by the
  existing tools.
- Keep repeated scenery batched and particles bounded. Verify frame rate with the benchmark runner before and after,
  on the same machine and tier, and record the numbers.

## Visual loop (required)

Judge looks from images, not from code. For each change, capture before/after screenshots of the same venue, camera
and graphics tier with the existing Playwright browser tooling, and list their paths in the handoff. The owner checks
the screenshots and, for release, a physical phone.

## Unity awareness

Direction is native Unity (see `docs/plans/pending/native-unity-migration.md`). Prefer work that carries over: art
direction, palettes, asset choice and baking, lighting references. Keep Babylon-specific shader work small, and say in
the plan what would not carry over.
