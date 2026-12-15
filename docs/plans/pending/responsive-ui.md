# Responsive menus and UI across iPhone sizes

Status: owner request 2026-12-08. The interface looks right on an iPhone 18 Pro Max, but on smaller phones (an iPhone
13, for example) some words break across two or more lines. **RESP-01–RESP-10 implemented 2026-12-08**; RESP-11 (owner
iPhone check) closed by owner approval 2026-12-15.

## Device matrix (CSS pixels, portrait × landscape)

| Class | Example | Portrait | Landscape |
| --- | --- | --- | --- |
| Small | iPhone SE (3rd gen) | 375 × 667 | 667 × 375 |
| Standard | iPhone 13 / 14 | 390 × 844 | 844 × 390 |
| Standard Pro | iPhone 15 / 16 / 17 Pro | 393 × 852 / 402 × 874 | 852 × 393 / 874 × 402 |
| Large | iPhone 17 Pro Max (18 Pro Max assumed the same) | 440 × 956 | 956 × 440 |

Landscape heights of 375–440 px, minus safe areas and the Home indicator, are the tightest case. The Dynamic Island
inset also takes space in landscape.

## Tasks

| Code | Task | Size | Blocked by | Done when |
| --- | --- | --- | --- | --- |
| RESP-01 | Automated layout audit: a Playwright tool visits every menu and race screen at each matrix size and both orientations. It reports text that wraps where it should not (buttons, segmented options, labels, titles, chips), horizontal overflow, clipped or overlapping controls, and touch targets under 44 px | S | — | One report (JSON plus screenshots) per size listing each offending element by screen. It is the baseline for the tasks below. |
| RESP-02 | Shared rules: fluid type with `clamp()` tied to the viewport's short side; `white-space: nowrap` with ellipsis or shorter labels for single-word controls; `min-width: 0` in flex and grid rows; one spacing scale for the small class | S | RESP-01 | The rules live in one place in `style.css`. No screen-specific magic numbers are added. |
| RESP-03 | Home and Multiplayer menus | S | RESP-02 | Zero audit findings at all four classes, portrait and landscape. |
| RESP-04 | Race setup (circuit picker, laps, drivers, drawing view) | S | RESP-02 | Zero audit findings; the primary action stays visible without scrolling in landscape. |
| RESP-05 | Private Race paddock (lobby, seat cards, settings, Grand Prix schedule, waiting and loading screens, results and recap) | M | RESP-02 | Zero audit findings; room code, Start and Share visible without scrolling on a small phone. |
| RESP-06 | Speed Cup (create, join, cup home with the code banner, confirm, results) | S | RESP-02 | Zero audit findings; code and Copy code in view on a small phone in both orientations. |
| RESP-07 | Settings, Pause and Collection / Challenges sheets | S | RESP-02 | Zero audit findings. |
| RESP-08 | Race HUD and ability controls: lap/position, notices, Hop/Thrust pads, drawing guide and timer | S | RESP-02 | No overlap with the course safe rectangle; controls at least 44 px; the timer stays legible (B35.4 sizes kept). |
| RESP-09 | Long names and text: the longest driver names, circuit names and localized-length test strings (+30 %) | S | RESP-03…08 | No wrap or overflow with the stress strings. |
| RESP-10 | Regression gate: the audit runs in CI at the small and standard classes and fails on new findings | S | RESP-03…08 | A CI job is green; a deliberately long label makes it fail. |
| RESP-11 | Owner device check: iPhone 13 and a Pro Max, both orientations, each menu | XS | RESP-10 | Owner confirms that no word breaks across lines and nothing is clipped. |

Frontier: RESP-01, then RESP-02, then RESP-03…08 in parallel (each S/M), then RESP-09, RESP-10, RESP-11.

## Decision log

| Decision | Chosen option | Why |
| --- | --- | --- |
| A word that does not fit | Shorter label or a smaller step of fluid type; never a mid-word break | Owner: words must not split across lines |
| Measure first | RESP-01 audit before fixing | Fixes follow evidence per size rather than guesswork |

## Always / Never

- Always: test both orientations at every class, and respect safe-area insets.
- Never: shrink touch targets below 44 px or text below 12 px; hide a primary action behind scrolling in landscape.

## Progress

| Phase | Status |
| --- | --- |
| RESP-01 audit | **Done.** `tools/ui-audit/` (`inspect.mjs`, `screens.mjs`, `responsive-audit.mjs`) covers 13 screens, including Private Race (entry, lobby) and Speed Cup (create, cup home) with a local room and cup server, at 4 classes × 2 orientations. It detects words split mid-word directly. |
| RESP-02 shared rules | **Done.** No mid-word breaks (`overflow-wrap:break-word` replaces every `anywhere`); one-line kickers, buttons and segmented options; circuit names scale with their card (container units); balanced headings. |
| RESP-03 Home/Multiplayer, RESP-04 Race setup | **Done.** Circuit lengths keep number and unit together; names fit in one line at every class. |
| RESP-05 Private Race | **Done.** On a narrow panel the room code moves under "Private room" (the title had split as PRIVA/TE); Start drawing gets a full row; Got it is 44 px tall. |
| RESP-06 Speed Cup | **Done.** Standings scroll sideways inside their card with one-line cells; Race (counts) is a short label (accessible name keeps the circuit). |
| RESP-07 Settings/Collection/Challenges | **Done.** "Earn your place." and challenge titles fit in one line, scaled. |
| RESP-08 HUD and drawing | **Done** (no findings on the drawing screen or the race HUD at any class). |
| RESP-09 long names | **Done.** 18-character names on every seat, menus, lobby, cup and HUD: no findings (`--long-names`). |
| RESP-10 CI gate | **Done.** `tests/browser/responsive.spec.ts` (SE and iPhone 13, both orientations, menus and drawing) and `tests/duels/responsive.spec.ts` (online screens on the SE, portrait then turned to landscape). |
| RESP-11 owner check | Closed by owner approval 2026-12-15; no separate iPhone 13 or orientation evidence supplied. [Batch checklist](paddock-circuits-cup-owner-steps.md#iphone-batch-2026-12-10). |

Final local run: 104 screen × size × orientation checks, **0 findings**, 0 errors.

## RESP-01 first findings (2026-12-08, local dev build, Chromium at device sizes)

Findings by kind (screens × orientations × 4 sizes):

- **Circuit picker, landscape.** Circuit names ("Newport Island", "Capitan Yosemite") and lengths ("1313 m", "734 m")
  break onto two lines on the Pro Max (956 × 440). The lengths also break on the small SE landscape on Multiplayer
  setup. Fix in RESP-04: keep the number and unit together (`nowrap`), and use a narrower name style when the card is
  short.
- **Collection, portrait.** The heading "Earn your place." wraps on the SE and the iPhone 13 (RESP-07).
- **Home button in the setup header.** The touch target is under 44 px on every size (RESP-02/RESP-08).
- **None found** on Home, Settings and Time Trial setup portrait text, apart from the above.

Run: `pnpm dev`, then
`CHROME_PATH=<chromium> node tools/ui-audit/responsive-audit.mjs --out artifacts/ui-audit` (JSON + screenshots).
