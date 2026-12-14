# Keep the screen awake in the foreground

Status: on 2026-12-14 the owner approved IOS-03 for GitHub Pages and IOS-01 for the installed Capacitor app. **IOS-03 implemented 2026-12-14** (`src/app/screen-wake-lock.ts`; deployment and public-smoke results are in the [handoff](../../../AI_HANDOFF.md)); IOS-03.1 (owner, physical device) is open. **IOS-01 implemented 2026-12-14** (`SceneDelegate.swift`; commit and IPA workflow run in the handoff); IOS-01.1 (owner, install the fresh Capacitor IPA) is open. IOS-02 remains proposed for Unity at U5.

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

## IOS-01 behavior and limits (implemented 2026-12-14)

- `SceneDelegate` sets `UIApplication.shared.isIdleTimerDisabled = true` in `sceneDidBecomeActive` and `false` in `sceneWillResignActive` and `sceneDidEnterBackground`. The app uses scenes, so the `AppDelegate` lifecycle stubs are not called and carry no policy.
- The policy covers every screen and phase while the scene is active. Inactive states (calls, Control Centre, app switcher), the background and manual lock return to the normal OS idle policy. The device-wide Auto-Lock setting is never changed.
- Evidence: `tests/unit/ios-idle-timer.test.ts` guards the source (Swift cannot be compiled on Windows); the unsigned IPA workflow compiles it. Physical behavior stays pending until IOS-01.1.

## IOS-03 behavior and limits (implemented 2026-12-14)

- `installScreenWakeLock()` runs once at start-up (`src/main.ts`). It requests a `screen` lock while `document.visibilityState` is `visible`, on every screen and phase, and holds at most one lock and one in-flight request.
- It releases the lock on `visibilitychange` to hidden and on `pagehide`, and requests again on `visibilitychange` to visible and on `pageshow` (back/forward cache). A lock that arrives after the page was hidden is handed straight back.
- A lock the browser revokes is dropped without an immediate retry. A denied or failed request is never retried in a loop: the next visibility change retries, and a touch retries at most once per 5 s (some browsers grant the lock only after user activation). The touch listener is passive and never changes touch handling.
- Unsupported browsers (no `navigator.wakeLock`) and insecure contexts do nothing; play and navigation are unaffected. Manual lock and the normal background idle policy are the browser's and are untouched. The device-wide Auto-Lock setting is not changed.
- Limits: the lock only lasts while the page is visible, and the browser or OS (for example Low Power Mode or low battery) may deny or revoke it. In the sideloaded Capacitor app the web view may or may not expose the API; IOS-01 provides the native policy there.
- Evidence 2026-12-14: 14 unit tests (`tests/unit/screen-wake-lock.test.ts`), plus a throwaway Chrome run against the built site (acquire at load, release on hidden, a single new lock on visible, no page errors). Physical Safari and Home Screen behavior stays pending until IOS-03.1.

## Physical procedure

1. Use an unplugged device and a finite Auto-Lock or screen timeout, such as 30 seconds. Record device model, OS version, build and timeout. Confirm the unmodified OS policy with the app backgrounded and the device left idle on its Home Screen.
2. Open RoadsterRace. Leave it untouched for longer than the configured timeout, plus a 15-second margin, on Home, at the drawing or waiting screen, during a race long enough to observe the full window, and at Pause or Results. Pass if the screen stays lit and unlocked in each state. Record the actual intervals and pass/fail.
3. Background the app and check that the device again follows its idle timeout. Manually lock the phone while RoadsterRace is active, unlock it and return to RoadsterRace. Repeat one foreground idle check to confirm the policy is reapplied. Restore the tester's prior timeout after the run.

Implementation references: [UIKit idle timer](https://developer.apple.com/documentation/uikit/uiapplication/isidletimerdisabled), [Unity Screen.sleepTimeout](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Screen-sleepTimeout.html), [Screen Wake Lock API](https://developer.mozilla.org/en-US/docs/Web/API/Screen_Wake_Lock_API) and [WebKit Home Screen support](https://webkit.org/blog/16574/#web-api).
