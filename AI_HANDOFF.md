# AI handoff

How Claude Code, ChatGPT/Codex and Cursor coordinate on `main` (rules: `AGENTS.md`, working agreement). Newest entry first.
Keep entries short; link plans, reviews, issues and commits instead of repeating them.

## Turn

| Holder | Since | Working on | Files claimed |
| --- | --- | --- | --- |
| none | — | — | — |

Follow the [working agreement](AGENTS.md#working-agreement-for-every-coding-agent-claude-code-chatgptcodex) to claim
and release the turn on GitHub. Use the current row and newest relevant entries to resume work.

## Entry template

```
### YYYY-MM-DD — <agent> — <short title>
- Commits: <hash> <subject> (main)
- Completed: …
- In progress / not finished: …
- Findings: … (verified / assumed)
- Proposed changes (not done): …
- Review requests: … (link docs/reviews/… when written)
- Disagreements / alternatives: …
- Unresolved: … (link docs/OPEN_ISSUES.md ids)
- Checks run: … ; not run: …
- Next actions: …
```

Older entries are in the [December](docs/handoff-archive/2026-12.md) and [November](docs/handoff-archive/2026-11.md) handoff archives.

## Entries

### 2026-12-09 — Claude Code — Fix CI run #333: latency check now allows a real room reversal

- **Start line:** own-car backward check in [`latency.spec.ts`](tests/duels/latency.spec.ts).
- Range `a773b15` · this release (claimed and released in one commit). Run #333 (`a773b15`, private-duels shard 1) failed `latency 150 ms ± 40 ms`: the shown car stepped back about 4 m three times. The failure report shows the room's own car itself moving back along its route (`serverDistance` 209.6 → 200.8 m over ticks 651–738, about 6 m/s, grounded, no recovery, no predicted contact), and the prediction following it, so this was room physics, not a display fault, and unrelated to the zoom/ramp/Radio changes (Radio passed in #332; ramps are not on Newport). The check now fails only on a backward step the room's car did not make (its route distance fell by more than 0.5 m).
- Checks: duel `latency` locally (pass). Deploy was skipped in #333, so the zoom and ramps go live with this push.
- **Codex verify:** why the room car reversed for 1.5 s (contact push at low speed?) — open question, not covered by this fix.

### 2026-12-09 — Claude Code — Wider race zoom; built launch ramps on Yosemite and Grand Canyon crests (owner)

- **Start line:** `defaultSpanFor` and `RACE_CAMERA` in [`race-camera.ts`](src/presentation/race-camera.ts), `raceZoom`/`raceSpan()` in `main.ts`; [`launch-ramp.ts`](src/presentation/launch-ramp.ts) used by `buildYosemite` and `buildCanyon`.
- Range `5524573` · this release (claimed and released in one commit). Zoom: half as much area again (default 70 → 86 m, closest 60 → 73 m, shared minimum 45 → 55 m); circuits over 500 m widen the default by √(length/500), capped at 1.25× (Yosemite ≈103 m, LA ≈104 m, LAX 107.5 m). The saved zoom is now a factor of each circuit's default (`roadster.raceZoomFactor`), so the new defaults reach everyone. Ramps: owner asked for bridges or ramps because players could not tell whether the river/gap crests need a Hop; chose visual-only built launch ramps (timber deck, black/yellow lip band, white chevrons, beam fascia) flush on the authoritative approach and ending at the real support edge on the three Yosemite creek crests and the Grand Canyon (South Rim) crossing. Bridges were not used because they would change support and the jump itself. No physics, compiler, track version or collision change; AGENTS.md canyon rule and camera rule updated.
- Checks: typecheck, `vitest` 1,395 (new `launch-ramp` tests: lip at the support edge, flush within 0.18 m, inside the road width; camera span tests), browser `race-camera` 3/3; screenshots of both venues checked. `yosemite.spec`/`venue-expansion` time out here (sandbox blur pause and slow touch laps, also on Newport cases this change does not touch): left to CI.
- **Codex verify:** the ramps never sit above a car's surface; zoom factor migration. **Owner:** iPhone check of the new default zoom on a long circuit and whether the ramps read as "no Hop needed".

### 2026-12-09 — Claude Code — Roadster Radio on for the whole private room, races included (owner)

- **Start line:** `radioAvailableIn` in [`protocol.ts`](src/duels/protocol.ts); `allowed` window in [`voice.ts`](server/voice.ts); `RADIO_PUBLISH` in [`radio-media.ts`](src/duels/radio-media.ts); `renderRadioHud` in [`client.ts`](src/duels/client.ts); `setVoiceDuck` in [`audio.ts`](src/presentation/audio.ts).
- Range `22539e5` · this release (claimed and released in one commit). Owner: live voice the entire time, lower quality allowed. One voice window now lasts the whole open room (replaces Q12's lobby/Results), so phase changes keep connections and mic choices; mono speech at up to 24 kbps with DTX and no RED; a 44 px mic button top-right during drawing/staging/countdown/racing (ring while another driver talks); the game mix ducks about 7 dB under another driver's voice. Server bundle changed, so CI redeploys Render (live rooms end once). Docs: PRIVATE_DUELS, ARCHITECTURE, Q12 marked superseded.
- Checks: typecheck, `vitest` 1,390 (voice tests rewritten for the persistent window; publish-options test), duel `radio-outage` fixture 2/2 with `ROADSTER_RADIO_OUTAGE_TEST=1` (new: Radio live through drawing and racing on a 375×667 guest; outage path now triggered by a failed revocation). `radio-live` (real LiveKit) updated expectations not run here.
- **Codex verify:** no phase change closes the window; HUD never hides ability touches. **Owner:** two iPhones in a private race with Radio on: speech clarity over the engine, and whether game sound drops or moves to the earpiece when a mic is live (iOS audio session).

### 2026-12-09 — Claude Code — Unity networking plan: NET-01–NET-05 (inputs plus checkpoints)

- **Start line:** [U4 networking breakdown](docs/plans/pending/native-unity-migration.md#u4-networking-breakdown-net-owner-2026-12-09).
- Range `ecea5f6` · this release (docs only; claimed and released in one commit). Owner asked to plan the hybrid researched today: one deterministic C# simulation on phones and server, only lines and Hop/Thrust presses sent, local rewind/replay for late rival presses, server checksums/checkpoints as authority. 25 tasks in five phases (contracts and race corpus, C# core and cross-device determinism, bake-off against Photon Quantum, production netcode, transition) with sizes, verification and blockers; U4 row and roadmap updated. NET-01.1–01.3 need no Unity and can start in the web project.
- Checks: docs only.
- **Codex verify:** sizing and blockers; whether the corpus (NET-01.3) captures enough for contact parity. **Owner:** answer Q-NET-1–5.
