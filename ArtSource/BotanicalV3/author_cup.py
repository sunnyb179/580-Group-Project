"""Authored Velvet cup: five overlapping rounded tepals, lateral flower, bud, and ovate foliage.
Blender 5.2, meters, Z up. Runtime FBX: Y up, linear COLOR, local UV0, UV1(type,height).
Run: blender --background --python author_cup.py -- --export
"""
import bpy, math, json, sys
from mathutils import Vector, Quaternion
from pathlib import Path
from math import sin, cos, pi

SOURCE=Path(__file__).resolve().parent
sys.path.insert(0,str(SOURCE))
from botanical_mesh import MeshBuilder,bezier,mix,unit,normal_of
from author_lily import point_camera,add_area

PROJECT=SOURCE.parents[1]
OUT=PROJECT/'output/moonlit-bloom/v3'
FBX=PROJECT/'Assets/MoonlitBloom/Art/Models/BotanicalV3'
HEIGHT=1.10
EXPORT='--export' in sys.argv
PREVIEW_ONLY='--preview-only' in sys.argv
LEAF=(.135,.205,.09)
STEM=(.16,.235,.105)
PETAL=(.40,.265,.56)


def surface(g,fn,steps,across,pigment,kind,lod):
    """Near petals have a sub-mm closed edge; lower LODs keep the same curved silhouette."""
    if lod==0:
        g.shell(fn,steps,across,.00075 if kind==1 else .00065,pigment,kind)
        return
    rows=[]
    for i in range(steps+1):
        t=i/steps;row=[]
        for j in range(across+1):
            s=j/across*2-1
            row.append(g.vertex(fn(t,s),normal_of(fn,t,s),((s+1)*.5,t),pigment(t,s,1),kind))
        rows.append(row)
    for i in range(steps):
        for j in range(across):
            g.face((rows[i][j],rows[i+1][j],rows[i+1][j+1],rows[i][j+1]))


def stem_point(z):
    t=z/.89
    return Vector((.028*sin(t*pi*.75),.018*sin(t*pi*1.1),z))


def blossom(g,center,scale,frame,lod,secondary=False):
    # Rounded, broad shoulders overlap at mid-radius. An elliptic distal cap avoids
    # the pointed shield outline of a generic lily petal or a five-sided paper cup.
    steps=(14,5,3)[lod] if not secondary else (8,3,2)[lod]
    across=(6,3,2)[lod] if not secondary else (4,2,1)[lod]
    for petal_index in range(5):
        rotation=frame@Quaternion(Vector((0,0,1)),petal_index*2*pi/5+.12)
        phase=petal_index*1.13
        width=.136*(1+.045*sin(phase))
        def petal(t,s,rotation=rotation,phase=phase,width=width,order=petal_index):
            t=.5-.5*cos(pi*t)  # Concentrate silhouette samples around the rounded tip.
            # Bezier bowl wall, then a gentle flared, slightly undulating round rim.
            radius=.012+.205*t*(1+.045*sin(phase+.4))
            shoulder=max(.003,sin(pi*t)**.50*(.35+.65*t)/.70)
            x=width*s*shoulder
            y=radius+.010*sin(s*pi*.5)*sin(phase)*sin(pi*t)
            # A convex rising centreline preserves each petal's round distal shoulder
            # in silhouette instead of collapsing all five rims onto one horizontal bowl.
            z=.004+.180*t-.025*sin(pi*t)+.012*s*s*sin(pi*t)
            z+=.003*s*sin(pi*t)**.6+.0035*sin(s*5.2+phase)*t**3*sin(pi*t)**.5
            z+=.0035*sin(t*8+phase)*sin(pi*t)+.003*order*t
            return center+rotation@Vector((x*scale,y*scale,z*scale))
        def pigment(t,s,side):
            throat=max(0,1-t/.48)**1.25
            edge=max(0,(t-.66)/.34)*.11+abs(s)**4*.035
            root=(.215,.12,.34)
            c=[mix(PETAL[k],root[k],throat*.65)+edge*(.85 if k==2 else 1) for k in range(3)]
            return tuple(max(.01,c[k])*(1 if side>0 else .96) for k in range(3))
        surface(g,petal,steps,across,pigment,1,lod)
    # Small sepals cup the base; there is no polygonal lid across the flower opening.
    if lod<2:
        for j in range(5):
            rotation=frame@Quaternion(Vector((0,0,1)),j*2*pi/5)
            def sepal(t,s,rotation=rotation):
                return center+rotation@Vector((s*.013*max(.04,sin(pi*t))*scale,(.008+.047*t)*scale,(-.011+.024*t*t)*scale))
            surface(g,sepal,3 if lod==0 else 2,2 if lod==0 else 1,lambda t,s,side:STEM,0,1)
    pollen_count=(5,4,0)[lod] if not secondary else (4,2,0)[lod]
    for j in range(pollen_count):
        a=j*2*pi/max(1,pollen_count)+.4
        end=center+frame@Vector((cos(a)*.037*scale,sin(a)*.037*scale,(.11+.011*sin(j*1.8))*scale))
        start=center+frame@Vector((0,0,.014*scale))
        control=[start,start+frame@Vector((0,0,.04*scale)),end-frame@Vector((cos(a)*.009,sin(a)*.009,.022))*scale,end]
        g.tube(lambda t,control=control:bezier(control,t),.0017*scale,.0012*scale,(2,2,1)[lod],(4,3,3)[lod],(.58,.43,.19),2)
        rot=frame@Quaternion(Vector((0,1,0)),.55)
        g.ellipsoid(end,(.004*scale,.0055*scale,.012*scale),rot,(.63,.37,.085),2,(6,4,3)[lod],(3,2,2)[lod])
    # Low pollen mound remains legible after the tiny anthers disappear in the far LOD.
    g.ellipsoid(center+frame@Vector((0,0,.013*scale)),(.021*scale,.021*scale,.010*scale),frame,(.53,.32,.085),2,(8,6,4)[lod],(3,2,2)[lod])


def leaf(g,root,angle,length,width,lod,index):
    rotation=Quaternion(Vector((0,0,1)),angle)
    phase=index*.77
    basal=root.z<.22
    petiole_length=.11+.02*sin(phase) if basal else .045
    blade_root=root+rotation@Vector((0,petiole_length,.035 if basal else .018))
    if lod<2:
        control=[root,root+rotation@Vector((0,petiole_length*.25,.04)),blade_root-rotation@Vector((0,petiole_length*.20,.01)),blade_root]
        g.tube(lambda t:bezier(control,t),.0035,.0022,2 if basal else 1,(4,3)[lod],STEM,0)
    def blade(t,s):
        width_shape=max(.006,sin(pi*t)**.58)
        # Shallow small serrations on an ovate leaf; not the long strap leaf of the lily.
        serration=1+.035*sin(t*pi*13+phase)*abs(s)**5
        x=s*width*width_shape*serration
        y=length*t+.006*sin(t*pi)*sin(phase)
        z=(.055+.018*sin(phase))*sin(t*pi*.9)-.045*t*t
        z+=.006*math.exp(-s*s*8)*sin(pi*t)-.014*s*s*sin(pi*t)
        z+=.004*sin(t*12+phase)*abs(s)**4*sin(pi*t)
        return blade_root+rotation@Vector((x,y,z))
    def pigment(t,s,side):
        midrib=math.exp(-s*s*22)*sin(pi*t)
        value=.93+.11*midrib+.025*sin(t*17+phase)
        return tuple(c*value*(1 if side>0 else .88) for c in LEAF)
    # Leaf blades are thin two-sided sheets. Spend their budget on the ovate outline
    # rather than invisible sub-millimetre side walls; the runtime shader handles both faces.
    surface(g,blade,(16,3,2)[lod],(6,2,1)[lod],pigment,0,max(1,lod))


def build_cup(lod):
    g=MeshBuilder(height=HEIGHT)
    g.tube(lambda t:stem_point(.89*t),.0095,.0045,(13,6,3)[lod],(6,4,3)[lod],STEM,0)
    main=stem_point(.89)
    main_frame=Quaternion(Vector((1,0,0)),math.radians(25))@Quaternion(Vector((0,1,0)),math.radians(-7))
    blossom(g,main,1,main_frame,lod)
    lateral=Vector((-.265,-.015,.635))
    controls=[stem_point(.30),Vector((-.13,-.005,.42)),Vector((-.24,-.010,.57)),lateral]
    g.tube(lambda t:bezier(controls,t),.005,.0028,(8,4,2)[lod],(5,3,3)[lod],STEM,0)
    blossom(g,lateral,.55,Quaternion(Vector((1,0,0)),math.radians(34))@Quaternion(Vector((0,1,0)),math.radians(-18)),lod,True)
    bud_base=Vector((.245,.025,.765))
    controls=[stem_point(.43),Vector((.10,.015,.51)),Vector((.205,.025,.66)),bud_base]
    g.tube(lambda t:bezier(controls,t),.0048,.0024,(8,4,2)[lod],(5,3,3)[lod],STEM,0)
    bud_rotation=Quaternion(Vector((0,1,0)),math.radians(27))
    g.ellipsoid(bud_base+bud_rotation@Vector((0,0,.040)),(.023,.024,.058),bud_rotation,(.30,.18,.42),1,(10,6,4)[lod],(7,4,2)[lod])
    if lod<2:
        for j in range(3):
            rot=bud_rotation@Quaternion(Vector((0,0,1)),j*2*pi/3)
            def bud_sepal(t,s,rot=rot):
                return bud_base+rot@Vector((s*.011*max(.05,sin(pi*t)),.014*sin(t*pi*.8),.055*t))
            surface(g,bud_sepal,3 if lod==0 else 2,2 if lod==0 else 1,lambda t,s,side:STEM,0,1)
    # Varied height, angle, and origin creates a low bush, not a stack of leaf pairs.
    foliage=[(.055,.20,.26,.077),(.070,1.8,.25,.078),(.09,3.3,.275,.082),
             (.10,4.7,.27,.085),(.15,2.6,.29,.09),(.18,5.8,.26,.082),
             (.24,.65,.28,.086),(.29,3.7,.27,.087),(.36,5.2,.25,.080),
             (.43,2.1,.23,.073),(.51,.30,.23,.074),(.59,4.0,.22,.073),
             (.69,1.7,.205,.062)]
    if lod==1: foliage=[foliage[i] for i in (0,2,3,5,6,7,9,11)]
    if lod==2: foliage=[foliage[i] for i in (0,2,4,6,8,11)]
    if lod==0: foliage=foliage[5:]
    for i,(z,angle,length,width) in enumerate(foliage):
        leaf(g,stem_point(z),angle,length,width,lod,i)
    if lod<2:
        leaf(g,Vector((-.14,-.01,.44)),3.8,.18,.063,lod,14)
        leaf(g,Vector((.12,.016,.55)),.40,.185,.062,lod,15)
    if lod==0:
        # Root-born curved petioles rise through the lower half of the plant, filling
        # the central fork with overlapping ovate blades rather than a flat ground ring.
        for i,(angle,z) in enumerate(((.45,.23),(2.05,.31),(3.5,.40),(5.0,.47),(1.2,.51),(4.1,.29))):
            radial=Vector((cos(angle),sin(angle),0))
            start=Vector((0,0,.018+i*.004));end=radial*(.11+.025*sin(i))+Vector((0,0,z))
            control=[start,start+radial*.025+Vector((0,0,z*.45)),end-radial*.015-Vector((0,0,.055)),end]
            g.tube(lambda t,control=control:bezier(control,t),.004,.0026,4,4,STEM,0)
            leaf(g,end,angle-pi*.5,.24+.025*sin(i),.078+.006*cos(i),lod,20+i)
    name=('VelvetCup_Near','VelvetCup_Mid','VelvetCup_Far')[lod]
    obj=g.create(name)
    # Exact height and root are export contracts, not just Object scale fields.
    bottom=min(v.co.z for v in obj.data.vertices)
    ratio=HEIGHT/(max(v.co.z for v in obj.data.vertices)-bottom)
    for v in obj.data.vertices:v.co.z=(v.co.z-bottom)*ratio
    obj.data.normals_split_custom_set_from_vertices([unit(Vector((n[0],n[1],n[2]/ratio))) for n in g.normals])
    for loop in obj.data.loops:obj.data.uv_layers['BotanicalData'].data[loop.index].uv.y=obj.data.vertices[loop.vertex_index].co.z/HEIGHT
    obj.data.update()
    return obj


def material():
    mat=bpy.data.materials.new('Velvet Cup linear pigment preview');mat.use_nodes=True
    nodes=mat.node_tree.nodes;links=mat.node_tree.links;nodes.clear()
    color=nodes.new('ShaderNodeVertexColor');color.layer_name='Color'
    bsdf=nodes.new('ShaderNodeBsdfPrincipled');out=nodes.new('ShaderNodeOutputMaterial')
    links.new(color.outputs['Color'],bsdf.inputs['Base Color'])
    bsdf.inputs['Roughness'].default_value=.56
    bsdf.inputs['Specular IOR Level'].default_value=.30
    bsdf.inputs['Subsurface Weight'].default_value=.035
    links.new(bsdf.outputs['BSDF'],out.inputs['Surface'])
    return mat


def validate(obj):
    mesh=obj.data;mesh.calc_loop_triangles()
    normals=[n.vector.copy() for n in mesh.corner_normals]
    assert all(all(math.isfinite(c) for c in n) and .99<n.length<1.01 for n in normals),obj.name+' invalid normals'
    bounds=[min(v.co.z for v in mesh.vertices),max(v.co.z for v in mesh.vertices)]
    assert abs(bounds[0])<.0001 and abs(bounds[1]-HEIGHT)<.0001
    assert len(mesh.materials)==1 and len(mesh.uv_layers)==2 and len(mesh.color_attributes)==1
    assert all(-.001<=k.uv.y<=1.001 and abs(k.uv.x-round(k.uv.x))<.001 for k in mesh.uv_layers[1].data)
    return dict(name=obj.name,vertices=len(mesh.vertices),triangles=len(mesh.loop_triangles),height=HEIGHT,root_z=bounds[0],unit_normals=True,material_slots=1,uv_sets=2,linear_COLOR=True)


def main():
    OUT.mkdir(parents=True,exist_ok=True);FBX.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
    scene.render.resolution_x=900;scene.render.resolution_y=1150;scene.render.resolution_percentage=100
    scene.view_settings.view_transform='AgX'
    mat=material();objects=[];report=[]
    for lod in range(3):
        obj=build_cup(lod);obj.data.materials.append(mat);objects.append(obj);report.append(validate(obj))
        obj.hide_render=lod!=0;obj.hide_set(lod!=0)
    bpy.ops.object.camera_add(location=(0,-4,1.4));camera=bpy.context.object;scene.camera=camera
    add_area('Broad neutral key',(-2,-3,3.5),220,2.8,(1,.96,.90),(0,0,.65))
    add_area('Soft cool fill',(2,-1.5,2),95,3.0,(.84,.90,1),(0,0,.7))
    add_area('Soft rim',(.5,2,2.5),170,2.1,(.90,.95,1),(0,0,.8))
    scene.world.use_nodes=True
    scene.world.node_tree.nodes['Background'].inputs['Color'].default_value=(.032,.055,.061,1)
    scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value=.48
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.007));ground=bpy.context.object;ground.name='Preview ground'
    floor=bpy.data.materials.new('Preview charcoal');floor.use_nodes=True
    floor.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.023,.040,.043,1)
    floor.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.85
    ground.data.materials.append(floor)
    views=[('velvetcup-front',(0,-4,1.42),(0,0,.56),1.38),
           ('velvetcup-threequarter',(2.25,-4,1.60),(0,0,.56),1.38),
           ('velvetcup-side',(4,0,1.4),(0,0,.56),1.38),
           ('velvetcup-crown',(.8,-1.8,1.8),(.015,0,.94),.62)]
    point_camera(camera,*views[0][1:])
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'VelvetCup_authoring.blend'))
    if EXPORT:
        for lod,obj in enumerate(objects):
            bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.select_set(True);bpy.context.view_layer.objects.active=obj
            bpy.ops.export_scene.fbx(filepath=str(FBX/('VelvetCup_LOD'+str(lod)+'.fbx')),use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,use_triangles=True,mesh_smooth_type='OFF',axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,colors_type='LINEAR')
    (SOURCE/'velvetcup-validation.json').write_text(json.dumps(report,indent=2))
    print('CUP_VALIDATION '+json.dumps(report),flush=True)
    for name,pos,target,scale in views:
        if PREVIEW_ONLY and name not in ('velvetcup-threequarter','velvetcup-crown'): continue
        point_camera(camera,pos,target,scale);scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)

if __name__=='__main__':main()
