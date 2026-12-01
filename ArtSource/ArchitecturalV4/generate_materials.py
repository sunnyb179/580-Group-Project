"""Original deterministic tileable architectural surfaces, authored for Moonlit Bloom.
No photographs, third-party texture input, painted illumination, AO, or alpha masks.
Basecolor PNGs are sRGB pigment; normal PNGs are linear tangent-space +Y (OpenGL/Unity).
All noise is sampled on a periodic torus; derivatives use wrapped central differences.
"""
from pathlib import Path
import json, hashlib
import numpy as np
from PIL import Image, PngImagePlugin

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/MoonlitBloom/Art/Textures'
PREVIEW = ROOT / 'output/moonlit-bloom/v4'
SIZE = 1024
V, U = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32) / SIZE

def noise(nx, ny, seed, u=U, v=V):
    rng = np.random.default_rng(seed)
    lattice = rng.random((ny, nx), dtype=np.float32)
    x, y = (u % 1) * nx, (v % 1) * ny
    ix, iy = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32)
    fx, fy = x-ix, y-iy
    fx = fx**3 * (fx*(fx*6-15)+10)
    fy = fy**3 * (fy*(fy*6-15)+10)
    a = lattice[iy % ny, ix % nx]*(1-fx) + lattice[iy % ny, (ix+1) % nx]*fx
    b = lattice[(iy+1) % ny, ix % nx]*(1-fx) + lattice[(iy+1) % ny, (ix+1) % nx]*fx
    return (a*(1-fy)+b*fy).astype(np.float32)

def cells(count, seed):
    """Periodic irregular round cushions: distance and seed of the nearest cell center."""
    rng = np.random.default_rng(seed)
    centers = rng.uniform(.12,.88,(count,count,2)).astype(np.float32)
    pigment = rng.random((count,count),dtype=np.float32)
    x, y = U*count, V*count
    ix, iy = x.astype(np.int32), y.astype(np.int32)
    best = np.full_like(U,100); color = np.zeros_like(U)
    for dy in (-1,0,1):
        for dx in (-1,0,1):
            cx, cy = (ix+dx) % count, (iy+dy) % count
            p = centers[cy,cx]
            d = (x-(ix+dx+p[...,0]))**2 + (y-(iy+dy+p[...,1]))**2
            closer = d < best
            color = np.where(closer,pigment[cy,cx],color)
            best = np.minimum(best,d)
    return np.sqrt(best),color

def normal_from_meters(height, span):
    # Image arrays run top to bottom, while UV V runs bottom to top.
    du = (np.roll(height,-1,axis=1)-np.roll(height,1,axis=1))*SIZE/(2*span)
    dv = -(np.roll(height,-1,axis=0)-np.roll(height,1,axis=0))*SIZE/(2*span)
    n = np.stack((-du,-dv,np.ones_like(du)),axis=-1)
    n /= np.linalg.norm(n,axis=-1,keepdims=True)
    return n*.5+.5

def save(name, image, note):
    data = np.round(np.clip(image,0,1)*255).astype(np.uint8)
    meta = PngImagePlugin.PngInfo()
    meta.add_text('Description',note)
    meta.add_text('Source','Original procedural material; ArtSource/ArchitecturalV4/generate_materials.py')
    Image.fromarray(data).save(OUT / (name+'.png'),pnginfo=meta)
    return data

def slate():
    warp = noise(5,7,58041)-.5
    bedding = noise(7,132,58042,U+warp*.055,V+warp*.035)
    fine = noise(43,296,58043,U+warp*.045,V+warp*.027)
    mineral = noise(17,13,58044)
    dust = noise(172,168,58045)
    # Pigment varies independently of height derivatives: never a pre-lit raised edge.
    value = (mineral-.5)*.075 + (bedding-.5)*.043 + (fine-.5)*.023 + (dust-.5)*.022
    color = np.array([.310,.354,.405],np.float32) + value[...,None]
    warm = noise(4,5,58046)-.5
    color += warm[...,None]*np.array([.020,.008,-.012],np.float32)
    # Very fine cleavage layers, not grout, bricks, outlined tiles, or an entire shingle.
    height = bedding*.00024 + fine*.000085 + dust*.000027
    return color,normal_from_meters(height,.32)

def moss():
    # Domain-warp the pigment populations: a regular value-noise grid reads as camouflage.
    warp_u=U+(noise(5,4,58068)-.5)*.19
    warp_v=V+(noise(4,6,58069)-.5)*.19
    broad = noise(6,7,58061,warp_u,warp_v)*.72+noise(13,15,58070,warp_u,warp_v)*.28
    damp = noise(11,9,58062,warp_u,warp_v)
    distance,cell_color = cells(33,58063)
    small_distance,_ = cells(121,58064)
    cushions = np.exp(-distance*distance*5.5)
    sponge = np.exp(-small_distance*small_distance*7.5)
    fine = noise(173,147,58065)
    # Several living pigment populations, not brown gravel with a green color wash.
    blue_green=np.array([.155,.295,.195],np.float32)
    fern_green=np.array([.285,.405,.170],np.float32)
    yellow_green=np.array([.445,.470,.215],np.float32)
    blend=np.clip((broad-.24)*1.9,0,1)
    color=blue_green*(1-blend[...,None])+fern_green*blend[...,None]
    warm=np.clip((damp-.53)*2.3,0,.64)
    color=color*(1-warm[...,None])+yellow_green*warm[...,None]
    # Soft chlorophyll variation inside cushions and tiny sponge pores, with no light vector.
    pigment=(cell_color-.5)*.025+(sponge-.45)*.038+(fine-.5)*.025
    color+=pigment[...,None]*np.array([.78,1,.65],np.float32)
    filaments=noise(198,93,58066,U+(noise(14,14,58067)-.5)*.018,V)
    height=cushions*.0017+sponge*.00046+filaments*.00011+fine*.000035
    return color,normal_from_meters(height,.28)

def seam_report(data):
    a=data.astype(np.float32)/255
    regular=np.concatenate((np.diff(a,axis=0).ravel(),np.diff(a,axis=1).ravel()))
    seams=np.concatenate(((a[0]-a[-1]).ravel(),(a[:,0]-a[:,-1]).ravel()))
    return {'internal_rms':float(np.sqrt(np.mean(regular**2))),
            'wrap_rms':float(np.sqrt(np.mean(seams**2))),
            'min_rgb':a.min(axis=(0,1)).tolist(),'max_rgb':a.max(axis=(0,1)).tolist()}

def main():
    OUT.mkdir(parents=True,exist_ok=True);PREVIEW.mkdir(parents=True,exist_ok=True)
    results={}; previews=[]
    for name,fn in [('architectural-slate',slate),('cushion-moss',moss)]:
        albedo,normal=fn()
        a=save(name+'-basecolor',albedo,'sRGB unlit basecolor pigment; seamless; opaque RGB; no alpha.')
        n=save(name+'-normal',normal,'Linear tangent normal +Y; import as Unity NormalMap, sRGB off.')
        results[name]={'resolution':[SIZE,SIZE],'basecolor':seam_report(a),'normal':seam_report(n),
                       'basecolor_sha256':hashlib.sha256(a.tobytes()).hexdigest(),
                       'normal_sha256':hashlib.sha256(n.tobytes()).hexdigest()}
        tile=Image.fromarray(a).resize((384,384),Image.Resampling.LANCZOS)
        tiled=Image.new('RGB',(1152,1152))
        for y in range(3):
            for x in range(3):tiled.paste(tile,(x*384,y*384))
        tiled.save(PREVIEW/(name+'-repeat-preview.png'))
        previews.append(Image.fromarray(a).resize((768,768),Image.Resampling.LANCZOS))
    sheet=Image.new('RGB',(1536,768));sheet.paste(previews[0],(0,0));sheet.paste(previews[1],(768,0))
    sheet.save(PREVIEW/'architectural-materials-v4.png')
    (Path(__file__).parent/'validation.json').write_text(json.dumps(results,indent=2))
    print(json.dumps(results,indent=2))

if __name__=='__main__':main()
