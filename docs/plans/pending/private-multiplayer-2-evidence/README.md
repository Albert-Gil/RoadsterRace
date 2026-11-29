# Evidence for the Private Multiplayer 2.0 plan

Scratch probes behind the numbers in `../private-multiplayer-2.md` §4 (2026-11-28, cloud sandbox: 2 vCPU, Node 22.23,
Chromium 153 with SwiftShader). Compare ratios, not absolute times, across machines. Phase 0 (backlog B01–B03) replaces
these with a maintained runner in `tools/duel-audit/`.

| Probe | Command (repository root) | Plan section |
| --- | --- | --- |
| Step time and frame bytes for 1–8 cars | `npx tsx docs/plans/pending/private-multiplayer-2-evidence/seat-scaling.ts coastal-launch,golden-gate,snowy-tahoe,lax 1800` | §4.1 |
| CPU profile, 6 cars on LAX | `node --cpu-prof --import tsx docs/plans/pending/private-multiplayer-2-evidence/profile-race.ts lax` | §4.2 |
| Draw calls and car meshes for 1–8 cars | start `pnpm dev`, then `node docs/plans/pending/private-multiplayer-2-evidence/car-draw-calls.mjs` (set `executablePath` in the file or remove it) | §4.3 |

`seat-scaling.ts` bypasses the four-car limit of `LocalRace` by calling `stepRacers` directly and places cars on a
two-row grid, four abreast, all on the practice line (collision-heavy). `car-draw-calls.mjs` sets eight paints before
adding cars, because the renderer currently crashes on a fifth car without one (plan §1).
