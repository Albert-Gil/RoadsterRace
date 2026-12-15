# Keep the screen awake in the foreground

Status: on 2026-12-14 the owner approved IOS-03 for GitHub Pages and IOS-01 for the installed Capacitor app. **IOS-03 implemented 2026-12-14** (`src/app/screen-wake-lock.ts`; deployment and public-smoke results are in the [handoff](../../../AI_HANDOFF.md)); IOS-03.1 failed in both web modes on 2026-12-15; IOS-03.2 (owner-approved correction) was implemented 2026-12-15 ([behavior](#ios-032-correction-implemented-2026-12-15)) and deployed (commit `a398f82`, [run 49527178648](https://github.com/Albert-Gil/RoadsterRace/actions/runs/49527178648), `deploy` and `public-smoke` success, checked by the PM 2026-12-15); **IOS-03.3 passed in both web modes on 2026-12-15 (owner report)**, which closes the IOS-03 web work. **IOS-01 implemented 2026-12-14** (`SceneDelegate.swift`; commit and IPA workflow run in the handoff); IOS-01.1 foreground behavior passed on IPA #364 on 2026-12-15; remaining lifecycle checks accepted by the owner on 2026-12-15; IOS-01.1 closed by owner disposition. IOS-02 remains proposed for Unity at U5.

## Acceptance

- While RoadsterRace is the active foreground app, the OS idle timeout must neither dim the display nor put the phone to sleep or auto-lock it. The policy applies at launch and after returning to the app, across Home, setup, drawing, waiting, countdown, racing, pause and results.
- Restore the normal OS idle policy when RoadsterRace becomes inactive or moves to the background. Manual side-button lock, app switching and system interruptions continue to work. Do not change the user's device-wide Auto-Lock setting.
- Scope includes the installed Capacitor iOS app, its Unity replacement for iOS/iPadOS, the later Android export and the temporary GitHub Pages client.
- The sideloaded Capacitor app uses the native iOS idle-timer policy and has its own device verification. Completion of the hosted client task does not satisfy IOS-01 or IOS-01.1.
- The hosted client uses the browser's Screen Wake Lock capability while visible, including in a Safari tab and when launched as a Home Screen web app on supported iOS versions. The browser or OS can deny or revoke the lock. A failed request leaves play and navigation available.

## Tasks

| ID | Work and allowed files | Role | Exit gate |
| --- | --- | --- | --- |
| IOS-01 | Apply the native UIKit idle-timer policy in the Capacitor app lifecycle under `ios/App/App/` (use the existing app/scene lifecycle). Update [iOS app documentation](../../IOS_APP.md) for the behavior and IPA verification. | Developer | The policy is applied on activation and released on deactivation/background. `pnpm typecheck`, `pnpm test`, `pnpm build` pass and the unsigned iOS workflow produces a fresh IPA. Record the commit and workflow run. |
| IOS-01.1 | Install that IPA and run the iPhone procedure below. Record evidence in this plan. Depends on IOS-01. | Owner | The positive foreground, negative background and reactivation checks pass on the iPhone 16 Pro Max. |
| IOS-02 | Implement the same policy in the Unity mobile app lifecycle using `Screen.sleepTimeout` under `unity/` and document it in `unity/README.md`. Schedule with [U5 Apple beta](native-unity-migration.md#migration-packages-and-gates). | Unity | The policy is set at launch and on resume and restored on loss of active state. Applicable Unity lifecycle tests and an iOS build pass, along with the repository handoff checks. Record the tested build. |
| IOS-02.1 | Run the same procedure on the Unity iPhone build. Check iPad on hardware when the U5 device matrix is available and keep that result separately pending until tested. Record evidence in this plan. Depends on IOS-02. | Owner | Physical iPhone evidence is recorded for U5. The iPad result is recorded against the U5 device matrix when available. |
| IOS-02.2 | Run the same procedure on a physical Android phone when the U7 export is ready. Record evidence in this plan. Any failure goes to the Unity role before Android release. | Owner | The Android build passes the foreground, background and reactivation checks. |
| IOS-03 | Add a Screen Wake Lock lifecycle helper for the HTTPS GitHub Pages client in `src/app/` and wire it through `src/main.ts`. Add focused coverage in `tests/unit/` for visibility and unsupported, denied or revoked locks. Request a screen lock while the page is visible, release it on hide or teardown and request it again on return. Keep the game usable whenever the browser cannot grant a lock. | Developer | `pnpm typecheck`, `pnpm test`, `pnpm build`, `pnpm test:legacy` and applicable browser checks pass. GitHub Pages deployment and public smoke pass. Record the deployed commit for IOS-03.1. |
| IOS-03.1 | On the same iPhone 16 Pro Max, run the physical procedure against the deployed GitHub Pages build in a Safari tab and as a web app launched from the Home Screen. In Safari also switch to another tab, then return. Record each mode separately in this plan. Depends on IOS-03. | Owner | Supported Safari keeps the screen awake while RoadsterRace is visible. The screen can auto-lock when RoadsterRace is hidden and stays awake again on return. Manual lock still works. |
| IOS-03.2 | Diagnose and correct the web wake lock in `src/app/`, with minimal wiring in `src/main.ts` and focused `tests/unit/` coverage. Inspect secure context, API support, activation, rejection and release; provide opt-in on-device diagnostics (including build, current lock state, reason for failure, visibility and activation). Test acquisition on trusted touch/pointer release or click, recovery after foregrounding, and bounded retry after denial or revocation; keep at most one lock and in-flight request. Avoid retrying while hidden and preserve manual lock, input ownership and normal background idle. No native, simulation or networking changes. | Developer | Typecheck, unit, build, legacy and applicable browser tests pass; regressions cover the activation and retry paths, hidden/late requests and unsupported API; Pages deployment and public smoke pass. Report root cause if established, otherwise limitations. |
| IOS-03.3 | Repeat IOS-03.1 against the corrected deployment on the iPhone 16 Pro Max, including Safari and the Home Screen web app separately; capture diagnostic output on failure. Depends on IOS-03.2. | Owner | Physical foreground, tab/background, manual lock and reactivation checks pass separately in both modes; do not infer acceptance from desktop browser tests. |

## Physical evidence — 2026-12-15 (owner report)

| Task / environment | Evidence | Result |
| --- | --- | --- |
| IOS-01.1 — iPhone 16 Pro Max, installed Capacitor IPA #364 | Owner reports “capacitor works, does not go to sleep”. Foreground screen stays awake. | Foreground PASS (reported); individual phase durations, background idle, manual lock and reactivation not yet confirmed. |
| IOS-01.1 — installed Capacitor app, final owner approval | Owner approved the full queue row on 2026-12-15, including background, manual lock and return. No additional build, timeout or per-phase observations supplied. | Closed — owner approval |
| IOS-03.1 — iPhone 16 Pro Max, Safari tab | Owner reports the screen still goes to sleep. Latest verified web deployment before the report: #384, `3e866c6` (actual loaded build not independently verified). | FAIL |
| IOS-03.1 — same phone, Home Screen shortcut / web app | Owner reports the same failure when launched from the Home Screen. | FAIL |
| IOS-03.3 — Safari tab | Owner reports all four checks passed: foreground, background/tab switch, manual lock and return. Retest of the IOS-03.2 correction (`a398f82`); loaded build not independently verified. | PASS (reported) |
| IOS-03.3 — Home Screen web app | Owner reports all four checks passed: foreground, background, manual lock and return. Retest of the IOS-03.2 correction (`a398f82`); loaded build not independently verified. | PASS (reported) |

For IOS-03.3 the owner confirmed the checks as a group; phone model, iOS version, Auto-Lock setting, intervals and a diagnostic log were not supplied. The pass does not prove the probable cause below. The next paragraph describes the earlier IOS-01.1 and IOS-03.1 reports.

iOS version, exact observed intervals, Auto-Lock setting, Low Power Mode and actual web build label were not supplied in the result. No detailed device logs are available. Root cause is unconfirmed: initial requests before activation, pointerdown-only throttled retries, silently discarded errors and revocation without immediate reacquisition are investigation targets, not proven Safari causes. On 2026-12-15 the owner explicitly approved corrective changes. Keep the working Capacitor implementation untouched. Keep the correction small because the web client is temporary; do not add media-based hacks, service workers or external dependencies without separate approval.


## IOS-01 behavior and limits (implemented 2026-12-14)

- `SceneDelegate` sets `UIApplication.shared.isIdleTimerDisabled = true` in `sceneDidBecomeActive` and `false` in `sceneWillResignActive` and `sceneDidEnterBackground`. The app uses scenes, so the `AppDelegate` lifecycle stubs are not called and carry no policy.
- The policy covers every screen and phase while the scene is active. Inactive states (calls, Control Centre, app switcher), the background and manual lock return to the normal OS idle policy. The device-wide Auto-Lock setting is never changed.
- Evidence: `tests/unit/ios-idle-timer.test.ts` guards the source (Swift cannot be compiled on Windows); the unsigned IPA workflow compiles it. IOS-01.1 is closed by owner approval; see the dated evidence above.

## IOS-03.2 correction (implemented 2026-12-15)

**Probable cause (from source, not confirmed on the device).** WebKit's `main` source (`WakeLock.cpp`, `LocalDOMWindow.cpp`, read 2026-12-15) refuses the lock with `NotAllowedError` unless permission was granted or the page had a user activation in the last 5 s; after one grant it remembers it for that page. The request at load therefore fails. The old retry ran on `pointerdown`, which the HTML standard does not count as activation for touch, and its 5 s throttle also skipped taps soon after the failed request. The iPhone's iOS version was not checked against that source.

- Requests follow `pointerup`, `touchend` and `click` (passive, capture), at most 3 per 5 s. A tap made while a request is in flight is used once that request is refused.
- A refused or revoked lock is retried after 1, 5 and 15 s, only while the page is visible; then a tap or a return to the page is needed. Returning, or losing a lock held for 60 s, starts the retries afresh. Hiding the page cancels any waiting retry. There is still at most one lock and one request in flight.
- **Diagnostics:** Settings › Touch test shows the lock state, the reason for the last failure, the build, visibility, activation and the newest two events. **Copy log** copies the last 20 events with times.
- **Limit:** after a fresh load in Safari the screen may still sleep until the first tap. The browser or OS may still refuse or revoke the lock.
- Evidence: `tests/unit/screen-wake-lock.test.ts` (a Safari-like browser, retry limits, revocation, hidden and late requests, missing API) and a Chrome run of the built site with a simulated Safari refusal at four phone sizes (lock held after the first taps, no page errors, no overlap on the Touch test screen). Desktop tests do not prove the iPhone result: that is IOS-03.3 (passed 2026-12-15, owner report).

**To repeat the check:** load the current build, tap once, then run the procedure. If the screen sleeps, open Settings › Touch test, tap **Copy log** and send the text.

## IOS-03 behavior and limits (implemented 2026-12-14; retry rules superseded by IOS-03.2)

- `installScreenWakeLock()` runs once at start-up (`src/main.ts`). It requests a `screen` lock while `document.visibilityState` is `visible`, on every screen and phase, and holds at most one lock and one in-flight request.
- It releases the lock on `visibilitychange` to hidden and on `pagehide`, and requests again on `visibilitychange` to visible and on `pageshow` (back/forward cache). A lock that arrives after the page was hidden is handed straight back.
- A lock the browser revokes is dropped without an immediate retry. A denied or failed request is never retried in a loop: the next visibility change retries, and a touch retries at most once per 5 s (some browsers grant the lock only after user activation). The touch listener is passive and never changes touch handling.
- Unsupported browsers (no `navigator.wakeLock`) and insecure contexts do nothing; play and navigation are unaffected. Manual lock and the normal background idle policy are the browser's and are untouched. The device-wide Auto-Lock setting is not changed.
- Limits: the lock only lasts while the page is visible, and the browser or OS (for example Low Power Mode or low battery) may deny or revoke it. In the sideloaded Capacitor app the web view may or may not expose the API; IOS-01 provides the native policy there.
- Evidence 2026-12-14: 14 unit tests (`tests/unit/screen-wake-lock.test.ts`), plus a throwaway Chrome run against the built site (acquire at load, release on hidden, a single new lock on visible, no page errors). The subsequent physical check failed in both modes; see the dated evidence above.

## Physical procedure

1. Use an unplugged device and a finite Auto-Lock or screen timeout, such as 30 seconds. Record device model, OS version, build and timeout. Confirm the unmodified OS policy with the app backgrounded and the device left idle on its Home Screen.
2. Open RoadsterRace. Leave it untouched for longer than the configured timeout, plus a 15-second margin, on Home, at the drawing or waiting screen, during a race long enough to observe the full window, and at Pause or Results. Pass if the screen stays lit and unlocked in each state. Record the actual intervals and pass/fail.
3. Background the app and check that the device again follows its idle timeout. Manually lock the phone while RoadsterRace is active, unlock it and return to RoadsterRace. Repeat one foreground idle check to confirm the policy is reapplied. Restore the tester's prior timeout after the run.

Implementation references: [UIKit idle timer](https://developer.apple.com/documentation/uikit/uiapplication/isidletimerdisabled), [Unity Screen.sleepTimeout](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Screen-sleepTimeout.html), [Screen Wake Lock API](https://developer.mozilla.org/en-US/docs/Web/API/Screen_Wake_Lock_API) and [WebKit Home Screen support](https://webkit.org/blog/16574/#web-api).
