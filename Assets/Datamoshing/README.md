# Datamoshing camera trails

## Comparison lab

Open [DatamoshLab](../Scenes/Datamosh/DatamoshLab.unity) and press **Play**. The lab copies the night forest into a separate scene and provides three modes: **Off**, **Classic Feedback**, and **Relative Motion**. Keys **1 / 2 / 3** switch modes. Right-click for mouse look, **Esc** releases the cursor, and **F1** toggles the panel. Controls hide while the cursor is locked.

The panel has **Effect / Demos / Inspect / Help** tabs, searchable English help, four starting presets, and session-only A/B settings. **Reset Lab** restores defaults and the Manual starting viewpoint while keeping stored A/B slots; recalling a slot replays the current demo. See the [complete English control manual](DatamoshLabManual.md) for every button, slider, dependency and reset behavior.

**Classic Feedback** is the name of the original speed-driven effect. In the lab, **Control by Speed + Every frame + History weight 0.95** reproduces the original horizontal-speed blend and warp formulas using the new camera-owned history buffers. It is a formula comparison, not a pixel-identical replay of the old end-of-frame screenshot path. The original scenes, Shader Graph, material, and capture scripts remain available.

**Relative Motion** activates trails per pixel from motion after compensating camera rotation and FOV changes. Nearby surfaces respond more strongly through perspective parallax. History intentionally follows this relative motion a little too slowly, while a separate activation history allows trails to fade after movement stops. The effect stores its own color, activation, and depth history before normal post-processing; diagnostic views and screen UI are not fed back into it.

The primary controls are on the Effect tab:

| Control | Behavior |
| --- | --- |
| Control by Speed | Relative Motion uses local screen speed; Classic uses camera translation speed |
| Control by Slider | Mosh strength sets activation and blends the visible effect without requiring movement; it ignores speed-based afterglow |
| History weight | History retained at each feedback update, at full activation in valid regions; 0 restores the current image, 1 retains valid history while activation remains nonzero |
| Datamosh Field of View | Circular effect coverage: 0 disables datamoshing, increasing the value grows coverage from the outside toward the center, and 1 covers the screen |
| Field of View Gradient | Smoothstep fade of visible effect strength at the circular edge: 0 is a hard edge, 1 is the widest fade; history weight stays independent |
| Invert (center outward) | Reverses the growth direction so coverage expands from the center; 0 and 1 retain the same meanings |
| Every frame | Inject current color into feedback every rendered camera frame |
| Fixed FPS | Update feedback at 1–60 Hz, with 12 / 24 / 30 / 60 presets |
| Every N frames | Update once per 1–12 actual camera render frames |

For a quick comparison, choose **Relative Motion → Control by Slider → Mosh strength 0.75 → History weight 0.9 → Fixed FPS 24**, then run **Strafe** or **Moving object**. The two primary sliders adjust live without resetting history. Either slider at zero immediately shows the current image, even between scheduled updates.

**Datamosh Field of View** controls effect coverage independently of the camera's lens. Its boundary is circular in screen pixels, with a soft transition, and supports both Classic and Relative modes. Coverage and Invert adjust live without resetting the whole history; excluded areas immediately receive fresh scene color, so old trails do not linger outside the region even at low feedback rates. **Inspect → FOV mask** shows the coverage directly: white receives the effect, black remains clear. The default coverage is 1.

**Field of View Gradient** changes the width of that transition using a smooth S-curve. It blends the visible effect with the current image, without changing feedback weight, cadence, or the circle's 50% boundary. The fade narrows near the coverage endpoints to preserve 0 = no effect and 1 = full screen. It defaults to 0.1, works in both directions, and adjusts live without resetting history. To compare it clearly, set Field of View to 0.6 and move Gradient between 0 and 0.6; at coverage 0 or 1 there is no visible edge to soften.

Cadence controls when current color is mixed into history. Motion transport, style warping, depth checks and newly revealed-region repair still run every rendered frame, keeping camera motion smooth; this does not cap the game's FPS or skip GPU rendering work. Fixed FPS preserves time phase rather than rounding to a frame interval, and cannot exceed the camera's actual rendering rate. Missed slots are dropped after a stall, not replayed as a burst. The counter includes the initial seed frame.

At full activation, weight 0.9 retains 90% of the warped history and adds 10% current color at each update. Lower activation and depth confidence reduce retention. Lowering the update rate with the same weight makes history persist longer in seconds. This direct per-update weight replaces the lab's former history half-life control; the speed-mode release half-life still controls afterglow. Independent switches, diagnostics and other tuning are under **Inspect**.

Choose a repeatable demo, then use **Replay** when comparing a setting. Switching effect modes does not interrupt the current path; Replay starts the same camera/object path and wind phase again. Demos run once and finish at rest:

| Demo | What to inspect |
| --- | --- |
| Strafe | Near/far parallax and trailing direction |
| Rotate | Little new activation with rotation compensation enabled |
| Move + turn | Translation trails survive while turning |
| Moving object | The rigid cube activates trails with a stationary camera |
| Camera FOV | Lens changes are compensated without treating them as translation |
| Track object | Camera and cube move together; cube-relative motion is small |
| Manual | Explore with WASD and Left Shift |

The checkboxes independently control rotation/FOV compensation, local activation, motion lag, afterglow on stop, depth rejection, and rigid object motion. Turn off one at a time and replay. Disabling afterglow removes the remembered activation after stopping; it does not disable feedback during motion. Disabling depth rejection retains basic out-of-bounds and invalid-history protection.

Diagnostic views show total motion, relative motion, activation, accumulated history, history validity, or depth (near is white; far/sky is black). **History** shows the color just committed to the feedback buffer, before the Slider mode's visible strength blend. **Validity** shows the confidence used when that frame was produced, including during editor repaints. Switching diagnostic views does not clear or contaminate the accumulated image. **Clear history** clears feedback without restarting the demo; **Return to start** restores Manual at the saved starting pose and resets wind and history while keeping effect settings.

The lab terrain uses a wrapper shader that reuses the original ground/creek color pass and adds depth/normal passes needed by the SSAO prepass and motion reconstruction. The original terrain shader only gains a name on its existing color pass; its color formula and the original scenes are preserved.

The lab currently targets a single full-viewport perspective Base Game camera with no XR, camera stack, TAA, or dynamic resolution. History follows the actual render-target size and resets after a resize, camera cut, mode change, or interrupted rendering. Normal resolution/render-scale changes are supported by reallocating history.

CPU-deformed wind trees do not yet supply accurate previous-vertex motion vectors. Their camera-relative trails work, but the rigid cube is the explicit object-motion test. Wind-field velocity is not treated as leaf velocity. Fast motion toward/away from the camera can be conservatively rejected by the approximate depth check. Transparent texture animation and long world-space ghost trails are outside this version.

If the lab needs to be recreated, use **Tools > Datamoshing > Create or Open Test Lab**. This creates a separate renderer and appends it to the PC pipeline without changing the existing renderer indices.

The lab UI is separated from rendering: [DatamoshTestBench](../Scripts/Datamosh/Relative/DatamoshTestBench.cs) handles presentation and input; [DatamoshLabActions](../Scripts/Datamosh/Relative/DatamoshLabActions.cs) handles resets, presets and A/B recall; [DatamoshSettingsSnapshot](../Scripts/Datamosh/Relative/DatamoshSettingsSnapshot.cs) stores settings; and [DatamoshTestMotion](../Scripts/Datamosh/Relative/DatamoshTestMotion.cs) runs the choreography. [DatamoshLabHelp](../Scripts/Datamosh/Relative/DatamoshLabHelp.cs) provides cached control labels and English explanations. The renderer feature, camera-owned history and shader retain the existing rendering behavior.

### Verification

The 62 Edit Mode tests cover rotation/FOV cancellation, near/far parallax, matched camera/object movement, history transport, time-based decay, controller reset, live slider/diagnostic behavior, and cadence scheduling. Fifteen tests execute the production shader on the GPU to check radial-mask endpoints, inversion, monotonic growth, equal screen-pixel radii, hard/soft gradients, and a stable 50% contour as the gradient changes. Timing tests include 24 Hz at 60/144 render FPS, repeated repaints, frame intervals, stalls, configuration resets, and independent camera clocks. Lab regressions cover settings round-trips, defaults from Off, A/B replay, preset replacement, controller ownership and disable/re-enable behavior. The history clock is reset in place to avoid repeated allocations during unused-history cleanup. Run the tests in **Window > General > Test Runner > EditMode**; GPU tests require a graphics device.

Live checks in Unity 6000.3.25f1 / URP 17.3 confirmed the following in this lab:

| Check | Observed result |
| --- | --- |
| Rotate / FOV with compensation | No new activation; turning activates the scene when compensation is disabled |
| Strafe / Move + turn | Terrain and trees activate while sky remains excluded |
| Moving object | A stationary camera detects the cube; disabling rigid object motion removes its activation |
| Track object | The matched cube stays inactive while the background activates |
| Stop | Activation decays toward zero |
| Off / Classic / Relative | Off bypasses feedback; both effect modes render and resume with fresh history |
| Render target resize | History follows 1920×1080 → 1280×720 → 1920×1080 |
| Restart / disable / editor repaint | Fresh history after restart or re-enable; repeated rendering of one frame does not accumulate feedback again |
| Feedback timing | About 2 seconds produced 49 updates at 24 Hz; every 3 frames produced 21 updates across 64 rendered frames |
| History weight | A controlled red-to-blue signal retained 25%, 90%, and 100% history as configured, within render-format precision; Classic also verified at 75% |
| Live zero controls | Weight 0 and Slider strength 0 restored the current signal without a history reset |
| Circular coverage | Both directions verified visually; at 1 Hz feedback, coverage 0 clears history immediately in Classic and Relative modes, while Invert changes which region retains history without resetting the whole effect |
| Field of View Gradient | Hard and broad transitions inspected in the live lab; changing gradient preserves the history reset version and configured history weight |
| Lab actions | All four presets seed valid history; Reset Lab restores Relative / Speed / Manual; A/B recall retains the current demo and replays it with fresh history |
| Help and navigation | All four tabs, native button clicks and search reviewed; queued keyboard input confirms typing cannot move the player or change modes, and F1 hide/show releases search focus |
| Session settings | A/B slots survive Reset Lab and start empty in a new Play session |

Diagnostic captures were inspected and no new shader/runtime errors remained after the final checks. These are functional checks in the Editor, not a standalone-player or performance benchmark. The additional full-resolution history buffers have a GPU memory/bandwidth cost; compare performance at the same resolution with the panel hidden.

## Classic Feedback scenes

This prototype explores how movement speed changes the trails around foliage while navigating a forest beside a creek.

Open [DatamoshForest](../Scenes/Datamosh/DatamoshForest.unity), press **Play**, and click the Game view. Use **WASD** to move, the **mouse** to look around, and **Left Shift** to sprint. **Esc** releases the cursor. Movement accelerates and slows down smoothly; trails become stronger as the player speeds up and fade as movement stops.

A fullscreen shader uses motion vectors to shift pixels from the previous output frame and blend them into the current view. [ForestWalk](../Scripts/Datamosh/ForestWalk.cs) handles movement and mouse look. [SpeedDatamosh](../Scripts/Datamosh/SpeedDatamosh.cs) reads the player's actual horizontal speed to control both history blending and distortion. Each run starts with a fresh frame, and the history texture automatically matches the Game view resolution.

On **Player → Speed Datamosh**, **Max History Blend** controls the maximum trail persistence, **Max Warp Strength** controls distortion, and **Full Effect Speed** sets the speed at which both reach their maximum.

The original [CameraTest](../Scenes/Datamosh/CameraTest.unity) remains available as an eight-second automatic move toward a single tree.

The lab adds controlled FOV tests; automatic sprint FOV in the original exploration controller remains a separate planned feature. Color-delay, block-based corruption, and accurate wind-deformation motion vectors are later experiments.
