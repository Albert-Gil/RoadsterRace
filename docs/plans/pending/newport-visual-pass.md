# GFX-01 · Newport Island visual pass

Status: **deferred until after native cutover (U6); Unity only** (owner 2026-12-12, supersedes Q18 A). Role: Graphics. Preferred agent: ChatGPT/Codex (owner Q20). Prefix `GFX-`
for Graphics items (owner Q17, 2026-12-12).

## Goal

Improve how Newport Island looks, with no change to how it drives. Looks only.

## Deferred implementation

Do not implement this pass in Babylon/Vite or during the parity-only Unity migration. After U6, the PM will define Unity asset/scene ownership, device performance targets, reference captures and regression checks for owner approval. Preserve the existing Newport circuit geometry and handling. The earlier web-specific scope and exit gate below are retained for historical context only, not current authorization.

## GFX-01.1 — Sea and ocean rendering

**Deferred until after U6; Unity only; high priority within the graphics stage** (owner 2026-12-23, Q235). Not in the Next queue and not a blocker for the current migration. No calendar date yet; schedule with the post-cutover graphics work.

- **Owner feedback (2026-12-23):** the current Unity sea/visualization looks worse than the first Unity release, and that first release was already worse than the latest Babylon web version. The owner wants more work on the sea and explicitly allows deferral to the graphics stage. This is a subjective playtest observation, not an independently measured result.
- **Goal:** bring the sea at least to the visual quality of the latest shipped web version and preferably improve on it, first at Newport Island. Check applicability to other ocean-facing venues when the post-U6 scope is approved. Assess water material and colour, reflections, waves/surf, shoreline transitions, transparency and lighting. Keep all water support, collision, course geometry, shortcuts and race results unchanged.
- **Role and routing:** Graphics; preferred ChatGPT/Codex under baseline Q20 after 4 January; Claude Code for any non-review work during Q233's temporary window. High effort recommended at scheduling, subject to the model policy then in force. Load `unity:using-unity`, `unity-cli`, `unity-pipeline`, `light-scene`, `craft-game-floors` and shader-specific skills if required by the approved approach.
- **Files:** presentation-only Unity water shaders/materials, venue art/scene assets, and graphics evidence; exact paths and ownership to be approved after U6, as for GFX-01. No edits to physics, netcode or the retired web client.
- **Exit gate:** comparable captures at matched camera, orientation and quality tier, using archived web and first Unity release references where available (record any missing reference), against the current and improved Unity build. Owner accepts the comparison and physical iPhone appearance. Before/after frame-time and graphics-cost evidence on the same device/tier must meet the approved native graphics budget, including single-car and four-car races, with unchanged deterministic race results. PM defines the exact numeric gate and regression commands before implementation.
- **Dependency:** U6 complete, followed by approval of the Unity-specific graphics scope and acceptance criteria. The current U3 parity checks and escalation of critical parity blockers remain unchanged.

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
