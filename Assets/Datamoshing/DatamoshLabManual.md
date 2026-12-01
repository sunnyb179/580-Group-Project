# Datamosh Lab Manual

Open [DatamoshLab.unity](../Scenes/Datamosh/DatamoshLab.unity), press **Play**, and click **Reset Lab** for a known starting state. Choose **Video Trails** for an immediate demonstration, or **Speed Motion** to explore the response to movement. Hover over controls for help, or open **Help** and search for a name or keyword.

The lab has four tabs: **Effect** for primary settings, **Demos** for repeatable paths, **Inspect** for feature comparisons and diagnostics, and **Help** for the searchable reference. Changing tabs or searching does not reset the effect. Disabled controls do not apply to the current mode or enabled features.

The Help search field filters control names, descriptions and groups. Empty text shows everything. While typing there, Manual movement/look and mode shortcuts are blocked; **Esc** or hiding the panel with **F1** releases that focus and input block.

## Reset, replay and A/B comparison

| Action | What changes |
| --- | --- |
| **Reset Lab** | Restore all effect and motion defaults, **Relative Motion**, **Composite**, and **Manual** at the original viewpoint. Reset the cube, wind phase, history and counters; unlock the cursor and reset the panel tab/scroll. **Stored A/B settings remain available.** |
| **Replay** | Keep the selected demo and effect settings, return to the original viewpoint, and restart the path and wind with fresh history. In Manual, return to the start. |
| **Clear history** | Clear feedback and its update counter. Keep settings, viewpoint, demo time and wind unchanged. The next rendered frame seeds new history. |
| **Return to start** | Switch to Manual at the original viewpoint, restore the starting lens FOV and cube state, restart wind and clear history. Keep effect settings. |
| **Store A / Store B** | Save or replace that slot with the current **effect settings only**, without clearing history or changing the image. No textures, demo selection or viewpoint are stored. |
| **Recall A / Recall B** | Apply the stored effect settings and replay the **currently selected demo** from its original viewpoint and wind phase with fresh history. Unavailable until that slot has been stored. |

A/B slots exist only during the current Play session. Reset Lab preserves them; leaving Play mode loses them. To compare fairly, select one demo, adjust and store A, change one setting and store B, then alternate Recall A and Recall B. Each recall starts the same current demo again. Switching only the effect mode does **not** restart a path; use Replay for a comparison from the same point.

## Presets

Every preset starts from the full effect defaults, applies the settings below, and replays its assigned demo with fresh wind and history. Presets do not erase A/B slots.

| Preset | Effect settings | Demo |
| --- | --- | --- |
| **Speed Motion** | Relative Motion, Speed control, history weight **0.9**, Every frame; remaining defaults | Strafe |
| **Video Trails** | Relative Motion, Slider strength **0.85**, history weight **0.95**, Fixed FPS **24** | Strafe |
| **Peripheral** | Video Trails, coverage **0.45**, gradient **0.3**, Invert off | Move + turn |
| **Classic** | Defaults with **Classic Feedback**, including history weight **0.9** | Strafe |

## Effect controls

### Modes and control source

| Control | Behavior | History |
| --- | --- | --- |
| **Off** | Show the scene without datamoshing. Diagnostics are unavailable. Shortcut **1**. | Clears on a mode change |
| **Classic Feedback** | Earlier feedback style based on total screen motion. Speed control uses horizontal camera translation speed; Slider provides direct strength. Relative-only switches do not apply. Shortcut **2**. | Clears on a mode change |
| **Relative Motion** | Default mode. Compensate camera rotation/lens changes, respond to relative screen motion, and optionally retain activation after stopping. Shortcut **3**. | Clears on a mode change |
| **Control by Speed** | Default. Relative uses local screen speed when Local motion activation is on; otherwise it uses horizontal camera speed. Classic uses horizontal camera speed. | Clears when changed |
| **Control by Slider** | Use Mosh strength instead of speed. Speed-only local activation and afterglow are ignored. A moving object can produce trails with a stationary camera. | Clears when changed |

Mode and control changes preserve the current demo and its elapsed time.

### Live strength and circular coverage

These controls adjust **without clearing the whole history**.

| Control | Range / default | Meaning |
| --- | --- | --- |
| **Mosh strength** | 0-1 / **0.75** | Slider control only. Adjust activation and the visible effect. **0** immediately shows current color; **1** uses full configured strength. It is not simply the percentage of history in the final image. |
| **History weight** | 0-1 / **0.9** | At full activation in valid regions, retain this fraction of warped history at each feedback update. **0** immediately restores current color; **1** retains valid history while activation remains nonzero. Safety checks still apply. |
| **Datamosh Field of View** | 0-1 / **1** | Circular effect coverage, independent of the camera lens. **0** means no effect; **1** covers the whole screen. Intermediate values are a radial control, not a percentage of screen area. Default growth is outside inward. |
| **Field of View Gradient** | 0-1 / **0.1** | Soften the visible coverage boundary. **0** gives a hard edge; **1** gives the widest fade. The halfway boundary and history weight stay unchanged. At coverage 0 or 1 there is no edge to soften. |
| **Invert (center outward)** | Off | When on, coverage grows from the center outward. The meanings of coverage 0 and 1 remain unchanged. |

Pixels outside the coverage receive fresh scene color even between scheduled feedback updates. To inspect the transition, set coverage to **0.6**, compare gradient **0** and **0.6**, and open **Inspect > FOV mask**. White receives the effect, black stays clear, and gray is the fade.

At full activation and valid depth, weight **0.9** retains 90% history and mixes in 10% current color per update. Lower activation or confidence can reduce retention. At the same weight, a lower update rate makes history persist longer in seconds. An unchanged scene can still look unchanged at high strength: run Strafe or Moving object to introduce visible motion.

### Feedback timing

| Control | Range / default | Meaning |
| --- | --- | --- |
| **Every frame** | Default timing | Inject current color on every rendered camera frame. |
| **Fixed FPS** | Fixed update rate | Schedule color injections per second. This does **not** set the game's FPS. |
| **Feedback FPS** | 1-60 / **24** | Available with Fixed FPS. Set the injection rate; **12 / 24 / 30 / 60** buttons select those rates. |
| **Every N frames** | Frame-based timing | Inject once per N actual rendered camera frames. |
| **Frame interval** | 1-12 / **3** | Available with Every N frames. One means every rendered frame; three means once per three frames. |

Changing timing mode, rate or interval clears history and restarts its counter. Motion transport, style warping and safety checks still run on every rendered frame, so camera motion stays smooth. Fixed FPS cannot exceed the camera's actual render rate. Missed updates after a stall are dropped rather than replayed in a burst. Every N frames depends on render FPS; it is not a fixed rate in seconds.

**Mosh updates** is the accumulated number of scheduled feedback updates since reset, including the initial seed frame. It is not a performance FPS measurement. **Last Mosh update frame** is the Unity frame index of the last update. Renderer status reports whether the effect is rendering, off, suspended, reusing a frame or unsupported. Lower feedback cadence does not skip the GPU's full-frame motion processing.

## Demos and navigation

Selecting a demo keeps effect settings but resets its viewpoint, cube state, wind phase and history. Automatic demos temporarily disable manual movement and run once; they do not teleport back in a loop. Defaults are a **0.5-second warm-up**, **6 seconds of motion**, then a stationary hold that continues until another action. The default path amplitude is 3 metres, turning is 25 degrees, and the camera-FOV amplitude is 12 degrees.

| Demo | What to inspect |
| --- | --- |
| **Manual** | Default. Explore with WASD and mouse look; selecting it returns to the initial viewpoint. |
| **Strafe** | Sideways camera movement. Compare near/far parallax and trail direction. |
| **Rotate** | Pure camera rotation. Relative + Speed with compensation should create little new activation. |
| **Move + turn** | Translation trails should remain while the camera turns. |
| **Moving object** | The rigid cube moves while the camera stays still. Test Rigid object motion in Relative mode. |
| **Camera FOV** | Change the camera lens without translation. This differs from the Datamosh coverage slider. Check rotation/FOV compensation with Speed control. |
| **Track object** | Camera and cube translate together at matching speed. Cube-relative motion should be small while the background moves. This is not an automatic tracking camera. |

| Input | Behavior |
| --- | --- |
| **WASD** | Move in Manual. Movement accelerates and brakes gradually; keys also work with the cursor unlocked, except while typing in Help search. |
| **Left Shift** | Sprint while moving in Manual. Default target speeds: 5 m/s walking, 16 m/s sprinting. Sprint does not change camera FOV. |
| **Right click** | In Manual, click once to lock the cursor, then move the mouse to look. Holding the button is unnecessary. The panel hides while locked. Look is blocked while Help search has focus. |
| **Esc** | Clear Help search focus, or release the cursor in Manual. It does not reset the effect or stop ordinary movement. If F1 separately hid the panel, use F1 to show it. |
| **F1** | Show/hide the panel without changing the effect or demo. Hiding also releases Help search focus and its input block. A locked cursor still hides it. |
| **1 / 2 / 3** | Number-row shortcuts for Off / Classic / Relative, even with the panel hidden. Blocked while typing in Help search. A changed mode clears history without restarting the demo. |

## Inspect controls

All six independent features default to **on**. Changing one clears history. Use Replay after changing a feature to compare the same path. Disabled controls are retained settings, but they do not apply to the current configuration.

| Feature | Available in | What it changes |
| --- | --- | --- |
| **Rotation / FOV compensation** | Relative | Remove camera rotation and lens changes from relative motion while aligning existing history. Off lets these changes contribute to motion. |
| **Motion lag** | Relative | Add intentional lag to history transport. Off removes extra lag; feedback can still persist. |
| **Depth rejection** | Relative | Reduce/reject history that disagrees with depth. Off still preserves basic invalid-history and out-of-bounds checks. |
| **Rigid object motion** | Relative | Include supported object vectors, such as the cube. Off uses camera-derived motion. CPU wind deformation is not accurately represented. |
| **Local motion activation** | Relative + Speed | Use each pixel's relative screen speed. Off uses horizontal camera speed across the image; Onset and Full effect speed then do not control activation. |
| **Afterglow on stop** | Relative + Speed | Remember recent activation and decay it after movement stops. Off removes activation memory, not feedback during movement. |

The following sliders clear history when changed:

| Parameter | UI range / default | Dependency and purpose |
| --- | --- | --- |
| **Onset speed** | 0-0.15 screen heights/s / **0.025** | Relative + Speed + Local activation. No new local activation at or below this speed. |
| **Full effect speed** | 0.05-1 screen heights/s, with lower bound above Onset / **0.25** | Relative + Speed + Local activation. Activation reaches one at this speed. Also scales motion-diagnostic brightness. |
| **Release half-life** | 0.02-0.8 s / **0.18** | Relative + Speed + Afterglow. Time for remembered activation to halve after new motion stops. Independent of History weight. |
| **Motion lag amount** | 0-0.9 / **0.3** | Relative + Motion lag. Increase intentional under-transport to lengthen trails; zero removes that extra lag. |
| **Max offset** | 0.001-0.15 screen heights / **0.06** | Relative. Cap extra stylized displacement beyond normal motion reprojection; it does not cap camera speed. |
| **Depth tolerance** | 0.001-0.2 / **0.025** | Relative + Depth rejection. Larger values accept more relative depth mismatch and may allow more occlusion artifacts. |

One screen height is the image's vertical extent. These motion thresholds are screen-space rates, not world metres per second.

### Diagnostic views

Changing views does not clear history, restart the demo or feed the diagnostic image into feedback. Diagnostics are unavailable in Off mode.

| View | How to read it |
| --- | --- |
| **Composite** | Default: the final visible image, including coverage, gradient and Slider-strength blending. |
| **Total motion** | Motion before rotation/FOV compensation. Color indicates direction; brightness indicates speed. Black can mean static, sky or invalid motion. |
| **Relative motion** | Motion after the selected compensation and object settings. It is not a measured leaf-velocity field. |
| **Activation** | White is strong activation, black is zero, gray is intermediate. May include remembered afterglow in Speed control. |
| **History** | Color just committed to the feedback buffer, before the final coverage/Slider-strength display blend. It can look stronger than Composite; it is not an untouched previous screenshot. |
| **Validity** | Stored history confidence: white accepted, black rejected, gray reduced confidence. Classic shows basic sampling validity. |
| **Depth** | Logarithmic depth display: near white, far/sky black. Around 100 metres and beyond also appears black, which does not necessarily indicate missing depth. |
| **FOV mask** | Datamosh coverage: white full effect, black clear, gray gradient. This is not camera lens FOV. |

## Known limits and troubleshooting

- **No visible effect:** check that the mode is not Off, History weight and coverage are above zero, and Slider strength is above zero when using Slider control. In Speed control, run Strafe or move the camera; pure turning may correctly have little activation. Choose Composite after inspecting diagnostics.
- **A control is disabled:** check its dependencies in the tables. The feature is not applicable to that mode or its parent switch is off. A disabled Recall button means the corresponding slot is empty.
- **The image is unexpectedly persistent:** lower History weight, raise feedback update rate, or use Clear history. Weight 1 deliberately preserves valid history while activation remains nonzero. For a known configuration, use Reset Lab.
- **Changes disappear after stopping Play:** settings and A/B slots are runtime experiments. They are not saved presets or exported scene assets.
- **Trees move but object diagnostics disagree:** the forest uses CPU-deformed meshes without accurate previous-vertex motion vectors. The cube is the supported object-motion test. Wind-field velocity is not leaf velocity.
- **Depth rejects some fast motion:** the depth test is approximate, particularly toward/away from the camera. Larger tolerance can retain more trails but increases occlusion artifacts. Transparent texture animation and long world-space ghosts are outside this version.
- **Camera support:** one full-viewport perspective Base Game camera, without XR, stacking, TAA or dynamic resolution. Normal resolution/render-scale changes reallocate and reset history. Cuts and interrupted rendering also reset it.
- **Performance:** the effect uses full-resolution history buffers. Hide the panel with F1 and compare at the same resolution and viewpoint. Feedback FPS is not rendering FPS and is not a performance benchmark.

If the test scene must be recreated, use **Tools > Datamoshing > Create or Open Test Lab**. The lab keeps its own scene and renderer; the earlier forest and camera prototypes remain available. See the [implementation and verification notes](README.md#comparison-lab) for technical details.
