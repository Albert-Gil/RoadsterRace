# GFX-01 · Newport Island visual pass

Status: **deferred until after native cutover (U6); Unity only** (owner 2026-12-12, supersedes Q18 A). Role: Graphics. Preferred agent: ChatGPT/Codex (owner Q20). Prefix `GFX-`
for Graphics items (owner Q17, 2026-12-12).

## Goal

Improve how Newport Island looks, with no change to how it drives. Looks only.

## Deferred implementation

Do not implement this pass in Babylon/Vite or during the parity-only Unity migration. After U6, the PM will define Unity asset/scene ownership, device performance targets, reference captures and regression checks for owner approval. Preserve the existing Newport circuit geometry and handling. The earlier web-specific scope and exit gate below are retained for historical context only, not current authorization.

## Historical web scope

- May touch: `src/presentation/**`, the Newport entries in `src/presentation/themes.ts`, `public/` assets, bake tools,
  `docs/ASSET_RIGHTS.md`, `docs/ART_DIRECTION.md`, `docs/VISUAL_GUIDE.md`.
- Must not change: track version (v8), road, footprints, support, collisions, setbacks, gate, camera fit, rules or
  compiler. All AGENTS.md scenery rules for Newport (palm garden parcel, harbour in the water, 24 m loose-scatter
  setback, batching) still apply.

## Historical web exit gate

- Before/after screenshots of the same views at desktop, 844 × 390 and 390 × 844, recorded in `docs/benchmarks/`.
- Draw calls with shadows, thrust and sand/impact effects active stay within 90 (one-car Time Trial) and 150
  (four-car Solo Race), same tier on both runs.
- `pnpm test:legacy` matches HEAD; `pnpm typecheck`, `pnpm test`, `pnpm build`; the presentation browser specs.
- Original Unity reuse proposal (superseded Q18 A): record the colour, lighting and composition choices in `docs/ART_DIRECTION.md` so the U3
  native scene can reuse them; Babylon code itself is discarded at cutover.
- Physical iPhone check added to the iPhone batch as pending.
