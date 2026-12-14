# Roadster Race

**Development status:** this repository currently runs the Babylon.js web prototype and Capacitor device-test wrapper. The definitive product will be a native Unity app for iPhone/iPad, followed by Android from the same Unity project. The playable web client will be retired after verified migration. See the [master roadmap](docs/plans/PROGRESS.md) and [native migration plan](docs/plans/pending/native-unity-migration.md).

A browser racing game with Solo Race against three computer drivers, local Multiplayer for two to four people, Time Trial with a personal-best ghost, and a guided Tutorial: draw a line and its pace, race one to six laps, and time your rechargeable thrust and hop. Visuals are replaceable through shared settings and assets. No account, backend, or external service is required to play.

Choose **Challenges** from Home for three curated sessions: both Fleet support-vessel sequences in one lap, a clean Snowy Tahoe lap, or the Frontier Cup title against Hard opponents. Completions save locally, independently of venue medals. Ordinary settings return when you leave. See [challenge rules](docs/CHALLENGES.md).

San Diego Fleet v2 replaces the platform-like course with sculpted ship hulls, higher flight decks, deck sweepers, larger naval command islands and visible water gaps. See the [ship rebuild guide](docs/FLEET_REBUILD.md).

Ten venues are available: Newport Island, Launchsite, Golden Gate, Santa Monica, Grand Canyon, LA nights, Snowy Tahoe, Capitan Yosemite, San Diego Fleet and LAX. The original Grand Canyon layout is retired; the South Rim layout (`canyon-south-rim`) is now simply **Grand Canyon**, and old `?circuit=grand-canyon` links open it. Newly created Full Tours include all ten; saved schedules that contain the retired layout cannot resume. See the [Grand Canyon retirement notes](docs/GRAND_CANYON_RETIREMENT.md). San Diego Fleet adds stationary ship decks, automatic crossings and two discoverable support-vessel alternatives. See the [fleet production guide](docs/FLEET_PRODUCTION.md), [local Collection rules](docs/PROGRESSION.md), [venue expansion](docs/VENUE_EXPANSION.md), [Grand Canyon guide](docs/GRAND_CANYON.md), [LA nights guide](docs/LA_NIGHTS.md) and [Snowy Tahoe guide](docs/TAHOE_GROUNDING_UPGRADE.md).

All roads are now **16 metres wide**, including Golden Gate's bridge and Santa Monica's pier/jump surfaces. The fixed camera fits the actual road tightly, with a phone-friendly orientation and compact controls. See [phone framing, computer drivers and lap ghosts](docs/PHONE_AND_MODES.md).

Every lap you draw from the start line in the arrows' direction is accepted, however wide, off-road or close to barriers it runs. The car drives it exactly: off the road it slides through sand or dirt, and where the line goes through a wall, building, cliff edge or open water the car crashes or falls and is reset just past that spot, losing the time the shortcut would have saved. The preview tells you how many such places your line has. Start a little past the line or beside the road, lift a little before the finish, or pause mid-stroke: all still count. Only a lap that skips most of the circuit, runs the wrong way or loses contact is asked to be redrawn. Jumps still need to be taken properly to pass their gap; a Hop lane's obstacle can be hopped whenever your line crosses it with the car inside the lane, moving forward, wherever the line joins or leaves the lane. This is compiler v20 and rules v19, so earlier records and unfinished championships cannot resume; driver names, paints and lap preferences remain saved. On iPad and other large touch screens the race and planning controls scale up with the screen. Home is on every screen.

Solo Race provides Easy/Normal/Hard opponents, with three slightly different CPU drivers using the same physics and thrust rules as you. Only you draw a line. Time Trial measures your **fastest lap**, with an optional translucent best-lap replay; its records save on this browser. Older championships cannot resume after the road-layout changes, while names, paints and lap preferences remain.

The latest playability pass enlarges thrust pads and racing cars, hides floating race tags, adds explicit pause Home navigation, and joins grid starts to each driver's line without chasing the stripe. Existing venues receive lighting, surface and architectural detail improvements. See [playability and venue polish](docs/PLAYABILITY_POLISH.md).

**Hop** now gives an immediate one-second lift with a separate seven-second recharge. Both manual hops and automatic ramps gently guide momentum instead of launching according to momentary body yaw. Sand drag is slightly lower; its reduced grip remains. Authored obstacle shortcuts remain unmarked. See [hop controls, flight assistance and tuning](docs/HOP.md).

**Interface.** Home shows one of five key-art pictures, chosen at random each time you arrive there and unchanged while you stay. Menus use translucent glass panels, slanted race tags and stacked mode bars; race setup is two columns (one in narrow portrait) with a summary and the start button at the bottom and Home in the header. The gear on Home and race setup opens **Settings**: Sound, Touch test, Graphics and Renderer. During a race, Sound is in the Pause menu.

**Graphics and the iOS app.** **Settings** has a **Graphics** setting (Auto, Low, Medium, High, Ultra). Medium and above light each venue with a real CC0 sky (HDRI) that also reflects in water, glass and the car; add world-space surface detail (sand ripples, asphalt, dirt and grass texture, animated waves) and sharper shadows. High adds ambient occlusion, soft contact-hardening shadows, bloom, anti-aliasing and a colour grade; Ultra adds screen-space reflections and 4K shadow maps. Auto picks a tier for the device and steps down by itself if frames run slow. Pinch and double-tap no longer zoom the page. The game can also be installed as a real iOS app for free testing (sideloaded with your own Apple ID) before deciding on the Apple Developer Program. See [graphics tiers](docs/GRAPHICS.md) and [the iOS app](docs/IOS_APP.md).

## Online testing

Testing site: **https://albert-gil.github.io/RoadsterRace/**. GitHub Actions verifies main builds before deploying. See [online testing and iPhone installation](docs/ONLINE_TESTING.md) for release, rollback, build labels and physical-device checks. Hosted physical iPhone/iPad verification remains pending until performed on hardware.

## Play locally

The dependencies are installed in this workspace. From this directory:

```powershell
pnpm dev
```

Open the Local URL printed by the server, normally http://localhost:5173/. On an iPhone/iPad connected to the same Wi-Fi, open the printed Network URL. Keep the computer and server running. A Windows firewall or isolated guest Wi-Fi can prevent access; no firewall rule is changed by this project.

For a new checkout, install Node 22.12 or newer and pnpm 11.25, then run:

```powershell
pnpm install --frozen-lockfile
pnpm dev
```

The supplied desktop runtime also provides pnpm at `C:\Users\alber\.cache\codex-runtimes\codex-primary-runtime\dependencies\bin\fallback\pnpm.cmd`. If needed in PowerShell, invoke that absolute path with `&`. This machine's system npm installation failed during setup; the project uses a pnpm lockfile and a local, ignored package cache instead. On networks using a trusted corporate certificate, Node's `NODE_USE_SYSTEM_CA=1` option may be needed for dependency downloads. TLS verification remains enabled.

## Controls

1. Select **Solo Race** or **Time Trial**, choose 1–6 laps, enter your driver name and select a paint finish. Choose **Draw racing line** to continue.
2. Start anywhere across the highlighted start/finish strip, or up to 30 metres behind it, and draw one complete lap following the arrows. You can draw well outside the road on supported runoff, but solid barriers, cliffs and unauthorized water still block the line. Draw slowly for deliberate corners and faster for straights. Once you cross the finish, lift anywhere; all later drawing is ignored.
3. Inspect the route and choose **Race this line**.
4. Tap **THRUST** (desktop **Space**) for a 0.7-second burst, recharging in five seconds. Tap **HOP** (**H**) for about one second of lift, recharging independently in seven seconds. Both can activate together. Holding does not repeat.
5. Use **Escape** or Pause to pause. App/tab interruption also pauses the race. Resume includes a countdown.
6. Retry the same line or draw a new one. Time Trial saves your fastest lap and replay locally, with an in-memory fallback when storage is unavailable.

New players can choose **Tutorial** on the home screen: one guided lap on Newport Island that explains drawing and pace (with an optional **Example** line), then pauses the race once for **Thrust** and once for **Hop** until you press each. It saves no records and leaves your chosen circuit and lap count unchanged. See [the tutorial guide](docs/TUTORIAL.md).

### Race with friends

1. Choose **Multiplayer**, select two, three, or four players, choose 1–6 laps, customize each name/paint, then **Plan your lines**.
2. Each player draws, previews and locks in a line. Pass the device at the handoff screen; earlier lines stay hidden until all plans are locked in.
3. Place the device flat in landscape. Everyone taps their numbered corner pad to get ready. The shared countdown starts when all players are ready.
4. Tap your pad for thrust during the race. Cars start on a separated grid with five seconds of ghosting, then physically collide: rear impacts transfer momentum, side contacts push and slide, and crashes can send you into sand or barriers. Finished cars leave active racing while everyone else completes the distance.
5. See finishing order and individual times. Times equal to the displayed hundredth share a place. **Rematch** preserves all lines and requests readiness again; **Draw new lines** starts at Player 1.

| Player | Corner | Thrust key | Hop key |
|---|---|---|---|
| 1 | Bottom left | A | Z |
| 2 | Bottom right | L | K |
| 3 | Top left | Q | W |
| 4 | Top right | P | O |

Solo keeps the bottom-right thrust/hop pads with Space (Thrust) and H (Hop). The top two multiplayer controls face players seated opposite the screen. Numbered car labels supplement color. Escape pauses everyone together. An interruption during the ready check clears readiness; an interrupted race requires an explicit resume and countdown. Four people are best served by a tablet; real-device comfort and Safari performance still need testing.

**Touch test** (in Settings) remains available for the 50-cycle input diagnostic.

### Tournaments and ten circuits

Choose **Tournament** at the top of Solo Race or Multiplayer setup (01 / RACE FORMAT, above the circuits). **Full Tour** races Newport Island, Launchsite, Golden Gate, Santa Monica, Grand Canyon, LA nights, Snowy Tahoe, Capitan Yosemite, San Diego Fleet and LAX in that order. **Custom Tour** supports 2–12 races, repeated venues and up/down reordering. The selected 1–6 laps apply throughout; each round begins with fresh private drawing turns.

First/second/third/fourth receive **10/6/4/0 points**. Race ties share place points and skip following ranks; equal championship totals share the title. Completed points save locally. **Resume tournament** preserves earlier results and restarts the unfinished round with fresh lines. Drivers and schedule lock at tournament start.

Golden Gate is a fictional San Francisco-inspired city circuit, with wider technical streets, with flat road and protected infield areas. Launchsite is the new display name for Orbital Launchyard; the older URL/preferences still work. Open [Golden Gate](http://localhost:5173/?circuit=golden-gate) or [Launchsite](http://localhost:5173/?circuit=launchsite). See [the milestone guide](docs/GOLDEN_GATE_TOURNAMENT.md).

The current handling raises the speed cap to 42 m/s, maximum drawn pace to 30 m/s and thrust acceleration to 25 m/s². Asphalt slides slightly more; off-road grip is substantially lower with a modest reduction in drag. White pooled vapor makes thrust visible. Turn **Sound on** in the header for motor, tire, thrust, impact and scrape sounds; local recordings can replace these roles later.

### Drawing and handling

Small finger wiggles and pace fluctuations are smoothed. Acceleration and braking build progressively. The drawn line is a steering target: taking a corner too fast carries the car away from it while steering tries to recover. Grip loss does not impose a timed speed cap or instant slowdown. Ordinary braking still follows the pace you drew.

When you lift your finger, accidental backward sections, hooks and small loops are removed. The preview shows the cleaned line; deleted detours do not become long braking pauses. You can also draw substantially beyond the asphalt, through roughly one additional road width of sand on either side. Start and finish can use different positions across the full-width gate. The compiler blends the last/first 20 metres into a safe forward connection. Muted dashed lead-ins stay visible but do not count toward pace or duration.

When the physical car reaches sand, lower traction makes it slide more and surface drag slows it down. The effect ends as the tires return to asphalt. Dust, tire marks and body movement show what is happening. This applies equally to solo and multiplayer. See [handling and tuning](docs/HANDLING.md).

## Commands

```powershell
pnpm typecheck
pnpm test
pnpm test:browser
pnpm test:pages
pnpm build
pnpm report:size
pnpm preview
pnpm docs:rules
pnpm test:legacy
pnpm bake:env      # rebuild the real-sky lighting files (dev-only tools)
pnpm build:app     # bundle for the iOS app (dist-app/)
pnpm ios:sync      # build:app, then copy into the Xcode project (ios/)
```

`pnpm docs:rules` regenerates [docs/CURRENT_RULES.md](docs/CURRENT_RULES.md) after a tuning or version change (`pnpm test` fails while it is stale). `pnpm test:legacy` replays 1-, 2- and 4-car races with thrust and hop on every circuit and requires results identical to a Git revision (default `HEAD`, or `LEGACY_BASELINE=<rev>`); use it for refactors and presentation work that must not change race results.

Browser checks use locally installed Google Chrome on Windows and Playwright Chromium on Linux (`pnpm exec playwright install --with-deps chromium`). Set `CHROME_PATH` for another installed Chrome/Chromium executable. By default they use software WebGL and touch emulation, so they do not certify physical Safari performance. If the preview server is not already running, the browser suite starts a local test server. `test:pages` needs a production build made with `VITE_BASE_PATH=/RoadsterRace/`; see the online-testing guide.

On this Windows machine, Intel Direct3D 11 rendering avoids software-renderer stalls. To use that verified backend for browser checks:

```powershell
$env:WEBGL_BACKEND = 'd3d11'
pnpm test:browser
```

Without that setting, the portable default remains SwiftShader. `node tools/check-renderer.mjs` checks the local Windows renderer and game-clock progress; neither backend certifies Safari on a physical iPhone/iPad.

## Change the appearance

Edit `src/presentation/themes.ts` for branding, typography, semantic UI colors, player colors, materials, lighting, and scene colors. Edit `src/presentation/assets.ts` for optional model/texture files. See [the visual guide](docs/VISUAL_GUIDE.md) for asset conventions and common requests.

- Default: **Coastal Day**.
- Alternate: add `?theme=graphite` to the URL.
- During development, **T** toggles the two presets without restarting the race.
- There is no end-user style editor. Describe a desired change and update the central presentation files.

Appearance examples: [Coastal Day](artifacts/coastal-day.png) and [Graphite](artifacts/graphite.png). Also see [multiplayer racing](artifacts/multiplayer-race.png), [phone readiness](artifacts/multiplayer-ready-phone.png), [four-player phone results](artifacts/multiplayer-four-results-phone.png), the [solo phone preview](artifacts/phone-preview.png), and [touch diagnostics](artifacts/touch-diagnostics.png).

The game uses a hand-refined RoadsterLAB-derived car, graphite/crimson menus with bundled Barlow typography, red-to-green pace lines and protected venue scenery. Lines through walls or unsupported terrain remain drawable and become race hazards; cars physically crash or fall and recover with a time cost. Ordinary drifting has no timed speed debuff. Mountain courses have authoritative elevation and authored natural jumps. See [appearance guide](docs/VISUAL_GUIDE.md), [handling](docs/HANDLING.md), [asset provenance](docs/ASSET_RIGHTS.md) and the [latest scenery composition pass](docs/SCENERY_COMPOSITION.md). Matching recent views are in `artifacts/scenery-impact/`.

The [playability follow-up](docs/PLAYABILITY_FOLLOWUP.md) covers the Launchsite T2 and Golden Gate T4 Hop crossings, remote rocket staging and dense boil-off, moving Yosemite canoes, visible desktop drawing lines and the centered phone pause sheet.

## Sound

Sound is on by default and starts with your first tap; turn it off or on in **Settings** (Home and race setup) or the **Pause** menu. The electric drive tone follows speed; tire and sand layers follow actual sliding/contact. Thrust, 3–2–1, start, final lap, finish and recharge have distinct cues. Pause/interruption silence play sounds; mute leaves the race running.

Recordings can replace individual roles through `src/presentation/audio-assets.ts`, with synthesized fallback. This is ready for future ElevenLabs exports without adding any service credentials or API dependency to the game. See [the sound guide](docs/SOUND_GUIDE.md) for file slots, briefs and mix settings, and listen to the [current synthesized cue preview](artifacts/sound-preview.wav).

## Architecture

`src/core` contains track data, route compilation, and the engine-independent 60 Hz simulation. `LocalRace` advances all cars through shared forces/contact substeps, commits physical progress afterward and ranks positions against the common circuit. The core tournament module scores complete rounds independently of presentation and local storage. `src/core/stepping.ts` is the single fixed-step loop shared by `LocalRace` and `RaceSimulation`. `src/input` contains independent pointer ownership and the `InputRouter` for ability pads and keys. `src/presentation` contains themes, assets, procedural scenery/cars, optional GLB loading, and audio cues. `src/ui` holds pure panel/control markup and the HUD renderer; `src/app` holds the application shell, phase layout rules and the development inspector. `src/main.ts` coordinates drawing turns, readiness, races and phase transitions. Theme changes cannot alter route or simulation data.

Current scope: nine playable circuits; Solo Race against three computer drivers; two-to-four-human local Multiplayer; single races and saved tournaments; Time Trial with browser-local fastest-lap records and replay ghosts; one to six laps; saved names/paint; thrust, manual hop, physical contacts, authored automatic jumps and hidden Hop lanes; rematches, two presentation presets, touch diagnostics and public GitHub Pages testing. An iOS app wrapper (Capacitor) builds on GitHub Actions for free sideloaded testing; App Store/TestFlight distribution, Challenge mode, global records, online multiplayer and promotion remain later milestones.

Current rule, compiler and course values are listed in [docs/CURRENT_RULES.md](docs/CURRENT_RULES.md), which is generated from the source (`pnpm docs:rules`) and checked by `pnpm test`. Dated milestone documents in `docs/` record history; where their numbers differ, the generated file and the code are authoritative.

See [multiplayer decisions and next steps](docs/MULTIPLAYER.md), [verification and device checklist](docs/VERIFICATION.md), [original asset ledger](docs/ASSET_RIGHTS.md), and the existing detailed planning documents. Physical iPhone/iPad verification remains pending until tested on actual hardware.

## Race setup and driver identity

Race setup serves solo and local play. Choose 1–6 laps and enter each driver's name (up to 18 characters) and one of six paints: Stainless steel gray (the fresh-profile default), Crimson, Cobalt blue, Solar yellow, Verdant green or Ultraviolet. Names appear in setup, handoff and results; racing hides floating name tags and retains numbered controls and distinct paints.

These choices are saved locally in this browser, with a safe session-only fallback if storage is unavailable. The pace line is 10 CSS pixels wide while planning (14 px outline), and 8 pixels during racing (11 px outline). Coaching pop-ups during drift and advice after the race have been removed. Racing results show the selected distance, finishing order and split times, with session bests scoped by circuit/version/lap count. Time Trial ranks fastest laps and stores records by circuit/track/physics/compiler version, independently of session length.

The nine current courses are listed below. Older expansion documents record proposals; the registered source and generated rules are authoritative.

## Select a circuit

In race setup, choose **Newport Island**, **Launchsite**, **Golden Gate**, **Santa Monica**, **Grand Canyon**, **LA nights**, **Snowy Tahoe**, **Capitan Yosemite**, **San Diego Fleet** or **LAX** before drawing. Cards show gameplay artwork/map, name, difficulty and approximate length, without descriptive notes. See [venue expansion](docs/VENUE_EXPANSION.md), [Yosemite waterways](docs/YOSEMITE_WATERWAYS.md) and [scenery composition](docs/SCENERY_COMPOSITION.md) for recent changes.

The selected circuit is remembered with names, paint and lap count. A deliberate circuit change discards every previous plan, ready state and race; names, paint and distance remain. Race session bests remain separate by circuit/version/lap count; Time Trial lap records are independent of lap count. Old one-circuit saved preferences migrate to Coastal Launch. A direct local link is `http://localhost:5173/?circuit=orbital-launchyard`.

Circuit metadata lives in `src/content/circuits.ts`, physical Orbital geometry in `src/core/tracks/orbital.ts`, and biome dispatch in `src/presentation/scenery.ts`. Spaceport materials/lighting are centralized alongside the other presentation settings in `themes.ts`. The scene changes reuse one WebGL engine and dispose previous scenes. Physical Safari and sustained mobile performance remain pending.

See [Golden Gate city and drawing guide](docs/GOLDEN_CITY_DRAWING.md) for gate tolerances, lap blending, supported city placement and bridge exceptions. The [latest venue-signature pass](docs/VENUE_SIGNATURES.md) documents Newport's 351.4 m enlarged loop, Santa Monica's 32 m wheel and timber landing, stronger venue artwork and warmer LA lighting.

Launchsite now includes an optional manually activated Hop service lane. See [heavier flight and shortcut tuning](docs/HEAVY_HOP.md).

### LA nights

The sixth circuit adds original neon-lit downtown scenery, an optional storm-channel jump and a hidden manual-Hop backlot lane. Open `/?circuit=la-nights`. See [LA nights](docs/LA_NIGHTS.md) for route and art details.

Capitan Yosemite adds an original granite valley with packed-earth climbs, a natural creek jump, ranger lodges, pine groves, a waterfall and mist. See [the circuit guide](docs/CAPITAN_YOSEMITE.md).

The latest [large attractions](docs/ATTRACTIONS.md) add venting launch vehicles, a connected amusement pier, bridge hangers, resort equipment and a taller downtown skyline.

## Collection and native production kit

Collection adds independent Finish/Clean/Rival medals, four cosmetic finishes, driver badges and Pacific/Frontier/Fleet Cup presets. Progress is shared locally by human seats and does not sync between browsers, devices or app installations. All original six paints remain unlocked, with stainless steel first/default. See [progression rules](docs/PROGRESSION.md) and the [verification report](docs/FLEET_PRODUCTION_TEST_REPORT.md).

Run `pnpm bake:production` to export/check the original native art kit into ignored artifacts. The nine previous venue layouts and handling are preserved; named naval deck contracts use physics 19/compiler 20. New features reach the public testing site only after the pushed main build passes the Pages workflow.
