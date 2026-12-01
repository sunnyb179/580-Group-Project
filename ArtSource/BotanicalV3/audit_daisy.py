"""Reimport the exported DoubleDaisy FBXs; report without editing runtime assets."""
import bpy
import json
import math
from pathlib import Path

root = Path(__file__).resolve().parents[2]
results = []
for lod in range(3):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    path = root / f'Assets/MoonlitBloom/Art/Models/BotanicalV3/DoubleDaisy_LOD{lod}.fbx'
    bpy.ops.import_scene.fbx(filepath=str(path), use_custom_normals=True, colors_type='LINEAR')
    objects = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    assert len(objects) == 1, 'Each LOD must contain exactly one mesh'
    obj = objects[0]
    mesh = obj.data
    mesh.calc_loop_triangles()
    assert '_LOD' not in obj.name and '_LOD' not in mesh.name
    assert len(mesh.materials) == 1 and len(mesh.uv_layers) == 2 and len(mesh.color_attributes) == 1
    normals = [n.vector.copy() for n in mesh.corner_normals]
    assert all(all(math.isfinite(c) for c in n) and .99 < n.length < 1.01 for n in normals)
    kinds = mesh.uv_layers[1]
    assert all(abs(v.uv.x-round(v.uv.x)) < .001 and 0 <= v.uv.x <= 2 and -.001 <= v.uv.y <= 1.001 for v in kinds.data)
    assert all(all(math.isfinite(c) and 0 <= c <= 1 for c in entry.color)
               for entry in mesh.color_attributes[0].data)
    points = [obj.matrix_world @ v.co for v in mesh.vertices]
    lo = min(p.z for p in points)
    hi = max(p.z for p in points)
    assert abs(lo) < .001 and abs(hi-.85) < .001
    assert not any(not all(math.isfinite(c) for c in v) for v in points)
    areas = [((points[t.vertices[1]]-points[t.vertices[0]]).cross(points[t.vertices[2]]-points[t.vertices[0]])).length*.5
             for t in mesh.loop_triangles]
    record = {
        'file': str(path.relative_to(root)), 'name': obj.name,
        'vertices': len(mesh.vertices), 'triangles': len(mesh.loop_triangles),
        'root_z': lo, 'height_m': hi-lo,
        'material_slots': len(mesh.materials), 'uv_names': [v.name for v in mesh.uv_layers],
        'linear_color_attribute': mesh.color_attributes[0].name,
        'normal_length_range': [min(n.length for n in normals), max(n.length for n in normals)],
        'zero_area_triangles': sum(a < 1e-12 for a in areas),
        'kind_counts': {str(kind): sum(abs(v.uv.x-kind) < .001 for v in kinds.data) for kind in range(3)},
    }
    assert record['zero_area_triangles'] == 0
    results.append(record)
output = root / 'output/moonlit-bloom/v3/daisy-fbx-roundtrip-audit.json'
output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(json.dumps(results, indent=2), encoding='utf-8')
print('DAISY_FBX_ROUNDTRIP_PASS ' + json.dumps(results))
