using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Sparse wind handwriting, world-anchored close wisps, and bounded 3D moon shafts.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MoonlitAirDetails : MonoBehaviour
{
    public MoonlitValley valley;
    public MoonlitAtmosphere atmosphere;
    public Material windMaterial, mistMaterial, beamMaterial;
    public Vector2 gladeCenter = new Vector2(185, 181);
    public Vector2 gladeRadii = new Vector2(25, 29);
    [Range(0, 31)] public int airLayer;
    [Range(0, 18)] public int windRibbonCount = 15;
    [Range(.008f, .12f)] public float windHalfWidth = .076f;
    [Range(0, .8f)] public float windOpacity = .60f;
    [Range(8, 40)] public float windCycleSeconds = 15.5f;
    [Range(.15f, .45f)] public float windActiveFraction = .30f;
    [Range(.5f, 2f)] public float windSpeed = 1f;
    [Tooltip("Legacy scene enable control: zero disables the nearby mist; positive values use the bounded world cache.")]
    [Range(0, 24)] public int mistParticleCount = 15;
    public bool nearMistEnabled = true;
    public Camera mistViewer;
    [Range(0, .60f)] public float mistOpacity = .30f;
    [Range(.1f, 1.5f)] public float mistNearStart = .45f;
    [Range(.5f, 3f)] public float mistNearEnd = 1.6f;
    [Range(5f, 12f)] public float mistHeight = 10f;
    [Range(3f, 11.9f)] public float mistTopFadeStart = 8.7f;
    public Vector3 mistLayerDensity = new Vector3(1.15f,.85f,.62f);
    [Range(0, .35f)] public float mistContinuity = .12f;
    [Range(0, 3)] public int moonbeamCount = 3;
    [Range(.001f, .03f)] public float beamDensity = .028f;
    [Range(0, .18f)] public float beamOpacityLimit = .14f;
    public Color windColor = new Color(.81f, .79f, .90f);
    public Color mistColor = new Color(.52f, .40f, .58f);
    public Color beamColor = new Color(.70f, .84f, 1f);
    public int seed = 58321;
    [SerializeField, HideInInspector] bool nearMistVisible = true;
    [SerializeField, HideInInspector] bool windStrokesVisible = true;
    [SerializeField, HideInInspector] bool moonshaftsVisible = true;
    readonly List<MeshRenderer> windRenderers = new List<MeshRenderer>(3);
    readonly List<MeshRenderer> moonshaftRenderers = new List<MeshRenderer>(3);

    // Visibility is independent of authoring parameters and never releases or rebuilds resources.
    public bool NearMistVisible {
        get => nearMistVisible;
        set {
            if (nearMistVisible == value) return;
            nearMistVisible = value;
            if (!value) NearMistDrawCallsLastCamera = NearMistLastDrawInstances = NearMistHeightSamplesLastUpdate = 0;
        }
    }
    public bool WindStrokesVisible {
        get => windStrokesVisible;
        set { if (windStrokesVisible == value) return; windStrokesVisible = value; SetVisible(windRenderers, value); }
    }
    public bool MoonshaftsVisible {
        get => moonshaftsVisible;
        set { if (moonshaftsVisible == value) return; moonshaftsVisible = value; SetVisible(moonshaftRenderers, value); }
    }
    public int WindStrokeRendererCount => windRenderers.Count;
    public int VisibleWindStrokeRendererCount => VisibleCount(windRenderers);
    public int MoonshaftRendererCount => moonshaftRenderers.Count;
    public int VisibleMoonshaftRendererCount => VisibleCount(moonshaftRenderers);
    public int DrawMeshCount { get; private set; }
    public int TriangleCount { get; private set; }
    public int NearMistInstanceCount { get; private set; }
    public int NearMistAnchorCount { get; private set; }
    public int NearMistHeightSamplesLastUpdate { get; private set; }
    public int NearMistDrawCallsLastCamera { get; private set; }
    public int NearMistLastDrawInstances { get; private set; }
    public Material NearMistRuntimeMaterial => nearMistMaterial;
    public float NearMistFarDistance => MistFarDistance;
    public float NearMistMaximumHeight => Mathf.Clamp(mistHeight,5,12);
    public float NearMistTopFadeStart => Mathf.Clamp(mistTopFadeStart,0,NearMistMaximumHeight-.1f);
    public Bounds NearMistWorldBounds { get; private set; }
    public Vector2 NearMistCenter => mistCenterX==int.MinValue?Vector2.zero:new Vector2((mistCenterX+.5f)*MistCellSize,(mistCenterZ+.5f)*MistCellSize);
    const float MistCellSize = 4f, MistFarDistance = 14f;
    const int MistRadius = 5, MistSide = MistRadius*2+1, MistCapacity = MistSide*MistSide, MistLayers = 3;
    const int MistCellsPerUpdate = 3;
    struct MistSlot {
        public bool valid;public int x,z;
        public Matrix4x4 matrix,middleMatrix,upperMatrix;
        public Vector4 lowData,middleData,upperData;
    }
    readonly MistSlot[] mistSlots = new MistSlot[MistCapacity];
    readonly Matrix4x4[] mistDrawMatrices = new Matrix4x4[MistCapacity*MistLayers];
    readonly Vector4[] mistDrawData = new Vector4[MistCapacity*MistLayers];
    MaterialPropertyBlock mistProperties;
    Vector2Int[] mistOrder;
    Material nearMistMaterial;
    Mesh nearMistMesh;
    Matrix4x4 mistTerrainMatrix;
    int mistCenterX=int.MinValue,mistCenterZ=int.MinValue,mistCursor;
    float nextViewerLookup,appliedMistOpacity;
    Color appliedMistColor;
    Vector4 appliedMistRanges;
    Vector3 appliedLayerDensity;
    float appliedMistHeight,appliedMistContinuity;
    static readonly int MistLayerDataId=Shader.PropertyToID("_MistLayerData");
    readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
    GameObject generated;
    bool pending;

    void OnEnable() { RenderPipelineManager.beginCameraRendering-=RenderNearMist;RenderPipelineManager.beginCameraRendering+=RenderNearMist;Rebuild(); }
    void OnDisable() { RenderPipelineManager.beginCameraRendering-=RenderNearMist;Clear(); }
    void OnValidate() => pending = true;
    void Update() { if (pending) { pending = false; Rebuild(); } UpdateNearMist(); }

    public void Rebuild()
    {
        Clear(); pending = false;
        if (valley == null || !isActiveAndEnabled) return;
        generated = new GameObject("Moonlit air details (generated)") { hideFlags = HideFlags.DontSave };
        generated.transform.SetParent(valley.transform, false);
        Material wind = MakeMaterial(windMaterial, "Moonlit Bloom/Wind Handwriting");
        Material mist = MakeMaterial(mistMaterial, "Moonlit Bloom/Close Wisps");
        Material beam = MakeMaterial(beamMaterial, "Moonlit Bloom/Local Moonshaft");
        var random = new System.Random(seed);
        if (wind != null)
        {
            wind.SetColor("_Tint", windColor); wind.SetFloat("_Opacity", windOpacity);
            wind.SetFloat("_HalfWidth", windHalfWidth);
            wind.SetFloat("_CycleSeconds", windCycleSeconds);
            wind.SetFloat("_ActiveFraction", windActiveFraction);
            wind.SetFloat("_Speed", windSpeed);
            BuildWind(wind, random);
        }
        if (mist != null)
        {
            mist.SetColor("_Tint", mistColor); mist.SetFloat("_Opacity", mistOpacity);
            BuildMist(mist);
        }
        if (beam != null)
        {
            Vector3 moon = atmosphere != null ? atmosphere.moonDirection : new Vector3(.38f, .5f, .78f);
            moon = moon.sqrMagnitude > .001f ? moon.normalized : Vector3.up;
            beam.SetVector("_MoonDirection", moon);
            beam.SetColor("_Tint", beamColor); beam.SetFloat("_Density", beamDensity);
            beam.SetFloat("_OpacityLimit", beamOpacityLimit);
            BuildBeams(beam, moon);
        }
    }

    Material MakeMaterial(Material source, string shaderName)
    {
        Shader shader = source != null ? source.shader : Shader.Find(shaderName);
        if (shader == null) return null;
        var mat = source != null ? new Material(source) : new Material(shader);
        mat.name = shaderName + " (runtime)"; mat.hideFlags = HideFlags.DontSave;
        owned.Add(mat); return mat;
    }

    Vector3 At(Vector2 point, float above) => new Vector3(point.x, valley.Height(point.x, point.y) + above, point.y);

    void BuildWind(Material material, System.Random random)
    {
        // Staggered paths keep the five strokes in each region from tracing in unison.
        // The three regions can be culled independently.
        Vector2[] anchors = {
            new Vector2(valley.CreekX(42) + 6, 42), new Vector2(151, 111), gladeCenter + new Vector2(-12, -4),
            new Vector2(valley.CreekX(65) - 8, 65), new Vector2(166, 142), gladeCenter + new Vector2(8, 6),
            new Vector2(valley.CreekX(55) + 10, 55), new Vector2(158, 122), gladeCenter + new Vector2(-3, 14),
            new Vector2(valley.CreekX(78) - 7, 78), new Vector2(171, 156), gladeCenter + new Vector2(12, -10),
            new Vector2(valley.CreekX(92) + 9, 92), new Vector2(146, 103), gladeCenter + new Vector2(-18, 10),
            new Vector2(valley.CreekX(34) - 8, 34), new Vector2(164, 132), gladeCenter + new Vector2(1, -17)
        };
        int count = Mathf.Clamp(windRibbonCount, 0, anchors.Length);
        const int segments = 64;
        Vector3 direction = new Vector3(.94f, 0, .34f), across = new Vector3(-.34f, 0, .94f);
        for (int zone = 0; zone < 3; zone++)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>();
            var uv = new List<Vector2>(); var motion = new List<Vector4>(); var origins = new List<Vector3>(); var tr = new List<int>();
            int zoneCount = Mathf.Max(1, (count + 2 - zone) / 3);
            for (int index = zone; index < count; index += 3)
            {
                bool rising = index % 2 == 0;
                Vector3 start = At(anchors[index], rising ? 1.6f : 4.6f);
                float length = Range(random, 8.5f, 12.5f);
                Vector3 end = start + direction * length + Vector3.up * (rising ? 3.0f : -2.9f);
                Vector3 p1 = start + direction * length * .28f + across * Range(random, .6f, 1.35f) + Vector3.up * (rising ? -.25f : -.3f);
                Vector3 p2 = start + direction * length * .70f - across * Range(random, .6f, 1.2f) + Vector3.up * (rising ? 3.4f : -3.2f);
                float phase = (float)(index / 3) / zoneCount + zone * .137f + .035f;
                // One seed/width/speed for the whole ribbon, including both sides. Per-vertex
                // random motion would tear the two edges apart as a stroke travels.
                Vector4 variation = new Vector4(phase, index * 3.71f, Range(random, .80f, 1.18f), Range(random, .92f, 1.08f));
                int first = v.Count;
                for (int step = 0; step <= segments; step++)
                {
                    float t = (float)step / segments;
                    Vector3 p = Bezier(start, p1, p2, end, t);
                    Vector3 tangent = (Bezier(start, p1, p2, end, Mathf.Min(1, t + .005f)) -
                        Bezier(start, p1, p2, end, Mathf.Max(0, t - .005f))).normalized;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        v.Add(p); n.Add(tangent); uv.Add(new Vector2(t, side));
                        motion.Add(variation); origins.Add(start);
                    }
                    if (step == 0) continue;
                    int a = first + (step - 1) * 2;
                    tr.Add(a); tr.Add(a + 2); tr.Add(a + 1); tr.Add(a + 1); tr.Add(a + 2); tr.Add(a + 3);
                }
            }
            if (v.Count == 0) continue;
            var mesh = NewMesh("Wind brush region " + zone, v, uv, tr);
            mesh.SetNormals(n); mesh.SetUVs(1, motion); mesh.SetUVs(2, origins); ExpandBounds(mesh, 26f);
            var renderer = RendererObject(mesh.name, mesh, material).GetComponent<MeshRenderer>();
            windRenderers.Add(renderer); renderer.enabled = windStrokesVisible;
        }
    }

    void BuildMist(Material material)
    {
        // One outward-wound volume hull; the shader integrates its inscribed soft ellipsoid.
        // Separate hash randomness leaves every BuildWind Random result unchanged.
        nearMistMaterial=material;material.enableInstancing=true;
        material.SetFloat("_FarStart",9f);material.SetFloat("_FarEnd",MistFarDistance);
        material.SetFloat("_Seed",seed);
        if(mistProperties==null)mistProperties=new MaterialPropertyBlock();
        ApplyMistLayerSettings(true);appliedMistHeight=NearMistMaximumHeight;
        appliedMistOpacity=mistOpacity;appliedMistColor=mistColor;
        var vertices=new List<Vector3>(24);var uv=new List<Vector2>(24);var triangles=new List<int>(36);
        Vector3[] faces={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
        foreach(Vector3 normal in faces){
            Vector3 u=Mathf.Abs(normal.y)>.5f?Vector3.right:Vector3.up,w=Vector3.Cross(normal,u);
            Vector3[] corners={normal-u-w,normal+u-w,normal+u+w,normal-u+w};int first=vertices.Count;
            foreach(Vector3 c in corners){vertices.Add(new Vector3(c.x,c.y*.5f+.5f,c.z));uv.Add(Vector2.zero);}
            triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
            triangles.Add(first);triangles.Add(first+2);triangles.Add(first+3);
        }
        nearMistMesh=NewMesh("World anchored soft mist volume",vertices,uv,triangles);DrawMeshCount++;
        if(mistOrder==null){
            var order=new List<Vector2Int>(MistCapacity);
            for(int z=-MistRadius;z<=MistRadius;z++)for(int x=-MistRadius;x<=MistRadius;x++)order.Add(new Vector2Int(x,z));
            order.Sort((a,b)=>{int d=a.sqrMagnitude.CompareTo(b.sqrMagnitude);return d!=0?d:a.y!=b.y?a.y.CompareTo(b.y):a.x.CompareTo(b.x);});
            mistOrder=order.ToArray();
        }
        mistTerrainMatrix=valley.transform.localToWorldMatrix;
        UpdateMistWaterPlane();
    }

    void UpdateMistWaterPlane()
    {
        // WaterHeight is a linear grade. A world plane also handles a transformed valley.
        float level=valley.WaterHeight(0),slope=valley.WaterHeight(1)-level;
        Vector3 normal=valley.transform.worldToLocalMatrix.transpose.MultiplyVector(new Vector3(0,1,-slope)).normalized;
        Vector3 point=valley.transform.TransformPoint(new Vector3(0,level+.015f,0));
        nearMistMaterial.SetVector("_WaterPlane",new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(normal,point)));
        nearMistMaterial.SetVector("_CreekShape",new Vector4(valley.size*.5f,valley.creekWidth*.5f,level,slope));
        nearMistMaterial.SetMatrix("_MistWorldToValley",valley.transform.worldToLocalMatrix);
    }

    void UpdateNearMist()
    {
        NearMistHeightSamplesLastUpdate=0;
        if(!valley||!nearMistMaterial||!nearMistMesh)return;
        if(appliedMistOpacity!=mistOpacity){nearMistMaterial.SetFloat("_Opacity",mistOpacity);appliedMistOpacity=mistOpacity;}
        if(appliedMistColor!=mistColor){nearMistMaterial.SetColor("_Tint",mistColor);appliedMistColor=mistColor;}
        ApplyMistLayerSettings(false);
        if(appliedMistHeight!=NearMistMaximumHeight){
            Array.Clear(mistSlots,0,mistSlots.Length);mistCenterX=int.MinValue;appliedMistHeight=NearMistMaximumHeight;
        }
        if(!nearMistVisible||!nearMistEnabled||mistParticleCount<=0)return;
        if(!mistViewer&&Time.realtimeSinceStartup>=nextViewerLookup){
            var presentation=valley.GetComponent<MoonlitPresentation>();
            mistViewer=presentation&&presentation.viewCamera?presentation.viewCamera:Camera.main;
            nextViewerLookup=Time.realtimeSinceStartup+1f;
        }
        if(mistViewer)UpdateNearMistAt(mistViewer.transform.position,MistCellsPerUpdate,true);
    }

    void ApplyMistLayerSettings(bool force)
    {
        Vector4 ranges=new Vector4(mistNearStart,Mathf.Max(mistNearStart+.1f,mistNearEnd),NearMistTopFadeStart,NearMistMaximumHeight);
        if(force||ranges!=appliedMistRanges){
            nearMistMaterial.SetFloat("_NearStart",ranges.x);nearMistMaterial.SetFloat("_NearEnd",ranges.y);
            nearMistMaterial.SetFloat("_TopFadeStart",ranges.z);nearMistMaterial.SetFloat("_HeightLimit",ranges.w);appliedMistRanges=ranges;
        }
        if(force||appliedLayerDensity!=mistLayerDensity){
            nearMistMaterial.SetVector("_LayerDensity",new Vector4(Mathf.Max(0,mistLayerDensity.x),Mathf.Max(0,mistLayerDensity.y),Mathf.Max(0,mistLayerDensity.z),0));
            appliedLayerDensity=mistLayerDensity;
        }
        if(force||appliedMistContinuity!=mistContinuity){nearMistMaterial.SetFloat("_Continuity",mistContinuity);appliedMistContinuity=mistContinuity;}
    }

    /// <summary>Prewarm a teleport/capture location explicitly; does not change viewer, opacity or time.</summary>
    public void PrepareNearMist(Camera observer)
    {
        if(!observer||!nearMistMesh||!valley)return;
        NearMistHeightSamplesLastUpdate=0;UpdateNearMistAt(observer.transform.position,MistCapacity,false);
    }

    void UpdateNearMistAt(Vector3 worldPosition,int budget,bool warmArrival)
    {
        Matrix4x4 terrain=valley.transform.localToWorldMatrix;
        if(terrain!=mistTerrainMatrix){Array.Clear(mistSlots,0,mistSlots.Length);mistTerrainMatrix=terrain;mistCenterX=int.MinValue;UpdateMistWaterPlane();}
        Vector3 local=valley.transform.InverseTransformPoint(worldPosition);
        int cx=Mathf.FloorToInt(local.x/MistCellSize),cz=Mathf.FloorToInt(local.z/MistCellSize);
        if(cx!=mistCenterX||cz!=mistCenterZ){
            bool arrival=mistCenterX==int.MinValue||Mathf.Abs(cx-mistCenterX)>2||Mathf.Abs(cz-mistCenterZ)>2;
            mistCenterX=cx;mistCenterZ=cz;mistCursor=0;
            // Fill the nearest 3x3 first after a teleport. Ordinary walking remains 3 cells/update.
            if(arrival&&warmArrival)budget=Mathf.Max(budget,9);
        }
        int made=0;
        while(mistCursor<MistCapacity&&made<budget){
            Vector2Int offset=mistOrder[mistCursor++];int gx=cx+offset.x,gz=cz+offset.y;
            int index=PositiveMod(gx,MistSide)+PositiveMod(gz,MistSide)*MistSide;
            if(mistSlots[index].valid&&mistSlots[index].x==gx&&mistSlots[index].z==gz)continue;
            mistSlots[index]=MakeMistSlot(gx,gz);made++;
        }
        int valid=0;bool hasBounds=false;Bounds allBounds=default;
        for(int i=0;i<MistCapacity;i++){
            MistSlot slot=mistSlots[i];if(!slot.valid)continue;
            if(Mathf.Abs(slot.x-cx)<=MistRadius&&Mathf.Abs(slot.z-cz)<=MistRadius)valid++;
            IncludeMistBounds(ref allBounds,ref hasBounds,slot.matrix);
            IncludeMistBounds(ref allBounds,ref hasBounds,slot.middleMatrix);
            IncludeMistBounds(ref allBounds,ref hasBounds,slot.upperMatrix);
        }
        NearMistAnchorCount=valid;NearMistInstanceCount=valid*MistLayers;NearMistWorldBounds=allBounds;
    }

    MistSlot MakeMistSlot(int gx,int gz)
    {
        uint h;unchecked{h=MixMist((uint)(gx*73856093)^(uint)(gz*19349663)^(uint)seed^0x42fe73b1u);}
        float x=(gx+.5f+(MistUnit(h)-.5f)*.46f)*MistCellSize;
        float z=(gz+.5f+(MistUnit(MixMist(h+17))-.5f)*.46f)*MistCellSize;
        float y=MistGround(x,z)+.025f;
        float dx=(MistGround(x+1.5f,z)-MistGround(x-1.5f,z))/3f;
        float dz=(MistGround(x,z+1.5f)-MistGround(x,z-1.5f))/3f;
        // All three independent volumes reuse these same five ground samples.
        float scale=NearMistMaximumHeight/10f;
        var slot=new MistSlot{valid=true,x=gx,z=gz};
        slot.matrix=LayerMatrix(x,y,z,dx,dz,h,0,scale,out slot.lowData);
        slot.middleMatrix=LayerMatrix(x,y,z,dx,dz,MixMist(h+137),1,scale,out slot.middleData);
        slot.upperMatrix=LayerMatrix(x,y,z,dx,dz,MixMist(h+293),2,scale,out slot.upperData);
        return slot;
    }
    Matrix4x4 LayerMatrix(float x,float y,float z,float dx,float dz,uint h,int layer,float heightScale,out Vector4 data)
    {
        float rx,rz,baseHeight,height;
        if(layer==0){
            rx=Mathf.Lerp(2.75f,3.45f,MistUnit(h));rz=Mathf.Lerp(2.6f,3.3f,MistUnit(MixMist(h+11)));
            baseHeight=0;height=Mathf.Lerp(2.55f,3.05f,MistUnit(MixMist(h+29)));
        }else if(layer==1){
            rx=Mathf.Lerp(3.8f,4.8f,MistUnit(h));rz=Mathf.Lerp(2.7f,3.6f,MistUnit(MixMist(h+11)));
            baseHeight=Mathf.Lerp(1.05f,1.35f,MistUnit(MixMist(h+19)));height=Mathf.Lerp(4.9f,5.2f,MistUnit(MixMist(h+29)));
        }else{
            rx=Mathf.Lerp(4.1f,5f,MistUnit(h));rz=Mathf.Lerp(3.3f,4.1f,MistUnit(MixMist(h+11)));
            baseHeight=Mathf.Lerp(4.4f,4.8f,MistUnit(MixMist(h+19)));height=Mathf.Lerp(5.85f,6.15f,MistUnit(MixMist(h+29)));
        }
        baseHeight*=heightScale;height*=heightScale;
        float ox=layer==0?0:(MistUnit(MixMist(h+41))-.5f)*1.1f;
        float oz=layer==0?0:(MistUnit(MixMist(h+61))-.5f)*1.1f;
        float yaw=layer==0?MistUnit(MixMist(h+79))*360:-20+(MistUnit(MixMist(h+79))-.5f)*70;
        var matrix=Matrix4x4.TRS(new Vector3(x+ox,y+dx*ox+dz*oz+baseHeight,z+oz),Quaternion.Euler(0,yaw,0),new Vector3(rx,height,rz));
        matrix.m10=dx*matrix.m00+dz*matrix.m20;matrix.m12=dx*matrix.m02+dz*matrix.m22;
        data=new Vector4(baseHeight+.025f,height,layer,MistUnit(MixMist(h+97))*6.2831853f);
        return mistTerrainMatrix*matrix;
    }
    float MistGround(float x,float z)
    {
        NearMistHeightSamplesLastUpdate++;float ground=valley.Height(x,z);
        return Mathf.Abs(x-valley.CreekX(z))<valley.HalfWidth(z)+.15f?Mathf.Max(ground,valley.WaterHeight(z)):ground;
    }
    static int PositiveMod(int x,int divisor){int r=x%divisor;return r<0?r+divisor:r;}
    static uint MixMist(uint h){unchecked{h^=h>>16;h*=0x7feb352d;h^=h>>15;h*=0x846ca68b;return h^(h>>16);}}
    static float MistUnit(uint h)=>(h&0xffffff)/16777216f;

    static Bounds MistBounds(Matrix4x4 matrix)
    {
        Vector3 a=matrix.GetColumn(0),b=matrix.GetColumn(1),c=matrix.GetColumn(2);
        Vector3 extent=new Vector3(Mathf.Abs(a.x)+Mathf.Abs(c.x)+Mathf.Abs(b.x)*.5f,
            Mathf.Abs(a.y)+Mathf.Abs(c.y)+Mathf.Abs(b.y)*.5f,Mathf.Abs(a.z)+Mathf.Abs(c.z)+Mathf.Abs(b.z)*.5f);
        return new Bounds(matrix.MultiplyPoint3x4(new Vector3(0,.5f,0)),extent*2);
    }
    static void IncludeMistBounds(ref Bounds combined,ref bool hasBounds,Matrix4x4 matrix)
    {
        Bounds b=MistBounds(matrix);
        if(!hasBounds){combined=b;hasBounds=true;}else{combined.Encapsulate(b.min);combined.Encapsulate(b.max);}
    }
    void AddMistDraw(Matrix4x4 matrix,Vector4 data,Vector3 eye,ref int count,ref Bounds bounds,ref bool hasBounds)
    {
        Bounds b=MistBounds(matrix);
        if(b.SqrDistance(eye)>MistFarDistance*MistFarDistance)return;
        mistDrawMatrices[count]=matrix;mistDrawData[count]=data;count++;
        if(!hasBounds){bounds=b;hasBounds=true;}else{bounds.Encapsulate(b.min);bounds.Encapsulate(b.max);}
    }

    void RenderNearMist(ScriptableRenderContext context,Camera camera)
    {
        if(!camera)return;
        if(camera.cameraType!=CameraType.Game&&camera.cameraType!=CameraType.SceneView)return;
        if((camera.cullingMask&(1<<Mathf.Clamp(airLayer,0,31)))==0||!gameObject.scene.isLoaded)return;
        NearMistDrawCallsLastCamera=NearMistLastDrawInstances=0;
        if(!isActiveAndEnabled||!nearMistVisible||!nearMistEnabled||mistParticleCount<=0||!nearMistMaterial||!nearMistMesh||!SystemInfo.supportsInstancing)return;
        int count=0;Bounds bounds=default;bool hasBounds=false;Vector3 eye=camera.transform.position;
        for(int i=0;i<MistCapacity;i++){
            MistSlot slot=mistSlots[i];if(!slot.valid)continue;
            AddMistDraw(slot.matrix,slot.lowData,eye,ref count,ref bounds,ref hasBounds);
            AddMistDraw(slot.middleMatrix,slot.middleData,eye,ref count,ref bounds,ref hasBounds);
            AddMistDraw(slot.upperMatrix,slot.upperData,eye,ref count,ref bounds,ref hasBounds);
        }
        if(count==0)return;
        mistProperties.SetVectorArray(MistLayerDataId,mistDrawData);
        var parameters=new RenderParams(nearMistMaterial){camera=camera,layer=Mathf.Clamp(airLayer,0,31),worldBounds=bounds,
            matProps=mistProperties,
            shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,lightProbeUsage=LightProbeUsage.Off,
            reflectionProbeUsage=ReflectionProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
#if UNITY_EDITOR
        parameters.overrideSceneCullingMask=true;parameters.sceneCullingMask=UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(gameObject.scene);
#endif
        Graphics.RenderMeshInstanced(parameters,nearMistMesh,0,mistDrawMatrices,count);NearMistDrawCallsLastCamera=1;NearMistLastDrawInstances=count;
    }

    void BuildBeams(Material material, Vector3 moon)
    {
        Vector2[] feet = { new Vector2(162, 139), gladeCenter + new Vector2(-5, -5), gladeCenter + new Vector2(12, 3) };
        int count = Mathf.Clamp(moonbeamCount, 0, 3);
        for (int i = 0; i < count; i++)
        {
            // With the authored moon elevation (~24 degrees), 34m gives 14m of vertical
            // reach. A shorter volume ended inside the canopy and read as no shaft at all.
            float length = i == 0 ? 28 : i == 1 ? 32 : 36;
            float radius = i == 0 ? 1.65f : i == 1 ? 1.85f : 2.25f;
            Vector3 bottom = At(feet[i], .6f);
            var mesh = CubeMesh();
            GameObject go = RendererObject("Soft moonshaft " + i, mesh, material);
            var renderer = go.GetComponent<MeshRenderer>();
            moonshaftRenderers.Add(renderer); renderer.enabled = moonshaftsVisible;
            go.transform.localPosition = bottom + valley.transform.InverseTransformDirection(moon).normalized * length * .5f;
            // Match world moon direction even if the whole valley has a rotation.
            go.transform.rotation = Quaternion.LookRotation(-moon, Mathf.Abs(moon.y) > .98f ? Vector3.forward : Vector3.up);
            go.transform.localScale = new Vector3(radius * 2, radius * 2, length);
        }
    }

    Mesh CubeMesh()
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 normal in normals)
        {
            Vector3 u = Mathf.Abs(normal.y) > .5f ? Vector3.right : Vector3.up;
            Vector3 w = Vector3.Cross(normal, u);
            int first = v.Count;
            v.Add((normal - u - w) * .5f); v.Add((normal + u - w) * .5f);
            v.Add((normal + u + w) * .5f); v.Add((normal - u + w) * .5f);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
            tr.Add(first); tr.Add(first + 1); tr.Add(first + 2); tr.Add(first); tr.Add(first + 2); tr.Add(first + 3);
        }
        return NewMesh("Moonshaft volume bounds", v, uv, tr);
    }

    Mesh NewMesh(string name, List<Vector3> v, List<Vector2> uv, List<int> tr)
    {
        var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tr, 0); mesh.RecalculateBounds();
        TriangleCount += tr.Count / 3; owned.Add(mesh); return mesh;
    }
    static void ExpandBounds(Mesh mesh, float amount) { Bounds b = mesh.bounds; b.Expand(amount); mesh.bounds = b; }
    GameObject RendererObject(string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name) { layer = Mathf.Clamp(airLayer, 0, 31) };
        go.transform.SetParent(generated.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        DrawMeshCount++; return go;
    }
    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    { float u = 1 - t; return a * (u*u*u) + b * (3*u*u*t) + c * (3*u*t*t) + d * (t*t*t); }
    static float Range(System.Random r, float min, float max) => Mathf.Lerp(min, max, (float)r.NextDouble());
    static void SetVisible(List<MeshRenderer> renderers, bool visible)
    {
        for (int i = 0; i < renderers.Count; i++) if (renderers[i]) renderers[i].enabled = visible;
    }
    static int VisibleCount(List<MeshRenderer> renderers)
    {
        int count = 0;
        for (int i = 0; i < renderers.Count; i++)
            if (renderers[i] && renderers[i].enabled && renderers[i].gameObject.activeInHierarchy) count++;
        return count;
    }
    public void Clear()
    {
        windRenderers.Clear(); moonshaftRenderers.Clear();
        nearMistMaterial=null;nearMistMesh=null;
        Array.Clear(mistSlots,0,mistSlots.Length);mistCenterX=mistCenterZ=int.MinValue;mistCursor=0;
        NearMistInstanceCount=NearMistAnchorCount=NearMistHeightSamplesLastUpdate=NearMistDrawCallsLastCamera=NearMistLastDrawInstances=0;
        NearMistWorldBounds=default;mistProperties?.Clear();nextViewerLookup=0;
        if (generated != null) { generated.SetActive(false); Dispose(generated); }
        generated = null;
        foreach (var value in owned) if (value != null) Dispose(value);
        owned.Clear(); DrawMeshCount = TriangleCount = 0;
    }
    static void Dispose(UnityEngine.Object value) { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
}
