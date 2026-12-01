"""Read-only FBX roundtrip validation; does not alter any runtime asset."""
import bpy,json,math
from pathlib import Path
root=Path(__file__).resolve().parents[2]
result=[]
for lod in range(3):
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    path=root/'Assets/MoonlitBloom/Art/Models/BotanicalV3'/('Lily_LOD'+str(lod)+'.fbx')
    bpy.ops.import_scene.fbx(filepath=str(path),use_custom_normals=True,colors_type='LINEAR')
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(objects)==1
    obj=objects[0];mesh=obj.data;mesh.calc_loop_triangles()
    assert len(mesh.materials)==1 and len(mesh.uv_layers)==2 and len(mesh.color_attributes)==1
    normals=[n.vector.copy() for n in mesh.corner_normals]
    assert all(all(math.isfinite(c) for c in n) and .99<n.length<1.01 for n in normals)
    kinds=mesh.uv_layers[1]
    assert all(abs(v.uv.x-round(v.uv.x))<.001 and 0<=v.uv.x<=2 and -.001<=v.uv.y<=1.001 for v in kinds.data)
    points=[obj.matrix_world@v.co for v in mesh.vertices]
    lo=min(p.z for p in points);hi=max(p.z for p in points)
    assert abs(lo)<.001 and abs(hi-1.5)<.001
    result.append({'name':obj.name,'triangles':len(mesh.loop_triangles),'root_z':lo,'height_m':hi-lo,'material_slots':len(mesh.materials),'uv_names':[v.name for v in mesh.uv_layers],'linear_color_attribute':mesh.color_attributes[0].name,'normal_length_range':[min(n.length for n in normals),max(n.length for n in normals)]})
path=root/'output/moonlit-bloom/v3/fbx-roundtrip-audit.json'
path.write_text(json.dumps(result,indent=2))
print('FBX_ROUNDTRIP_PASS '+json.dumps(result))
