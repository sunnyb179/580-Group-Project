"""Read-only validation of all three VelvetCup FBX exports in Blender 5.2."""
import bpy,json,math
from pathlib import Path

root=Path(__file__).resolve().parents[2]
report=[]
for lod in range(3):
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    source=root/'Assets/MoonlitBloom/Art/Models/BotanicalV3'/('VelvetCup_LOD'+str(lod)+'.fbx')
    bpy.ops.import_scene.fbx(filepath=str(source),use_custom_normals=True,colors_type='LINEAR')
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(objects)==1
    obj=objects[0];mesh=obj.data;mesh.calc_loop_triangles()
    assert len(mesh.materials)==1 and len(mesh.uv_layers)==2 and len(mesh.color_attributes)==1
    assert '_LOD' not in obj.name
    points=[obj.matrix_world@v.co for v in mesh.vertices]
    low=min(p.z for p in points);high=max(p.z for p in points)
    assert abs(low)<.001 and abs(high-1.1)<.001
    normals=[n.vector.copy() for n in mesh.corner_normals]
    assert all(all(math.isfinite(c) for c in n) and .99<n.length<1.01 for n in normals)
    kind=mesh.uv_layers[1]
    assert all(abs(k.uv.x-round(k.uv.x))<.001 and 0<=k.uv.x<=2 and -.001<=k.uv.y<=1.001 for k in kind.data)
    report.append(dict(name=obj.name,triangles=len(mesh.loop_triangles),height_m=high-low,root_z=low,materials=1,uv_sets=2,linear_COLOR=True,normal_length_range=[min(n.length for n in normals),max(n.length for n in normals)]))
(root/'output/moonlit-bloom/v3/cup-fbx-roundtrip-audit.json').write_text(json.dumps(report,indent=2))
print('CUP_FBX_ROUNDTRIP_PASS '+json.dumps(report))
