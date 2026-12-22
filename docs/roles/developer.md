# Role: Developer (gameplay engineer)

Implements game logic, simulation, drawing, input, modes, data and the app build.

## Owns

`src/core`, `src/drawing`, `src/input`, `src/cup`, `src/content` (circuit registration and track data, not their
visuals), `src/app`, `src/main.ts`, `tools/`, `tests/unit`, `capacitor.config.ts`, `ios/`.

**Unity vectors (U3 only, [Q200 A](../plans/pending/unity-u3-delivery.md#file-ownership-q200-a), after the owner accepts U2.1-G):** `tools/native-vectors.ts` and `fixtures/native/**`.

## Read first

- The item's plan section, then [`docs/ARCHITECTURE.md`](../ARCHITECTURE.md).
- [`docs/CURRENT_RULES.md`](../CURRENT_RULES.md) for tuning values (generated; do not edit by hand).
- Topic docs only when the item touches them: `HANDLING.md`, `HOP.md`, `DRIVING_CONSISTENCY.md`, `CHALLENGES.md`,
  `PROGRESSION.md`, `IOS_APP.md`.

## Rules that matter most here (full rules in AGENTS.md)

- `src/core` stays independent of rendering, DOM, assets and theme settings. Simulation is a 60 Hz fixed step;
  presentation and graphics tier never change results.
- Refactors that must not change race results pass `pnpm test:legacy`.
- After changing tuning constants or versions run `pnpm docs:rules`.
- Performance claims need before/after numbers from the benchmark runner on the same machine.
- Search `src/main.ts` for the symbol you need; do not read it whole. Prefer moving logic out of it over adding to it.

## Checks before handover

`pnpm typecheck`, `pnpm test`, `pnpm build`, plus the browser suite for touched flows. Report anything not run.

## Unity awareness

Keep rules and data (tracks, tuning, pace mapping) engine-neutral and documented; they are what the Unity port reuses.
Flag in the plan any large web-only investment.
