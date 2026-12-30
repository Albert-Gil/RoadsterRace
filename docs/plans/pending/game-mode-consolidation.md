# Game-mode consolidation and player-facing improvements

Status: UX-01–UX-06 record the P2 menu work. **Very long term:** UX-07–UX-12 and GAME-01–GAME-05 are deferred by the owner as of 2026-12-03.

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

**P2 · Implemented.** Swatch changes send immediately. Valid names save after 300 ms of typing inactivity and flush on blur, Enter or host start. Empty edits restore the latest valid name on blur. The lobby card shows the server-confirmed identity.

Acceptance covers both host and guest, two-device name and paint synchronization, rapid edits, empty or invalid names, and reconnect with the last accepted identity. Keep the input focused while room updates arrive. The lobby uses the existing server-authoritative profile and [painted car card](private-multiplayer-2.md#b324--enlarge-the-car-image-on-lobby-cards). Verify with B32.3.

### Related P2 design tasks

| ID | Task | Dependency | Acceptance |
| --- | --- | --- | --- |
| UX-04 | Single Race / Tournament chooser | Format comes before circuit. Solo Tournament uses its schedule and Private Race uses the existing Grand Prix rules with host-only setup. | Put format first, make the circuit choice appropriate to that format and reuse the existing results and series rules. |
| UX-05 | Random circuit for Single Race | Use every circuit available in the mode and avoid an immediate repeat when there is another eligible circuit. | Draw from circuits the current mode and server support. Show the selected circuit before the race begins. |
| UX-06 | Lobby music with Radio | Closed by the owner. Existing music attenuation is sufficient. | Complete. |

#### UX-04.1 — Use custom schedules in Private Grand Prix

**P2 · Implemented.** Private Grand Prix opens directly to the host-controlled two-to-six-round schedule editor. Guests see the saved order. Solo Tournament retains its presets.

Acceptance is that the host can add, remove, and select rounds without a preset picker, affected guests see the same ordered circuit list, and a two-device custom Grand Prix reaches Results. Keep presets in Solo Tournament and their associated progression.

## Mode consolidation and migration discovery

**Very long term · UX-07–UX-10.** UX-07 covers reusable Results, UX-08 covers mode parity, UX-09 covers ORG and UX-10 covers Valor. Each keeps its original scope and has a discovery step before its pilot.

| Task | Dependency | Deliverable and acceptance |
| --- | --- | --- |
| **UX-07.1 · Compare Results screens** | Existing local and online results | Record the score, rank, next action, focus order and mobile layout by mode. Link B36 for the private GP recap and propose the smallest shared standings/results component. |
| **UX-07.2 · Pilot shared Results presentation** | UX-07.1 and shared scope approval | Replace one common display component in two modes. Keep scoring, rematch, polling and routing in their existing owners. Verify ties, DNF, next race, return Home and keyboard/touch navigation. |
| **UX-08.1 · Build a mode-parity matrix** | First for any cross-mode adoption | Compare Solo, local Multiplayer, Time Trial, Challenges, Private Race, Grand Prix and Speed Cup across entry, setup, drawing, race, results, progression and rejoin. Record what should transfer and what is mode-specific. Export the result to Unity U0. **Absorbed by U0.8 (2026-12-13):** see the [cross-mode grid](../../unity/PARITY_MATRIX.md#9-cross-mode-grid-absorbs-ux-081) in the Unity parity matrix (draft; owner decisions pending). |
| **UX-08.2 · Pick and verify the next shared UX slice** | UX-08.1 | Select one owner-approved feature to share outside the private lobby. Capture baseline flows, implement the smallest reusable piece and verify both affected modes plus legacy race results. |
| **UX-09.1 · Establish ORG scope** | Owner identifies destination and feature scope | Verify the repo and maintainer, then produce a source/destination mapping for the requested multiplayer behavior. Record reuse boundaries, incompatible assumptions and a single pilot feature. |
| **UX-09.2 · Validate an ORG pilot** | UX-09.1 and separate implementation approval | Exercise the agreed feature in an isolated prototype with client/server contract and asset checks. Record migration and rollback conditions. |
| **UX-10.1 · Establish Valor scope** | Owner identifies repo and intended relationship | Verify whether Valor is a destination, source or separate product and map overlapping work with ORG. Decide whether a pilot is justified. |
| **UX-10.2 · Validate a Valor pilot** | UX-10.1 and separate implementation approval | Verify one portable behavior with controlled fixtures. Document the owning repo, any remaining dependencies, and rollback. |

Use the same review points for web and native. Preserve progression isolation, room authority, touch ownership, accessibility and legacy results. Track the owner's ORG and Valor decisions here before editing either repo.

## Future gameplay and content exploration

**Very long term · GAME-01–GAME-05 and UX-11–UX-12.** These discovery tasks each end with a decision and evidence. Subsequent rows are conditional on approval of their scope.

| Task | Dependency | Deliverable and exit check |
| --- | --- | --- |
| **GAME-01 · Shareable ghost challenges and replay export** | Existing personal lap ghost and Speed Cup replay | Inventory the common replay format and choose whether a minimal local export/import or invite workflow is the first slice. Prototype one same-version round trip with validity and size limits. Show clear handling for invalid or obsolete files and keep replayed runs out of live progression. Coordinate public publishing and verification with COM-03. |
| **GAME-02 · Double Hop and authored shortcuts** | Existing Hop and shortcut rules | Compare Double Hop against one additional authored single-Hop shortcut on a controlled circuit. Establish cooldown, input and progression consequences in one offline prototype. Verify existing runs, no unintended bypass of gates, and a versioning plan before proposing a rules change. |
| **GAME-03 · Multiple routes and tactical overtaking** | Current route, contact and grid behavior | Use one existing circuit to compare two competitive paths, then test slipstream separately in a prototype. Measure time trade-offs, contact and exploitability, and decide whether authored route choice alone meets the goal before adding a drafting mechanic. |
| **GAME-04 · New venue and circuit variant shortlist** | Existing venue rules, camera safe area and asset budget | Write short concept briefs for nighttime Launchsite, Alpine Relay, Neon Harbour and Beverly Hills. Choose one candidate for blockout and verify course legibility, route compiler/clearance, shortcuts and target phone rendering. Pursue Fleet landing changes as a separate revision only if a repeatable handling problem and intended behavior are approved. |
| **GAME-05 · Circuit creator feasibility** | Track format and native data pipeline | Define a restricted offline layout schema. Build one shareable sample and apply it through validation, size/count caps, start/finish and route checks. Record determinism, compatibility, publishing moderation and rollback before proposing public sharing. |
| **UX-11 · Check independent Music and Effects controls** | Existing Settings and Radio behavior | Audit saved gain controls in local and private modes. If the controls are missing, propose one Music switch and one Effects switch. Verify persistence across relaunch, expected mixes in Home and race, and existing voice attenuation/cutoff behavior. |
| **UX-12 · Audit mastery and challenge coverage** | Collection and curated challenges inventory | Map existing unlocks and attempts by source. Identify a specific progression gap with a baseline example before proposing a new challenge or mastery system. |

Original liveries, additional models and cosmetic-only customization are covered by the [vehicle variety plan](vehicle-variety.md). The [dynamic camera](race-camera-zoom.md) and [native migration](native-unity-migration.md) retain their own acceptance gates.

The two-browser lobby check passed in 375 × 667 portrait and 667 × 375 landscape. It covered the first-screen room code and Join controls, Home via keyboard, post-join name and paint updates, the rendered preview, and host-only random circuit selection. A separate two-device Grand Prix completed both races. Physical iPhone verification remains B32.3.


#### UX-13 — Consistent Home navigation across menus

**Status:** Released in `1cc3a98`. Home uses the Private Race house icon and the top-right menu header on local setup, handoff, ready, pause, results, settings, tutorial, collection and challenges, and in Private Race and Speed Cup. The active drawing rail stays in place. Championship exit confirmations and player-by-player results votes keep their existing safeguards. Speed Cup pause and results offer Home and Back to the cup. [Portrait and landscape browser verification](https://github.com/Albert-Gil/RoadsterRace/actions/runs/47225568080/job/144685499575) passed. The physical iPhone check is pending.

#### UX-14 — Screen redesigns (owner 2026-12-12)

**Status: the layouts UX-14.1 to 14.3 are approved (Q245 to Q248, Q251, 2026-12-24) and built for Solo Race (U3.2.5 and U3.2.6, 2026-12-26); UX-14.4 stays deferred until after U6 (Q243, 2026-12-23).** The owner chose to redesign Home, race setup and results in Unity during U3 instead of copying the web. Unity only; no web redesign. Role: UX/UI. Preferred agent: ChatGPT/Codex (owner Q20). Q19 still preserves all four screen tasks, one per turn, in this order; the owner may reorder or drop any before it starts. For U3 the three layouts are written in one turn, because they share one style, and approved one by one; the screens are built in [U3.2.5 and U3.2.6](unity-u3-delivery.md#u32--complete-solo-race-on-newport-island).

| ID | Screen | Status |
| --- | --- | --- |
| UX-14.1 | Home (key art, mode buttons, Settings gear) | **layout approved 2026-12-24 (Q245)**, [spec](#ux-141-home-approved-layout); built in U3.2.5 |
| UX-14.2 | Race setup (numbered sections, circuit cards) | **layout approved 2026-12-24 (Q247), with the garage of UX-14.6 as its driver page (Q251)**, [spec](#ux-142-race-setup-approved-layout); Solo built in U3.2.5, the other modes in U3.3.4 (2026-12-30), circuits in U3.4.4 |
| UX-14.3 | Results (single race and tournament) | **layout approved 2026-12-24 (Q248)**, [spec](#ux-143-results-approved-layout); built in U3.2.6 and, for tournaments, Time Trial and votes, U3.3.4 (2026-12-30) |
| UX-14.4 | Online lobbies (Private Race and Speed Cup) | deferred until after U6, Unity only |
| UX-14.5 | [The whole app: menu structure, style and every screen](#ux-145-redesign-of-the-whole-app-q249) | **not chosen** (Q251, 2026-12-24); kept as a record and for its [research](ux-14-layouts/redesign/RESEARCH.md) |
| UX-14.6 | [The combined design: approved look, new structure](#ux-146-the-combined-design-q250) | **not chosen** (Q251, 2026-12-24), except its garage, which is now part of UX-14.2 |
| UX-14.7 | [Home once the tutorial starts by itself](#ux-147-home-once-the-tutorial-starts-by-itself-deferred) | deferred; the owner's idea for later (Q251) |
| UX-14.8 | [The stages of a race](#ux-148-the-stages-of-a-race) | **approved 2026-12-24 (Q252, Q253)**; Solo built in U3.2.6, the rest in U3.3.4 (2026-12-30) |

**Layout turn (Q243; UX/UI, no code).** It does not depend on the UI framework, so it need not wait for iPhone session A.

- **Per screen:** a short spec in this section and a mockup in portrait and landscape at iPhone 16 Pro Max size, with the smallest supported iPhone checked. List every state, for example no saved tour, a long driver name, or four players.
- **One style for the whole app:** colours, type sizes, spacing, icons, panels and motion. The planning rail, preview, race display, pads, pause and Settings keep their steps, copy and control positions and take this style.
- **Rules that stay:** all rules in `AGENTS.md`, among them: Home reachable exactly once per screen; the Settings gear only on Home and race setup; single-race results with Restart (same lines), Draw new lines and Home as direct actions; numbered setup sections in screen order, with the race format first; circuit cards with only name, map, difficulty and length; controls of at least 44 px; form text of at least 16 px; no driving advice in results; the Home key-art rules; tournament exit safeguards; a spoken label for every control. If a better layout needs one of these changed, ask the owner in the spec.
- **Where:** the approved mockups are committed in `docs/plans/pending/ux-14-layouts/`, because U3.2.5, U3.2.6 and U3.3.4 are judged against them. The UX/UI role may write there and in this section in the layout turn.
- **Exit gate:** the owner approves each of the three layouts, or says what to change, and the approved mockups are in that folder. No screen is built before its layout is approved.

**Mockups:** open [`ux-14-layouts/index.html`](ux-14-layouts/index.html) in a browser from a checkout of the repository. It shows every state on three iPhones, upright and sideways, at normal and large text, next to today's web version. `node check.mjs` in that folder checks every combination for the safe area, 44-point controls, overlaps, cut or hidden text and missing labels (on this PC's Chrome, not on an iPhone).

##### One style (approved layout)

- **Meaning of colour:** a full red button = go, one per screen; white = chosen or first; steel = available. Since the owner chose the red header (Q247), red also marks the header, the section numbers and the left edge of a choice. The coastal palette stays. Exact colours, six type sizes, spacing and heights are the variables at the top of `ux-14-layouts/kit.css`; the "Style" tab shows them in use.
- **Red header:** every full screen except Home starts with a red field that runs into the top left corner and ends in the white slash of the logo. It holds the title, and Back where there is one; Settings, Home and other buttons stand to its right on the dark ground.
- **Shape:** one slanted plate (12°) for buttons and choices. Barlow for text, Barlow Condensed Bold Italic for names, titles and numbers. U3.2.5 must add that Bold Italic font to Unity.
- **Buildable in UI Toolkit and in uGUI:** flat colours, gradients as pictures and four-point shapes. No blur, no blend modes.
- **Race screens, pause and Settings** keep their steps, copy and control positions and take this style. Three differences from the web: Settings has no Renderer choice (Q91), the discard question makes "Keep it" the red button, and four players in landscape on smaller iPhones drop the word "Finished".

##### Logo and app icon (approved 2026-12-24, Q246)

- **Chosen:** the sharper R/: a white R on red, a white slash that runs off both edges, night behind it. Files in [`ux-14-layouts/app-icon/`](ux-14-layouts/app-icon/): `icon.svg`, `icon-1024.png` (square and opaque, because iOS cuts the corners) and `logo.svg` for the header of Home. It replaces `public/assets/mark.svg` in Unity.
- **Kept for later (owner):** the steel car seen head-on, `alternative-head-on-1024.png`.
- **Not done yet:** the Unity project has no app icon. U3.2.5 sets the icon and uses the logo. The web test client and its iOS wrapper keep the old mark unless the owner asks.
- **Origin (for `ASSET_RIGHTS.md` in U3.2.5):** original vector drawing made for this project on 2026-12-24; the alternative adds a render of the game's own car model. No outside asset.

##### UX-14.1 Home (approved layout)

- **Flow:** open the app → pick a mode → race setup, or the guided lap for Tutorial. The gear opens Settings. Home has no Home button.
- **Upright:** name and gear on top, key art over the top 60 %, four equal mode tiles in two rows, then Collection and Challenges. **Sideways:** key art, name, Collection and Challenges on the left; gear and tiles on the right.
- **Mode tile:** picture, red icon tab at the top left, solid strip with the name (34 pt) and one short line. All four modes weigh the same. The whole tile is the button.
- **Pictures follow the background:** each of the five key-art paintings has its own four pictures (`ux-14-layouts/pictures/tile-<mode>-<art>.webp`) and is loaded with them. Solo Race: one red car. Multiplayer: a red, a blue, a yellow and a green car. Time Trial: the red car and its blue ghost. Tutorial: the green line with the touch ring. The key-art rules stay (random on every arrival, never the previous one, stable while Home is open).
- **Kept for later (owner):** the state "Alternative: big icons" shows one large icon per tile instead of a picture. It is not built now.

| State | What changes | Stage |
| --- | --- | --- |
| Solo only | one large Solo Race tile; modes that do not exist yet are hidden, never greyed out | U3.2 |
| Four modes | the four tiles, no bottom row | U3.3 |
| Everything | Collection and Challenges with their progress | U3.5.2 |
| Saved tournament | card with progress, leader, **Resume** as the only red button and Discard; mode icon tabs turn grey | U3.3.4 |
| Tournament from an old version | a notice in place of the card | U3.3 |
| Discard question | "Keep it" is red, "Discard tournament" is steel | U3.3 |

- **Spoken labels:** "Solo Race, vs 3 CPU", "Multiplayer, 2–4 players", "Time Trial, Best lap", "Tutorial, 1 guided lap", "Collection, 12 of 30 medals", "Challenges, 1 of 3 complete", "Resume tournament", "Discard tournament", "Settings".
- **Large text:** checked at 1.35 times. Names grow up to 1.1 times so that MULTIPLAYER stays on one line. On an iPhone SE held upright with a saved tournament the tiles show only the name; VoiceOver still reads the full label.
- **Copy changes from the web:** gone are "Your line. Your race.", "A little planning. A lot of racing." and "Turn your phone sideways for the best line."; new are the short lines in the tiles and the progress under Collection and Challenges (the numbers in the mockup are samples).
- **Origin of the 20 pictures (for `ASSET_RIGHTS.md` in U3.2.5):** made for this project on 2026-12-24 with `ux-14-layouts/studio/`. The scenery is cut from the five Home paintings, which are AI-made and were supplied by the owner on 2026-10-26; the car is the game's own model; the rest is drawn by the studio. No outside asset. They are 960 × 600; the studio can render them larger.

##### UX-14.2 Race setup (approved layout)

- **Flow:** mode on Home → one screen with every choice and its default already set → the red button starts drawing. Only the circuit, the races and the drivers (the garage) open a second screen; **Back**, **Done** or a tap on a circuit returns with everything kept. Changing the circuit or the format still discards drawn lines, as today.
- **Upright:** red header with the mode, gear and Home; race format; the chosen circuit as a large picture with name, difficulty, length and **Change**; the other choices as rows; the red button at the bottom. **Sideways:** format and circuit on the left, rows with their names beside them on the right. Nothing scrolls on this screen, down to the iPhone SE.
- **Sections in order:** 01 Race format, 02 Circuit (or Races), 03 Rivals (Players in Multiplayer, Ghost in Time Trial), 04 Laps, 05 Drawing view, 06 Driver(s). Time Trial has no race format, so its numbers start at the circuit.
- **Drivers** are their cars: number, name and the car in the chosen paint, on the colour of that paint. A tap opens the garage.
- **Garage (Q251, replaces the first driver page):** the car across the full width on a chequered line, on the colour of its paint, behind the red header. Below it, or beside it when sideways: a tab for each driver, the name, the paints, the badge, and one row with **Collection** (medals so far) and the red **Done**. With more than one driver the header says whose garage it is and where that player sits.
- **Collection:** behind the garage, and behind the Collection plate on Home; Back returns to where it was opened. Progress to the next reward, all rewards including the locked ones, then three medals and the best lap for each circuit.
- **Locked paints: a change of today's rule, which follows from Q251.** [PROGRESSION](../../PROGRESSION.md) says that locked finishes appear only in the Collection. In Unity the garage shows them too, with a lock. A tap on one does not change the car; the line next to "Paint" says "Copper Alloy: 15 medals". Locked badges stay in the Collection only. The web keeps its rule.
- **Not drawn yet:** the Challenges page. It follows the Collection page in U3.5.2.
- **Room for later:** Multiplayer can give 44 points of the picture to a row for Private Race and Speed Cup (UX-14.4).

| State | What changes | Stage |
| --- | --- | --- |
| First version | Solo on Newport Island: no race format, circuit without **Change** | U3.2 |
| Multiplayer | 2, 3 or 4 players; one car per driver | U3.3 |
| Time Trial | best-lap ghost on or off in place of the rivals | U3.3 |
| Tournament | section 02 becomes **Races** with small pictures of all rounds; button "Start tournament" | U3.3 |
| Races | Full Tour, Custom Tour (2 to 12 races, order and circuit can change) or a cup; list of the rounds and the points | U3.3; cups U3.5.2 |
| Garage, first version | name, car, the six original paints and Done | **U3.2.5** |
| Garage, two to four drivers | a tab for each driver; the header says whose garage it is and in which corner that player sits | U3.3.4 |
| Typing a name | the name moves up above the keyboard on every phone and the rest makes room; an empty name becomes "Player 1" | **U3.2.5** |
| Garage with rewards | ten paints, those still locked with a lock; each driver's badge, only the ones you own; the Collection plate. Sideways with several drivers the paints are one row that scrolls and starts at the chosen paint | U3.5.2 |
| Collection | progress to the next reward, all seven rewards with a lock and the medals they need, then medals and best lap for every circuit | U3.5.2 |
| Choose a circuit | all ten cards: picture, outline, name, difficulty, length; Random except in Time Trial | U3.4 |

- **Spoken labels:** "Circuit: Newport Island, CLUB 2, 351 metres. Change circuit"; "Races: Full Tour, 10 races, first Newport Island. Change races"; "3 laps"; "Player 2: Maya, Cobalt blue. Change driver"; "Copper Alloy, locked, needs 15 medals"; "Collection, 12 of 30 medals"; "Newport Island: 3 of 3 medals, best lap 24.46"; "Best-lap ghost on"; "Random circuit"; "Round 3: Snowy Tahoe. Change circuit"; "Move round 3 up"; "One race more"; "Back to race setup"; every choice says whether it is chosen. The section numbers are not needed for VoiceOver.
- **Large text:** checked at 1.35 times. Titles and buttons grow less than text; on small phones the paint name under a single driver goes away, and Random shows only its icon.
- **The red button says "Start"** (owner, Q252), also in Time Trial; in a tournament it says "Start tournament". It opens the [stages of the race](#ux-148-the-stages-of-a-race).
- **Copy changes from the web:** "Grid" is now "Rivals" or "Players", "Race distance" is "Laps"; the summary line, the Collection link beside the start button, a few hints and the tags "Opening race", "Round n" and "Finale" are gone; the races of a tournament are section 02 instead of part of 01.
- **Pictures:** the circuit pictures are the game's own, 480 × 270; U3.2.5 needs them about three times larger for this screen. The ten car pictures (720 × 360) are renders of the game's own car made with `ux-14-layouts/studio/`; `ASSET_RIGHTS.md` needs one entry for them.

##### UX-14.3 Results (approved layout)

- **Flow:** the race ends → results → **Restart** (same lines), **Draw new lines** or Home, each one tap. After a tournament race the way forward is **Next race**. With two to four people on one phone, a vote replaces the buttons.
- **Upright:** red header with circuit and laps, and Home; the winner; the table; the next step at the bottom. **Sideways:** the winner on the left, table and next step on the right; during a vote the table moves under the winner and the vote takes the right side.
- **Winner:** the car in its paint on a chequered line, on the colour of that paint, with a large 1 behind it and the headline below. After a tie, both cars. When there is little height the 1 goes first, then the car; the headline always stays.
- **Table:** one tab for the result, one for lap times (laps as rows, cars as columns, the fastest lap of the race in white). White row = first place; a red edge = the person playing against CPU drivers. All four cars are always visible; only long lap and all-race tables may scroll.

| State | What changes | Stage |
| --- | --- | --- |
| Solo Race won or lost | the winner on top is the player or the CPU driver | U3.2 |
| Vote, two to four players | one row per player with Race again, New lines, Home; the Home button goes away, because Home is a vote; choices can change until all have chosen | U3.3 |
| Shared victory | two cars, "1=" and "Shared 1st" | U3.3 |
| Time Trial | "Personal best lap." or "Time trial complete.", the fastest lap in large numbers, every lap, total, thrust bursts and best lap | U3.3 |
| After a tournament race | points of this race and total, a strip of all races, second tab with this race | U3.3 |
| Tournament complete | third tab with the points of every race; "Race tournament again", or a vote with Replay championship and Home | U3.3 |
| Saving failed | a notice until saving works | U3.3 |
| Award or challenge | one line each, only when there is one; the award opens the Collection | U3.5.2 |

- **Spoken labels:** each row is one sentence, for example "2nd: Apex, computer, 00:51.92, +1.28 s"; "Restart with the same lines"; "Draw new lines"; "Next race, Santa Monica"; "Player 3: Race again"; "Race 4, Santa Monica, next".
- **Large text:** checked at 1.35 times. On small phones the Home icon inside a vote button goes away, and "+10 this race" becomes "+10"; VoiceOver keeps the full sentence.
- **Copy changes from the web:** "Classification" is "Results"; "Lap splits" is the tab "Lap times"; the fastest lap is marked; the Collection and Challenges links are gone (both are on Home); the vote says "Waiting for players 3, 4"; "Keep this page open" is "Keep the app open".

##### UX-14.5 Redesign of the whole app (Q249)

Shown to the owner on a private page (owner only): https://claude.ai/artifact/J5h8pWjt8dv76wr8bgTTE9. The approved layouts stay on their own page: https://claude.ai/artifact/7KVbGSBQSfEaZLf1e4agN8. **Answer to Q250 (2026-12-24):** neither yet; he wants a balance of the approved design and this one: [UX-14.6](#ux-146-the-combined-design-q250).

**Status: not chosen (Q251); kept as a record.** The owner asked for research and a new design of everything: menu structure, grouping, type, colour and every screen. The approved layouts above are the ones to build, in U3.2.5, U3.2.6 and later rows.

**See it:** open [`redesign/index.html`](ux-14-layouts/redesign/index.html) in a browser from a checkout. It is a working phone: tap through it, draw a lap, turn it sideways and compare each screen with the approved one. The [research](ux-14-layouts/redesign/RESEARCH.md) holds the sources, the skills to use and the Unity limits.

- **Idea:** the circuit is the menu and the drawn line is the thread. Draw flies the camera from the menu picture up to the drawing view.
- **Three places** instead of Home plus a long setup page, always on top with the gear: **Race** (circuit, who races, options, Draw), **Cups** (saved tour first, new cups, challenges), **Garage** (name, paint, medals, badges, best laps). Circuits, options and pause open over them.
- **Each way to race has its own picture** behind the menu and on its tile: Solo from behind with the rivals, Friends from the front with everyone's name (two to four cars), Time Trial with the ghost. The chosen tile gets a chalk outline; no tile is larger or filled.
- **Taps from Home to drawing:** same race 1 (approved: 2); any other circuit from the pictures 3 (4), a neighbouring one with the arrows 2; friends 2 (2).
- **Style:** ink `#11151a` panels, chalk `#f7f4ed` for what is chosen, red `#d81f33` only for the one button that goes on; the pace colours belong to the line. Rounded shapes; the slant stays in the logo. One typeface, Archivo: extra wide 800 for names and numbers, 500 and 600 for the rest, 14 to 76 points. The logo and icon (Q246) stay.
- **Movement:** press 0.12 s, change of screen 0.13 + 0.26 s, flight 0.7 s; Reduce Motion turns all of it off.
- **Race display:** one strip with place, lap and time; pads keep their size (73.6 and 66), corners and live places (P1 #3), and a white ring shows how full they are.

**By stage**

| Part | U3.2 | U3.3 | U3.4 and later |
| --- | --- | --- | --- |
| Race | Solo at Newport, laps, rivals (state "first version") | Friends, Time Trial, passing the phone | Circuit choice, swipe, map cards |
| Cups | hidden | Full Tour, own cup, saved tour | Pacific, Frontier and Fleet Cup, challenges |
| Garage | Name and paint | Best laps | Medals, badges, locked paints |
| Tutorial | – | Offered at first launch, later in Settings | – |

**What it would change (only if chosen; `AGENTS.md` is edited in a later PM turn)**

- No setup page: no numbered sections with the race format first; tournaments move to Cups.
- Home: the four mode tiles become three; Tutorial moves to first launch and Settings, Collection to the Garage, Challenges to Cups. "Multiplayer" is called Friends and "Solo Race" Solo. The live circuit replaces the rotating key art.
- The gear is on Race, Cups and Garage, not on a setup page. No red header.
- Drawing and preview: no rail and no Setup button; Home and Start again in the upper corners, Redraw and Race at the bottom, or in a column on the right when sideways (the course then sits further left).
- Racing: the timing becomes one strip. Pause is in the upper right corner; with four friends it stands beside the strip, at the top or below the upper pads.
- Missing in this mockup by mistake: the Drawing view choice (Auto, By sector, Whole circuit) and the CPU tags in the results. Both would have to come back; UX-14.6 has them.
- **Unchanged:** all other rules, among them Home exactly once per screen, 44-point controls, 16-point form text, safe areas, touch ownership, pad sizes and seats, player numbers, fixed drawing camera, minimal circuit cards, no driving advice, no shortcut hints, the three direct result actions, tournament save safeguards and spoken labels.

**Checked** (this PC's Chrome only; not on an iPhone, not in Unity): `check.mjs`: 636 layouts (21 screens, and Home at all ten circuits in all three ways to race) on three iPhone sizes, both directions, normal and large text: nothing overlaps, leaves the safe area or is smaller than 44 points, and 4,935 texts have enough contrast. `walk.mjs`: the page clicked through at two widths, with a lap drawn by mouse and by simulated finger; the page does not scroll while drawing.

**Still to design if chosen**

- Needed for U3.2: ready and countdown, touch test, error screen, long names, very close finishes.
- For U3.3 and later: first launch and tutorial, the steps of a cup (intro, standings, final), the discard question, ties, two and three players, medals, badges and best-lap lists.

**Limits of the mockup:** its pictures come from today's web game, so Unity will look different. The gantry over Newport's start line is left out of the menu view because it would cross the picture; Unity must do the same. The cars on the circuit keep their colours when the paint changes, only Newport can be driven, and the other circuits show four friends whatever the number of players.

##### UX-14.6 The combined design (Q250)

**Status: not chosen (Q251, 2026-12-24): the owner prefers the approved design and took over only the garage, see [UX-14.2](#ux-142-race-setup-approved-layout). Kept as a record.** The owner had asked for "a good balance between the approved one, adding the things you learnt with your research". So the approved look is the base, and only what makes the way to the race shorter or shows more of the game was added.

**See it:** private page (owner only): https://claude.ai/artifact/FnwPruuQeNMnQnX2rKZjoX, or open [`blend/index.html`](ux-14-layouts/blend/index.html) in a browser from a checkout: a working phone, with the approved and the new version of every screen one tap away or side by side.

| Screen | Kept from the approved design | Added from UX-14.5 |
| --- | --- | --- |
| Home | Painting, logo, gear, four equal picture tiles with the approved names | Bottom row: Garage and one red button, **Quick race** (last kind of race, one tap), or **Resume** with a progress line when a tour is saved. The Tutorial tile becomes **Cups** (tours, cups, challenges) with a gold cup in the approved picture style |
| Race setup | Red header with gear and Home, slanted plates, white = chosen | The live circuit with the rivals, the named friends or the ghost behind it; two rows (rivals, players or ghost; laps) instead of six numbered sections; arrows, swipe and All circuits |
| Circuits | Cards with name, level and length, random button | The pace-coloured line on each map |
| Cups, a cup | Approved round lists and tour kinds | Saved tour first; one page for each cup with the same rows as race setup |
| Garage, medals | Driver page with the big car on its paint colour, tabs for four drivers with their corners | Collection is here: medals, best laps, locked paints |
| Drawing, preview | Slanted plates, note that never blocks | No rail: Home and Start again in the upper corners, Redraw and Race at the bottom, or beside the course when sideways |
| Racing, pause | Segmented timing strip, pads with their sizes and paints, pause panel | Place first; a white ring shows how full Thrust and Hop are; pause in the upper right corner |
| Results | "Alber takes it." on the red header, white winner row, CPU tags, both buttons | The real finish instead of the studio |
| Settings | Same choices | Tutorial and Drawing view |

- **One rule for every menu:** the last row is a dark plate (the other thing you can do) and one red plate (go on), always in the same place. The logo's slash is the only shape; the pace colours belong to the line.
- **Type:** Barlow Condensed Bold Italic and Barlow, as approved; the smallest text grows from 13 to 14 points. No new typeface.
- **Taps to drawing:** same race 1 (approved 2, new 1); another circuit from the pictures 4 (4, 3), a neighbouring one with the arrows 3 (4, 2); friends 2 (2, 2); saved tour 1 (1, 2).
- **By stage:** as in UX-14.5. The first version (U3.2) shows one large picture that opens Solo at Newport, plus Garage and Draw line.
- **Rules it would change (only if chosen, in a later PM turn):** race setup without numbers and without race format, which moves to Cups; no drawing rail; Tutorial and Drawing view in Settings; Collection in the Garage and Challenges in Cups instead of Home. The red header, the names, the gear on Home and race setup and all other rules stay.
- **Compared with UX-14.5:** it keeps the slanted plates and red header that racing games such as Asphalt also use. The painting, the live circuits and the drawn line are what set it apart.
- **Checked** (this PC's Chrome only; not on an iPhone, not in Unity): `check.mjs`: 696 layouts (23 screens, race setup at all ten circuits in all three modes) on three iPhone sizes, both directions, normal and large text, and 7,037 texts with enough contrast. `walk.mjs`: every main path at two widths, with a lap drawn by mouse and by simulated finger; `probe.mjs`: every button of every screen within reach in full screen at eight window sizes, and each one does something; also on the copy for the private page under the hosting rules for scripts and pictures. The hosted page itself was not opened (the browser extension was not connected); its files were compared by list only.
- **Still to design if chosen:** ready and countdown, touch test, error screen, long names, very close finishes; first launch and tutorial, the steps of a cup, ties; ordering your own tour keeps the approved panel. Limits of the pictures as in UX-14.5.
- Files: `others.mjs` makes the comparison pictures, `stage.py` the copy for the private page, `../studio/` the cup pictures (`cup-*`).

##### UX-14.8 The stages of a race

**The owner asked (Q252, 2026-12-24):** "very explicitly say or show the stages of the race in a transition screen". Mockup: group "Race start" in [`ux-14-layouts/index.html`](ux-14-layouts/index.html), file `stages.js`. **He approved this screen on 2026-12-24, and that Solo Race goes on by itself after 3 seconds (Q253).**

- **One new screen, after Start.** Fields from edge to edge, parted by the white slash of the logo, so they do not look like buttons. Each has "Stage 1", "Stage 2", … , a name, one short line and a picture; the first one is marked in red. The red button says "Draw now". Back returns to race setup.
- **Solo Race and Time Trial go on by themselves after 3 seconds,** and the button fills up meanwhile. A tap on it goes at once. With VoiceOver or Switch Control it waits for a tap. The touch that skips must never begin a line. Drawing has no time limit, so nothing is lost by going on.
- **With friends it waits for a tap,** because the phone has to reach the first driver. "Pass to Maya" and "Take your corner" exist today and stay; they show the same stages in small, with a tick for what is done. The pass screen also shows who has drawn. It never shows a line.
- **In a tournament the stages take the place of today's race intro,** with the strip of races, before every race. It waits for a tap; the house saves and exits.
- **Not shown** after Restart, "Draw new lines" or "New lines": those players know the stages.

| Stages | Solo Race | Time Trial | Two to four players |
| --- | --- | --- | --- |
| 1 | Draw your line: "One lap. Your finger sets the pace." | the same | Draw your lines: "One at a time, Alber first." |
| 2 | Race: "2 laps against three CPU drivers." | Race the clock: "3 laps. The fastest one counts." | Take your corner: "One corner for each driver." |
| 3 | – | – | Race: "2 laps, all together." |

- **Copy that differs from today** on the screens that already exist: "I'm Maya" is "Draw now", "TAP READY" is "Tap", "1 of 4 lines locked in" is a tick on the driver's number (still spoken), and the intro of a tournament race loses its tagline. The hint for the player's corner and the note that cars pass through each other for the first 3 s stay.
- **Pictures:** only the circuit's outline and the car pictures in the drivers' paints, so nothing new is needed per circuit. The colours of the example line come from the bends of the outline; they are not a suggested line.
- **Exception to a rule, from Q252:** `AGENTS.md` keeps explanatory copy in the Tutorial only and bans drawing instructions. This screen names the stages with one line each. Drawing, preview, countdown and racing stay free of it.
- **Spoken:** "Stage 1 of 2: Draw your line. One lap. Your finger sets the pace."; on the small bar "Stage 2 of 3: Corners, now".
- **Built in:** Solo in U3.2.6; Time Trial, friends, tournaments and the tutorial in U3.3.4. The tutorial opens with the same screen: Draw a line, Thrust, Hop. It waits for a tap on "Start tutorial".
- **Checked** (this PC's Chrome only): all screens together, 852 combinations of screen, iPhone, direction and text size; Start from seven kinds of race with its exact target, the 3 seconds, skipping them and going back; the pictures looked at for all ten circuits, twelve races and an 18-letter name.

##### UX-14.7 Home once the tutorial starts by itself (deferred)

**The owner's idea for later (Q251, 2026-12-24); he asked to leave Home as it is for now.** No layout yet.

- The tutorial runs by itself the first time the app is opened. Settings then needs an entry to repeat it.
- The **Tutorial** tile on Home becomes **Garage** or **Online**.
- With that change Multiplayer must say that it is local: the tile named "Local multiplayer", or its short line "2–4 players, local".
- **Suggestion, not decided:** Online, together with UX-14.4 and U4, because the garage is already one tap from race setup; and the short line, because "Local multiplayer" does not fit on one line in a tile.
- **The PM looks at it again after iPhone session C** (U3.3.6).
- **Starts when** the tutorial exists in Unity (U3.3) and, for Online, online play (U4). It needs a small layout for the owner's approval first.

**UX-14.4 after U6:** prepare a Unity-native layout spec, ownership and device verification plan for approval before code. The following original web criteria are retained as reference only; replace web-specific paths and tests with native ones before execution.

**Historical web task:** first a short layout spec in this section (layout, states, 44+ px targets, Home placement), approved by
the owner before code. May touch `src/ui/**`, `src/style.css` and the `tests/browser` UI specs. Existing binding rules
stay: Home reachable exactly once, minimal circuit cards, no zoom, 16 px form text, the Home key-art rules, tournament
exit safeguards.

**Historical web exit gate:** screenshots at 667 × 320, 844 × 390 and 390 × 844; browser UI specs pass; `pnpm typecheck`, `pnpm test`,
`pnpm build`; physical iPhone check added to the iPhone batch as pending. Original Unity reuse proposal (superseded Q18 A): write the layout
spec so the U3 native screens can follow it; the DOM implementation is discarded at cutover.
