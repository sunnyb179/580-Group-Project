# Moonlit Bloom Valley — production plan

## Visual target

The initial `concept.png` and the three `concepts-v2/` sheets are art-direction targets, not screenshots. The current composition follows a creek-side camp and turning woodland trail into an irregular enclosed flower glade, with an axe stump as a close landmark. Retain silver-blue moonlit water, lavender/ivory flower communities, framing trees, warm cottage windows, a stone bridge, stars, clouds and localized mist. Primary presentation: an explorable 3D scene.

The work began at commit `915fb4e` with a copy of `Assets/Scenes/ForestDemo.unity`. The scene developed as Moonlit Bloom Valley now ships as [ForestFinal](../../Assets/Scenes/ForestFinal.unity). Its code, shaders, materials and art live in `Assets/MoonlitBloom/`.

## Existing systems and decisions

- Keep the existing CharacterController-based ForestWalk for exploration and the shared ForestWindField solver for a common environmental wind signal.
- The original CPU tree deformation scales poorly for a dense meadow vista. New flowers use spatially grouped GPU instances and light vertex animation. Tree count, LOD and shadows remain bounded; visible movement is sampled from the common wind field.
- The dedicated valley generator now supplies the continuous core/streamed height field, bank and trail shaping, bridge/cottage clearing and GPU water surface. Ground and collision are prepared before streamed decoration within an incremental generation budget.
- Keep datamoshing optional for demonstration; the default presentation should show the environment clearly. Preserve all existing lab work.
- Original lighting and materials are reused only through dedicated copies where needed. One shadow-casting moon, warm window accents, one local campfire light, sky ambient light and restrained bloom establish the palette.

## Implementation sequence

1. Duplicate the source scene and record hardware, resolution and a comparable baseline. Inspect existing meshes/materials before acquiring assets.
2. Build terrain, curved creek, walkable banks and an opening camera composition; add terrain colliders and a return-to-start control.
3. Add real flower/grass assets in cullable spatial batches. Concentrate detail at eye level, reduce density at distance, retain species/color grouping, keep frame-loop allocation bounded.
4. Add canopy silhouettes, distant terrain, a small material-rich stone/timber cottage and a functional arched bridge; retain collision and route readability.
5. Build a consistent sky/moon direction, moving soft clouds, sparse fireflies and localized low mist. Match color/value hierarchy in actual Unity captures.
6. Add licensed ambient water/night audio and record provenance; set import compression, loop behavior, spatial blend and voice budgets.
7. Add seeded surrounding terrain streaming only after the core vista works. Keep active chunks bounded; avoid promising unlimited detail or unbounded memory.
8. Test walking, bridge crossing, reset, re-entry, scene reopen, rendering and cleanup. Measure fixed viewpoints and a repeatable exploration route at a stated resolution. Tune the measured bottleneck, then compare again.
9. Deliver a clean scene, instructions, screenshots, asset credits and measured results. Clearly distinguish Editor measurements, standalone measurements and visual limitations.

## Targets and acceptance

- Primary target: 1920×1080, 60 FPS (16.7 ms); establish actual measurements on this RTX 5080 / Core Ultra 7 265F machine before claiming success.
- Moon/water are the lightest broad areas. Flowers have illuminated tips and darker foliage; the ground never becomes flat neon blue. Warm lights remain small accents.
- No full-screen depth of field or forced motion effects that interfere with exploration. No heavy per-flower GameObject population or real point light for every firefly.
- Static resources persist safely through edit/play cycles and are released on disable. Scene-specific quality overrides restore their previous values.
- Show performance context and limitations; test image similarity by looking at actual game renders, not only counting implemented features.

## V3 source status

Four authored Blender flower families now provide all three geometry LODs through one `MoonlitFlowerLibrary` in both the core and streamed world. Close-up LOD uses a 12m per-instance boundary; the other geometry boundary is 55m. The old separate hero-flower system remains only for compatibility. Campfire, axe stump, quiet frog calls, local mist and sparse wind strokes are integrated. The V3 Windows player has built successfully and completed three visible-player benchmark segments plus an independent long-distance streaming test. Remaining visual differences from the concept are recorded in `BOTANICAL-REVIEW-V3.md`.

## Refinement rules from the visual reviews

- Use an irregular forest clearing, with denser tree clusters surrounding a low flower basin. Domain-warped multi-scale Perlin noise combines flat meadow, gentle banks and steeper hills. One continuous height function serves the core and streamed chunks.
- Concentrate fallen wood, pebbles, ferns and mossy boulders on creek banks. Add separate grouped slope ecosystems, including 2–3 m ferns, while retaining the central vista.
- Replace coarse foreground grass cards with curved geometric blades and distance-based density budgets. Use the same authored moon lily, velvet cup, double daisy and bell spire models near and far through three LODs, rather than a separate foreground flower family. Shared linear surface/normal/thickness atlases add restrained tissue variation; silhouette and petal curvature come from the actual mesh.
- Ground blends grass/soil with triplanar mossy rock on slopes. Keep plant roots close to the ground value. Avoid saturated green leaves, bright flat flower stripes and identical repeated grass tufts.
- Keep local fog layers, restrained distant haze, small fireflies and real fluttering petals. Large halo balls and sharp regular water stripes were rejected in actual render reviews.

Artist references consulted for ecology, canopy normals and atmospheric depth:
- [Deserted House in Forest — artist breakdown](https://80.lv/articles/learn-how-to-set-up-a-deserted-forest-modular-environment-with-unreal-engine)
- [Cozy wooden cabin — grass, canopy and local fog breakdown](https://80.lv/articles/building-a-cozy-stylized-wooden-cabin-in-the-mountains-scene-using-custom-modular-kits-shaders)
- [Unity GPU optimization guidance](https://unity.com/how-to/gpu-optimization)

These informed placement and rendering choices; their Unreal-specific numerical settings were not copied into URP.

## Implementation status

- [x] Source inspected, clean baseline confirmed, dedicated branch and duplicate scene created.
- [x] Core valley and water
- [x] Instanced meadow and tree composition
- [x] Cottage / bridge / stones / sound
- [x] Sky / clouds / fog / fireflies
- [x] Exploration and bounded extension
- [x] Historical visual tuning and V2 streaming verification
- [x] V3 authored flower family, single-instance LOD and botanical material/AO revisions
- [x] V3 standalone build, visible-player screenshots and fixed/accelerated-tour/glade measurements
- [x] V3 independent long-distance streaming result

## V3 standalone evidence — local date 2026-12-01

`output/moonlit-bloom/final-v3/build-report.json` records a successful Windows 64-bit build, zero warnings/errors and 129,510,041 bytes. All 12 imported flower meshes are valid; the Editor test summary records 62/62 passing, and `v3/scene-validation.json` records 401 path samples with zero missing ground or blocked path samples.

Visible standalone measurement: 1920×1080, RTX 5080 / Core Ultra 7 265F, 120 FPS cap, after warmup. The ordinary 95-second tour is accelerated to 32 seconds for this benchmark, with the final 30 seconds sampled.

| Segment | Rendered FPS | P95 / P99 ms | Max ms | Rendered frames |
| --- | ---: | ---: | ---: | ---: |
| Fixed vista, 12s | 119.30 | 8.65 / 9.20 | 15.87 | 1,433 |
| Accelerated tour, final 30s of 32s | 119.26 | 8.68 / 9.26 | 13.85 | 3,579 |
| Flower glade, 12s | 119.83 | 8.38 / 8.63 | 11.93 | 1,438 |

Each report has `validRendering=true`, one counted main-camera render per recorded sample, and zero frames above 33.33ms or 50ms. The JSON files are `final-v3/fixed-vista.json`, `walking-tour.json` and `flower-glade.json`; Player screenshots are `standalone-start.png` and `standalone-tour-end.png` in the same directory. These are capped results on the stated machine, not an uncapped throughput claim. GPU timing and GC samples were unavailable and remain -1.

The separate `output/moonlit-bloom/final-v3-streaming/streaming-tour.json` and frame CSV record a PathX trip from Z26 to Z666 and back: approximately 1.28km, 16m/s Z advance, 8s warmup and 80.011s measured. All 9,546 samples have counted main-camera renders (`validRendering=true`): 119.31 rendered FPS, P95 8.66ms, P99 9.20ms and max 17.66ms. One frame exceeded 16.67ms; none exceeded 33.33ms, 50ms or 100ms. There were 71 generated/67 released chunks, a peak of 25 active external chunks and 0 missing ground in 318 probes. Streamer main-thread wall time was P99 2.04ms / max 4.25ms; nested stage times must not be added together.

The streaming route disables CharacterController and probes collision every 30 frames. It validates loading/rendering and sampled ground availability, not continuous player-collision behavior. The V2 Editor baseline used a 1.92km route and older assets, so these are separate evidence sets rather than a matched before/after performance comparison.

## Historical verification evidence (before V3)

Eight numbered assembly captures record the material/composition iterations. Assembly 08 includes corrected planar-reflection UV sampling. Core features are implemented; the generated concept remains an art target, not a claim of pixel-identical reproduction.

The existing 62 Editor tests passed. `output/moonlit-bloom/verification.json` records 9 scene checks: creek-path ground samples, bridge deck collision, two playing audio loops, three streamed positions, rebuilding streamed ground, returning mesh/chunk counts to their initial bound, and populated vegetation. The bridge sample-to-sample rise was 0.106m, below the controller's 0.30m step offset.

The fixed vista measured about 80.2 FPS in the Editor at 1920×1080 before the final reflection pass, with 1,442 draws and 2.88M triangles. This is intermediate evidence, not the final standalone claim. The initially reported 114.8 FPS run had zero render counters and is unsuitable for performance comparison.

The standalone benchmark warms up, records a fixed vista and a repeatable walking tour, verifies actual main-camera render callbacks, and captures the Player output. Invalid profiler counters are reported as -1. It is dormant unless launched with `-moonlit-benchmark <output-directory>`.

Earlier Player results remain in `output/moonlit-bloom/final/`: 113.63 FPS fixed vista and 115.83 FPS walking tour at 1920×1080 on RTX 5080 / Core Ultra 7 265F, with a 120 FPS cap. GPU timings and GC samples were unavailable. Hidden-window measurements had zero main-camera render callbacks and are excluded. These screenshots and measurements describe the earlier asset set, not the current V3 flower models or final performance.

That earlier build had 0 warnings / 0 errors and was 117,677,440 bytes. Its 140,000 meadow instances, 120,000 grass tufts and 1000 separate dimensional flowers are historical counts and no longer describe the V3 population. Current asset parameters are in `asset-manifest-v3.json`; current standalone evidence is recorded in the V3 section above.
