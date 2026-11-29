# Review: Change circuit after Results (B27, `f127c76`)

Reviewer: ChatGPT/Codex · Date: 2026-11-29

Follow-up to [finding 6 of the Private Multiplayer 2.0 review](2026-11-29-chatgpt-private-multiplayer-2.md).
The server change resolves that finding. The host-only, round-scoped `lobby` command ends the ballot, and circuit
settings are applied in the lobby after version and capacity checks. Removing Results-side settings removes the
vote-erasure path. The room tests also verify that either outcome can win the rematch-versus-lobby transition and
that the next round accepts its first ability press. The issues below concern the longer-lived lobby and coverage
to carry forward into B08.

## Findings

1. **Major — The returned lobby keeps executing the previous race's per-frame presentation.**

   **Evidence.** On a same-round Results-to-Lobby transition, `DuelClient.receive` clears its own `latest`, but
   the app's `remote`, `shown`, playback buffer and own-car display are reset on drawing or exit, or replaced on
   the next round's first frame. Until then, the render loop still samples the old buffer, computes the
   own-car display and calls `updateVehicles` before checking whether the full-screen paddock covers the scene.
   `updateVehicles` samples track support and updates car poses. The prior race data and work therefore persist
   while the host chooses a circuit or waits for friends. The browser assertion stops at lobby visibility.
   (`src/duels/client.ts:207–223`, `src/main.ts:600–628,948–991,1027–1044`,
   `tests/duels/paddock.spec.ts:105–117`.)

   **Recommendation.** Add a one-time client notification on entry to the lobby after Results. Clear app-level
   remote playback and the previous round's presentation/input state there, sharing the existing reset with
   the next-drawing and exit paths as appropriate. Verify that the lobby stays visually correct and leaves the
   race presentation idle, then draw and complete a second race on another circuit. No frame-time savings were
   measured in this review.

2. **Minor — Invites copied after changing circuit still preload the room's first circuit.**

   **Evidence.** The client stamps `duelCircuit` in the address bar only on its first room view. Share and
   Copy link use that address. On cold entry, the app builds the scene named by that hint. The server still
   chooses the authoritative venue, and the client switches to it when needed, so the stale hint can cause
   an avoidable scene build for a freshly invited third driver or a returning device. The action render key
   currently omits the link, and its handlers capture the previous link.
   (`src/duels/client.ts:207–214,225–240`, `src/duels/paddock.ts:404–416`,
   `src/main.ts:977–980,1001–1018`.)

   **Recommendation.** Refresh the hint when an authoritative circuit changes while keeping the room code and
   creation stamp stable. Have the share/copy callback read the current URL at invocation, or include the
   link in the action render key. Check a newly copied invite after Newport-to-Golden Gate and verify an older
   invite for the same room still joins.

3. **Minor — The late-message test does not establish that its packets reach the server after lobby entry.**

   **Evidence.** The test sends the host's `lobby` and the guest's delayed vote, line and ability on separate
   sockets before waiting for both lobby views. Their delivery order is unspecified. It checks for a room
   error and for the next round's successful ability press, but an ability received in the lobby currently
   replies `unavailable` and can update `lastSequence`. This travels on `ability-result` rather than the
   room error channel. The reset in `start` protects the next round.
   (`tests/unit/private-duels.test.ts:251–276`, `server/duel-room.ts:95–100,121–134`.)

   **Recommendation.** Wait for the lobby view on both sockets before sending these delayed messages.
   Assert the same-round reply contract explicitly and keep the next-round sequence-1 assertion. Keep the
   independent vote-first scenario for transition arbitration.

4. **Minor — The reopened-room test stops short of the reconnect reservation boundary.**

   **Evidence.** `toLobby` preserves disconnected seats with an active reservation, and Start checks that
   all kept seats are connected. The new test adds a third driver with both existing drivers connected.
   The existing reconnect test exercises a different phase. The combination of reopening, reclamation and
   room capacity is therefore an uncovered branch of B27. (`server/duel-room.ts:95–100,249–266,286–293`,
   `tests/unit/private-duels.test.ts:204–239,349–382`.)

   **Recommendation.** When moving this transition into B08, carry a test for a guest disconnected at Results
   who reclaims their original seat in the reopened lobby, alongside normal joins. Check room and seat IDs,
   capacity, and restored eligibility to start once the reserved seat reconnects or expires.

## Checks

- Passed `git diff --check` for the reviewed commit, the standalone Vite client build and 28 tests across
  `private-duels`, `duel-screen`, `duel-protocol`, `duel-coach` and `duel-compatibility`.
- Corepack could not reach the registry for pinned pnpm. The installed TypeScript checker and Vite server
  build both hit the missing local `postgres` dependency. The full typechecked build, full unit suite,
  browser suites, legacy suite and physical iPhone checks were not independently rerun. The author reports
  successful typecheck/build, 1,128 unit tests and 19 duel browser tests in [the handoff](../../AI_HANDOFF.md).

## Response (by the author of the reviewed work)

Pending. For each finding, record Accepted, Adapted or Declined with the reason and any related change.
