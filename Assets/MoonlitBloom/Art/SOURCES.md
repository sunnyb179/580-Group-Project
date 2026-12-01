# Moonlit Bloom Valley asset provenance

Acquired on 2026-12-01. These files are sourced assets, not AI-generated textures or field recordings.

## Textures

All texture pairs below are the provider's **1K JPEG diffuse and OpenGL normal maps**, downloaded without alteration. Import normals as Unity NormalMap textures; diffuse maps use sRGB. The project may tint diffuse colors in its materials. No displacement textures or tessellation are required.

| Repository files under `Textures/` | Original asset and creator | License | Intended use |
| --- | --- | --- | --- |
| `leafy_grass-basecolor.jpg`, `leafy_grass-normal.jpg` | [Leafy Grass](https://polyhaven.com/a/leafy_grass), Charlotte Baglioni | CC0 1.0 | Meadow ground |
| `forest_ground_04-basecolor.jpg`, `forest_ground_04-normal.jpg` | [Forest Ground 04](https://polyhaven.com/a/forest_ground_04), Rob Tuytel; minor adjustment by Rico Cilliers | CC0 1.0 | Soil paths and creek banks |
| `cobblestone_floor_001-basecolor.jpg`, `cobblestone_floor_001-normal.jpg` | [Cobblestone Floor 001](https://polyhaven.com/a/cobblestone_floor_001), Rob Tuytel | CC0 1.0 | Cottage/bridge stone |
| `medieval_wood-basecolor.jpg`, `medieval_wood-normal.jpg` | [Medieval Wood](https://polyhaven.com/a/medieval_wood), Rob Tuytel | CC0 1.0 | Cottage timber/door/shutters |
| `mossy_rock-basecolor.jpg`, `mossy_rock-normal.jpg` | [Mossy Rock](https://polyhaven.com/a/mossy_rock), Rob Tuytel | CC0 1.0 | Natural creek rocks and mossy boulders; distinct from building cobbles |

Primary license: [Poly Haven asset license](https://polyhaven.com/license), [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). Poly Haven permits asset use, modification and redistribution under CC0; attribution is recorded here voluntarily. Provider metadata and exact file URLs can be obtained from `https://api.polyhaven.com/info/<asset-id>` and `https://api.polyhaven.com/files/<asset-id>`.

## Audio

| Repository file under `Audio/` | Source | License and modifications |
| --- | --- | --- |
| `night-crickets.mp3` | [Crickets Ambient Noise - loopable](https://opengameart.org/content/crickets-ambient-noise-loopable), **Wolfgang_**; original `crickets_1.mp3` | **CC0 1.0**. Original MP3 bytes unchanged, filename renamed. Stereo, 44.1 kHz, approximately 11.45 seconds. |
| `creek-loop.wav` | [Stream Sounds](https://opengameart.org/content/stream-sounds), **kurt**; `stream1.ogg` in `stream-waterfall.zip` | **CC BY 3.0**. Field recording converted from 48 kHz stereo to 32 kHz mono, one-second equal-power tail/head crossfade, peak level reduced to 0.5, written as PCM16 WAV. Result approximately 30.896 seconds. |

**Required creek attribution, retain in any distributed project/game credits:**

> Creek ambience adapted from “Stream Sounds” by kurt, OpenGameArt.org, licensed under CC BY 3.0. Converted to mono, resampled, loop crossfaded and level adjusted.

[Original recording](https://opengameart.org/content/stream-sounds) · [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)

The stream recording author describes recording the source during a camping trip. The exact biological source of the crickets is not independently verified; do not describe it as a newly recorded project sound. These files are environmental ambience, not a soundtrack. Audio listening and final mix acceptance should be checked in the running scene; numeric headroom and a smoothed seam do not prove subjective quality or loudness compliance.

## Generated geometry

The V4 slate shingles and cushion moss use four original 1024-square RGB textures. Their deterministic authoring source, texture scale and repeat checks are recorded in `ArtSource/ArchitecturalV4/`. Roof and bridge moss uses curved, seam-following meshes and an edge mask. Shallow gravel bars use original seeded meshes and the credited Mossy Rock maps.

The V4 creek material is authored in this project. Its art reference is the [MatrixRex Uber Stylized Water showcase](https://github.com/MatrixRex/Uber-Stylized-Water), cited in the project README. The [project presentation, Terrain and Creek](https://docs.google.com/presentation/d/1WIJ6ZBCIETb5TthtM24bfieVSEi6Ot-3xQuFgLcWHTE/edit#slide=id.h3afe464c092edc90_0_15) describes downstream highlights that follow creek bends and respond to lateral wind. The runtime samples scene depth, refracts the rendered bed, adds broken contact foam, and mixes reflected color and moonlight across the moving surface. The submerged pebble meshes use original seeded geometry with the project's existing mossy-rock maps.

`MoonlitLandmarks.cs` authors the cottage, segmented stone bridge, roof shingles, window frames, timber braces, chimney and creek rocks as original deterministic mesh geometry for this project. It does not embed a downloaded building model. The finished meshes are batched by shared material and reconstructed from the component's settings. The cottage is an exterior landmark; its collision is intentionally solid, with no playable interior.

The moonlit scene concept was generated with the built-in OpenAI image generation tool in this project chat; it is an art-direction reference, not a runtime background asset or a performance benchmark.

`MoonlitFineGrass`, `MoonlitEcology` and `MoonlitPetals` create original deterministic grass, fern, rock, log, mushroom and drifting-petal geometry. Tree prefabs reuse the pre-existing `ThirdParty/StylizedTrees` project assets; their original notices and licenses continue to apply and are not replaced by the CC0 texture licenses above. The old `MoonlitHeroFlowers` and `coniferous_forest` plant references remain available for compatibility; the rebuilt flower family uses the original authored models described below.

## Botanical V3 models and surface maps

The moon lily, velvet cup, double daisy and bell spire are original models authored for this project with explicit curved surfaces in Blender 5.2. Editable `.blend` files and reproducible Python source live in `ArtSource/BotanicalV3/`; exported runtime FBXs live in `Models/BotanicalV3/`. They are not downloaded third-party models. Their visual reference is the concept sheet generated in this project chat at `docs/moonlit-bloom/concepts-v2/03-botanical-props.png`.

`Textures/BotanicalV3/` contains three original 2048×1024 numeric atlases generated by `AgentScripts/BuildBotanicalMaterials.cs`: surface variation with smoothness in alpha, tangent-space micro normals, and thickness with micro occlusion. Left tile is leaf, right tile is petal. All three use linear sampling; COLOR in the FBX supplies linear species pigment. No photographed source, baked scene lighting or third-party texture is embedded in these maps.

`MoonlitCampfire` adds original pebble-ring, logs, coals, roasting sticks and marshmallow geometry; `MoonlitLandmarks` adds the original rooted stump, growth rings and diagonal axe. Existing credited wood and moss maps are reused on their materials. The stump's bark samples the vertical-bark region of the project's existing `ThirdParty/StylizedTrees/Textures/T_Trunk_BaseColor.png`; that tree asset's original license continues to apply.

# Quiet frog call

- Asset: `Audio/frog-bank.wav`.
- Original: **Frog Croak Ambient**, **Sojan**, 2017-07-13. Real pond frog recorded with a Tascam DR-05.
- Source and explicit CC0 license: https://freesound.org/people/Sojan/sounds/397568/
- Public high-quality preview used (same CC0 recording): https://cdn.freesound.org/previews/397/397568_5477651-hq.mp3
- Processing: excerpt 15–18 seconds, mono 24 kHz PCM16, peak adjusted to 0.42, 120 ms fade at both boundaries. The full original remains available from the source page; no account-only download was accessed.
- Recommended courtesy credit: “Frog Croak Ambient by Sojan / Freesound, CC0; excerpt and level adjustment.”
- Validation: decoded successfully, duration/channel/rate/peak and fades checked. The available assistant tool explicitly does not support audio input, so listening quality has not been represented as verified.
