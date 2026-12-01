using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Clustered, curved five-petal flowers and daisies beside the opening walk; four material batches.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MoonlitHeroFlowers : MonoBehaviour
{
    public MoonlitValley valley;
    public Material petalPurple, petalIvory, leafMaterial;
    [Range(0, 1500)] public int flowerCount = 1000;
    public int seed = 58071;
    public int TriangleCount { get; private set; }
    public int PlantedCount { get; private set; }
    private GameObject generated;
    private readonly List<Object> owned = new List<Object>();
    private readonly Dictionary<Material, Geometry> batches = new Dictionary<Material, Geometry>();
    private Material purple, ivory, green, pollen;
    private System.Random random;
    private const int PetalTileSize=128,PetalTilePadding=8;

    private void OnEnable() { if (valley != null) Rebuild(); }
    private void OnDisable() => Clear();

    [ContextMenu("Rebuild dimensional flowers")]
    public void Rebuild()
    {
        Clear();
        if (valley == null) return;
        random = new System.Random(seed);
        purple = MakePaletteMaterial(petalPurple, "Lavender, cornflower and rose petals", new[] {
            new Color(.68f,.61f,.79f),new Color(.74f,.67f,.84f),new Color(.79f,.72f,.87f),
            new Color(.68f,.69f,.81f),new Color(.72f,.75f,.85f),new Color(.77f,.79f,.88f),
            new Color(.84f,.69f,.77f),new Color(.88f,.75f,.80f)},true);
        ivory = MakePaletteMaterial(petalIvory, "Moon ivory petals", new[] {
            new Color(.90f,.87f,.77f),new Color(.94f,.91f,.83f),new Color(.83f,.85f,.91f),new Color(.91f,.84f,.80f)},false);
        green = leafMaterial ? leafMaterial : MakeMaterial("Flower foliage green", new Color(.15f, .27f, .11f), .18f);
        pollen = MakeMaterial("Daisy golden pollen", new Color(.72f, .43f, .09f), .12f);
        generated = new GameObject("Near-bank dimensional flower groups");
        generated.hideFlags = HideFlags.DontSave;
        generated.transform.SetParent(transform, false);
        Vector2 cluster = Vector2.zero;
        int clusterRemaining = 0, clusterAttempts = 0;
        float clusterAngle=0,clusterStretch=1,clusterRadius=1,clusterHeight=1,clusterCrown=1,clusterHue=0;
        int desiredCount = Mathf.Clamp(flowerCount, 0, 1500);
        for (int index = 0, attempt = 0; index < desiredCount && attempt < desiredCount * 12; attempt++)
        {
            if (clusterRemaining == 0 || clusterAttempts > 38)
            {
                bool left = Next() < .78f;
                // Wide, irregular islands extend into the meadow instead of tracing two rail-straight borders.
                float z = left ? Mathf.Lerp(20f, 60f, Next()) : Mathf.Lerp(28f, 68f, Next());
                float meander=Mathf.Sin(z*.27f+.7f)*1.1f;
                float x = left ? valley.PathX(z) - 1.45f - Next() * 7.2f + meander
                    : valley.CreekX(z) + valley.HalfWidth(z) + 1.2f + Next() * 7f + meander;
                cluster = new Vector2(x, z);
                clusterRemaining=random.Next(8,13);clusterAttempts=0;
                clusterAngle=Next()*Mathf.PI*2;clusterStretch=Mathf.Lerp(.72f,1.7f,Next());
                clusterRadius=Mathf.Lerp(.70f,1.20f,Next());
                float lowFrequency=Mathf.PerlinNoise(x*.075f+13.7f,z*.075f+21.1f);
                clusterHeight=Mathf.Lerp(.59f,1.0f,lowFrequency);
                clusterCrown=Mathf.Lerp(1.10f,1.58f,Mathf.PerlinNoise(x*.09f+7.1f,z*.09f+8.3f));
                clusterHue=Mathf.PerlinNoise(x*.12f+seed*.002f,z*.12f+5.7f);
            }
            clusterAttempts++;
            float angle = Next() * Mathf.PI * 2f, radius = Mathf.Sqrt(Next()) * clusterRadius;
            Vector2 offset=new Vector2(Mathf.Cos(angle)*clusterStretch,Mathf.Sin(angle)/clusterStretch)*radius;
            Vector2 xz=cluster+new Vector2(offset.x*Mathf.Cos(clusterAngle)-offset.y*Mathf.Sin(clusterAngle),offset.x*Mathf.Sin(clusterAngle)+offset.y*Mathf.Cos(clusterAngle));
            if (Mathf.Abs(xz.x - valley.PathX(xz.y)) < 1.15f ||
                Mathf.Abs(xz.x - valley.CreekX(xz.y)) < valley.HalfWidth(xz.y) + .50f ||
                Vector2.Distance(xz, valley.cottageXZ) < 5.2f ||
                (Mathf.Abs(xz.y - valley.bridgeZ) < 3f && Mathf.Abs(xz.x - valley.CreekX(xz.y)) < valley.HalfWidth(xz.y) + 5f)) continue;
            Vector3 root = new Vector3(xz.x, valley.Height(xz.x, xz.y) - .015f, xz.y);
            float h = Mathf.Clamp(clusterHeight*Mathf.Lerp(.82f,1.19f,Next()),.45f,1.13f);
            float yaw = Next() * 360f;
            int species=index%20<9?0:index%20<16?1:2;
            // Select an atlas tile per flower; the crown maps its own local coordinates inside it.
            int coloredIndex;
            if(species==2 && (index%5==0 || clusterHue>.72f)) coloredIndex=6+random.Next(2);
            else coloredIndex=(clusterHue>.51f?3:0)+random.Next(3);
            Get(purple).CurrentUV=new Vector2((coloredIndex+.5f)/8f,.5f);
            Get(ivory).CurrentUV=new Vector2((random.Next(4)+.5f)/4f,.5f);
            BuildFlower(root, h*(species==0?1.06f:species==1?.93f:.84f), yaw, species,clusterCrown*Mathf.Lerp(.88f,1.12f,Next()));
            index++;
            clusterRemaining--;
            PlantedCount = index;
        }
        foreach (var batch in batches)
        {
            Mesh mesh = batch.Value.ToMesh(batch.Key.name);
            owned.Add(mesh);
            TriangleCount += batch.Value.TriangleCount;
            var go = new GameObject(batch.Key.name);
            go.transform.SetParent(generated.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = batch.Key;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
        }
        batches.Clear();
    }

    private void BuildFlower(Vector3 root, float height, float yaw, int species, float crownScale)
    {
        Quaternion spin = Quaternion.Euler(0, yaw, 0);
        Vector3 lean = spin * new Vector3(.09f + Next() * .08f, 0, .025f);
        Vector3 tip = root + Vector3.up * height + lean;
        const int stemSteps = 4, stemSides = 4;
        for (int step = 0; step < stemSteps; step++)
        {
            float ta = step / (float)stemSteps, tb = (step + 1f) / stemSteps;
            Vector3 a = root + Vector3.up * (height * ta) + lean * (ta * ta);
            Vector3 b = root + Vector3.up * (height * tb) + lean * (tb * tb);
            Quaternion frame = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            float ra = Mathf.Lerp(.010f, .0045f, ta), rb = Mathf.Lerp(.010f, .0045f, tb);
            for (int s = 0; s < stemSides; s++)
            {
                float pa = s * Mathf.PI * 2 / stemSides, pb = (s + 1f) * Mathf.PI * 2 / stemSides;
                Vector3 na = frame * new Vector3(Mathf.Cos(pa), 0, Mathf.Sin(pa));
                Vector3 nb = frame * new Vector3(Mathf.Cos(pb), 0, Mathf.Sin(pb));
                Get(green).Quad(a + na * ra, b + na * rb, b + nb * rb, a + nb * ra, na, na, nb, nb);
            }
        }
        for (int l = 0; l < 2; l++)
        {
            float t = .24f + l * .25f;
            Vector3 start = root + Vector3.up * (height * t) + lean * (t * t);
            Quaternion frame = spin * Quaternion.Euler(0, 155f * l + 20f, 0);
            Ribbon(Get(green), start, frame, .19f + Next() * .08f, .037f + Next() * .012f, .08f, .012f);
        }
        float azimuth=yaw*Mathf.Deg2Rad;
        Vector3 facing=new Vector3(Mathf.Sin(azimuth)*.18f,.92f,-.20f-Next()*.20f).normalized;
        Quaternion crownFrame=Quaternion.FromToRotation(Vector3.up,facing)*spin;
        float flowerScale=crownScale*.68f;
        if(species==1)Daisy(tip,crownFrame,flowerScale);
        else OpenCorolla(tip,crownFrame,flowerScale,species==2?.062f:.036f);
    }

    private void OpenCorolla(Vector3 center,Quaternion frame,float scale,float depth)
    {
        // A continuous five-lobed surface spans the center and every petal.
        // Both faces share the exact same boundary; there is no hollow neck or disconnected inner ring.
        const int sides=25,rings=3;
        float[] radialSteps={.24f,.60f,1f};
        var ids=new int[2,1+sides*rings];
        Geometry mesh=Get(purple);
        float hue=mesh.CurrentUV.x;
        for(int skin=0;skin<2;skin++)
        {
            float sign=skin==0?1f:-1f;
            ids[skin,0]=mesh.Vertex(center,frame*Vector3.up*sign,PetalUV(hue,.5f,.5f,8));
            for(int ring=0;ring<rings;ring++)
            for(int segment=0;segment<sides;segment++)
            {
                float angle=segment*Mathf.PI*2f/sides,t=radialSteps[ring];
                CorollaSurface(t,angle,depth,out Vector3 point,out Vector3 normal);
                float radius=depth>.05f?.205f:.145f;
                ids[skin,1+ring*sides+segment]=mesh.Vertex(center+frame*point*scale,frame*normal*sign,PetalUV(hue,.5f+point.x/(2f*radius),.5f+point.z/(2f*radius),8));
            }
            for(int segment=0;segment<sides;segment++)
            {
                int next=(segment+1)%sides;
                mesh.Face(ids[skin,0],ids[skin,1+segment],ids[skin,1+next]);
                for(int ring=0;ring<rings-1;ring++)
                {
                    int a=ids[skin,1+ring*sides+segment],b=ids[skin,1+(ring+1)*sides+segment];
                    int c=ids[skin,1+(ring+1)*sides+next],d=ids[skin,1+ring*sides+next];
                    mesh.Face(a,b,c);mesh.Face(a,c,d);
                }
            }
        }
        FlowerHeart(center+frame*Vector3.up*.006f*scale,frame,scale*.65f);
    }
    private static void CorollaSurface(float t,float angle,float depth,out Vector3 point,out Vector3 normal)
    {
        float cos=Mathf.Cos(angle),sin=Mathf.Sin(angle),lobe=Mathf.Cos(5f*angle);
        float gap=(1f-lobe)*.5f,gapSlope=2.5f*Mathf.Sin(5f*angle);
        float radius=depth>.05f?.205f:.145f;
        float r=radius*t*(1f-.38f*gap*t);
        float drdt=radius*(1f-.76f*gap*t),drda=-radius*.38f*gapSlope*t*t;
        float y=depth*t*t+.008f*lobe*t*t*t;
        float dydt=2f*depth*t+.024f*lobe*t*t,dyda=-.04f*Mathf.Sin(5f*angle)*t*t*t;
        point=new Vector3(cos*r,y,sin*r);
        Vector3 radial=new Vector3(cos*drdt,dydt,sin*drdt);
        Vector3 angular=new Vector3(-sin*r+cos*drda,dyda,cos*r+sin*drda);
        normal=Vector3.Cross(angular,radial).normalized;
    }

    private void Daisy(Vector3 center,Quaternion frame,float scale)
    {
        const int edgeCount=10;
        Geometry mesh=Get(ivory);
        float hue=mesh.CurrentUV.x;
        for(int petal=0;petal<8;petal++)
        {
            Quaternion orientation=frame*Quaternion.Euler(0,petal*45f+Next()*3f-1.5f,0);
            float length=.170f*scale*Mathf.Lerp(.95f,1.05f,Next()),width=.047f*scale;
            float mid=.027f*scale+length*.5f;
            var ids=new int[2,edgeCount+1];
            for(int skin=0;skin<2;skin++)
            {
                float sign=skin==0?1f:-1f;
                DaisySurface(0,0,length,width,mid,out Vector3 point,out Vector3 normal);
                ids[skin,0]=mesh.Vertex(center+orientation*point,orientation*normal*sign,PetalUV(hue,.5f,.5f,4));
                for(int edge=0;edge<edgeCount;edge++)
                {
                    float theta=edge*Mathf.PI*2f/edgeCount,u=Mathf.Sin(theta),v=Mathf.Cos(theta);
                    DaisySurface(u,v,length,width,mid,out point,out normal);
                    ids[skin,edge+1]=mesh.Vertex(center+orientation*point,orientation*normal*sign,PetalUV(hue,(u+1f)*.5f,(v+1f)*.5f,4));
                }
                for(int edge=0;edge<edgeCount;edge++)mesh.Face(ids[skin,0],ids[skin,edge+1],ids[skin,(edge+1)%edgeCount+1]);
            }
        }
        FlowerHeart(center,frame,scale);
    }
    private static void DaisySurface(float u,float v,float length,float width,float mid,out Vector3 point,out Vector3 normal)
    {
        // Elliptical rounded outline with a soft convex cross-section and a gentle tip curl.
        float y=length*(.055f+.030f*v+.050f*(1f-u*u-v*v)+.035f*v*v);
        point=new Vector3(u*width,y,mid+v*length*.5f);
        float dx=-.10f*length*u/width,dz=2f*(.03f-.03f*v);
        normal=new Vector3(-dx,1f,-dz).normalized;
    }
    private static void Ribbon(Geometry mesh,Vector3 start,Quaternion frame,float length,float width,float rise,float curl,int segments=3,bool rounded=false)
    {
        for(int segment=0;segment<segments;segment++)
        {
            float ta=segment/(float)segments,tb=(segment+1f)/segments;
            float a=rounded?.5f-.5f*Mathf.Cos(ta*Mathf.PI):ta;
            float b=rounded?.5f-.5f*Mathf.Cos(tb*Mathf.PI):tb;
            Vector3 ca=start+frame*new Vector3(0,rise*a+Mathf.Sin(a*Mathf.PI)*curl-a*a*curl,length*a);
            Vector3 cb=start+frame*new Vector3(0,rise*b+Mathf.Sin(b*Mathf.PI)*curl-b*b*curl,length*b);
            float wa=width*Mathf.Max(.025f,Mathf.Sin((rounded?ta:a)*Mathf.PI)),wb=width*Mathf.Max(.025f,Mathf.Sin((rounded?tb:b)*Mathf.PI));
            Vector3 right=frame*Vector3.right;
            Vector3 na=frame*new Vector3(0,length,-(rise+Mathf.Cos(a*Mathf.PI)*Mathf.PI*curl-2f*a*curl)).normalized;
            Vector3 nb=frame*new Vector3(0,length,-(rise+Mathf.Cos(b*Mathf.PI)*Mathf.PI*curl-2f*b*curl)).normalized;
            mesh.Quad(ca-right*wa,cb-right*wb,cb+right*wb,ca+right*wa,na,nb,nb,na);
            mesh.Quad(ca+right*wa,cb+right*wb,cb-right*wb,ca-right*wa,-na,-nb,-nb,-na);
        }
    }

    private void FlowerHeart(Vector3 center,Quaternion frame,float scale)
    {
        Vector3 top=center+frame*Vector3.up*.023f*scale;
        Vector3 bottom=center-frame*Vector3.up*.007f*scale;
        const int sides=10;
        for(int s=0;s<sides;s++)
        {
            float a=s*Mathf.PI*2f/sides,b=(s+1f)*Mathf.PI*2f/sides;
            Vector3 va=center+frame*new Vector3(Mathf.Cos(a)*.035f*scale,.010f*scale,Mathf.Sin(a)*.035f*scale);
            Vector3 vb=center+frame*new Vector3(Mathf.Cos(b)*.035f*scale,.010f*scale,Mathf.Sin(b)*.035f*scale);
            Get(pollen).Triangle(top,vb,va,frame*Vector3.up);
            Get(green).Triangle(bottom,va,vb,frame*Vector3.down);
        }
    }

    private static Vector2 PetalUV(float hue,float u,float v,int colorCount)
    {
        int tile=Mathf.Clamp(Mathf.FloorToInt(hue*colorCount),0,colorCount-1);
        float span=PetalTileSize-2*PetalTilePadding-1;
        return new Vector2((tile*PetalTileSize+PetalTilePadding+.5f+Mathf.Clamp01(u)*span)/(PetalTileSize*colorCount),
            (PetalTilePadding+.5f+Mathf.Clamp01(v)*span)/PetalTileSize);
    }

    private Material MakePaletteMaterial(Material source,string label,Color[] colors,bool radial)
    {
        int width=PetalTileSize*colors.Length;
        var palette=new Texture2D(width,PetalTileSize,TextureFormat.RGBA32,true,false){name=label+" subtle vein atlas",hideFlags=HideFlags.DontSave,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=2};
        var pixels=new Color[width*PetalTileSize];
        for(int y=0;y<PetalTileSize;y++)for(int x=0;x<PetalTileSize;x++)
        {
            float u=Mathf.Clamp01((x-PetalTilePadding)/(float)(PetalTileSize-2*PetalTilePadding-1));
            float v=Mathf.Clamp01((y-PetalTilePadding)/(float)(PetalTileSize-2*PetalTilePadding-1));
            PetalDetail(u,v,radial,out float shade,out float edgeTint);
            for(int tile=0;tile<colors.Length;tile++)
            {
                Color color=colors[tile]*shade;
                color.r+=edgeTint*.006f;color.b-=edgeTint*.004f;color.a=1;
                pixels[y*width+tile*PetalTileSize+x]=color;
            }
        }
        // Eight-pixel gutters protect adjacent hues; mipmaps average the fine veins in the distance.
        palette.SetPixels(pixels);palette.Apply(true,true);owned.Add(palette);
        var material=source?new Material(source):new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name=label;material.hideFlags=HideFlags.DontSave;
        material.SetTexture("_BaseMap",palette);material.SetColor("_BaseColor",Color.white);
        material.SetFloat("_Smoothness",.14f);material.SetFloat("_Metallic",0);
        material.SetColor("_EmissionColor",Color.black);material.DisableKeyword("_EMISSION");
        material.DisableKeyword("_NORMALMAP");
        owned.Add(material);return material;
    }

    private static void PetalDetail(float u,float v,bool radial,out float shade,out float edgeTint)
    {
        float x=u*2f-1f,z=v*2f-1f,t,phase,finePhase,edge;
        if(radial)
        {
            float r=Mathf.Sqrt(x*x+z*z),angle=Mathf.Atan2(z,x);
            float gap=(1f-Mathf.Cos(angle*5f))*.5f;
            // Invert the same radial mapping as CorollaSurface so pigment follows each rounded petal.
            float discriminant=Mathf.Max(0,1f-1.52f*gap*r);
            t=Mathf.Clamp01(gap>.001f?(1f-Mathf.Sqrt(discriminant))/(.76f*gap):r);
            phase=angle*35f+.65f*Mathf.Sin(angle*5f)*t+.22f*Mathf.Sin(t*11f);
            finePhase=angle*75f+1.3f*Mathf.Sin(t*5f+angle*5f);
            edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.80f,1f,t))*(.75f+.25f*Mathf.Cos(angle*5f));
        }
        else
        {
            t=v;
            float fan=x/(.30f+.70f*Mathf.Sqrt(v+.02f));
            phase=fan*19f+.45f*Mathf.Sin(v*5f);
            finePhase=fan*37f+.7f*Mathf.Sin(v*9f);
            edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.80f,1f,Mathf.Sqrt(x*x+z*z)));
        }
        float visibility=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.34f,t));
        float veins=Mathf.Pow(.5f+.5f*Mathf.Cos(phase),14f)*.014f+Mathf.Pow(.5f+.5f*Mathf.Cos(finePhase),18f)*.004f;
        float grain=(Mathf.PerlinNoise(u*37f+7.3f,v*41f+11.7f)-.5f)*.004f;
        shade=Mathf.Lerp(.87f,1f,Mathf.SmoothStep(0,1,t))*(1f-veins*visibility+grain);
        edgeTint=edge;
    }

    private Material MakeMaterial(string label,Color color,float smoothness)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=label,hideFlags=HideFlags.DontSave};
        m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smoothness);
        owned.Add(m);return m;
    }
    private float Next()=>(float)random.NextDouble();
    private Geometry Get(Material material)
    {
        if(!batches.TryGetValue(material,out Geometry geometry)){geometry=new Geometry();batches.Add(material,geometry);}return geometry;
    }
    public void Clear()
    {
        if(generated!=null){generated.SetActive(false);Dispose(generated);}generated=null;
        foreach(var resource in owned)if(resource!=null)Dispose(resource);
        owned.Clear();batches.Clear();TriangleCount=0;PlantedCount=0;
    }
    private static void Dispose(Object value){if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}

    private sealed class Geometry
    {
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<Vector3> normals=new List<Vector3>();
        private readonly List<Vector2> uvs=new List<Vector2>();
        private readonly List<int> triangles=new List<int>();
        public Vector2 CurrentUV=new Vector2(.5f,.5f);
        public int TriangleCount=>triangles.Count/3;
        public int Vertex(Vector3 position,Vector3 normal,Vector2 uv)
        {
            int index=vertices.Count;vertices.Add(position);normals.Add(normal);uvs.Add(uv);return index;
        }
        public void Face(int a,int b,int c)
        {
            if(Vector3.Dot(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]),normals[a]+normals[b]+normals[c])<0)
            {int swap=b;b=c;c=swap;}
            triangles.Add(a);triangles.Add(b);triangles.Add(c);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 na,Vector3 nb,Vector3 nc,Vector3 nd)
        {
            int i=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            normals.Add(na);normals.Add(nb);normals.Add(nc);normals.Add(nd);
            for(int k=0;k<4;k++)uvs.Add(CurrentUV);
            bool reverse=Vector3.Dot(Vector3.Cross(b-a,c-a),na+nb+nc)<0;
            triangles.Add(i);triangles.Add(i+(reverse?2:1));triangles.Add(i+(reverse?1:2));
            triangles.Add(i);triangles.Add(i+(reverse?3:2));triangles.Add(i+(reverse?2:3));
        }
        public void Triangle(Vector3 a,Vector3 b,Vector3 c,Vector3 normal)
        {
            int i=vertices.Count;
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0){Vector3 t=b;b=c;c=t;}
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            normals.Add(normal);normals.Add(normal);normals.Add(normal);
            uvs.Add(CurrentUV);uvs.Add(CurrentUV);uvs.Add(CurrentUV);
            triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
        }
        public void DoubleTriangle(Vector3 a,Vector3 b,Vector3 c,Vector3 normal){Triangle(a,b,c,normal);Triangle(c,b,a,-normal);}
        public Mesh ToMesh(string label)
        {
            var mesh=new Mesh{name=label,hideFlags=HideFlags.DontSave,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
        }
    }
}
