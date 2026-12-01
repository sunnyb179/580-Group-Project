# Forest in Motion

USC CSCI 580 Graphics Final Project

## Overview

We plan to show a gust passing through a small forest beside a creek. The viewer will watch from the bank, then replay the same gust while accelerating along a curved path. Can we still tell which tree bends first, and follow its shadow across the bank, when the camera moves?

## Graphics Techniques

1. **Forest placement (Lecture 12).** We will place two marker trees beside the creek and scatter the surrounding trees using a fixed random seed. Both camera runs will see the same forest.
2. **Wind transport.** We will model a gust as a pulse carried downwind at a constant speed. At 3 m/s, we expect the pulse to peak at a tree 6 m downwind after 2 seconds and at a tree 12 m downwind after 4 seconds. We will compare that timing with a noise-driven wind field. [Linear advection model](https://www.clawpack.org/riemann_book/html/Advection.html)
3. **Vegetation and shadows (Lectures 19 and 08).** We will use an HLSL vertex shader to keep roots fixed, bend the branches and flutter the leaves. The shadow pass will use the same deformed vertices so the branch silhouette moves across the bank.
4. **Camera replay (Lecture 18).** We will reset one clock for each eight-second run. The first camera will hold still. The second will start at the same pose and follow a cubic Bézier curve along the creek.

**Wind model to investigate.** The traveling pulse assumes the air moves at a speed we choose. To explore Professor Slocum’s suggestion, we will also study a small 2D airflow grid. We could inject a gust at the upstream edge and let the simulated velocity carry it across the grid. Using the same two trees and fixed camera would let us compare how the grid and the noise field affect the order and direction of branch motion. [Jos Stam, *Real-Time Fluid Dynamics for Games*](https://www.dgp.toronto.edu/public_user/stam/reality/Research/pdf/GDC03.pdf)

## Setup and Run

The current presentation scene is **ForestFinal**: an explorable moonlit valley with the complete Datamosh Lab, two automatic routes, and independent environment controls. The original proposal and earlier experiment notes on this page are retained below and above this section.

1. Install **Unity Editor 6000.3.25f1** through Unity Hub. The project requests **Universal Render Pipeline 17.3.0** and **Input System 1.20.0**. Keep the supplied rendering and input settings. [Editor version](ProjectSettings/ProjectVersion.txt) · [Package manifest](Packages/manifest.json)
2. Clone the complete repository, then use Unity Hub's **Add project from disk** to select the folder containing `Assets`, `Packages`, and `ProjectSettings`.

   ```powershell
   git clone https://github.com/sunnyb179/580-Group-Project.git
   cd 580-Group-Project
   ```

   ForestFinal is included on `main`. For an existing checkout, preserve local work before updating.

3. Open the project with that editor version and let the first import and package resolution finish. Open [ForestFinal.unity](Assets/Scenes/ForestFinal.unity), press **Play**, and use the **Game** view. No prebuilt executable or local capture files are required. [Chinese recipient guide](docs/moonlit-bloom/使用说明.md)

**Routes and exploration.** Click **Valley tour** for the approximately 95-second bridge and flower-glade route, or **River run** for the 1.28 km outbound/return route (about 80 seconds, with safe waits if streamed ground is not ready). **Stop · explore here** or a right-click returns control at the current position. **Esc** stops automatic movement and opens graphics settings. Use **WASD**, **Left Shift**, and mouse look for manual exploration. **T** starts/stops the valley route; **H** toggles the route HUD.

**Environment.** **Environment +** opens independent near-mist, wind-stroke, firefly, falling-petal, moonshaft, and audio switches. **Restore initial environment** recalls the values captured on scene entry. **M** shares the audio switch's mute state. Wind strokes do not control vegetation motion. Opening this panel hides the Lab panel without stopping its experiment.

**Daylight.** **N** blends between the original moonlit scene and natural daylight with thin shadowed sun shafts and 3D volumetric clouds. The scene starts at night. `Moon Light` holds the daylight controller; `Natural Daylight`, `Forest Sun Shafts` and `Volumetric Clouds` are saved scene objects. Final retains its existing procedural trees, flowers, terrain, atmosphere, tours and reflection system.

**Graphics and wind debug.** **Esc → Graphics** controls vegetation distance (32–128 m), brightness, FOV, water reflection, movement filter and FPS. **Wind debug** exposes wind speed/direction, gust/steady/noise patterns, gust radius/force/duration, and five visualization modes: particle trails, streamlines, streaklines, arrows and heatmap. Adjust debug-line height, width and density; enable **Live preview** to run the simulation while keeping the camera stopped. Display height moves the debug lines above Final's terrain; the airflow simulation remains horizontal (2D), and the heatmap remains on the ground. Plants use the same field sampled near the camera, with Final's GPU animation. Wind edits last for the current Play session. The numeric fields use fixed precision, and a separate **Actual near camera** readout distinguishes simulated wind from the base setting. Trees, grass, flowers, wind strokes and cloud drift share continuous wind inputs. [Wind verification and performance](docs/forest-wind-review/REPORT.md). [Integration checks and screenshots](docs/forestfinal-integration/REPORT.md)

**Datamosh Lab.** Open with **F1** or the on-screen button. The initial scene has the effect off. **1 / 2 / 3** select Off / Classic Feedback / Relative Motion. The Lab retains its four tabs, six automatic camera/object experiments, four presets, A/B settings, diagnostics, and reset controls. **R** replays the current experiment while the Lab is visible; otherwise it returns to the forest opening. Help text entry blocks scene shortcuts; the first **Esc** clears text focus. [English Lab manual](Assets/Datamoshing/DatamoshLabManual.md) · [Implementation and limitations](Assets/Datamoshing/README.md#comparison-lab)

### Build a Windows player

Use the repository's [ForestFinal Windows Build Profile](Assets/MoonlitBloom/Settings/ForestFinal.asset). The [global scene list](ProjectSettings/EditorBuildSettings.asset) also enables ForestFinal as scene 0 and leaves SampleScene disabled, so the default scene list starts in the same presentation. In **File → Build Profiles**, select this profile, make it active, and confirm **Windows 64-bit** with `Assets/Scenes/ForestFinal.unity` enabled. If Unity reports a missing platform module, install it for the same editor version through Unity Hub. Leave Play Mode, choose **Build** or **Build and Run**, and select your own output folder and `ForestFinal.exe` filename. Distribute the complete output folder, including the data directory and player libraries. **Alt+F4** exits the Windows player.

Build products, local screenshots, videos, and hardware-specific reports are optional delivery artifacts, not prerequisites for a clean clone. The repository includes the runtime assets and verification source: [full scene acceptance](AgentScripts/VerifyForestFinal.cs), [environment acceptance](AgentScripts/VerifyForestEnvironment.cs), and [Editor tests](Assets/Tests/Editor/). The acceptance scripts require an Editor script runner; they do not add menu items automatically.

### Earlier scenes

[ForestDemo](Assets/Scenes/ForestDemo.unity) preserves the original wind visualization controls. The earlier [DatamoshForest](Assets/Scenes/Datamosh/DatamoshForest.unity), eight-second [CameraTest](Assets/Scenes/Datamosh/CameraTest.unity), and standalone [DatamoshLab](Assets/Scenes/Datamosh/DatamoshLab.unity) also remain available. [Camera prototype details](Assets/Datamoshing/README.md)

**Local ForestDemo controls.** In the Project window, open [ForestDemo](Assets/Scenes/ForestDemo.unity) and press **Play**. Right-click the Game view to control the camera. Use **WASD** to move, the **mouse** to look around, and **Left Shift** to sprint. Press **Esc** to open graphics settings for tree distance, brightness, FOV, reflections, motion feedback and the frame counter. Movement accelerates and slows down smoothly, with stronger datamoshing trails at higher speeds.

## Earlier Results and Project Notes

**Forest wind integration.** `ForestDemo` brings the night forest, creek, camera trails and wind together. All 161 trees share one 2D wind field whose origin and size follow the terrain. Particle trails, streamlines, streaklines, arrows and a speed heatmap visualize that same field along the terrain. The current tree animation uses CPU mesh deformation; the HLSL approach above remains planned.

**Performance progress.** Nearby trees receive priority, while other trees take turns updating their geometry. All trees continue simulating wind response, with less leaf flutter at a distance and lighter wind-trail meshes. In the same Editor view with 81 trees, particle trails and wind arrows enabled, average frame time improved from about **107 ms to 33 ms** (roughly **9 to 30 FPS**). The original wind test scene remains compatible.

**Authored demonstration.** Select `Forest Gust Demonstration` in the Hierarchy. In Play Mode, its Inspector has **Replay fixed camera** and **Replay moving camera** buttons. Each run lasts eight seconds and restores normal exploration afterward. Both reset the shared wind and vegetation state, use the same initial camera pose and FOV, and reproduce the same wind. Move `Camera Start`, `Path Control 1`, `Path Control 2`, `Path Finish` and `Gust Inlet` in Edit Mode to adjust the demonstration. The two canopy probes reference actual deforming mesh vertices.

**Volumetric clouds.** `Volumetric Clouds` is a saved scene object. Its Transform sets the volume bounds. Its material exposes 3D density coverage, extinction, view samples and light samples. Ray marching accumulates transmittance through the volume and toward the main light. The existing day/night transition fades the clouds, and the creek reflection renders the same volume. The former particle cloud object is saved inactive.

**Natural daylight and canopy shafts.** Press **N** in Play Mode to see the daylight preset. Sky, horizon and ground fill give the forest directional ambient lighting, with daylight tone mapping that fades out at night. The saved `Forest Sun Shafts` volume integrates thin scattering against scene depth and real-time canopy shadows. Adjust the sun and fill on `LightEnvironment`, and the air density, scattering and sample count on the volume's material. [Daylight screenshots, measurements and editing guide](docs/forest-daylight-review/REPORT.md)

**Measured wind comparison.** Three fluid-grid repetitions and three seeded-noise repetitions use the same two trees, vertex probes, camera and 20-second window, with an additional background-only reference. The fluid-grid wind peaks occur at 1.78 s and 5.86 s after background subtraction. The finite-width gust and pressure projection produce measurable changes earlier than the ideal distance/speed estimate. Raw data, paired camera samples, curves, screenshots and performance comparisons are in the [December 1 validation report](docs/forest-final-review/REPORT.md).

**Relative-motion experiments.** A separate datamoshing lab separates camera rotation/FOV from local screen motion, adds controlled history lag and afterglow, and keeps feedback in camera-owned render buffers. It supports speed or live-slider control, adjustable history weight, circular coverage with an invert option, and feedback updates at a selected FPS or every N rendered frames. The original scenes retain Classic Feedback. Accurate CPU wind-deformation motion vectors remain future work.

**Expected result.** We plan to record one fixed shot and one fly-through. In the fixed shot, the nearer crown should bend first and its shadow should move across the bank. For the replay check, we will pause each run at 2 and 4 seconds and inspect the marked branches and shadows through the same fixed camera. We will add the paired clips and describe what we actually observed once the forest runs.

<details>
<summary>Current starter scene, November 13, 2026</summary>

The main camera shows the starter skybox and horizon.

![Unity starter camera showing a blue sky fading into a gray horizon](docs/images/starter-scene.png)

</details>

## Credits and References

Our team is Qiuyi Chen, Wenting Zhang, Zhehao Cai and Zhongbo Sun. Professor Carter Slocum suggested exploring physically based wind models alongside noise functions.

- Renaldas Zioma describes how a vertex shader can animate trees using a wind field. [GPU Gems 3, Chapter 6](https://developer.nvidia.com/gpugems/gpugems3/part-i-geometry/chapter-6-gpu-generated-procedural-wind-animations-trees)
- We are considering these visual references for the tree canopy and creek surface. [StylizedTrees by mozankatip](https://github.com/mozankatip/StylizedTrees) · [Uber Stylized Water by MatrixRex](https://github.com/MatrixRex/Uber-Stylized-Water)
- Jam2go’s real-time datamoshing demo inspired the camera trails in `CameraTest` and `DatamoshForest`. [Unreal demo](https://www.youtube.com/watch?v=Uapad3pVxBY)


### ForestFinal asset provenance

[Asset sources, licenses, and modifications](Assets/MoonlitBloom/Art/SOURCES.md) cover the added textures, ambient audio, botanical models, and generated geometry. StylizedTrees by Mert Ozan Katipoglu retains its [MIT license](Assets/ThirdParty/StylizedTrees/LICENSE.txt). Poly Haven textures, Wolfgang_'s cricket ambience, and Sojan's frog recording are CC0; the creek recording is **CC BY 3.0** and requires the following credit with distributed builds:

> Creek ambience adapted from “Stream Sounds” by kurt, OpenGameArt.org, licensed under CC BY 3.0. Converted to mono, resampled, loop crossfaded and level adjusted.

[Stream recording](https://opengameart.org/content/stream-sounds) · [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). The botanical meshes were authored with Blender 5.2/Python; concepts used the OpenAI image-generation tool as art references. These authoring tools are not required to play or build the supplied Unity scene.
