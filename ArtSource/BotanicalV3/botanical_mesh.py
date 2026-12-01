"""Stable Blender botanical mesh utilities. Coordinates in meters, Blender Z-up.
RGB vertex pigments are LINEAR. UV0=local surface coordinates; UV1=(kind,z/height).
kind: 0 leaf/stem, 1 petal/bud, 2 pollen. Caller supplies one shared material.
"""
import bpy,math
from mathutils import Vector,Quaternion
from math import sin,cos,pi

def mix(a,b,t): return a*(1-t)+b*t
def bezier(p,t):
    return p[0]*(1-t)**3+p[1]*3*(1-t)**2*t+p[2]*3*(1-t)*t*t+p[3]*t**3
def silhouette(t,keys):
    for i in range(len(keys)-1):
        if t<=keys[i+1][0]:
            u=(t-keys[i][0])/(keys[i+1][0]-keys[i][0]);u=u*u*(3-2*u)
            return mix(keys[i][1],keys[i+1][1],u)
    return keys[-1][1]
def unit(v):
    size=max(abs(x) for x in v)
    assert math.isfinite(size) and size>1e-20, 'Degenerate authored normal'
    v=v/size
    return v/math.sqrt(v.dot(v))
def normal_of(fn,t,s):
    a=max(0,t-.0005);b=min(1,t+.0005)
    dt=(fn(b,s)-fn(a,s))/(b-a)
    ds=(fn(t,s+.0005)-fn(t,s-.0005))/.001
    return unit(ds.cross(dt))
class MeshBuilder:
    def __init__(self,height=1.5):
        self.height=height
        self.vertices=[];self.normals=[];self.colors=[];self.uv=[];self.kinds=[];self.faces=[]
    def vertex(self,p,n,uv,color,kind):
        self.vertices.append(tuple(p));self.normals.append(tuple(unit(n)))
        self.colors.append(tuple(color)+(1,));self.uv.append(uv);self.kinds.append(kind)
        return len(self.vertices)-1
    def face(self,ids):
        if len(ids)>3:
            for i in range(1,len(ids)-1):self.face((ids[0],ids[i],ids[i+1]))
            return
        a,b,c=(Vector(self.vertices[i]) for i in ids[:3])
        cross=(b-a).cross(c-a)
        if cross.length_squared<1e-20: return
        average=sum((Vector(self.normals[i]) for i in ids),Vector())
        if cross.dot(average)<0: ids=tuple(reversed(ids))
        self.faces.append(tuple(ids))
    def shell(self,fn,steps,across,thickness,pigment,kind):
        grids=[]
        for side in (1,-1):
            grid=[]
            for i in range(steps+1):
                t=i/steps;row=[]
                for j in range(across+1):
                    s=j/across*2-1;n=normal_of(fn,t,s);p=fn(t,s)
                    row.append(self.vertex(p+n*thickness*.5*side,n*side,((s+1)/2,t),pigment(t,s,side),kind))
                grid.append(row)
            for i in range(steps):
                for j in range(across): self.face((grid[i][j],grid[i+1][j],grid[i+1][j+1],grid[i][j+1]))
            grids.append(grid)
        # Rolled shell boundary is closed, with separate side normals rather than hard paper shading.
        boundary=[(0,j) for j in range(across+1)]+[(i,across) for i in range(1,steps+1)]+[(steps,j) for j in range(across-1,-1,-1)]+[(i,0) for i in range(steps-1,0,-1)]
        for k,(i,j) in enumerate(boundary):
            ni,nj=boundary[(k+1)%len(boundary)]
            old=[grids[0][i][j],grids[0][ni][nj],grids[1][ni][nj],grids[1][i][j]]
            a,b,c=[Vector(self.vertices[x]) for x in old[:3]]
            cross=(b-a).cross(c-a)
            if cross.length_squared<1e-20:continue
            n=unit(cross);ids=[]
            for index in old: ids.append(self.vertex(Vector(self.vertices[index]),n,self.uv[index],self.colors[index][:3],kind))
            self.face(tuple(ids))
    def tube(self,curve,r0,r1,steps=16,sides=8,color=(.16,.22,.095),kind=0):
        rows=[]
        for i in range(steps+1):
            t=i/steps;p=curve(t);dt=unit(curve(min(1,t+.001))-curve(max(0,t-.001)))
            guide=Vector((1,0,0)) if abs(dt.x)<.9 else Vector((0,1,0))
            x=unit(dt.cross(guide));y=dt.cross(x)
            row=[]
            for j in range(sides):
                a=j*2*pi/sides;n=x*cos(a)+y*sin(a)
                pigment=tuple(c*(.9+.1*cos(a)) for c in color)
                row.append(self.vertex(p+n*mix(r0,r1,t),n,(j/sides,t),pigment,kind))
            rows.append(row)
        for i in range(steps):
            for j in range(sides):self.face((rows[i][j],rows[i+1][j],rows[i+1][(j+1)%sides],rows[i][(j+1)%sides]))
        for end in (0,steps):
            t=end/steps;p=curve(t);n=unit(curve(min(1,t+.001))-curve(max(0,t-.001)))*(1 if end else -1)
            center=self.vertex(p,n,(.5,.5),color,kind)
            for j in range(sides):self.face((center,rows[end][j],rows[end][(j+1)%sides]))
    def ellipsoid(self,center,radii,rotation,color,kind,sides=10,rings=6):
        ids=[]
        for i in range(rings+1):
            phi=pi*i/rings;row=[]
            for j in range(sides):
                a=2*pi*j/sides
                local=Vector((sin(phi)*cos(a),sin(phi)*sin(a),cos(phi)))
                p=Vector(tuple(local[k]*radii[k] for k in range(3)))
                n=Vector(tuple(local[k]/radii[k] for k in range(3)))
                row.append(self.vertex(center+rotation@p,rotation@n,(j/sides,i/rings),color,kind))
            ids.append(row)
        for i in range(rings):
            for j in range(sides):self.face((ids[i][j],ids[i+1][j],ids[i+1][(j+1)%sides],ids[i][(j+1)%sides]))
    def create(self,name,height=None):
        if height is not None:self.height=height
        mesh=bpy.data.meshes.new(name);mesh.from_pydata(self.vertices,[],self.faces);mesh.update()
        for poly in mesh.polygons:poly.use_smooth=True
        mesh.normals_split_custom_set_from_vertices(self.normals)
        uv=mesh.uv_layers.new(name='PetalUV');kind=mesh.uv_layers.new(name='BotanicalData')
        colors=mesh.color_attributes.new(name='Color',type='FLOAT_COLOR',domain='CORNER')
        for loop in mesh.loops:
            i=loop.vertex_index;uv.data[loop.index].uv=self.uv[i]
            kind.data[loop.index].uv=(self.kinds[i],self.vertices[i][2]/self.height)
            colors.data[loop.index].color=self.colors[i]
        mesh.color_attributes.active_color=colors
        obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj)
        return obj
