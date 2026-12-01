"""Moon lily DCC source. Authored profile curves, thin petal shells, rooted at Z=0.
Run in Blender 5.2 with --background --python author_lily.py.
Runtime export: one mesh/material, COLOR, PetalUV, BotanicalData(type,height).
"""
import bpy, math, json, os, sys
from mathutils import Vector, Quaternion
from pathlib import Path
from math import sin, cos, pi

sys.path.insert(0,str(Path(__file__).resolve().parent))
PROJECT=Path(__file__).resolve().parents[2]
OUT=PROJECT/'output/moonlit-bloom/v3'
FBX=PROJECT/'Assets/MoonlitBloom/Art/Models/BotanicalV3'
SOURCE=Path(__file__).resolve().parent
CROWN_DIAMETER=.62
EXPORT_RUNTIME='--export' in sys.argv
OUT.mkdir(parents=True,exist_ok=True)
FBX.mkdir(parents=True,exist_ok=True)

from botanical_mesh import MeshBuilder,mix,bezier,silhouette,unit,normal_of

def stem_point(z):
    t=z/1.27
    return Vector((.027*sin(t*pi*1.55)-.012*t,.021*sin(t*pi*1.2),z))

def build_lily(lod=0,source=False):
    g=MeshBuilder()
    ns=36 if source else (16,8,4)[lod];na=8 if source else (4,2,1)[lod]
    def blade(fn,steps,across,thickness,pigment,kind):
        if source or lod==0:return g.shell(fn,steps,across,thickness,pigment,kind)
        rows=[]
        for i in range(steps+1):
            t=i/steps;row=[]
            for j in range(across+1):
                s=j/across*2-1;row.append(g.vertex(fn(t,s),normal_of(fn,t,s),((s+1)/2,t),pigment(t,s,1),kind))
            rows.append(row)
        for i in range(steps):
            for j in range(across):g.face((rows[i][j],rows[i+1][j],rows[i+1][j+1],rows[i][j+1]))
    def petiole(curve):
        sides=6 if source else (4,3,3)[lod]
        g.tube(curve,.006,.0035,5 if source else (3,2,1)[lod],sides,(.20,.28,.12))
        if not source:del g.faces[-sides*2:]
    g.tube(lambda t:stem_point(t*1.27),.012,.0065,20 if source else (16,5,4)[lod],9 if source else (7,4,3)[lod])
    crown=stem_point(1.27)
    tilt=Quaternion(Vector((1,0,0)),math.radians(22))
    # Three inner tepals rise before reflexing; three staggered outer tepals open lower.
    for p in range(6):
        inner=p%2==0;a=p*pi/3+.34
        rotation=tilt@Quaternion(Vector((0,0,1)),a)
        crown_scale=CROWN_DIAMETER/.54
        length=.272 if inner else .267
        profile=[Vector((.020,.012)),Vector((.068,.12 if inner else .075)),Vector((.175,.23 if inner else .135)),Vector((.238,.22 if inner else .10))]
        tip_tangent=profile[-1]+(profile[-1]-profile[-2])*(.12/.88)
        tip_profile=[profile[-1],tip_tangent,Vector((.278,.24 if inner else .04)),Vector((.265,.19 if inner else -.005))]
        phase=p*.73;width=.071 if inner else .083
        def petal(t,s,profile=profile,tip_profile=tip_profile,rotation=rotation,width=width,phase=phase,inner=inner):
            t=1-(1-t)**1.5
            radial,height=bezier(profile,t/.88) if t<.88 else bezier(tip_profile,(t-.88)/.12)
            # Broad shoulders through the final third; closed rounded tip, slight asymmetry and spiral twist.
            width_shape=max(.003,.20*(1-t)**2+1.04*max(0,sin(pi*t))**.55)
            x=width*s*width_shape+.008*sin(t*pi)*sin(phase)+.012*t*t*sin(phase+1)
            y=radial+.009*s*sin(pi*t)*sin(phase)
            ridge=.024*math.exp(-s*s*7)*max(0,sin(pi*t))**.55
            roll=-.006*abs(s)**2*sin(pi*t)**.7+.003*sin(t*pi*3+phase)*s*s*sin(pi*t)
            z=height+ridge+roll+.007*s*sin(pi*t)*sin(phase+.6)
            return crown+rotation@Vector((x*crown_scale,y*crown_scale,z))
        def petal_color(t,s,side):
            throat=max(0,1-t*3)
            ivory=(.78,.72,.57)
            tint=(.59,.53,.24)
            c=tuple(mix(ivory[k],tint[k],throat*.44) for k in range(3))
            edge=abs(s)**3*.06;grain=.012*sin(t*26+s*13)*sin(pi*t)
            return tuple(max(0,c[k]+edge+grain)*(1 if side>0 else .95) for k in range(3))
        blade(petal,ns,na,(.00135,.001,.0006)[lod],petal_color,1)
    # Small fleshy floral tube/calyx makes the six tepals emerge from a supported throat.
    g.tube(lambda t:crown+tilt@Vector((0,0,-.048+t*.042)),.010,.023,(6,3,2)[lod],(10,6,4)[lod],(.28,.34,.14),0)
    g.tube(lambda t:crown+tilt@Vector((0,0,-.015+t*.029)),.012,.025,(5,3,2)[lod],(12,6,4)[lod],(.62,.58,.34),1)
    # Helical leaf order extends up the stem; shoulders are wide, blade has an arched midrib and rolled tips.
    leaf_specs=[(.025,3.74,.22,.043,0),(.04,1.42,.24,.045,0),(.07,2.72,.32,.056,0),(.10,.02,.34,.060,0),(.15,4.65,.32,.058,0),(.29,.70,.38,.068,0),(.43,3.70,.40,.071,0),(.57,1.37,.35,.064,0),(.71,4.80,.36,.066,0),(.84,2.42,.33,.061,0),(.98,5.68,.29,.053,0),(1.10,.60,.25,.046,0)]
    # Long basal petioles rise beside the main stem, then unfurl into a dense lower fan.
    leaf_specs += [(.012,.24,.34,.073,.37),(.018,1.02,.33,.071,.22),(.015,1.84,.35,.074,.61),(.012,2.62,.33,.073,.29),(.020,3.40,.35,.077,.67),(.015,4.20,.34,.071,.35),(.012,5.00,.33,.069,.18),(.016,5.78,.35,.073,.56)]
    if lod==1:leaf_specs=[leaf_specs[i] for i in (1,3,5,6,7,8,10,11,12,13,14,15,16,18)]
    if lod==2:leaf_specs=[leaf_specs[i] for i in (1,4,7,10,12,14,16,18)]
    for index,(height,angle,length,width,basal_rise) in enumerate(leaf_specs):
        root=stem_point(height);rot=Quaternion(Vector((0,0,1)),angle)
        blade_root=root+rot@Vector((0,.035+basal_rise*.09,.038+basal_rise))
        controls=[root,root+rot@Vector((0,.008,.025+basal_rise*.55)),blade_root-rot@Vector((0,.018,.008+basal_rise*.12)),blade_root]
        petiole(lambda t,controls=controls:bezier(controls,t))
        phase=index*.81
        def leaf(t,s,rot=rot,length=length,width=width,phase=phase,blade_root=blade_root):
            longitudinal=t
            shoulder=silhouette(t,[(0,.008),(.17,.55),(.38,1),(.54,.91),(.68,.65),(.82,.31),(.94,.075),(1,.002)])
            x=width*s*shoulder+.018*sin(t*pi)*sin(phase)
            y=length*longitudinal
            lift=.16+.035*sin(phase)
            z=lift*sin(pi*longitudinal*.85)-(.065+.045*cos(phase))*longitudinal**5
            z+=.014*math.exp(-s*s*15)*sin(pi*t)-.013*s*s*sin(pi*t)
            z+=.006*sin(t*3*pi+phase)*s**4*sin(pi*t)+.012*s*longitudinal**3*shoulder*sin(phase+.8)
            return blade_root+rot@Vector((x,y,z))
        def leaf_color(t,s,side):
            ridge=math.exp(-s*s*40)*sin(pi*t)
            value=.92+.12*ridge+.035*sin(t*23+s*8)
            return tuple(v*value*(1 if side>0 else .82) for v in (.19,.27,.12))
        blade(leaf,20 if source else (16,5,3)[lod],6 if source else (6,2,1)[lod],.0012,leaf_color,0)
    # Slender bowed filaments with real, elongated pollen sacs.
    for i in range(6 if lod<2 else 3):
        a=i*pi/3+.25;direction=Vector((cos(a),sin(a),0))
        start=crown+tilt@Vector((0,0,.017))
        finish=crown+tilt@(direction*(.055+.008*sin(i*2)) +Vector((0,0,.175+.025*sin(i))))
        controls=[start,start+tilt@Vector((0,0,.07)),finish-tilt@direction*.019,finish]
        g.tube(lambda t,controls=controls:bezier(controls,t),.0028,.002,7 if source else (4,3,1)[lod],5 if source else (4,3,3)[lod],(.65,.56,.30),2)
        rot=tilt@Quaternion(Vector((0,0,1)),a)@Quaternion(Vector((0,1,0)),math.radians(58))
        g.ellipsoid(finish,(.0048,.0075,.018),rot,(.62,.31,.065),2,10 if source else (8,6,4)[lod],5 if source else (4,3,2)[lod])
    g.tube(lambda t:crown+tilt@Vector((.005*t,-.012*t,.20*t)),.0035,.003,(6,3,2)[lod],(6,4,3)[lod],(.38,.43,.17),2)
    g.ellipsoid(crown+tilt@Vector((.005,-.012,.20)),(.006,.006,.004),tilt,(.45,.51,.23),2,(8,6,4)[lod],(4,3,2)[lod])
    # Two immature buds on a thin fork preserve the concept's asymmetry.
    for i in range(2 if lod<2 else 1):
        root=stem_point(.65+i*.13);tip=Vector((-.19 if i==0 else .14,-.075 if i==0 else .02,1.00+i*.11))
        controls=[root,root+Vector((-.02,0,.11)),tip-Vector((-.015,0,.12)),tip]
        g.tube(lambda t,controls=controls:bezier(controls,t),.0045,.0028,(9,5,3)[lod],(6,4,3)[lod],(.17,.24,.10))
        budrot=Quaternion(Vector((0,1,0)),math.radians(-20-i*7))
        g.ellipsoid(tip+budrot@Vector((0,0,.044)),(.018,.019,.060),budrot,(.53,.53,.33),1,12 if source else (8,6,4)[lod],8 if source else (6,4,3)[lod])
    obj=g.create('Lily_LOD'+str(lod))
    # Keep the actual exported mesh rooted at zero and exactly 1.5m tall.
    bottom=min(v.co.z for v in obj.data.vertices)
    ratio=1.5/(max(v.co.z for v in obj.data.vertices)-bottom)
    for v in obj.data.vertices:v.co.z=(v.co.z-bottom)*ratio
    for loop in obj.data.loops:
        obj.data.uv_layers['BotanicalData'].data[loop.index].uv.y=obj.data.vertices[loop.vertex_index].co.z/1.5
    normals=[unit(Vector((n[0],n[1],n[2]/ratio))) for n in g.normals]
    obj.data.normals_split_custom_set_from_vertices(normals)
    obj.data.update()
    return obj

def studio_material():
    mat=bpy.data.materials.new('Moonlit Botanical Vertex Color');mat.use_nodes=True
    nodes=mat.node_tree.nodes;links=mat.node_tree.links;nodes.clear()
    out=nodes.new('ShaderNodeOutputMaterial');bsdf=nodes.new('ShaderNodeBsdfPrincipled');color=nodes.new('ShaderNodeVertexColor');color.layer_name='Color'
    links.new(color.outputs['Color'],bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value=.42
    bsdf.inputs['Specular IOR Level'].default_value=.30
    bsdf.inputs['Subsurface Weight'].default_value=.045
    links.new(bsdf.outputs['BSDF'],out.inputs['Surface']);return mat

def point_camera(camera,position,target,scale):
    camera.location=position;camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=scale
def add_area(name,pos,power,size,color,target):
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size;data.color=color
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj);obj.location=pos;obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()

def validate(obj):
    mesh=obj.data;mesh.calc_loop_triangles()
    normals=[loop.vector.copy() for loop in mesh.corner_normals]
    bad=[(i,tuple(n),n.length) for i,n in enumerate(normals) if not(all(math.isfinite(x) for x in n) and .99<n.length<1.01)]
    if bad: print('INVALID_NORMALS',obj.name,len(bad),bad[:8])
    assert not bad
    heights=[v.co.z for v in mesh.vertices]
    assert abs(min(heights))<.02 and abs(max(heights)-1.5)<.001
    assert len(mesh.materials)==1 and len(mesh.uv_layers)==2
    return {'name':obj.name,'vertices':len(mesh.vertices),'triangles':len(mesh.loop_triangles),'min_z':min(heights),'max_z':max(heights),'materials':len(mesh.materials),'uv_sets':len(mesh.uv_layers),'unit_normals':True}

def main():
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    scene.render.engine='CYCLES';scene.cycles.samples=48;scene.cycles.use_denoising=True
    scene.render.resolution_x=1000;scene.render.resolution_y=1400;scene.render.resolution_percentage=100
    scene.view_settings.view_transform='AgX';scene.world.color=(.025,.025,.025)
    material=studio_material();objects=[];report=[]
    master=build_lily(0,source=True);master.name='Lily_Authoring_Master';master.data.materials.append(material);master.hide_render=True;master.hide_set(True)
    for lod in range(3):
        obj=build_lily(lod);obj.data.materials.append(material)
        objects.append(obj);report.append(validate(obj));obj.hide_render=lod!=0;obj.hide_set(lod!=0)
    bpy.ops.object.camera_add(location=(2,-4,2));camera=bpy.context.object;scene.camera=camera
    add_area('Large soft key',(-2,-3,4),250,3.0,(1,.92,.80),(0,0,.9))
    add_area('Cool fill',(2,-1,2),100,3.0,(.72,.85,1),(0,0,.9))
    add_area('Rim',(.4,2,3),300,2.0,(.86,.92,1),(0,0,1))
    world=scene.world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs['Color'].default_value=(.032,.055,.061,1);world.node_tree.nodes['Background'].inputs['Strength'].default_value=.45
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.006));ground=bpy.context.object;ground.name='Studio ground'
    floor=bpy.data.materials.new('Studio charcoal');floor.diffuse_color=(.023,.040,.043,1);floor.use_nodes=True
    floor.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.023,.040,.043,1)
    floor.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.85
    ground.data.materials.append(floor)
    views=[('lily-front',(0,-4,1.65),(0,0,.79),1.75),('lily-threequarter',(2.6,-4,1.8),(0,0,.79),1.75),('lily-side',(4,0,1.65),(0,0,.79),1.75),('lily-crown',(.7,-1.5,2.0),(0,0,1.28),.70)]
    # Exports are deliberately separated from the authoring .blend to avoid Unity's automatic Blender import.
    if EXPORT_RUNTIME:
        for lod,obj in enumerate(objects):
            obj.name='MoonLily_'+('Near','Mid','Far')[lod];obj.data.name=obj.name
            bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.select_set(True);bpy.context.view_layer.objects.active=obj
            bpy.ops.export_scene.fbx(filepath=str(FBX/('Lily_LOD'+str(lod)+'.fbx')),use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,use_triangles=True,mesh_smooth_type='OFF',axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,colors_type='LINEAR',path_mode='AUTO')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'Lily_authoring.blend'))
    print('LILY_ASSETS_FROZEN '+json.dumps(report),flush=True)
    for name,pos,target,scale in views:
        point_camera(camera,pos,target,scale);scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)
    (SOURCE/'lily-validation.json').write_text(json.dumps(report,indent=2))
    print('BOTANICAL_VALIDATION '+json.dumps(report))

if __name__=='__main__':main()
