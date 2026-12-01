"""Original Double Daisy master, Blender 5.2, meters, Z up.

Run: blender --background --python ArtSource/BotanicalV3/author_daisy.py
Add -- --export to publish the three explicitly authored runtime LODs.
No image textures or third-party geometry. COLOR is LINEAR, UV1 is botanical data.
"""
import bpy
import json
import math
import sys
from pathlib import Path
from math import sin, cos, pi
from mathutils import Vector, Quaternion

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))
from botanical_mesh import MeshBuilder, bezier, mix, unit, normal_of, silhouette

OUTPUT = ROOT / 'output/moonlit-bloom/v3'
FBX = ROOT / 'Assets/MoonlitBloom/Art/Models/BotanicalV3'
HEIGHT = .85
GREEN = (.066, .125, .052)


def color_mix(a, b, amount):
    return tuple(mix(x, y, amount) for x, y in zip(a, b))


def curve(points):
    controls = [Vector(p) for p in points]
    return lambda t: bezier(controls, t)


def surface(g, fn, steps, across, pigment, kind):
    """Double-sided shader surface for middle LOD; keep authored smooth normals."""
    rows = []
    for i in range(steps + 1):
        t = i / steps
        row = []
        for j in range(across + 1):
            s = 2 * j / across - 1
            row.append(g.vertex(fn(t, s), -normal_of(fn, t, s),
                                ((s + 1) / 2, t), pigment(t, s, 1), kind))
        rows.append(row)
    for i in range(steps):
        for j in range(across):
            g.face((rows[i][j], rows[i+1][j], rows[i+1][j+1], rows[i][j+1]))


def diamond(g, fn, pigment, kind):
    # The far LOD keeps actual silhouette petals instead of a textured billboard.
    ids = []
    for t, s in ((0, 0), (.56, -1), (1, 0), (.56, 1)):
        ids.append(g.vertex(fn(t, s), -normal_of(fn, t, s),
                            ((s + 1) / 2, t), pigment(t, s, 1), kind))
    g.face(ids)


def rounded_petal(g, fn, pigment, closed):
    # Concentrate vertices around the elliptical end. Parametric radial motion
    # remains linear; the tip is not squeezed into a zero-derivative strip.
    samples = (0, .10, .23, .38, .54, .68, .80, .89, .95, .98, .994, 1)
    across = 2
    grids = []
    for side in ((1, -1) if closed else (1,)):
        rows = []
        for t in samples:
            row = []
            for j in range(across + 1):
                s = j - 1
                n = -normal_of(fn, t, s)
                p = fn(t, s) + n * (.0004 * side if closed else 0)
                row.append(g.vertex(p, n*side, (j/across, t), pigment(t, s, side), 1))
            rows.append(row)
        for i in range(len(samples)-1):
            for j in range(across):
                g.face((rows[i][j], rows[i+1][j], rows[i+1][j+1], rows[i][j+1]))
        grids.append(rows)
    if closed:
        last = len(samples)-1
        boundary = [(0,j) for j in range(across+1)] + [(i,across) for i in range(1,last+1)]
        boundary += [(last,j) for j in range(across-1,-1,-1)] + [(i,0) for i in range(last-1,0,-1)]
        for k,(i,j) in enumerate(boundary):
            ni,nj = boundary[(k+1)%len(boundary)]
            ids = [grids[0][i][j],grids[0][ni][nj],grids[1][ni][nj],grids[1][i][j]]
            # Reuse smooth edge normals: a submillimeter rim should not appear black.
            g.face(ids)


def petal_surface(center, rotation, angle, length, width, inner, variant):
    radial = Vector((cos(angle), sin(angle), 0))
    tangent = Vector((-sin(angle), cos(angle), 0))
    root = .026 if not inner else .017

    def fn(t, s):
        profile = (silhouette(t, ((0, .08), (.15, .30), (.42, .80), (.68, 1)))
                   if t <= .68 else math.sqrt(max(.0009, 1-((t-.68)/.32)**2)))
        spread = width * profile * s
        # A shallow spoon, a raised midrib and tiny asymmetric twist read in side view.
        arch = (.028*sin(pi*t) + .016*t*t) if inner else (.018*sin(pi*t) - .018*t*t)
        cup = .006 * s*s * sin(pi*t)
        rib = .002 * sin(pi*t) * (1 - s*s)
        twist = .004 * sin(variant*1.71) * t * s
        p = radial * (root + length*t) + tangent * spread
        p.z = arch + cup + rib + twist + (.017 if inner else 0)
        return center + rotation @ p

    def pigment(t, s, side):
        root_color = (.115, .094, .29) if not inner else (.175, .148, .405)
        edge_color = (.250, .270, .570) if not inner else (.310, .302, .630)
        result = color_mix(root_color, edge_color, .34 + .66 * sin(t*pi*.5))
        veins = .975 + .025*cos(s*6*pi + .2*sin(t*8))
        irregularity = .96 + .04*sin(variant*2.17 + .6)
        # Pigment is not a lighting bake; the underside is only slightly cooler.
        return tuple(c * veins * irregularity * (1 if side > 0 else .94) for c in result)
    return fn, pigment


def pollen(g, center, rotation, radius, lod):
    n = (12, 8, 6)[lod]
    rings = (4, 3, 2)[lod]
    g.ellipsoid(center + rotation @ Vector((0, 0, .028)),
                (radius, radius, radius*.43), rotation,
                (.56, .338, .055), 2, sides=n, rings=rings)
    if lod == 0:
        # Small actual florets distinguish the yellow central button at close range.
        for i in range(19):
            r = radius * .83 * math.sqrt((i + .5) / 19)
            a = i * 2.39996323
            local = Vector((r*cos(a), r*sin(a), .031 + .014*(1-r/radius)))
            g.ellipsoid(center + rotation @ local, (.0037, .0037, .0045),
                        rotation, (.72, .468, .103), 2, sides=4, rings=2)


def flower(g, center, size, rotation, lod, small=False):
    counts = ((14, 9), (10, 6), (8, 6)) if not small else ((11, 7), (8, 4), (6, 4))
    outer, inner = counts[lod]
    for layer, count in enumerate((outer, inner)):
        for k in range(count):
            angle = 2*pi*k/count + (pi/outer if layer else 0) + .025*sin(k*2.4)
            length = size * (.70 if layer else 1) * (1 + .052*sin(k*2.13 + layer))
            width = size * (.154 if layer else .160) * (1 + .08*cos(k*1.9))
            fn, pigment = petal_surface(center, rotation, angle, length,
                                         width, layer > 0, k + layer*23)
            if lod == 0:
                rounded_petal(g, fn, pigment, closed=layer == 0 and not small)
            elif lod == 1:
                surface(g, fn, 3, 1 if small else 2, pigment, 1)
            else:
                diamond(g, fn, pigment, 1)
    pollen(g, center, rotation, .031 if small else .039, lod)
    # The green involucre is visible from behind; no floating flower disks.
    if lod < 2:
        g.ellipsoid(center + rotation @ Vector((0, 0, -.012)),
                    (.033 if small else .046, .033 if small else .046, .018),
                    rotation, (.073, .12, .044), 0,
                    sides=8 if lod == 0 else 5, rings=3)


def leaf_surface(start, angle, length, width, rise, phase):
    direction = Vector((cos(angle), sin(angle), 0))
    sideways = Vector((-sin(angle), cos(angle), 0))

    def fn(t, s):
        # Three broad deep lobes per side, staggered slightly across the midrib.
        t_side = max(0, min(1, t + .008*s*sin(phase)))
        # Rounded ovate lobes, not sawteeth. A broad underlying blade connects the
        # Gaussian lobes; their lateral reach is 40% shorter than the first study.
        envelope = max(.018, sin(pi*t_side)**.70)
        lobes = sum(amplitude*math.exp(-((t_side-location)/.079)**2)
                    for location, amplitude in ((.22,.46),(.47,.57),(.72,.42)))
        outline = min(1, .42*envelope + .60*lobes)
        width_here = width * outline
        p = start + direction * (length*t) + sideways * (s*width_here)
        p.z += rise*t + .058*sin(pi*t) - .025*t*t
        p.z += .006*(1-s*s)*sin(pi*t) + .002*s*sin(phase+t*4)
        p.z += .0025*sin(t*7*pi+phase)*abs(s)**1.6*sin(pi*t)
        # Roll the lateral leaves toward the viewer rather than presenting every
        # blade edge-on; directions around the rosette remain fully three-dimensional.
        p.z += width_here*s*sideways.y*.85
        return p

    def pigment(t, s, side):
        base = color_mix((.045, .089, .037), (.087, .148, .069), t*.6 + abs(s)*.3)
        vein = .025 * math.exp(-abs(s)*14) * sin(pi*t)
        return tuple((c + vein) * (1 if side > 0 else .87) for c in base)
    return fn, pigment


def leaves(g, lod):
    # Stable subset between LODs. Fan positions vary in height and angle.
    arrangements = [
        (205, .245, .071, .025, .05), (332, .25, .073, .02, .065),
        (158, .235, .073, .055, .09), (19, .24, .071, .07, .075),
        (258, .215, .069, .00, .10), (76, .225, .070, .07, .08),
        (126, .205, .067, .13, .07), (305, .20, .066, .12, .10),
        (37, .19, .063, .19, .13), (190, .195, .066, .20, .12),
        (111, .14, .049, .285, .10), (342, .15, .050, .30, .06),
        (218, .13, .047, .385, .045),
    ]
    indices = range(len(arrangements)) if lod == 0 else (0, 1, 2, 3, 4, 6, 8, 9, 11) if lod == 1 else (0, 1, 2, 3, 8, 9)
    for i in indices:
        degrees, length, width, attach_z, rise = arrangements[i]
        a = math.radians(degrees)
        direction = Vector((cos(a), sin(a), 0))
        base = Vector((.008*sin(i), .005*cos(i), max(.018, attach_z)))
        petiole_len = .085 if i < 10 else .045
        end = base + direction * petiole_len + Vector((0, 0, .04))
        petiole = curve((base, base + direction*.025 + Vector((0,0,.03)),
                         end - direction*.025, end))
        if lod < 2:
            g.tube(petiole, .0022, .0015, steps=3 if lod == 0 else 1,
                   sides=4 if lod == 0 else 3, color=GREEN)
        fn, pigment = leaf_surface(end, a, length, width, rise, i*.29)
        if lod == 0:
            surface(g, fn, 44 if i < 10 else 36, 4, pigment, 0)
            def midrib(t, fn=fn):
                return fn(t, 0) - normal_of(fn, t, 0)*.0008
            g.tube(midrib, .0011, .00015, steps=12, sides=4,
                   color=(.10,.162,.074), kind=0)
        elif lod == 1:
            surface(g, fn, 6, 1, pigment, 0)
        else:
            diamond(g, fn, pigment, 0)


def make_plant(lod, material):
    g = MeshBuilder(height=HEIGHT)
    main_center = Vector((.055, .018, .705))
    left_center = Vector((-.212, -.022, .492))
    bud_center = Vector((.223, .028, .514))
    main_rotation = Quaternion(Vector((0, 0, 1)), math.radians(-6)) @ Quaternion(Vector((1, 0, 0)), math.radians(41))
    left_rotation = Quaternion(Vector((0, 0, 1)), math.radians(-18)) @ Quaternion(Vector((1, 0, 0)), math.radians(49))
    bud_rotation = Quaternion(Vector((0, 1, 0)), math.radians(19))
    stem = curve(((0, 0, 0), (-.032, .012, .22), (.012, .025, .57), main_center))
    left = curve((stem(.37), (-.09, -.014, .32), (-.205, -.02, .405), left_center))
    right = curve((stem(.43), (.094, .03, .31), (.185, .02, .445), bud_center))
    steps, sides = ((12, 7), (6, 4), (3, 3))[lod]
    g.tube(stem, .0052, .0028, steps=steps, sides=sides, color=GREEN)
    for branch in (left, right):
        g.tube(branch, .0031, .0018, steps=max(2, steps//2), sides=max(3, sides-1), color=GREEN)
    flower(g, main_center, .214, main_rotation, lod)
    flower(g, left_center, .118, left_rotation, lod, small=True)
    g.ellipsoid(bud_center + bud_rotation @ Vector((0, 0, .027)),
                (.019, .021, .037), bud_rotation, (.263, .232, .473), 1,
                sides=(8, 6, 4)[lod], rings=(5, 3, 2)[lod])
    if lod < 2:
        for j in range(5):
            angle = 2*pi*j/5
            radial = Vector((cos(angle), sin(angle), 0))
            def sepal(t, s, radial=radial):
                tangent = Vector((-radial.y, radial.x, 0))
                p = radial*(.010 + .012*sin(pi*t)) + tangent*(.005*s*max(.04,sin(pi*t)))
                p.z = -.003 + .038*t
                return bud_center + bud_rotation @ p
            surface(g, sepal, 3 if lod == 0 else 2, 1,
                    lambda t, s, side: (.071, .125, .052), 0)
    leaves(g, lod)
    # Exact .85 m height, root zero, and correct inverse-transpose normal adjustment.
    minimum = min(v[2] for v in g.vertices)
    maximum = max(v[2] for v in g.vertices)
    scale_z = HEIGHT / (maximum - minimum)
    g.vertices = [(x, y, (z-minimum)*scale_z) for x, y, z in g.vertices]
    g.normals = [tuple(unit(Vector((x, y, z/scale_z)))) for x, y, z in g.normals]
    name = ('DoubleDaisy_Near', 'DoubleDaisy_Mid', 'DoubleDaisy_Far')[lod]
    obj = g.create(name)
    obj.data.materials.append(material)
    return obj


def studio_material():
    mat = bpy.data.materials.new('DoubleDaisy_LinearPigment')
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    shader = nodes.get('Principled BSDF')
    attr = nodes.new('ShaderNodeVertexColor')
    attr.layer_name = 'Color'
    mat.node_tree.links.new(attr.outputs['Color'], shader.inputs['Base Color'])
    shader.inputs['Roughness'].default_value = .50
    shader.inputs['Specular IOR Level'].default_value = .28
    shader.inputs['Subsurface Weight'].default_value = .035
    return mat


def aim(obj, target):
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat('-Z', 'Y').to_euler()


def area(name, position, energy, size):
    data = bpy.data.lights.new(name, 'AREA')
    data.energy = energy
    data.shape = 'DISK'
    data.size = size
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    obj.location = position
    aim(obj, (0, 0, .43))


def measure(obj, lod):
    mesh = obj.data
    mesh.calc_loop_triangles()
    vertices = [v.co for v in mesh.vertices]
    normals = [n.vector for n in mesh.corner_normals]
    valid = all(all(math.isfinite(x) for x in n) and abs(n.length-1) < .002 for n in normals)
    lo = [min(v[k] for v in vertices) for k in range(3)]
    hi = [max(v[k] for v in vertices) for k in range(3)]
    kinds = mesh.uv_layers.get('BotanicalData')
    uv_valid = all(-.0001 <= d.uv.y <= 1.0001 and abs(d.uv.x-round(d.uv.x)) < .0001 for d in kinds.data)
    record = dict(name=obj.name, lod=lod, vertices=len(vertices), triangles=len(mesh.loop_triangles),
                  bounds_min=lo, bounds_max=hi, height=hi[2]-lo[2], width=hi[0]-lo[0],
                  depth=hi[1]-lo[1], materials=len(mesh.materials),
                  normal_count=len(normals), normals_valid=valid, botanical_uv_valid=uv_valid,
                  uv_sets=[uv.name for uv in mesh.uv_layers],
                  color_attributes=[c.name for c in mesh.color_attributes])
    assert valid and uv_valid and len(mesh.materials) == 1 and abs(record['height']-HEIGHT) < 1e-5
    return record


def export(objects):
    FBX.mkdir(parents=True, exist_ok=True)
    for lod, obj in enumerate(objects):
        bpy.ops.object.select_all(action='DESELECT')
        obj.hide_set(False)
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(
            filepath=str(FBX / f'DoubleDaisy_LOD{lod}.fbx'),
            use_selection=True, object_types={'MESH'}, use_mesh_modifiers=True,
            use_triangles=True, mesh_smooth_type='OFF', axis_forward='-Z', axis_up='Y',
            apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
            bake_space_transform=True, bake_anim=False, colors_type='LINEAR', path_mode='AUTO')


def main():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    OUTPUT.mkdir(parents=True, exist_ok=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.render.resolution_x = 1100
    scene.render.resolution_y = 1400
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.view_settings.exposure = 0
    scene.world = bpy.data.worlds.new('DoubleDaisy_StudioWorld')
    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes.get('Background')
    background.inputs['Color'].default_value = (.11, .14, .15, 1)
    background.inputs['Strength'].default_value = .4
    material = studio_material()
    objects = [make_plant(lod, material) for lod in range(3)]
    records = [measure(obj, lod) for lod, obj in enumerate(objects)]
    (HERE / 'daisy-validation.json').write_text(json.dumps(records, indent=2), encoding='utf-8')
    if '--export' in sys.argv or '--export-only' in sys.argv:
        export(objects)
    if '--export-only' in sys.argv:
        print('DAISY_VALIDATION ' + json.dumps(records))
        return
    for lod, obj in enumerate(objects):
        obj.hide_render = lod > 0
        obj.hide_set(lod > 0)
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, -.006))
    ground = bpy.context.object
    ground.name = 'NeutralStudioGround'
    groundmat = bpy.data.materials.new('NeutralGrayTeal')
    groundmat.use_nodes = True
    groundmat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value = (.072, .095, .1, 1)
    groundmat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value = .88
    ground.data.materials.append(groundmat)
    area('SoftKey', (-2.0, -3.0, 3.2), 235, 3.0)
    area('SoftFill', (2.2, -1.5, 1.8), 100, 3.0)
    area('Rim', (.5, 2, 2.5), 160, 2.5)
    data = bpy.data.cameras.new('DoubleDaisyStudyCamera')
    camera = bpy.data.objects.new('DoubleDaisyStudyCamera', data)
    bpy.context.collection.objects.link(camera)
    scene.camera = camera
    data.type = 'ORTHO'
    data.ortho_scale = 1.04
    views = [('front', (0, -3, .91)), ('side', (3, 0, .86)),
             ('threequarter', (2.15, -3, 1.04))]
    for label, position in views:
        camera.location = position
        aim(camera, (0, 0, .42))
        scene.render.filepath = str(OUTPUT / f'daisy-{label}.png')
        bpy.ops.render.render(write_still=True)
    camera.location = views[0][1]
    aim(camera, (0, 0, .42))
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE / 'DoubleDaisy_authoring.blend'))
    print('DAISY_VALIDATION ' + json.dumps(records))


if __name__ == '__main__':
    main()
