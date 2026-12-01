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

The current demo combines forest exploration, datamoshing and a shared wind field. Install **Unity Editor 6000.3.25f1** through Unity Hub. The project manifest requests **Universal Render Pipeline 17.3.0**, which Unity resolves on first open. [Editor version](ProjectSettings/ProjectVersion.txt) · [Package manifest](Packages/manifest.json)

1. Clone the repository if you need a fresh copy.

   ```powershell
   git clone https://github.com/sunnyb179/580-Group-Project.git
   cd 580-Group-Project
   ```

2. In Unity Hub, choose **Add project from disk** and select the folder containing `Assets`. On Windows with the default Hub install location, you can also launch the editor from that folder in PowerShell.

   ```powershell
   & "$env:ProgramFiles\Unity\Hub\Editor\6000.3.25f1\Editor\Unity.exe" -projectPath .
   ```

3. In the Project window, open [ForestDemo](Assets/Scenes/ForestDemo.unity) and press **Play**. Right-click the Game view to control the camera. Use **WASD** to move, the **mouse** to look around, and **Left Shift** to sprint. Press **Esc** to release the cursor and show the wind visualization options; these hide while controlling the camera. Movement accelerates and slows down smoothly, with stronger datamoshing trails at higher speeds.

   The earlier [DatamoshForest](Assets/Scenes/Datamosh/DatamoshForest.unity) and eight-second [CameraTest](Assets/Scenes/Datamosh/CameraTest.unity) scenes remain available. [Camera prototype details](Assets/Datamoshing/README.md)

   For controlled comparisons, open [DatamoshLab](Assets/Scenes/Datamosh/DatamoshLab.unity). It compares **Classic Feedback** with **Relative Motion**, with independent feature switches, diagnostic views, and replayable camera/object paths. The panel includes **Reset Lab**, four presets, session-only A/B settings, and searchable English help. [English Lab manual](Assets/Datamoshing/DatamoshLabManual.md) · [Implementation and limitations](Assets/Datamoshing/README.md#comparison-lab)

## Results

**Forest wind integration.** `ForestDemo` brings the night forest, creek, camera trails and wind together. All 81 trees share one 2D wind field whose origin and size follow the terrain. Particle trails, streamlines, streaklines, arrows and a speed heatmap visualize that same field along the terrain. The current tree animation uses CPU mesh deformation; the HLSL approach above remains planned.

**Performance progress.** Nearby trees receive priority, while other trees take turns updating their geometry. All trees continue simulating wind response, with less leaf flutter at a distance and lighter wind-trail meshes. In the same Editor view with 81 trees, particle trails and wind arrows enabled, average frame time improved from about **107 ms to 33 ms** (roughly **9 to 30 FPS**). The original wind test scene remains compatible.

**Current camera prototype.** The forest scene supports first-person exploration and speed-dependent trails using motion vectors and frame feedback. History resets when the effect starts and automatically matches the Game view resolution. Smooth sprint FOV changes are planned next.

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
