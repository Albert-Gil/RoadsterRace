# Private Duels beta

Multiplayer offers a same-device race and a private room. In a room, each human driver uses one device. The host can choose up to six seats on Newport Island and Golden Gate. Other offered circuits currently allow four. The host selects Newport Island, Golden Gate or Santa Monica and one to six laps (2 by default, as on Race Setup) (the other seven circuits — San Diego Fleet, Launchsite, Grand Canyon, LA Nights, Snowy Tahoe, Capitan Yosemite and LAX — only when the server lists them in `DUEL_EXTRA_VENUES`, comma-separated ids `san-diego-fleet,orbital-launchyard,canyon-south-rim,la-nights,snowy-tahoe,capitan-yosemite,lax`: `/health` lists the enabled venues and the app offers only those. Each stays off until `/stats` shows the free server can run it; the weighted room limit then admits it (`server/capacity.ts`). Every one has a room-versus-local equivalence test, `tests/unit/duel-venues.test.ts`, and a reference race; Snowy Tahoe, Capitan Yosemite and LAX also race two browsers to Results, `tests/duels/venues.spec.ts`), and changes both in the lobby. After a race the host's main button on Results is **Change circuit**: everyone returns to the lobby with their seats, names and paints, lines and votes are cleared, the room accepts new drivers again, and the host picks the next circuit and laps. The invite address keeps its room code and creation stamp; its circuit hint follows the room's current circuit, so Share invite and Copy link hand out the current address. The host can toggle **Remove driver**, select a driver’s card, and confirm with **Yes, remove**. The mode stays active while there are eligible drivers. It also works for Away seats. Removing a driver immediately revokes seat and transport reconnect access. A connected guest sees **Removed from room** with a single **Home** action. A running car is withdrawn and its slot leaves the roster before the next race. Open the invite or enter its code, draw privately, then lock in. The shared countdown begins once every driver has a valid line. The race menu leaves the shared clock running. Results show the same standings to everyone. Race again on the same circuit is the second choice: remaining drivers vote Race again or New lines; once everyone still connected has voted, any New lines vote starts a fresh drawing round (the same rule as same-device play, `src/core/rematch-vote.ts`). Votes can change until then. Online races do not award local medals, records or challenge stamps.

Rooms use a full-screen paddock led by the circuit's artwork (`src/duels/paddock.ts`, decided by the DOM-free model in `src/duels/screen.ts`): numbered player cards with name, painted car preview and status (Joined, Drawing, Sending line, Ready, Reconnecting; ranks, times and votes on Results), open seats, the room code with Share invite and Copy link, and the host's circuit cards and lap buttons (guests see them read-only). The create/join screen and the room use the Race Setup frame and its parts (`src/presentation/setup-parts.ts`): numbered sections, circuit cards with artwork, lap buttons, the driver card with paint swatches, and a footer with the summary and the main button. Cards update in place by seat, and circuit cards are rebuilt only when the offered circuits change, so the focused control survives another driver joining; the press guard advances only when the screen itself changes. Your own drawing uses the full screen; after you lock in, the paddock returns. While a device's circuit is still loading in a racing room it shows Loading circuit and then joins the race where it is (no replayed start). The race menu and a dropped connection during a race are compact notices over the race, which keeps running. The scene is not drawn while the paddock covers it, and resumes as the paddock fades out (180 ms; no fade with reduced motion). On a device's first rooms, short dismissible tips explain inviting, private lines, Hop and Thrust, and the rematch vote (never during a race; remembered per device; Settings → Online race tips shows them again; `src/duels/coach.ts`). Development and duel-test builds accept `?duelSceneDelay=ms` to hold a round's scene as loading (`tests/duels/paddock.spec.ts`).

Players join with their saved profile. Either driver can then edit their name and paint in the lobby and select **Save driver**. The room shows the updated card on every device, and the submitting device remembers the confirmed choice. The assigned seat remains the same when reconnecting.

## Grand Prix results

Each round ends with the race podium and Grand Prix standings. **Skip recap** hides the podium on that device for the current round. The earned points, standings and driver results stay visible. The host's Next race action and the intermission timer continue while the recap is open. The final race has the same optional recap and keeps the championship standings available.

## Production seat capacity

On 2026-12-06 Gate B found that neither circuit qualifies on the Free instance ([results](benchmarks/2026-12-06-gate-b-six-seat-render.md)), and the owner returned both to four seats: `DUEL_MAX_SEATS` was removed from the Render service, and public health showed `maxSeats` 4 and four seats on every circuit (revision `d7f81f5`). History: On 2026-12-03 the owner approved `DUEL_MAX_SEATS=6` on the existing Render service before Gate B qualification. [Verified deployment](https://dashboard.render.com/web/srv-dc3ba41ksfps739k2770/deploys/dep-dc8vhju7bikc739v6gog) and [public health](https://roadster-race-duels.onrender.com/health) showed protocol 11 at `b945e838`, six seats on Newport Island and Golden Gate, and four seats on the other five offered circuits. The release at `1cc3a98` retained those limits, as verified against public health. Circuit weights and existing room admission rules still apply. The owner approval covers six seats. The qualification plan still tracks the outstanding workload, soak and device evidence.

## Run locally

Use Node 24 and the pinned pnpm. Install with `pnpm install --frozen-lockfile`. Run `pnpm duel:build`, then `pnpm duel:serve` in one terminal and `pnpm dev --host 0.0.0.0` in another. Development clients use port 2567 on the device hosting the game. For a different address, set `VITE_DUEL_SERVER` to the room service's HTTPS origin before starting Vite or building. Keep the website and room service independently deployable.

## Internet test

1. Deploy the repository's Render Blueprint (`render.yaml`) to a free Oregon web service. The health endpoint is `/health`. Keep the service on free compute for this beta.
2. Set the GitHub Actions repository **variable** `ROADSTER_DUEL_SERVER` to the assigned public HTTPS origin. The existing verified Pages workflow embeds it when building the site. Use the assigned origin even if Render appends a suffix to the service name. No Render credentials belong in the game or its repository.
3. Copy the room service's Deploy Hook URL from Render Settings to the GitHub Actions secret `RENDER_DEPLOY_HOOK_URL` in the `github-pages` environment. Render's independent auto-deploy is off. The server build writes `dist-server/contract.json`: a hash of every source module in the server bundle plus the lockfile (`server/contract.ts`). `/health` reports that contract with the protocol, physics, compiler and track versions. After verification, the Pages workflow builds the same contract and calls Render only when the live contract differs, then waits for `/health` to report it before publishing. Website-only releases therefore keep live rooms. Handoff and documentation-only pushes skip the testing-site workflow. A verified release can still publish after those pushes if its build inputs match main. Changes outside the handoff and docs require a fresh verified release. Without `ROADSTER_DUEL_SERVER` the build hides Private Duels and the website publishes alone. With it, a live server that is outdated or cannot be verified is deployed through the hook first; if the hook secret is missing or invalid, the release **holds** (the workflow fails and Pages is not published) rather than shipping a game the live server cannot serve. If a requested server update never becomes healthy, the website also waits for a successful retry (`tools/duel-release.ts`). After publishing, the `public-smoke` job opens the public site in a fresh browser, waits for the released build (`<html data-build>`), creates a Newport Island room, joins it from a second browser and leaves; a failure fails the run (`tools/public-smoke.mjs`; run it by hand with `node tools/public-smoke.mjs --url <site>`). Revert and release from `main` to roll back both services together.
4. Check the first join after idle, an active two-device race and a reconnect from cellular. A sleeping free instance may take about a minute to start. A process restart closes its rooms. One free instance stores sessions in memory, without accounts or a database.

## Enabling San Diego Fleet

Fleet duels are built, tested in CI (`tests/unit/private-duels.test.ts`, `tests/duels/fleet.spec.ts`) and hidden until the room server sets `DUEL_EXTRA_VENUES=san-diego-fleet`. Enable it only after a real-device test passes:

1. Steps 1–3 above are done and `/health` reports the current contract.
2. In Render, add `DUEL_EXTRA_VENUES=san-diego-fleet` temporarily (Render restarts the service; live rooms close). `/health` must list `san-diego-fleet` under `venues`.
3. Four real devices, at least one iPhone in Safari on cellular (Wi-Fi off) and one in portrait: create a Fleet room, 1 lap; everyone joins from the shared invite.
4. Draw: one main route, one route through each support-ship shortcut, one deliberately slow line. Lock in. Check each preview shows the amber ramp rings for a slow line, and nobody sees anyone else's line.
5. Mid-drawing, lock and unlock the iPhone, or switch it to another app for 10 s, then return: the drawing board comes back.
6. Race: press Hop at a support-ship lip. Watch flights and a missed landing on another phone: the car rises and lands on the decks, and a missed landing recovers once, without flicker or a car hanging in the air.
7. Results show the same standings and times on every device. Vote **Race again**, finish a second race, then **New lines**: everyone draws fresh with no old lines shown.
8. Note any failure with the device, network, step and room code. If all pass, keep the variable; otherwise remove it (Fleet disappears from the pickers on the next app open).



The Colyseus server runs one existing LocalRace per room at 60 Hz. Clients submit the combined sector stroke once, in metres and elapsed milliseconds. The server uses the ordinary route compiler including off-road hazards. Other drivers receive readiness only. All four cars are rendered from shared 20 Hz reports. Other cars are drawn 100 ms behind the server, interpolated by tick and snapped across recovery. A missing snapshot coasts along the last segment for at most 50 ms (`OTHER_EXTRAPOLATE_MS`), then holds, so a late or bunched packet still moves the field. Your own car is drawn where the room will be when a press sent now arrives: the newest server pose moved along your own line by the frame's age plus twice the measured one-way delay (from command round trips), at most 200 ms ahead. The car is located within its current section of the line (never a neighbouring deck) unless a point elsewhere on the line is clearly closer (more than 4 m), the lead stops at each takeoff lip until the room reports the flight, the flight itself is drawn from the newest authoritative pose, and recovery and the finish fall back to the buffer. Landing back into the lead is taken at once. While the car is already grounded, a predicted distance the room has not reached is eased onto the next pose over 1.5× the time needed to cover the gap, so the car does not surge, stop, or step; it waits only when that target stops (`src/duels/own-car.ts`). Each measured press in the latency spec reports the display state (mode, catching up, route distances, lead). Input feedback is local, and the server decides whether a Hop or Thrust actually fires.

Protocol 12 is defined in `src/duels/protocol.ts` (protocol 12, 2026-12-06: contact rules v2, so every seat must run the same car-contact rules; frames as in protocol 2; protocol 3 changed room codes to words; protocol 4 added private ability results, typed errors, word-and-digit codes and invite stamps; protocol 5 added the host's `lobby` message on Results). Each car in a frame is a flat array of integers (`carCodec`): positions and elevation in centimetres, angles in milliradians, times in milliseconds, booleans as 0/1 and enums as indexes. Thrust and Hop readiness are not broadcast; each seat receives its own through a `cooldowns` message when it changes. Protocol 2 frames are about 3x smaller than protocol 1 (330 kB instead of 1.0 MB per player-minute in the benchmark). A Thrust or Hop pressed in the last countdown beat is held by the client and sent with the first racing frame; a press the server has not confirmed within 0.6 s shows a "missed" notice. X/Z are horizontal metres, elevation is metres upward, positive heading rotates clockwise from +Z in radians. One tick is 1/60 second. The host chooses room settings only. Each driver has a seat ID and a separate SDK reconnection credential, stored in the joining tab's session storage. The room code is one everyday English word and a digit from 2–9, such as TIGER7 (256 × 8 codes; `src/duels/codes.ts`), typed in any case; it is shareable and cannot reclaim a seat. Invite links also carry the room's creation stamp (`&since=`), so a link made for an earlier room that reused the code says the invite has expired; a typed code joins normally. Ten failed joins a minute from one address are refused for a minute (`server/join-limiter.ts`). Plain-word, six-character and 9–10-character codes from earlier releases say the invite is outdated. The lobby offers **Share invite** (the system share sheet, where available) and **Copy link**. An invite in the old 10-character format explains that it is outdated. When the Private Duel screen opens, and again before joining, the client compares `/health` versions with its own (a server that reports no protocol at all counts as outdated). If either side is ahead, the screen shows **Online play is updating**: Create and Join stay disabled, the invite and saved seat are kept, and `/health` is rechecked every 3 s for up to 15 s (`src/duels/compatibility.ts`). Then it offers **Reload game** when a newer website build is deployed, otherwise **Try again**. It never reloads during drawing or racing. 

A server that confirms a previous race has ended removes its **Rejoin** shortcut and offers Create or Join for another race. An expired reconnect token falls back to the device’s held seat key when available. Network failures keep the saved seat and offer **Try again**. The matchmaker uses standard HTTP statuses through the hosting proxy so missing rooms and expired tokens reach the client as distinct errors.

| Message | Meaning |
|---|---|
| Join/create options | Protocol, physics/compiler versions, supported track versions, name, paint and, from an invite link, `since` (the room's creation stamp). A version mismatch fails with `version-mismatch`; a stamp for an earlier room fails with `invite-expired`. |
| `driver-profile` | The server advertises `driverProfiles` in the room view. A connected driver can submit `name` and `paint` for their own seat in the lobby. Accepted changes arrive in the next room view. |
| room | Round number, lobby/preparing/drawing/staging/countdown/racing/results phase, circuit/version, laps, host, seats with connection, readiness, withdrawal and vote, and `created` (seconds). |
| start / line | The host starts round preparation or drawing. Each seat submits its own round number and ordered [x, z, timeMs] samples. The server records full submissions against the room deadline before compiling them on one shared worker. Every driver gets the whole drawing window, 30 s plus 5 s for loading (owner 2026-12-09), however early the others or the host submit; the race starts early only when every line is in. The B35.3 shared five-second final window is off on the room server (`finalDrawingWindow:false`), so `finalDrawing` is not sent. At the cutoff, queued valid lines can still finish validation. The cut-off stroke delivery path remains available during its existing grace. |
| `drawing-ready` | With `drawingPreparation: 1` in every eligible seat’s join options, `room.preparation` identifies the attempt, target circuit and ready seats. After loading and intro, each driver sends `{round, attempt}`. A fresh 30-second drawing window opens when everyone is ready or when at least two seats are ready at the 10-second cutoff. Late seats sit out. With fewer than two, the room returns to the originating screen for retry. Mixed-capability rooms retain the previous drawing flow. |
| ability | Round, increasing per-seat sequence (restarting with each round), most recent observed simulation tick and ability. Commands from another round are dropped. Valid input takes effect on the next legal simulation step. |
| ability-result | To the sending seat only: `{round, sequence, ability, outcome, tick}`. `fired`, `recharging` and `unavailable` are decided at the fixed step that applies the rules; `too-late` (outside the 60-tick window, or not racing) and `duplicate` (an old sequence, or that ability already queued) on receipt. Hop and Thrust pressed together get one reply each. Players see only the usual button and recharge feedback; outcomes, unconfirmed commands (no reply in 1.5 s) and the display error at each press live in development diagnostics (`window.__roadsterDuel.commandLog`). |
| error | To one seat: `{category, reason, detail?}` with category `drawing` (back to your retained line), `lobby` (stays in the lobby) or `connection`, and a stable reason code from `src/duels/errors.ts`. Create/join failures use the same codes in their ServerError message; the client never shows raw SDK text. |
| frame | Round, authoritative tick, countdown ticks remaining, car rows in `carCodec` order, standings as [player, rank, progress cm, finished, finish ms] and events since the previous broadcast. |
| cooldowns | To one seat only: its round, hopReadyAt and thrustReadyAt (s), sent when they change and on sync. |
| sync / ownLine | After joining or reconnecting, request the current view, latest frame and only that seat's accepted line and last accepted input sequence. |
| rematch | **Restart** votes to race the same lines again. The protocol also accepts legacy redraw votes. The next round gets a new identity, grid and cooldowns. |
| lobby | Host only, on Results: `{round}` of the results on screen. Everyone returns to the lobby (drivers who left drop out; seats inside their reconnect window stay), lines, votes and readiness are cleared and the room accepts joins again. |

A dropped connection has 30 seconds to reclaim its seat. Its car follows the locked line without new inputs. A withdrawn, unfinished racer receives DNF and leaves contact. A finished driver keeps their finishing time. Local play runs without a room service.

When a driver reloads an invite, the saved credential reclaims the seat before the browser starts the 3D circuit. Once the scene is ready it requests the current round, the driver's own line and the latest standings, including a result reached during loading. Choosing Home explicitly releases the seat and clears its credential.

The transport pings every ten seconds and tolerates six unanswered pings. This lets a connected browser finish a slow graphics upload. A silent network loss can therefore take about a minute to detect. Once the socket closes, the room gives the driver its usual 30 seconds to reconnect.

A future Unity client can use the Colyseus C# SDK to consume the same messages. `tests/fixtures/duel-reference.json` contains actual timestamped lines, command ticks, car checkpoints, contacts, flight/recovery events and finishing order. The three reference races are renderer independent. Run `pnpm exec vitest run tests/unit/duel-reference.test.ts` to check them, and regenerate deliberately with `node --experimental-transform-types tools/duel-references.mjs` when the contract or physics changes.

## Roadster Radio

The room server offers Radio for the whole life of an open room: lobby, drawing, racing and Results (owner
2026-12-09; it was lobby and Results only). One `radio.generation` lasts until the room closes or the provider fails,
so phase changes keep every connection and mic choice. A visible client automatically joins it in listen-only mode. `voice-join` takes `{generation, request}` and `voice-leave` takes `{generation}`. `voice-mic`
takes `{generation, enabled, attempt}` for the sender only. The grant echoes `request`, and an enabled mic ack
echoes `attempt`. `voice-mute` takes `{generation, target}` for the host, with `target` equal to a seat ID or `all`.
Each new seat starts muted. While the paddock is away (drawing, staging, countdown, racing), a round mic button in
the top-right corner mutes and unmutes, with a ring while another driver talks; the game mix ducks about 7 dB under
their voice. The mic publishes mono speech at up to 24 kbps with silence suppression and no redundancy, so voice stays
small beside the race frames. After a successful unmute, the device remembers that seat's mic choice. After reconnecting, Radio restores the mic only when the browser reports permission is
already granted. When the browser would ask, or cannot report permission, tap **Mic** to start capture.
Safari users who want automatic restore can set **Microphone → Allow** for this website in Website Settings.
Muting yourself or receiving a host mute clears the mic choice. Seat badges show each connected driver's mic state
and highlight the current speaker. Closing the room or backgrounding the app stops local capture and playback.

`VOICE_PROVIDER=livekit` enables the server adapter with `LIVEKIT_URL`, `LIVEKIT_API_KEY` and `LIVEKIT_API_SECRET`.
Keep the API key and secret server-side in Render. `/health.voice` reports only `livekit` or `off`. The owner approved
public activation on 2026-12-02 (America/Los_Angeles). The public room service flag is `VOICE_PROVIDER=livekit`, and
`https://roadster-race-duels.onrender.com/health` reported `voice: livekit` on revision `eb9fc7e` with `maxSeats` 4
(rechecked 2026-12-02, America/Los_Angeles). When the room closes, grant issuance stops before revocation
begins. If LiveKit removal fails, the room continues without fresh Radio grants until cleanup succeeds.

For the first B-voice check, run the two-browser smoke test from the repo in PowerShell 7. Playwright starts its
own local room server and site. The test connects through loopback and uses a synthetic Chromium microphone
with real LiveKit Cloud transport.
Use the test project's credentials. The prompts keep the key and secret out of command history.

```powershell
$env:ROADSTER_LIVE_VOICE_TEST = '1'
$env:LIVEKIT_URL = Read-Host 'LiveKit project WebSocket URL'
$env:LIVEKIT_API_KEY = Read-Host 'LiveKit API key' -MaskInput
$env:LIVEKIT_API_SECRET = Read-Host 'LiveKit API secret' -MaskInput
try {
    corepack.cmd pnpm exec playwright test --config playwright.duels.config.ts tests/duels/radio-live.spec.ts --reporter=line
} finally {
    Remove-Item Env:ROADSTER_LIVE_VOICE_TEST, Env:LIVEKIT_URL, Env:LIVEKIT_API_KEY, Env:LIVEKIT_API_SECRET
}
```

The smoke test checks first-entry mute, remote audio, host mute-one and mute-all, local cutoff, and restoring the
mic choice after returning and on Results. For the isolated hosted room server, set `ROADSTER_LIVE_VOICE_STAGING=1`
and run the same Playwright command from an up-to-date checkout. That mode builds the isolated test client and
uses the hosted LiveKit configuration. On 2026-12-01 the owner ran
the original lobby-only smoke against `f929e15` with LiveKit Cloud and reported 1 passed (30.0 s).
After `48ce6cd` reached the isolated test services, the owner confirmed that Roadster Radio worked as intended.
The report covers functional behavior. The [eight-participant staging results](benchmarks/2026-12-01-b-voice-staging.md) record one Restart cutoff over the one-second release limit and a passing repeat.

Cutoff cleanup deletes the LiveKit room and requests per-identity revocation. A provider HTTP 404 is accepted for
cleanup. The manual **Roadster Radio connected cutoff (staging)** workflow records the connected cutoff only. The
[DeleteRoom restage](benchmarks/2026-12-01-b-voice-staging.md#deleteroom-restage-2026-12-01) passed one eight-player
connected run. Unused-grant and departed-grant acceptance require HTTP 200 administrative acknowledgements for
`DeleteRoom` and the explicit `RemoveParticipant`/revocation calls on the isolated LiveKit Cloud project (owner
revised 2026-12-02 America/Los_Angeles; the under-1-second acknowledgement gate is dropped). The client stops Radio
on `freeze` and restores the seat's mic choice after a visible bfcache `pageshow` when permission is granted.

Open the [Safari staging build](https://roadster-race-radio-safari-test.onrender.com) on both devices and check
that the [staging room service](https://roadster-race-radio-test.onrender.com/health) reports `voice: livekit` and
the expected protocol and revision. For the installed app, run [iOS test app (unsigned IPA)](https://github.com/Albert-Gil/RoadsterRace/actions/workflows/ios.yml)
manually with `https://roadster-race-radio-test.onrender.com` in `duel_server` and use the [iOS app guide](IOS_APP.md)
to install the artifact. LiveKit credentials stay on the test room service.

On two physical devices, check audible playback, permission denial, deafen and volume, backgrounding,
Bluetooth, cellular and mic-choice restoration in hosted Safari and the iOS app. Check that a muted seat remains
muted and an unmuted seat restores after Results and after returning to the foreground. Repeat the cutoff in Single Race and
Grand Prix. Record the device, OS/browser version and outcome for each check. For provider outage, use the isolated
LiveKit project to verify the lobby can still start drawing, two drivers reach Results and no local mic remains
active. Record how the outage was induced to distinguish a provider failure from a single device losing network.
The owner confirmed the remaining device checks and approved public activation on 2026-12-02 (America/Los_Angeles).

### Remaining Radio release tasks

| ID | Task | Owner and dependency | Done when |
| --- | --- | --- | --- |
| B24.1 | LiveKit revocation evidence | Engineering, isolated LiveKit project | **Passed (revised requirement, owner 2026-12-02 America/Los_Angeles).** `DeleteRoom` and explicit unused/departed `RemoveParticipant` calls returned HTTP 200 on the isolated Cloud project (`cffd014`, acks 1,390–1,434 ms). The under-1-second acknowledgement gate is dropped; LiveKit offers no cross-region timing guarantee. Do not chase a new sub-second unused-grant ack. [Evidence](benchmarks/2026-12-01-b-voice-staging.md#b241-provider-revocation-acknowledgements) |
| B25.1 | Physical Safari and iOS app | Owner, two devices on the staged build | **Passed (owner 2026-12-02 America/Los_Angeles).** Owner confirmed Single Race cutoff, Grand Prix cutoff, and the installed app, plus the earlier Safari Bluetooth, cellular, drawing voice cutoff, and mic-permission / deafen / volume / backgrounding / mic-restoration checks. [Evidence](benchmarks/2026-12-01-b-voice-staging.md#b251-owner-iphone-safari-checks) |
| B25.2 | Outage playability | Engineering, isolated service | **Passed.** Two real LiveKit Cloud clients stopped audio, reached Results and recovered after the app's cleanup requests received controlled 503s. [Evidence](benchmarks/2026-12-01-b-voice-staging.md#b252-livekit-cloud-staging) |
| B25.3 | Release decision | Owner, after B25.1 | **Approved and live (owner 2026-12-02 America/Los_Angeles).** Public flag is `VOICE_PROVIDER=livekit` on `roadster-race-duels` and in `render.yaml`. Recheck of `https://roadster-race-duels.onrender.com/health` reported `voice: livekit`, revision `eb9fc7e`, `maxSeats` 4. The first env deploy (`a43a096`) had reported `off` before the dashboard Cloud credentials were active. Secrets stay in Render, not in git. |

## Verification and capacity

Run `pnpm typecheck`, `pnpm test`, `pnpm test:legacy`, `pnpm build` and `pnpm duel:build`. Run `pnpm exec playwright test --config playwright.duels.config.ts` for independent browser sessions, mouse/touch drawing and reconnect/rematch. For Pages smoke, build with `VITE_BASE_PATH=/RoadsterRace/` and run `pnpm test:pages`.

`node --experimental-transform-types tools/benchmark-private-duels.mjs` measures simulation/serialization time and uncompressed snapshot payload per player-minute. It excludes TLS, WebSocket overhead, joins and drawings. On the development PC, four simultaneous four-car races used a median 3.25 ms per simulation step (95th percentile 4.97 ms); protocol 2 sends about 0.33 MB of snapshots per player per minute (protocol 1: 1.00 MB). At sixteen rooms the 95th percentile reached 18.44 ms, beyond the 16.67 ms step budget. Because Render Free provides 0.1 CPU, a process admits at most two rooms (`DUEL_MAX_ROOMS`, default 2) and their summed circuit weight must fit `DUEL_CAPACITY` (`server/capacity.ts`). A circuit's weight is its 4-car step time relative to Newport Island, measured on the development CPU until the live numbers replace it (`DUEL_WEIGHTS="lax=12,capitan-yosemite=10"`). The default budget (9.2) admits two rooms of any circuit offered before weights existed; it is the heavy circuits (Snowy Tahoe 8.9, Capitan Yosemite 9.6, LAX 11.2) that it limits. An idle process always admits one room. A host switching an open room to a circuit that no longer fits sees "too busy for that circuit" and keeps the current one.

`/stats` (no secrets, CORS open) reports uptime, `readyMs` (process start to listening, which includes a cold start), rooms by circuit, step median/95th percentile/maximum per circuit for the current minute and the last hour, and the time rooms fell behind real time. Each minute the server also logs one `duel-steps` JSON line per circuit. The release smoke check prints `/stats` in its log and job summary. Read it on the free service before raising a limit or enabling a heavy circuit with `DUEL_EXTRA_VENUES`. Opening the Multiplayer menu sends one background `/health` request (at most once a minute), so a sleeping server starts waking before Private Duel is chosen. The public menu shows Private Duel once its server origin is configured. Physical iPhone Safari, cellular handoff and iPad play require separate hardware verification.

`/stats.stallDiagnostics` provides 16 recent `duel-stall` records when the server lag monitor is enabled. Each record identifies the circuit, tick and slow phase. Step records separate wall time from main-thread CPU time. The records include overlapping V8 garbage collections and timestamped deltas for visible cgroup v2 CPU quotas and throttling. Missing counters are omitted and an unavailable reading window is `null`. The existing `DUEL_LAG_MONITOR=0` setting disables the diagnostic sampling as well.

Private room progress shows occupied seats in the lobby, server-confirmed lines during lock-in, and rematch votes on Results. A loading or reconnecting client shows indeterminate progress. Drawing and Resume release the modal immediately so the next tap reaches the canvas. The compact race menu keeps the race visible and explains that the car continues along its line. Resume and Escape both return to the live race. Leave room releases the seat.
