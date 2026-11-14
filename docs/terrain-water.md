# Forest terrain and creek prototype

Open `Assets/Scenes/terrain and water.unity`. The `Forest Terrain and Creek`
component generates the prototype in both Edit mode and Play mode. Generated
meshes are temporary; the scene saves the seed, settings, prefab and shader
references and reconstructs the same landscape when opened.

- 160 × 160 unit forest, four Perlin noise octaves, 180 × 180 grid cells.
- Curved creek with a gently sloping surface, a carved bed, exposed earth banks,
  and a still water surface. Water is an opaque prototype shader; wind-driven ripples are not implemented yet.
- 5 sample trees drawn from the project's existing StylizedTrees prefabs, with
  randomized rotation/scale and a clear strip beside the creek.
- Ground MeshCollider; initial camera overlooks the creek valley.

Scripts and shader are in `Assets/Scripts/terrain_water`. Change `seed`,
`hillHeight`, `creekWidth`, or `treeCount` on the component, then use its context
menu **Rebuild forest and creek**. **Tools > Terrain Water > Render Preview**
renders an image to `docs/images/terrain-water-preview.png`.

The supplied OpenGL assignment was read as reference material. The implementation
reuses its four-octave noise (frequency ×2 / amplitude ×0.5), height-grid triangles,
and separate water surface concepts. Unity's PerlinNoise replaces the original
gradient-grid implementation. Creek carving, shoreline colors and tree placement
extend those techniques for this project. This is a custom terrain mesh rather
than Unity's Terrain painting system.
