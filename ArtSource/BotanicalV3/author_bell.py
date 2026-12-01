"""Bell Spire: authored arcing stem, four pendulous flowers and a basal leaf fan."""
import bpy,math,json,sys
from pathlib import Path
from mathutils import Vector,Quaternion
from math import sin,cos,pi
sys.path.insert(0,str(Path(__file__).resolve().parent))
from botanical_mesh import MeshBuilder,bezier,mix,unit,normal_of,silhouette
from author_lily import studio_material,point_camera,add_area

PROJECT=Path(__file__).resolve().parents[2]
SOURCE=Path(__file__).resolve().parent
OUT=PROJECT/'output/moonlit-bloom/v3'
FBX=PROJECT/'Assets/MoonlitBloom/Art/Models/BotanicalV3'
HEIGHT=1.8
EXPORT='--export' in sys.argv

def smooth(a,b,t):
    u=max(0,min(1,(t-a)/(b-a)));return u*u*(3-2*u)
def main_stem(t):
    first=[Vector((0,0,0)),Vector((-.025,.01,.42)),Vector((-.025,-.01,.98)),Vector((.045,.015,1.28))]
    second=[first[-1],Vector((.14,.04,1.68)),Vector((.36,.015,1.88)),Vector((.62,-.015,1.78))]
    return bezier(first,t/.65) if t<.65 else bezier(second,(t-.65)/.35)

def build_bell(lod=0,source=False):
    g=MeshBuilder(height=HEIGHT)
    sides=8 if source else (6,4,3)[lod]
    g.tube(main_stem,.014,.0037,48 if source else (40,13,5)[lod],sides,(.16,.22,.095))
    def blade(fn,steps,across,pigment,kind=0):
        if source or lod==0:return g.shell(fn,steps,across,.0012,pigment,kind)
        ids=[]
        for i in range(steps+1):
            t=i/steps;row=[]
            for j in range(across+1):
                s=j/across*2-1;row.append(g.vertex(fn(t,s),normal_of(fn,t,s),((s+1)/2,t),pigment(t,s,1),kind))
            ids.append(row)
        for i in range(steps):
            for j in range(across):g.face((ids[i][j],ids[i+1][j],ids[i+1][j+1],ids[i][j+1]))

    # The neck expands quickly into a rounded shoulder, stays full through the body,
    # then ends in a short reflexed five-lobed lip. This profile has no conical section.
    def bell_point(t,a):
        r=.014+.073*(1-math.exp(-t*14))+.023*sin(pi*t)
        r+=.048*smooth(.66,1,t)+.010*cos(5*a)*smooth(.76,1,t)
        r+=.0055*cos(5*a)*sin(pi*t)
        z=-.29*t+.035*smooth(.87,1,t)+.011*cos(5*a)*smooth(.78,1,t)
        return Vector((r*cos(a),r*sin(a),z))

    for index,(attach,spread,scale) in enumerate(((.43,.18,1.08),(.57,.19,.98),(.71,.18,.87),(.84,.14,.75))):
        start=main_stem(attach)
        neck=start+Vector((spread,-.025 if index%2==0 else .025,.018))
        controls=[start,start+Vector((spread*.35,0,.10)),neck+Vector((-.015,0,.10)),neck]
        g.tube(lambda t,controls=controls:bezier(controls,t),.0055,.003,14 if source else (12,4,1)[lod],6 if source else (5,3,3)[lod],(.18,.25,.11))
        if lod==2:del g.faces[-6:]
        frame=Quaternion(Vector((0,1,0)),math.radians(8-index*3))@Quaternion(Vector((1,0,0)),math.radians(-18-index*2))
        around=40 if source else (30,10,8)[lod]
        rings=22 if source else (16,6,4)[lod]
        shell_sides=(1,-1) if source or lod==0 else (1,)
        grids=[]
        for side in shell_sides:
            rows=[]
            for r in range(rings+1):
                t=r/rings;row=[]
                # Duplicate the circumferential seam at u=1. Reuse angle zero
                # exactly so positions/normals match while UVs remain local.
                for s in range(around+1):
                    a=2*pi*(s%around)/around
                    ta=max(0,t-.0005);tb=min(1,t+.0005)
                    dt=(bell_point(tb,a)-bell_point(ta,a))/(tb-ta)
                    da=(bell_point(t,a+.0005)-bell_point(t,a-.0005))/.001
                    n=unit(dt.cross(da));point=bell_point(t,a)+n*.0007*side
                    low=Vector((.22,.125,.40));high=Vector((.39,.28,.60))
                    c=mix(low,high,.20+.80*smooth(.50,1,t))
                    c*=1 if side==1 else .94
                    row.append(g.vertex(neck+frame@point*scale,frame@n*side,(s/around,t),tuple(c),1))
                rows.append(row)
            for r in range(rings):
                for s in range(around):g.face((rows[r][s],rows[r+1][s],rows[r+1][s+1],rows[r][s+1]))
            grids.append(rows)
        if len(grids)==2:
            for edge in (0,rings):
                for s in range(around):g.face((grids[0][edge][s],grids[0][edge][s+1],grids[1][edge][s+1],grids[1][edge][s]))
        # Five slim green sepals hug the neck rather than forming a star under the head.
        if lod==0 or source:
            for j in range(5):
                a=j*2*pi/5
                def sepal(t,s,a=a):
                    r=.015+.048*t;w=.009*max(.025,sin(pi*t))
                    return neck+frame@Vector((cos(a)*r-sin(a)*s*w,sin(a)*r+cos(a)*s*w,-.064*t+.006*s*s*sin(pi*t)))
                blade(sepal,5 if source else (4,2)[lod],2,lambda t,s,side:(.14,.23,.10))
        # Pale filaments and small pollen sacs are visible just past the open mouth.
        filament_count=5 if lod==0 or source else 2 if lod==1 else 1
        for j in range(filament_count):
            a=j*2*pi/filament_count
            start_p=neck+frame@Vector((cos(a)*.026,sin(a)*.026,-.11))*scale
            end=neck+frame@Vector((cos(a)*.043,sin(a)*.043,-.285-.012*sin(j)))*scale
            g.tube(lambda t,start_p=start_p,end=end:mix(start_p,end,t),.0023,.0017,(4,2,1)[lod],(4,3,3)[lod],(.68,.58,.33),2)
            if lod<2:g.ellipsoid(end,(.004,.004,.010),frame,(.70,.47,.13),2,8 if source else (6,4)[lod],4 if source else (3,2)[lod])

    # Alternating upper blades plus long petioles rising out of the root fan.
    leaves=[(.13,2.9,.37,.068,0),(.24,.15,.39,.073,0),(.36,2.10,.35,.064,0),(.48,1.3,.32,.058,0),(.61,4.9,.30,.054,0),(.70,2.8,.23,.044,0)]
    leaves += [(.008,.3,.34,.069,.22),(.008,1.4,.35,.069,.42),(.01,2.5,.34,.067,.18),(.009,.95,.37,.071,.52),(.008,4.7,.34,.067,.32),(.009,5.7,.36,.071,.43)]
    if lod==1:leaves=[leaves[i] for i in (0,2,3,4,6,7,9,11)]
    if lod==2:leaves=[leaves[i] for i in (0,2,4,6,9,11)]
    for index,(at,angle,length,width,rise) in enumerate(leaves):
        root=main_stem(at);rotation=Quaternion(Vector((0,0,1)),angle)
        origin=root+rotation@Vector((0,.04+rise*.07,.03+rise))
        controls=[root,root+Vector((0,0,.025+rise*.6)),origin-rotation@Vector((0,.015,.015)),origin]
        tube_sides=(5,3,3)[lod]
        g.tube(lambda t,controls=controls:bezier(controls,t),.0055,.0035,6 if source else (4,2,1)[lod],tube_sides,(.18,.25,.11))
        if not source:del g.faces[-tube_sides*2:]
        phase=index*.8
        def leaf(t,s,origin=origin,rotation=rotation,length=length,width=width,phase=phase):
            w=silhouette(t,[(0,.006),(.16,.58),(.38,1),(.56,.89),(.73,.55),(.89,.17),(1,.002)])
            x=s*width*w+.012*sin(pi*t)*sin(phase)
            y=length*t
            z=(.16+.035*sin(phase))*sin(pi*.83*t)-(.06+.045*cos(phase))*t**5
            z+=.012*math.exp(-s*s*14)*sin(pi*t)-.013*s*s*sin(pi*t)
            z+=.004*sin(t*3*pi+phase)*s**4*sin(pi*t)
            return origin+rotation@Vector((x,y,z))
        def pigment(t,s,side):
            f=.94+.10*math.exp(-s*s*35)*sin(pi*t)
            return tuple(c*f*(1 if side>0 else .86) for c in (.19,.27,.12))
        blade(leaf,20 if source else (16,5,3)[lod],6 if source else (6,2,1)[lod],pigment)

    # Three closed top buds continue the large arcing line beyond the last open bell.
    for index,at in enumerate((.86,.94,1.0) if lod==0 or source else (.90,1.0) if lod==1 else (.96,)):
        start=main_stem(at);tip=start+Vector((.07+index*.012,-.01,.025-index*.016))
        controls=[start,start+Vector((.03,0,.06)),tip+Vector((0,0,.04)),tip]
        g.tube(lambda t,controls=controls:bezier(controls,t),.0035,.0025,(10,3,2)[lod],(5,3,3)[lod],(.18,.25,.11))
        rotation=Quaternion(Vector((0,1,0)),math.radians(42+index*18))
        g.ellipsoid(tip+rotation@Vector((0,0,-.035)),(.019,.020,.052-index*.006),rotation,(.26,.29,.13),0,(12,6,4)[lod],(7,4,3)[lod])
    obj=g.create('BellSpire_'+('Near','Mid','Far')[lod])
    bottom=min(v.co.z for v in obj.data.vertices);ratio=HEIGHT/(max(v.co.z for v in obj.data.vertices)-bottom)
    for v in obj.data.vertices:v.co.z=(v.co.z-bottom)*ratio
    for loop in obj.data.loops:obj.data.uv_layers[1].data[loop.index].uv.y=obj.data.vertices[loop.vertex_index].co.z/HEIGHT
    obj.data.normals_split_custom_set_from_vertices([unit(Vector((n[0],n[1],n[2]/ratio))) for n in g.normals]);obj.data.update()
    return obj

def validate(obj):
    mesh=obj.data;mesh.calc_loop_triangles()
    assert len(mesh.uv_layers)==2 and len(mesh.color_attributes)==1 and len(mesh.materials)==1
    assert all(.99<item.vector.length<1.01 for item in mesh.corner_normals)
    assert abs(min(v.co.z for v in mesh.vertices))<.001 and abs(max(v.co.z for v in mesh.vertices)-HEIGHT)<.001
    return {'name':obj.name,'triangles':len(mesh.loop_triangles),'vertices':len(mesh.vertices),'height':HEIGHT,'unit_normals':True,'linear_colors':True,'uv_sets':2,'material_slots':1}

def main():
    OUT.mkdir(parents=True,exist_ok=True);FBX.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
    scene.render.resolution_x=1000;scene.render.resolution_y=1400;scene.render.resolution_percentage=100
    scene.view_settings.view_transform='AgX'
    material=studio_material();objects=[];report=[]
    master=build_bell(0,source=True);master.name='BellSpire_Authoring_Master';master.data.materials.append(material);master.hide_render=True;master.hide_set(True)
    for lod in range(3):
        obj=build_bell(lod);obj.data.materials.append(material);objects.append(obj);report.append(validate(obj));obj.hide_render=lod!=0;obj.hide_set(lod!=0)
    bpy.ops.object.camera_add(location=(2,-4,2));camera=bpy.context.object;scene.camera=camera
    add_area('Large soft key',(-2,-3,4),250,3,(1,.92,.80),(.15,0,1))
    add_area('Cool fill',(2,-1,2),100,3,(.72,.85,1),(.15,0,1))
    add_area('Rim',(.4,2,3),300,2,(.86,.92,1),(.15,0,1))
    scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs['Color'].default_value=(.032,.055,.061,1);scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value=.45
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.006));ground=bpy.context.object;ground.name='Studio ground'
    floor=bpy.data.materials.new('Studio charcoal');floor.use_nodes=True;floor.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.023,.040,.043,1);floor.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.85;ground.data.materials.append(floor)
    if EXPORT:
        for lod,obj in enumerate(objects):
            obj.data.name=obj.name;bpy.ops.object.select_all(action='DESELECT');obj.hide_set(False);obj.select_set(True);bpy.context.view_layer.objects.active=obj
            bpy.ops.export_scene.fbx(filepath=str(FBX/('BellSpire_LOD'+str(lod)+'.fbx')),use_selection=True,object_types={'MESH'},use_mesh_modifiers=True,use_triangles=True,mesh_smooth_type='OFF',axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,colors_type='LINEAR')
    bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'BellSpire_authoring.blend'))
    (SOURCE/'bell-validation.json').write_text(json.dumps(report,indent=2));print('BELL_VALIDATION '+json.dumps(report),flush=True)
    for name,pos,target,scale in [('bell-front',(0,-4,1.8),(.17,0,.94),2.03),('bell-threequarter',(2.6,-4,1.9),(.17,0,.94),2.03),('bell-crown',(.8,-2,1.45),(.26,0,1.19),1.23)]:
        point_camera(camera,pos,target,scale);scene.render.filepath=str(OUT/(name+'.png'));bpy.ops.render.render(write_still=True)

if __name__=='__main__':main()
