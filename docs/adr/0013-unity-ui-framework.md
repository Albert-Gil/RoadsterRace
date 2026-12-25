# ADR-0013: UI framework for the Unity client

**Accepted 2026-12-25 by the owner (Q261) after iPhone session A (U3.1.6): UI Toolkit.** Proposed 2026-12-23 in U3.1.5.
[Plan](../plans/pending/unity-u3-delivery.md#u31--foundations) · [Evidence](../plans/pending/unity-u3-evidence.md)

## Context

From U3.2.5 on, every menu and the race display is built in one framework. Changing it later means building them again. Unity 6000.3
has two for a running game: **UI Toolkit** (pages and style sheets, close to HTML and CSS) and **uGUI** (objects under a Canvas,
text by TextMesh Pro). Both come with the pinned Editor and packages, so neither adds a package.

The screens must match the web game's captures, work with VoiceOver, stay inside the safe area, follow the iOS text size, take a
typed driver name, and create no garbage while racing (Q216 A).

## Proposal

**UI Toolkit for menus and the race display, if session A finds no fault in it that uGUI does not have.**

Independent of the choice, and proved with both:

- Thumbs on Thrust and Hop never go through the framework. `RacePads` reads them by touch ID; the framework only draws the pads.
  Menus get their touches from the framework.
- One description of each page (label, spoken text, state, action) feeds the picture, VoiceOver and the tests.
- VoiceOver needs our own code in both.

## What was compared

The same setup list, race display, pause and result pages around a real race, in `Runtime/UI/Spike/` (deleted in U3.2.5).

| | UI Toolkit | uGUI |
| --- | --- | --- |
| Unity's advice for a running game ([comparison](https://docs.unity3d.com/6000.3/Documentation/Manual/UI-system-compare.html)) | Alternative | Recommended |
| Code for the same pages | 340 lines + 52 lines of style | 535 lines |
| Layout | Flexible rows as in CSS; web measurements carry over | Nested layout groups; each minimum width set by hand |
| Faults while building | Text that hugs its width can wrap by a rounding error; fixed in the style | Words broken in the middle, buttons too tall or too wide, dark colours shifted to blue; each fixed in code |
| Font | Uses the Barlow font file directly, so typed names can use every letter in it | Needs a generated font picture with a fixed set of letters, here Western and Central European; others need a fallback font |
| Changing numbers | A new text needs a new string; one label per digit avoids it | `SetCharArray` avoids it |
| Garbage per racing frame (Editor, Unity's profiler, 101 frames) | None from the framework or our page code | 359 bytes, from a text copy that TextMesh Pro makes only in the Editor; none expected on the phone |
| VoiceOver ([manual](https://docs.unity3d.com/6000.3/Documentation/Manual/mobile-accessibility.html)) | Nothing by itself; Unity's separate accessibility hierarchy | The same |
| Safe area, iOS text size | Nothing by itself; our layout code | The same |
| Typed text | iOS keyboard through its text field | The same |

The whole racing frame made 752 bytes with UI Toolkit: 736 from the older test overlay (`OnGUI`) and 16 from the diagnostics recorder, both older
than this test. Five deliberate allocations showed up in the same measurement as exactly 660 more bytes. The Editor cannot say what a frame costs on the phone.

**Not compared:** animations, gamepad focus, right-to-left text, and the circuit drawings on the cards.

## How session A decides

Written before the session. Each variant is checked with these:

1. With VoiceOver off, a real race ends normally and Results says "both held at once: yes".
2. With VoiceOver on, every item is read with its name and state, a double tap works, the list scrolls to the next item, and both pads can be used.
3. While racing at Medium: at least 59 frames per second, p95 at most 18 ms, p99 at most 20 ms ([Q201 A](../plans/pending/unity-u3-delivery.md#performance-budgets)). The list has no limit; compare its numbers.
4. The driver name can be typed, and the text is visible while typing, in the field or in iOS's own bar above the keyboard.
5. A larger iOS text size makes the text larger and cuts nothing off.

| Result | Decision |
| --- | --- |
| Both pass | UI Toolkit |
| Only one passes | That one |
| Both fail the same point | The framework is not the cause; repair it in U3.2.5 and decide on the other points |
| Each fails a different point | The owner decides, with the cost of each repair |

### Result of session A (2026-12-25)

Both frameworks pass, so the table gives **UI Toolkit**. [Figures, limits of the evidence and hashes](../plans/pending/unity-u3-evidence.md#u316-iphone-session-a).

| Point | UI Toolkit | uGUI | Source |
| --- | --- | --- | --- |
| 1. Race ends normally, both pads at once | Pass | Pass | Owner |
| 2. VoiceOver | Pass | Pass, but pad activation through the screen reader worked only partly | Owner |
| 3. Racing at Medium: 59 fps, p95 18 ms, p99 20 ms | 60 fps; worst p95 17.382, p99 18.298 | 60 fps; worst p95 17.768, p99 18.707 | Exports |
| 4. Typing a name with an accent | Pass | Pass | Owner |
| 5. Larger text, nothing cut off | Pass | Pass | Owner |

The owner felt no real difference in speed. Every race was measured in portrait only.

## Alternatives

- **uGUI.** Unity's own recommendation, older and with more examples. It needs more code here and strays further from the web layout. It stays the fallback.
- **Both, menus in one and the race display in the other.** Two styles, two fonts and two sets of faults to keep equal, with no measured gain.
- **IMGUI (`OnGUI`), as the test scene uses.** Unity keeps it for Editor tools and debugging; it has no styles or layout that fit these screens.

## Consequences

- If accepted, U3.2.5 builds the shared parts in `Runtime/UI/**` and deletes both variants, the TextMesh Pro files and `UnityEngine.UI` from the assembly.
- Our accessibility code must send every page and position change to iOS, or VoiceOver reads the old page. The tests check labels, states and positions, not speech.
- The hierarchy exists only while the test pages are open. The older test scene has none, so VoiceOver cannot operate it.
