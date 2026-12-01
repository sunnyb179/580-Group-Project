# Architectural V4 materials

Original procedural assets authored for Moonlit Bloom. No external images, textures, or third-party assets are used. The deterministic NumPy/Pillow source is `generate_materials.py`; seeds are embedded. Generated 2026-12-01.

Run `python ArtSource/ArchitecturalV4/generate_materials.py` from the project directory. Four opaque RGB 1024-square PNG files are written under `Assets/MoonlitBloom/Art/Textures`. Previews and 3-by-3 repeat sheets go under `output/moonlit-bloom/v4`; numeric checks are saved alongside this source.

- Slate represents a continuous blue-gray cleaved stone surface, **not** complete shingles, grout, brickwork, or individual tile boundaries. Reference scale: 0.32 m per repeat.
- Moss is an opaque surface of varied teal, fern-green and yellow-green cushion colonies and fine sponge organization. Patch silhouette/edge fuzz belongs to the receiving mesh/shader. Reference scale: 0.28 m per repeat.
- Basecolor: import as sRGB, repeat wrap, mipmaps, anisotropic filtering 4–8.
- Normal: Unity NormalMap, sRGB off, repeat wrap, mipmaps. Standard tangent +Y, accounting for image-row versus texture-V direction. Start normal strength at 0.65 for slate and 0.55 for moss, then inspect in context.
- Starting material values: metallic 0; slate smoothness 0.22–0.30; moss smoothness 0.10–0.18. Neither map contains illumination, AO, a directional highlight, or an alpha mask.

The field and its derivatives are periodic. First and last image pixels are adjacent samples, not duplicated rows; wrap discontinuity is assessed against normal adjacent-pixel variation. Final in-engine inspection and importer setup are the integrating agent's responsibility.
