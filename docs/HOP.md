# Hop and forgiving flight

Manual Hop is available in Solo Race, Multiplayer and Time Trial. Tap the upward-arrow button for an immediate lift. It recharges independently in seven seconds; Thrust still recharges in five. Both can activate together. A held button never repeats, and unavailable presses are discarded.

## Tuning and interaction

`src/core/simulation.ts` owns rules v11: upward impulse 17 m/s, gravity 36 m/s², about 0.944 s airtime and 4.014 m peak height on level ground. Hop uses the current ramp height when activated on a ramp. A car already airborne receives no additional lip impulse. Hop requires ground support and cannot activate during countdown, flight, recovery or after finishing. Pause freezes the clock; retry/rematch/new rounds start with fresh abilities. Recovery preserves recharge deadlines.

Flight preserves horizontal momentum and has no tire acceleration, braking, grip or sand drag. Thrust remains available, with the existing 42 m/s speed cap. Gentle assistance rotates actual momentum toward the nearby drawn line for a hop, or the authored landing corridor for a ramp: at most 20° at launch and 30°/s in flight. Speed is preserved by correction. Reverse travel is never turned into a successful forward launch. The visible body follows flight direction smoothly; momentary body yaw does not determine the launch.

Grounded sand drag changes from 1.10 to 0.95 (13.6% lower). Grip, steering recovery, acceleration, braking and thrust remain unchanged. Different off-road trajectories can change impacts and final times; historic v9 timing fixtures are therefore superseded by an explicit v10 baseline on the same frozen geometry.

## Course protection and contacts

Launchsite v3 adds one approved manual-hop service lane. A forward traversal of its corridor must compile before its named one-metre barrier can use actual height clearance; all other walls and end sections remain protected. CPU plans retain the bypass. Existing above-road infield barriers and rails remain protected columns during flight; submerged landing faces retain their actual heights. Santa Monica water traversal still requires a compiled, approved jump route and its forward ramp corridor. A manual hop may enter that ramp corridor through its authored entrance; it does not authorize crossing water elsewhere. Landings require actual footprint support, without snapping to a distant deck. Invalid flight recovers to the last safe grounded position, with no retained progress/checkpoints from the failed branch. Time and recharge continue.

Car contacts use vertical envelopes. Cars can pass over one another only with sufficient height separation; landing contacts resolve normally. The three-second multi-car starting ghost period is unchanged.

## Controls and presentation

The 56 CSS px Thrust button pairs with a separate 44 px Hop button. Landscape pairs stack in the existing side rails; portrait pairs sit horizontally in the existing top/bottom strips. Neither changes the fixed course camera rectangle. Each button has its own recharge ring. Player identity remains in controls; racing name tags stay hidden.

Solo keys: Space (Thrust), H (Hop). Multiplayer pairs by player: A/Z, L/K, Q/W, P/O (Thrust/Hop). Focused buttons accept Space/Enter. Pointer ownership includes player and ability until release/cancellation, so simultaneous inputs do not transfer when fingers slide away.

CPU drivers use the same commands and rules. After starting ghosting, they consider a hop only when closing by at least 2 m/s on a slower car within 10 m ahead, with a straight, supported, barrier-clear path and clear predicted landing. They do not hop simply because recharge completes.

`src/presentation/themes.ts` owns bounded hop puff/pitch appearance. Four batched underbody nozzles feed narrow pale cores and widening white gas, firing for 0.22 s. Cores share one mesh and downward puffs reuse the existing vapor pool. Supported ground clips the plume and receives expanding clouds. Ordinary ramp launches have no downward exhaust. Tire marks and sand dust stay disabled in flight; shadows reflect height, and landings compress the suspension. The new `hop` sound role has a synthesized fallback in the replaceable audio system; future local ElevenLabs recordings can replace it. Existing replay frames already store actual elevation, so ghosts need no physics, sounds or extra effects.

## Compatibility and verification

Physics version is 11, compiler 10, and Launchsite track version 3; other track versions are unchanged. Records are isolated by rules version. Incompatible championship resumes are rejected with existing setup feedback, while names, paints and lap preferences are preserved. No automatic migration of v9 results is allowed.

See `HEAVY_HOP.md` for current geometry and tuning; `HOP_VERIFICATION.md` records the previous milestone. Physical iPhone/iPad Safari performance and comfort remain pending hardware testing; browser touch emulation is supplemental evidence.

Santa Monica automatic launches use `8 + forwardSpeed × rampSlope` m/s upward velocity. Its eight-metre ramp and 1.2-metre lip are unchanged. The shared stronger gravity gives aligned 20/30/42 m/s launches approximately 0.71/0.78/0.87 s airtime.

## Binding rules (moved from AGENTS.md, 2026-12-13)

These rules were moved word for word from `AGENTS.md` (DOC-03) and remain binding for every agent.

- Manual Hop has an independent 7 s recharge and 34 m/s upward impulse with 72 m/s² manual-hop gravity (about 8.03 m peak and 0.944 s airtime on level ground). One press triggers once; unavailable commands are discarded. It requires grounded support, is disabled in countdown/recovery/flight/finish, and never stacks a ramp lip impulse while airborne. Clear both ability commands on interruption; pause freezes timers.
- Flight assistance uses actual momentum and the nearby drawn line (manual) or approved landing corridor (ramp): at most 20 degrees at launch and 30 degrees/s in flight, without adding speed or rescuing reverse travel. Only airborne thrust accelerates horizontally; no tire forces or sand drag in flight. Sand drag is 0.95 with existing low grip unchanged.
- Hop only authorizes explicitly compiled manual-hop corridors: above-road protected footprints and rails remain solid during flight except the corridor’s named obstacle, which requires swept full-vehicle height clearance. Submerged landing faces retain real vertical bounds so approved jumps pass above them. Water crossings still require the compiled authored jump and forward corridor; missing support recovers without progress. Contacts between cars remain height-aware.
- Retain 73.6 px thrust and 66 px hop controls (scaled on large touch screens) inside the existing course rails, with separate recharge rings and player/ability pointer ownership. Preserve simultaneous independent touches, keyboard and assistive activation. Flight effects/audio are bounded presentation only; replay ghosts remain isolated.
- Gravity is selected by flight origin: manual hops use 72 m/s²; automatic ramps and unsupported falls retain 36 m/s². Shared flightGravity selection also drives CPU landing prediction, generated documentation and the manual-hop camera envelope. Santa Monica ramp takeoff uses 8 m/s plus forward speed times ramp slope; an already airborne car cannot stack a lip impulse. Reserve the full manual-hop height envelope, including ramp elevation, in the same fixed drawing/racing camera fit.
- Four underbody cold-gas mounts share body geometry; downward cores share one mesh and vapor uses the existing bounded pool. Fire for 0.22 s only after manual Hop, clip gas/ground clouds to real support, retain reduced-motion handling, and never show downward exhaust on an ordinary ramp launch. Keep the racing vehicle under 10,000 triangles.
- Manual shortcut recognition/progression must not capture ordinary inside lines on the main asphalt near shared forks. Preserve clearance-valid normal-road lines across the full usable width; a line commits to the manual lane only when its vehicle footprint meets the lane's named obstacle heading forward with the whole car inside the lane for one car length either side of it (compiler v15). A complete entry/exit traversal is recorded exactly; otherwise the traversal is the in-lane stretch around that crossing, and the line may join or leave the lane anywhere (forgiving lines). Reversed and wing-edge crossings get no exemption.

## Binding rules (moved from AGENTS.md, 2026-12-21)

Moved word for word from `AGENTS.md` on 2026-12-21 (DOC-04.4, owner Q168 A) to keep the always-loaded rules short. Still binding for every agent.

- Elevated road sections own support widths (including optional continuous distance/width profiles), height profiles and ordered progression. Rendering and physical support use the same width profile; join connected shoulders continuously rather than adding abrupt collars. Drawing intersects the expected connected section, including the invisible approved flight guide; smoothing, joining, checkpoints and recovery must preserve that association. Never choose the upper/lower crossing by nearest horizontal position alone. Grounded slopes change elevation/pitch, not horizontal tire forces or course-distance conventions.

- Live thrust pads are 73.6 CSS px on phones; on large touch screens all race and planning controls scale with the short side of the screen (src/app/ui-scale.ts, up to 1.6×; mouse layouts stay at 1×). Hide floating car/player tags during racing; retain player numbers and paints in controls, setup and results. Pause must offer an explicit Home action, preserving tournament exit/save safeguards.

- The larger-ability pass uses 73.6 px Thrust (+15%) and 66 px Hop (+50%), before existing large-touch-screen scaling. Preserve separate pointer ownership and keep both controls, HUD and Pause outside the fixed course rectangle, including 667×320 and 320×568 four-player layouts. Short landscapes use a compact top HUD; small portraits separate the HUD/Pause from the corner pairs.

- Unity exception (owner Q283 A, Q295 A, U3.3.12): Thrust is 80 points in the Unity app; Hop stays 66. The web keeps 73.6 px.
