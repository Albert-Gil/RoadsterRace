# Game-mode consolidation and player-facing improvements

Status: future UX plan requested by the owner on 2026-12-01. The P2 menu tasks below reflect the owner's requested behavior. Other draft items and implementation order still follow the Next queue.

## Scope

| Candidate | Current / proposed |
| --- | --- |
| Shared race setup | Reuse circuit, driver and format UI where appropriate; show the format before circuit choices. Online Grand Prix retains its existing rules and host-only setup. Single Race random selection uses the mode’s available circuits and avoids the currently selected circuit when possible. |
| Player identity and lobby | B32: car previews in chosen paint, compact room code/Join visibility; use existing private-multiplayer plan as canonical acceptance. |
| Results and transitions | Private Race Restart/Back to lobby and GP Next race implemented. UX-07 covers the reuse proposal. |
| Championship engine | Series v2 already shared by local and online tournaments (B21/B22); preserve distinct scoring, save migration and tie rules. |
| Radio and audio | Lobby/Results auto-join with first-entry mute and per-seat mic restoration implemented; evaluate music attenuation and accessible mic state, never introduce voice during drawing/staging/countdown/racing. Preserve moderation, permissions and public activation gates. |
| Dynamic camera | Separate [camera plan](race-camera-zoom.md); preserve drawing framing and input ownership. |
| ORG | UX-09 covers repository and scope discovery. |
| Valor | UX-10 covers repository and scope discovery. |

### Menu navigation and phone readability

| ID | Task | Scope | Acceptance |
| --- | --- | --- | --- |
| UX-01 | Consistent Home control | Use a recognizable house icon with the accessible label **Home** in a consistent, safe-area-aware position across menus, starting with Private Race entry, lobby and Results. Include menus reached from a race. | The same control returns to the game's Home screen from each menu. Use the current room-leave behavior. Keep **Back to lobby** as a separate action and keep the Home control out of the active race HUD. Verify touch and keyboard navigation in both phone orientations. |
| UX-02 | Home hero text contrast | Give text over the first screen's photo a localized scrim, gradient or backplate that follows the text as the layout changes. | Every title and caption over the photo stays readable in portrait and landscape, including on the brightest part of the crop. Check both orientations on a small iPhone and after rotating with Home open. |

### Private lobby racer identity

**UX-03 — Edit racer identity after joining.** Implemented for hosts and guests. Players enter the private room first, then choose or change their racer name and car color in the lobby while they can use Radio. Apply to hosts and guests. Keep the controls accessible throughout the lobby and show updates on all players' cards, including B32's car preview in the selected paint. The room-entry flow should not require choosing these details before joining.

#### UX-03.1 — Autosave Private Lobby identity

**P2 · Planned.** Apply a valid paint selection immediately. Validate and commit the name as the player types, keeping a short debounce for network updates so rapid typing sends the final edit. Flush the latest valid name when the field loses focus or the host starts the race. Remove the Save button and show the server-confirmed name and paint on the existing lobby card.

Acceptance covers both host and guest, two-device name and paint synchronization, rapid edits, empty or invalid names, and reconnect with the last accepted identity. Keep the input focused while room updates arrive. The lobby uses the existing server-authoritative profile and [painted car card](private-multiplayer-2.md#b324--enlarge-the-car-image-on-lobby-cards). Verify with B32.3.

### Related P2 design tasks

| ID | Task | Dependency | Acceptance |
| --- | --- | --- | --- |
| UX-04 | Single Race / Tournament chooser | Format comes before circuit. Solo Tournament uses its schedule and Private Race uses the existing Grand Prix rules with host-only setup. | Put format first, make the circuit choice appropriate to that format and reuse the existing results and series rules. |
| UX-05 | Random circuit for Single Race | Use every circuit available in the mode and avoid an immediate repeat when there is another eligible circuit. | Draw from circuits the current mode and server support. Show the selected circuit before the race begins. |
| UX-06 | Lobby music with Radio | Closed by the owner. Existing music attenuation is sufficient. | Complete. |

#### UX-04.1 — Use custom schedules in Private Grand Prix

**P2 · Planned.** Remove the Pacific Cup, Frontier Cup and Fleet Cup shortcuts from the Private Room Grand Prix setup screen. Leave the existing host-controlled custom editor as the setup path. The host selects the circuits and their order within the existing two-to-six-round schedule rules. Guests see the schedule.

Acceptance is that the host can add, remove, and select rounds without a preset picker, affected guests see the same ordered circuit list, and a two-device custom Grand Prix reaches Results. Keep presets in Solo Tournament and their associated progression.

## Approach and acceptance

- **UX-07 — Assess reusable Results UI.** Compare Solo and local flows with Private Race and Grand Prix; keep networking logic in its current mode.
- **UX-08 — Inventory mode parity.** Compare Solo, local Multiplayer, Time Trial, Challenges, Private Race, Grand Prix and Weekend Cup. Mark shared, mode-specific, implemented and excluded features.
- **UX-09 — Identify ORG scope.** Confirm the repository, feature set and owner intent before planning migration.
- **UX-10 — Identify Valor scope.** Confirm the repository, feature set and owner intent before planning migration.

Preserve existing state machines and cross-project boundaries. Preserve progression isolation, authoritative server rules, touch ownership and legacy race results. Verify each affected mode, physical iPhone/iPad, and relevant unit/browser/legacy suites. Keep portable UI/behavior requirements for [native migration](native-unity-migration.md).

## Retained future gameplay ideas (not approved)

Shareable versioned ghost challenges and replay export/import; Double Hop and further authored shortcuts; nighttime Launchsite; multiple competitive routes; slipstreaming/tactical overtaking; circuit creator with shareable layouts; original racing liveries; Alpine Relay, Neon Harbour and Beverly Hills venue concepts. Review existing Collection/curated challenges before proposing duplicate mastery or challenge features. Independent Music/Effects controls should be checked against current settings before new work. Preserve protected terrain, progression, versioning, rights and performance gates.

The two-browser lobby check passed in 375 × 667 portrait and 667 × 375 landscape. It covered the first-screen room code and Join controls, Home via keyboard, post-join name and paint updates, the rendered preview, and host-only random circuit selection. A separate two-device Grand Prix completed both races. Physical iPhone verification remains B32.3.
