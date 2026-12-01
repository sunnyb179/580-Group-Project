using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Deterministic landscape for the presentation valley. Its height function also supports surrounding chunks.</summary>
[ExecuteAlways, DefaultExecutionOrder(-150)]
public sealed partial class MoonlitValley : MonoBehaviour
{
    public int seed = 580;
    public float size = 240f;
    [Range(64,384)] public int resolution = 288;
    public float hillHeight = 21f;
    public float creekWidth = 5.8f;
    public Vector2 cottageXZ = new Vector2(96,77);
    public float bridgeZ = 72;
    public Material groundMaterial, waterMaterial;
    public Material gravelMaterial;
    public GameObject[] treePrefabs;
    public Material treeLeafMaterial, treeBarkMaterial;
    [Range(0,360)] public int treeCount = 230;
    public ForestWindField windField;
    public Transform windViewer;
    GameObject generated;
    Mesh distantMesh;
    readonly List<Object> owned = new List<Object>();
    private static readonly int WindId = Shader.PropertyToID("_MoonlitWind");
    private static readonly int WindMotionId = Shader.PropertyToID("_MoonlitWindMotion");
    private float windPhase, windDistance;
    private Vector2 windTravel;
    public Vector2 RenderedWind { get; private set; }
    public Vector4 WindMotion { get; private set; }
    public float CreekX(float z) => size*.5f + Mathf.Sin(z*.032f)*11f + Mathf.Sin(z*.081f)*3f;
    public float WaterHeight(float z) => 2.2f + z*.003f;
    public float HalfWidth(float z) => creekWidth*.5f*(1f+.13f*Mathf.Sin(z*.061f));
    // Extend into the bank so the terrain itself cuts the waterline. UVs measure
    // metres across/along the channel and continue through external chunk clips.
    public float WaterMeshHalfWidth(float z) => HalfWidth(z) + 2f;
    public Vector3 WaterVertexAt(float z, float u, out Vector2 flowUv)
    {
        float across = (u * 2f - 1f) * WaterMeshHalfWidth(z);
        flowUv = new Vector2(across, z);
        return new Vector3(CreekX(z) + across, WaterHeight(z), z);
    }
    public float PathX(float z) => CreekX(z)-HalfWidth(z)-2.2f;
    public float Height(float x,float z)
    {
        float h=NaturalHeight(x,z);
        float glade=MoonlitLayout.WorldGladeMask(this,x,z);
        if(glade>0)h=Mathf.Lerp(h,WaterHeight(z)+1.35f+(Mathf.PerlinNoise(x*.09f,z*.09f)-.5f)*.22f,glade);
        float clearing=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(5.2f,10f,Vector2.Distance(new Vector2(x,z),cottageXZ)));
        if(clearing>0)h=Mathf.Lerp(h,NaturalHeight(cottageXZ.x,cottageXZ.y),clearing);
        float camp=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(4.4f,7f,Vector2.Distance(new Vector2(x,z),MoonlitLayout.CampCenter)));
        if(camp>0)h=Mathf.Lerp(h,NaturalHeight(cottageXZ.x,cottageXZ.y),camp);
        // A gentle climb carries the trail from the bank into the enclosed woodland basin.
        if(x>129&&x<207&&z>99&&z<257){
            Vector2 nearest;float distance=MoonlitLayout.TrailDistance(this,x,z,out nearest);
            float trail=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.6f,5.5f,distance));
            if(trail>0){float grade=WaterHeight(z)+.65f+Mathf.Clamp01((z-105)/68)*.7f;h=Mathf.Lerp(h,grade,trail);}
        }
        return h;
    }
    // Continuous domain-warped Perlin terrain: gentle basin, uneven hills and occasional steeper ridges.
    // All streamed chunks sample this same world-space function, including their border normals.
    float NaturalHeight(float x,float z)
    {
        float crossCreek=x-CreekX(z);
        float d=Mathf.Abs(crossCreek);
        float w=HalfWidth(z);
        // Stagger each shoreline independently so the shallow margin opens and narrows along bends.
        float scallop=.36f*Mathf.Sin(z*.47f+Mathf.Sign(crossCreek)*1.8f)+.28f*Mathf.Sin(z*.23f-.5f*crossCreek);
        float bank=Mathf.SmoothStep(0,1,Mathf.InverseLerp(w*.55f,w+2f,d+scallop));
        float wx=x+(Mathf.PerlinNoise(x*.007f+17,z*.007f+seed*.13f)-.5f)*34;
        float wz=z+(Mathf.PerlinNoise(x*.009f+seed*.21f,z*.009f+29)-.5f)*27;
        float broad=Mathf.PerlinNoise(wx*.012f+seed*.11f,wz*.012f+seed*.19f);
        float middle=Mathf.PerlinNoise(wx*.032f+13,wz*.032f+19);
        float ridge=1-Mathf.Abs(Mathf.PerlinNoise(wx*.019f+43,wz*.019f+71)*2-1);
        float steepness=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.39f,.67f,Mathf.PerlinNoise(wx*.006f+9,wz*.006f+42)));
        float slopes=Mathf.SmoothStep(0,1,Mathf.InverseLerp(w+8,65,d));
        float outer=Vector2.Distance(new Vector2(x,z),new Vector2(size*.5f,size*.5f));
        float highlands=Mathf.SmoothStep(0,1,Mathf.InverseLerp(220,650,outer))*Mathf.PerlinNoise(wx*.004f+71,wz*.004f+8)*80;
        float relief=(broad*.70f+middle*.30f)*hillHeight+Mathf.Pow(ridge,3)*steepness*15+highlands;
        float basin=Mathf.Max(MeadowOpenness(x,z),MoonlitLayout.WorldGladeMask(this,x,z));
        float floorRipples=(Mathf.PerlinNoise(x*.075f+31,z*.075f+7)-.5f)*.48f;
        return WaterHeight(z)-.85f+bank*1.5f+slopes*relief*Mathf.Lerp(1,.14f,basin)+floorRipples*bank*Mathf.SmoothStep(0,1,Mathf.InverseLerp(w+4,w+8,d));
    }
    public float MeadowOpenness(float x,float z)
    {
        float bend=(Mathf.PerlinNoise(z*.016f+17,seed*.2f)-.5f)*11;
        float dx=(x-(size*.5f+bend))/39f,dz=(z-77)/66f;
        float shape=Mathf.Sqrt(dx*dx+dz*dz)+(Mathf.PerlinNoise(x*.035f+4,z*.035f+9)-.5f)*.20f;
        return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1.18f,shape));
    }
    void OnEnable(){Rebuild();}
    void OnDisable(){Clear();Shader.SetGlobalVector(WindId,Vector4.zero);Shader.SetGlobalVector(WindMotionId,Vector4.zero);}
    void Update()
    {
        Vector2 sample = windViewer ? new Vector2(windViewer.position.x, windViewer.position.z) : new Vector2(size*.5f,70);
        RenderedWind = windField && windField.IsReady ? windField.SampleWind(sample) : new Vector2(3.5f,.6f);
        float dt = Application.isPlaying ? Time.deltaTime : 0f;
        float speed = RenderedWind.magnitude;
        // Integrated phase/travel are continuous when speed or direction changes. No Time * new-frequency jumps.
        windPhase += dt * (1.10f + speed * .045f);
        windTravel += RenderedWind * dt;
        windDistance += speed * dt;
        WindMotion = new Vector4(windPhase,windTravel.x,windTravel.y,windDistance);
        Shader.SetGlobalVector(WindId,new Vector4(RenderedWind.x,RenderedWind.y,0,0));
        Shader.SetGlobalVector(WindMotionId,WindMotion);
    }
    [ContextMenu("Rebuild Moonlit Valley")]
    public void Rebuild()
    {
        Clear(); if(!groundMaterial || !waterMaterial)return;
        generated=new GameObject("Moonlit Landscape (generated)"); generated.hideFlags=HideFlags.DontSave;
        generated.transform.SetParent(transform,false);
        MakeGround(generated.transform,Vector2.zero,size,resolution,true);
        var creek = new GameObject("Creek").transform;
        creek.SetParent(generated.transform,false);
        MakeWater(creek,0,size,256);
        MakeGravelBeds(creek);
        MakeTrees(); MakeMountains();
    }
    public GameObject MakeGround(Transform parent,Vector2 origin,float span,int cells,bool collision)
    {
        var v=new Vector3[(cells+1)*(cells+1)];var uv=new Vector2[v.Length];var colors=new Color[v.Length];var normals=new Vector3[v.Length];
        var indices=new int[cells*cells*6];int ti=0;
        for(int z=0;z<=cells;z++)for(int x=0;x<=cells;x++){
            int i=z*(cells+1)+x;float px=origin.x+x*span/cells,pz=origin.y+z*span/cells;
            v[i]=new Vector3(px,Height(px,pz),pz);uv[i]=new Vector2(px*.18f,pz*.18f);
            normals[i]=new Vector3(Height(px-.2f,pz)-Height(px+.2f,pz),.4f,Height(px,pz-.2f)-Height(px,pz+.2f)).normalized;
            colors[i]=SampleGroundColor(px,pz);
            if(x<cells&&z<cells){indices[ti++]=i;indices[ti++]=i+cells+1;indices[ti++]=i+1;indices[ti++]=i+1;indices[ti++]=i+cells+1;indices[ti++]=i+cells+2;}
        }
        var mesh=new Mesh{name="Moonlit ground"};if(v.Length>65535)mesh.indexFormat=IndexFormat.UInt32;
        mesh.vertices=v;mesh.uv=uv;mesh.colors=colors;mesh.triangles=indices;mesh.normals=normals;mesh.RecalculateBounds();
        var go=CreateMesh("Rolling flower hills",mesh,groundMaterial,parent);if(collision)go.AddComponent<MeshCollider>().sharedMesh=mesh;return go;
    }
    public Color SampleGroundColor(float x,float z)
    {
        float d=Mathf.Abs(x-CreekX(z)),bank=Mathf.InverseLerp(HalfWidth(z)+.5f,HalfWidth(z)+4,d);
        float irregular=(Mathf.PerlinNoise(x*.8f,z*.8f)-.5f)*.22f;
        float path=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1.55f,MoonlitLayout.TrailDistance(this,x,z)+irregular));
        float clearing=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,6.3f,Vector2.Distance(new Vector2(x,z),cottageXZ)));
        float camp=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.6f,5.2f,Vector2.Distance(new Vector2(x,z),MoonlitLayout.CampCenter)));
        float patch=Mathf.PerlinNoise(x*.14f,z*.14f);
        Color grass=Color.Lerp(new Color(.25f,.36f,.28f,1),new Color(.38f,.46f,.34f,1),patch);
        return Color.Lerp(new Color(.40f,.34f,.28f,0),grass,bank*(1-Mathf.Max(path,clearing*.85f,camp)));
    }
    public GameObject MakeWater(Transform parent,float startZ,float length,int segments)
    {
        const int across=6;var v=new Vector3[(segments+1)*(across+1)];var uv=new Vector2[v.Length];var t=new int[segments*across*6];int k=0;
        for(int z=0;z<=segments;z++)for(int x=0;x<=across;x++){
            int i=z*(across+1)+x;float pz=startZ+length*z/segments,u=(float)x/across;
            v[i]=WaterVertexAt(pz,u,out uv[i]);
            if(z<segments&&x<across){t[k++]=i;t[k++]=i+across+1;t[k++]=i+1;t[k++]=i+1;t[k++]=i+across+1;t[k++]=i+across+2;}
        }
        var m=new Mesh{name="Moonlit creek"};m.vertices=v;m.uv=uv;m.triangles=t;m.RecalculateNormals();m.RecalculateBounds();
        var go=CreateMesh("Silver creek",m,waterMaterial,parent);go.layer=4;go.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;return go;
    }
    GameObject CreateMesh(string label,Mesh mesh,Material material,Transform parent)
    {
        var go=new GameObject(label);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial=material;owned.Add(mesh);return go;
    }
    void MakeTrees()
    {
        if(treePrefabs==null||treePrefabs.Length==0)return;
        var rng=new System.Random(seed);var positions=new List<Vector2>();
        // Deliberate near trees establish the concept's framing and readable valley opening.
        PlantTree(new Vector2(105,27),1.20f,0,positions);
        PlantTree(new Vector2(146,37),1.42f,1,positions);
        PlantTree(new Vector2(78,67),1.05f,2,positions);
        PlantTree(new Vector2(158,96),1.0f,1,positions);
        // Three staggered, irregular canopy belts enclose the reveal without blocking its paths.
        for(int ring=0;ring<3;ring++)for(int i=0;i<32;i++){
            float angle=(i+ring*.43f)*Mathf.PI*2/32f;
            float radius=32+ring*8+(float)rng.NextDouble()*4;
            Vector2 p=MoonlitLayout.GladeCenter+new Vector2(Mathf.Cos(angle)*radius*.89f,Mathf.Sin(angle)*radius);
            if(p.x>size-5||p.y>size-5||MoonlitLayout.TrailDistance(this,p.x,p.y)<3.6f)continue;
            PlantTree(p,1.40f-ring*.10f+(float)rng.NextDouble()*.62f,rng.Next(treePrefabs.Length),positions);
        }
        for(int attempt=0;attempt<treeCount*40 && positions.Count<treeCount;attempt++){
            float x=10+(float)rng.NextDouble()*(size-20),z=20+(float)rng.NextDouble()*(size-30);
            if(Mathf.Abs(x-CreekX(z))<HalfWidth(z)+7)continue;
            if(Vector2.Distance(new Vector2(x,z),cottageXZ)<10)continue;
            if(MoonlitLayout.IsClear(this,x,z,3.5f)||MoonlitLayout.GladeMask(x,z)>.10f)continue;
            if(MeadowOpenness(x,z)>.50f&&z<106)continue;
            float cluster=MoonlitLayout.ForestDensity(this,x,z);
            if(rng.NextDouble()>cluster)continue;
            float spacing=Mathf.Lerp(9,4.8f,cluster);
            bool close=false;foreach(var p in positions)if((p-new Vector2(x,z)).sqrMagnitude<spacing*spacing){close=true;break;}if(close)continue;
            PlantTree(new Vector2(x,z),.72f+(float)rng.NextDouble()*.76f,rng.Next(treePrefabs.Length),positions);
        }
    }
    void PlantTree(Vector2 p,float scale,int index,List<Vector2> positions)
    {
        var prefab=treePrefabs[index%treePrefabs.Length];if(!prefab)return;
        var tree=Instantiate(prefab,generated.transform);tree.name="Canopy "+positions.Count;tree.hideFlags=HideFlags.DontSave;
        tree.transform.localPosition=new Vector3(p.x,Height(p.x,p.y)-.1f,p.y);tree.transform.localRotation=Quaternion.Euler(0,p.x*17.1f,0);tree.transform.localScale=Vector3.one*scale;
        foreach(var wind in tree.GetComponentsInChildren<ForestWind>(true))wind.enabled=false;
        foreach(var r in tree.GetComponentsInChildren<MeshRenderer>(true)){
            var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++)if(mats[i]){
                bool bark=mats[i].name.ToLowerInvariant().Contains("trunk")||mats[i].name.ToLowerInvariant().Contains("bark");
                if(bark&&treeBarkMaterial)mats[i]=treeBarkMaterial;else if(!bark&&treeLeafMaterial)mats[i]=treeLeafMaterial;
            }r.sharedMaterials=mats;r.receiveShadows=true;
        }
        var lod=tree.GetComponent<LODGroup>();if(lod){var levels=lod.GetLODs();for(int i=0;i<levels.Length;i++)levels[i].screenRelativeTransitionHeight=i==0?.22f:i==1?.085f:.012f;lod.SetLODs(levels);}
        var collider=tree.AddComponent<CapsuleCollider>();collider.center=new Vector3(0,2,0);collider.radius=.38f;collider.height=4;
        positions.Add(p);
    }
    void MakeMountains()
    {
        UpdateDistantMountains(new Vector2(size*.5f,40),200);
    }
    public void UpdateDistantMountains(Vector2 center,float innerExtent)
    {
        var work=UpdateDistantMountainsIncremental(center,innerExtent);while(work.MoveNext()){};
    }
    public void Clear()
    {
        var streamer=GetComponent<MoonlitWorldStreamer>();if(streamer)streamer.Clear();
        if(generated)Dispose(generated);generated=null;
        foreach(var item in owned)if(item)Dispose(item);owned.Clear();
        distantMesh=null;
    }
    public void ReleaseGeneratedObject(GameObject go)
    {
        if(!go)return;
        foreach(var f in go.GetComponentsInChildren<MeshFilter>(true))
            if(f.sharedMesh && owned.Remove(f.sharedMesh))Dispose(f.sharedMesh);
        go.SetActive(false);Dispose(go);
    }
    static void Dispose(Object item){if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);}
}
