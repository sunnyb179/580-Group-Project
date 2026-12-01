# Botanical V3 DCC contract

All authoring scripts run in Blender 5.2, not the system Python runtime. The `.blend` files stay outside `Assets` to prevent Unity's automatic Blender import.

## Shared utility: botanical_mesh.py

Do not edit this module from species scripts. Import it after adding its directory to `sys.path`.

```python
from botanical_mesh import MeshBuilder, bezier, mix, unit
g = MeshBuilder(height=1.10)   # meters, Blender Z-up
```

`MeshBuilder` methods:

- `vertex(position, normal, uv, color, kind)` returns a vertex index. `color` is a three-channel **linear RGB** tuple. Normal must be nonzero and finite. `kind` is `0` for stem/leaf, `1` for petal/bud, `2` for pollen.
- `face(indices)` accepts a triangle or polygon; triangulates, skips zero-area triangles, and matches winding to supplied vertex normals.
- `shell(fn, steps, across, thickness, pigment, kind)` makes a thin, closed curved surface. `fn(t,s)` returns a Vector, with `t` in `[0,1]`, `s` in `[-1,1]`; it must also accept `s ± .0005` for derivatives. `pigment(t,s,side)` returns linear RGB, with `side` equal to `1` or `-1`. Use a tiny nonzero root/tip width so derivatives remain valid.
- `tube(curve, r0, r1, steps=16, sides=8, color=(...), kind=0)` makes a capped curved stem/filament. `curve(t)` returns a Vector.
- `ellipsoid(center, radii, rotation, color, kind, sides=10, rings=6)` makes smooth solid pollen sacs/buds. `rotation` is a Blender Quaternion; all radii must be positive.
- `create(name, height=None)` returns one mesh object with custom smooth normals, `Color`, `PetalUV` and `BotanicalData`. It adds no material; append exactly one shared material in the species authoring script. `height` controls UV1 normalization, not mesh scaling.

Each species must fit its own actual height before export: Lily 1.50m, Cup 1.10m, Daisy .85m, Bell 1.80m. If vertex Z is rescaled, adjust normals with inverse Z scale and rewrite UV1.y = final Z / height. Preserve UV1.x; this is material kind data, not lightmap UVs.

## Export

One FBX per species and LOD, one mesh and one material slot. Keep filenames such as `Lily_LOD0.fbx`, but name the **internal object and mesh** `MoonLily_Near`, `MoonLily_Mid`, `MoonLily_Far` (corresponding species names for other flowers). Unity interprets `_LOD1` inside an FBX as an automatic LOD-group child and warns about missing siblings. When updating a model, preserve its existing `.meta` file. Export only the selected mesh:

```python
bpy.ops.export_scene.fbx(
    filepath=path, use_selection=True, object_types={'MESH'},
    use_mesh_modifiers=True, use_triangles=True, mesh_smooth_type='OFF',
    axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=True,
    bake_anim=False, colors_type='LINEAR')
```

The mesh root is `(0,0,0)`. Unity receives Y-up mesh coordinates. COLOR values are already **linear**; do not apply another gamma-to-linear conversion. Import supplied normals and calculate MikkTSpace tangents. Do not generate lightmap UVs over UV1.

`MoonlitFlowerLibrary.authoredMeshes` indexes `species * 3 + lod`: Lily `[0..2]`, Cup `[3..5]`, Daisy `[6..8]`, Bell `[9..11]`. Imported meshes are borrowed; only procedural fallback meshes are destroyed by the library.

## Frozen family inventory

These are the actual exported triangle counts recorded by each species' validation JSON, not aspirational budgets. All twelve files are single-mesh, single-material assets with two UV channels and linear vertex color. LOD0 preserves close-view curvature; Unity's distance thresholds and instance counts control its cost. DCC validation does not replace the final Unity visual/performance check.

| Species / library index | Height | FBX filename stem | Near triangles | Mid triangles | Far triangles | Leaf blades: near / mid / far |
| --- | --- | --- | ---: | ---: | ---: | --- |
| Moon lily / 0 | 1.50 m | `Lily_LOD` | 13,518 | 1,296 | 348 | 20 / 14 / 8 |
| Velvet cup / 1 | 1.10 m | `VelvetCup_LOD` | 7,656 | 858 | 188 | 16 / 10 / 6 |
| Double daisy / 2 | 0.85 m | `DoubleDaisy_LOD` | 10,256 | 732 | 152 | 13 / 9 / 6 |
| Bell spire / 3 | 1.80 m | `BellSpire_LOD` | 18,478 | 1,296 | 470 | 12 / 8 / 6 |

Append `0.fbx`, `1.fbx` or `2.fbx` to each filename stem. Internal names respectively use `MoonLily`, `VelvetCup`, `DoubleDaisy`, `BellSpire`, followed by `_Near`, `_Mid`, `_Far`. The twenty-leaf specification applies to **near Moon lily**, not every flower family; leaf counts exclude small floral sepals.

Near-model shape inventory:

- **Moon lily:** one six-tepal flower with alternating inner/outer whorls, two closed side buds, six pollen sacs and a pistil. Twenty leaves include eight long petioles rising from near the root. Crown diameter is parameterized around a nominal .62 m; the rotated, recurved crown's bounds differ slightly from this parameter.
- **Velvet cup:** one five-petal main cup, a .55-scale lateral flower, and one closed bud. Six root-born petioles add overlapping ovate foliage to the main-stem and branch leaves.
- **Double daisy:** main flower with fourteen outer and nine staggered inner petals, one smaller lateral flower and one closed bud. Thirteen lobed leaves form its lower fan; see `DoubleDaisy.md` for its detailed source and audit notes.
- **Bell spire:** one broad arcing stem, four hanging round-shouldered flowers with full inner/outer walls and five-lobed reflexed lips, plus three top buds. All LODs retain all four open bells. Six of its twelve near leaves rise from the basal fan; the mid/far versions simplify buds and filaments.

Editable sources are `Lily_authoring.blend`, `VelvetCup_authoring.blend`, `DoubleDaisy_authoring.blend`, and `BellSpire_authoring.blend`, with matching `author_*.py` scripts. Each includes its complete runtime LOD family; Lily and Bell also retain the higher-resolution master. Counts are recorded in `lily-validation.json`, `velvetcup-validation.json`, `daisy-validation.json`, and `bell-validation.json`.

## Current Lily checkpoint

The frozen Lily runtime FBXs use 13,518 / 1,296 / 348 triangles. Near retains 20 leaves with 16 longitudinal by 6 transverse samples and complete thin shells. The higher near budget preserves the approved leaf curvature; the scene controls cost through the near-LOD distance. `audit_fbx.py` reimports these FBXs without modifying them and validates one material, two UV sets, linear colors, 1.5m height, root position and every corner normal.

`author_lily.py` directly samples all three LODs from the same authored curves. Automatic collapse was rejected because it damaged thin shells; the rejected reducer has been removed. Its default execution updates authoring/studio files only; `-- --export` opts into runtime export after validation. `Lily_authoring.blend` includes the high-resolution master and every runtime LOD. Final material appearance is assessed in Unity, separately from the neutral studio images.

Bell's near model intentionally retains 18,478 triangles to preserve four complete bell walls and smooth foliage. Its 1,296 / 470-triangle mid/far meshes simplify the same source curves directly. `author_bell.py` defaults to authoring/studio output; `-- --export` also updates its FBXs. The source validation checks finite unit normals, correct height/root, both UV sets and the single material slot. Lily additionally passed read-only FBX roundtrip validation after the final export. Final Bell import/render validation is performed in Unity with the rest of the family.

## Provenance

Original project-authored geometry, generated from explicit artist-controlled curves in Blender 5.2. The project's `docs/moonlit-bloom/concepts-v2/03-botanical-props.png` is the visual reference. No third-party mesh or texture is embedded. Current studio images use vertex pigment and a neutral Principled shader; the Unity botanical surface textures are managed separately.
