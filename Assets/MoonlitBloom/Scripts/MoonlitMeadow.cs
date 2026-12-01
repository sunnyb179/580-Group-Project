using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>One deterministic botanical family in the valley and streamed world. Generation can be budgeted by its caller.</summary>
[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(-130)]
public sealed class MoonlitMeadow : MonoBehaviour
{
    public MoonlitValley valley;
    public MoonlitFlowerLibrary flowerLibrary;
    // Kept as source references for the grass material and old scene compatibility.
    public GameObject[] flowerPrefabs=Array.Empty<GameObject>();
    public Material foliageMaterial;
    public int seed=580;
    [Range(1000,50000)] public int plantCount=30000;
    public float cellSize=16,plantHeight=1,bankClearance=.65f;
    public bool crossedCards,castShadows=true;
    public Vector2 areaOrigin;
    public float areaSize;
    public float nearDistance=12,viewDistance=140,distantDensity=.78f;
    [Tooltip("The world streamer advances RebuildIncremental within its frame budget.")]
    public bool deferBuild;
    public int InstanceCount {get;private set;}
    public int FlowerCount=>InstanceCount;
    public int GrassCount=>0;
    public int FocusBandCount {get;private set;}
    public int HillsideCount {get;private set;}
    public int LastVisibleInstances {get;private set;}
    public int LastDrawCalls {get;private set;}
    public int LastNearInstances {get;private set;}
    public int LilyCount {get;private set;}
    public int CupCount {get;private set;}
    public int DaisyCount {get;private set;}
    public int BellCount {get;private set;}
    public int HeroCount {get;private set;}
    public int ForegroundCount {get;private set;}
    public int MidFieldCount {get;private set;}
    public float MeanPlantHeight=>InstanceCount>0?heightSum/InstanceCount:0;
    public float ForegroundMeanHeight=>ForegroundCount>0?foregroundHeightSum/ForegroundCount:0;
    public float MidFieldMeanHeight=>MidFieldCount>0?midFieldHeightSum/MidFieldCount:0;
    public bool IsBuilt {get;private set;}
    float heightSum,foregroundHeightSum,midFieldHeightSum;
    readonly List<Cell> cells=new List<Cell>();
    readonly Plane[] frustum=new Plane[6];
    readonly Matrix4x4[][] lodScratch={new Matrix4x4[511],new Matrix4x4[511],new Matrix4x4[511]};
    readonly int[] lodCounts=new int[3];
    bool pending=true;
    Matrix4x4 terrainMatrix;
    class Cell {
        public Bounds Bounds;
        public Matrix4x4[][] Matrices;
    }
    void OnEnable(){RenderPipelineManager.beginCameraRendering-=RenderCamera;RenderPipelineManager.beginCameraRendering+=RenderCamera;if(!deferBuild&&!IsBuilt&&valley)Rebuild();}
    void OnDisable(){RenderPipelineManager.beginCameraRendering-=RenderCamera;if(!deferBuild)Clear();}
    void OnDestroy(){Clear();}
    void OnValidate(){pending=true;}
    void Update(){if(!deferBuild&&valley&&(pending||(IsBuilt&&terrainMatrix!=valley.transform.localToWorldMatrix)))Rebuild();}
    public void Rebuild(){var work=RebuildIncremental();while(work.MoveNext()){};}
    public IEnumerator RebuildIncremental()
    {
        Clear();pending=false;
        if(!valley||!SystemInfo.supportsInstancing)yield break;
        if(!flowerLibrary)flowerLibrary=valley.GetComponent<MoonlitFlowerLibrary>();
        if(!flowerLibrary)yield break;
        flowerLibrary.EnsureBuilt();if(!flowerLibrary.botanicalMaterial)yield break;
        terrainMatrix=valley.transform.localToWorldMatrix;
        float size=areaSize>0?areaSize:valley.size,span=Mathf.Clamp(cellSize,12,24);
        int side=Mathf.CeilToInt(size/span),count=side*side;
        var positions=new List<Matrix4x4>[count,4];var bounds=new Bounds[count];var occupied=new bool[count];
        // World-anchored jittered lattice: density, species and spacing are identical on both sides of a chunk boundary.
        const float spacing=MoonlitLayout.FlowerSpacing;
        int minX=Mathf.FloorToInt(areaOrigin.x/spacing),minZ=Mathf.FloorToInt(areaOrigin.y/spacing);
        int maxX=Mathf.CeilToInt((areaOrigin.x+size)/spacing),maxZ=Mathf.CeilToInt((areaOrigin.y+size)/spacing);
        int iteration=0;
        for(int gz=minZ;gz<maxZ;gz++)for(int gx=minX;gx<maxX;gx++){
            if((++iteration&63)==0)yield return null;
            if(InstanceCount>=plantCount)continue;
            uint h=Hash(gx,gz,seed);float rx=Unit(h),rz=Unit(Mix(h+17));
            float x=(gx+.12f+rx*.76f)*spacing,z=(gz+.12f+rz*.76f)*spacing;
            if(x<areaOrigin.x||z<areaOrigin.y||x>=areaOrigin.x+size||z>=areaOrigin.y+size)continue;
            float bank=Mathf.Abs(x-valley.CreekX(z))-valley.HalfWidth(z);
            if(bank<bankClearance||MoonlitLayout.IsClear(valley,x,z,1.08f))continue;
            float density=MoonlitLayout.FlowerDensity(valley,x,z);
            bool hero=MoonlitLayout.IsFlowerHero(valley,x,z);
            if(!hero&&Unit(Mix(h+53))>density)continue;
            var style=MoonlitLayout.SampleFlowerStyle(valley,x,z,Unit(Mix(h+101)),Unit(Mix(h+211)),Unit(Mix(h+409)),hero);
            if(!hero&&Unit(Mix(h+59))>style.DensityMultiplier)continue;
            float y=valley.Height(x,z);
            float dx=valley.Height(x+.3f,z)-valley.Height(x-.3f,z),dz=valley.Height(x,z+.3f)-valley.Height(x,z-.3f);
            Vector3 normal=new Vector3(-dx,.6f,-dz).normalized;if(normal.y<.68f)continue;
            int kind=style.Species;
            float s=style.UniformScale*Mathf.Max(.5f,plantHeight);
            // Uniform scale preserves every authored head/leaf/stem proportion.
            Quaternion rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,normal),.25f)*Quaternion.Euler(0,style.Yaw,0);
            int c=Mathf.Min(side-1,(int)((x-areaOrigin.x)/span))+side*Mathf.Min(side-1,(int)((z-areaOrigin.y)/span));
            if(positions[c,kind]==null)positions[c,kind]=new List<Matrix4x4>(64);
            Vector3 root=new Vector3(x,y-.015f,z);
            positions[c,kind].Add(terrainMatrix*Matrix4x4.TRS(root,rotation,Vector3.one*s));
            Vector3 world=terrainMatrix.MultiplyPoint3x4(root);
            if(!occupied[c]){bounds[c]=new Bounds(world,Vector3.zero);occupied[c]=true;}else bounds[c].Encapsulate(world);
            InstanceCount++;if(bank<35)FocusBandCount++;else HillsideCount++;
            if(kind==0)LilyCount++;else if(kind==1)CupCount++;else if(kind==2)DaisyCount++;else BellCount++;
            if(style.Hero)HeroCount++;
            float height=(kind==0?1.5f:kind==1?1.1f:kind==2?.85f:1.8f)*s;heightSum+=height;
            if(style.Glade>.5f){if(style.Foreground>.6f){ForegroundCount++;foregroundHeightSum+=height;}else if(style.Foreground<.25f){MidFieldCount++;midFieldHeightSum+=height;}}
        }
        for(int c=0;c<count;c++){
            if(!occupied[c])continue;
            var cell=new Cell{Bounds=bounds[c],Matrices=new Matrix4x4[4][]};cell.Bounds.Expand(5);
            for(int k=0;k<4;k++)cell.Matrices[k]=positions[c,k]?.ToArray();
            cells.Add(cell);yield return null;
        }
        IsBuilt=true;
    }
    public void Clear(){cells.Clear();InstanceCount=LastVisibleInstances=LastDrawCalls=LastNearInstances=FocusBandCount=HillsideCount=0;
        LilyCount=CupCount=DaisyCount=BellCount=HeroCount=ForegroundCount=MidFieldCount=0;heightSum=foregroundHeightSum=midFieldHeightSum=0;IsBuilt=false;pending=false;}
    static uint Hash(int x,int z,int seed){unchecked{return Mix((uint)(x*73856093)^(uint)(z*19349663)^(uint)seed);}}
    static uint Mix(uint h){unchecked{h^=h>>16;h*=0x7feb352d;h^=h>>15;h*=0x846ca68b;return h^(h>>16);}}
    static float Unit(uint h)=>(h&0xffffff)/16777216f;
    void RenderCamera(ScriptableRenderContext context,Camera camera)
    {
        if(!isActiveAndEnabled||cells.Count==0||!flowerLibrary||!flowerLibrary.botanicalMaterial||!camera||!gameObject.scene.isLoaded)return;
        if(camera.cameraType!=CameraType.Game&&camera.cameraType!=CameraType.SceneView)return;
        if((camera.cullingMask&(1<<gameObject.layer))==0)return;
        GeometryUtility.CalculateFrustumPlanes(camera,frustum);Vector3 eye=camera.transform.position;int draws=0,instances=0,nearInstances=0;
        foreach(Cell cell in cells){
            if(!GeometryUtility.TestPlanesAABB(frustum,cell.Bounds))continue;
            float distance=Vector3.Distance(eye,cell.Bounds.ClosestPoint(eye));if(distance>viewDistance)continue;
            int lod=distance<nearDistance?0:distance<55?1:2;
            float farthest=Vector3.Distance(eye,cell.Bounds.center)+cell.Bounds.extents.magnitude;
            bool split=(distance<nearDistance&&farthest>=nearDistance)||(distance<55&&farthest>=55);
            float fraction=Mathf.Lerp(1,distantDensity,Mathf.SmoothStep(0,1,Mathf.InverseLerp(55,viewDistance-20,distance)));
            fraction*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(viewDistance-20,viewDistance,distance));
            var rp=new RenderParams(flowerLibrary.botanicalMaterial){camera=camera,worldBounds=cell.Bounds,layer=gameObject.layer,
                shadowCastingMode=castShadows&&distance<16?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=true,
                lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.Camera};
#if UNITY_EDITOR
            rp.overrideSceneCullingMask=true;rp.sceneCullingMask=UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(gameObject.scene);
#endif
            for(int k=0;k<4;k++){
                var matrices=cell.Matrices[k];if(matrices==null)continue;
                int visible=Mathf.FloorToInt(matrices.Length*fraction);instances+=visible;
                if(!split){
                    Mesh mesh=flowerLibrary.GetMesh(k,lod);if(!mesh)continue;
                    if(lod==0)nearInstances+=visible;
                    rp.shadowCastingMode=castShadows&&lod==0?ShadowCastingMode.On:ShadowCastingMode.Off;
                    for(int start=0;start<visible;start+=511){Graphics.RenderMeshInstanced(rp,mesh,0,matrices,Mathf.Min(511,visible-start),start);draws++;}
                    continue;
                }
                // Only cells crossing a LOD boundary need per-plant classification. This keeps
                // a 16m cell from submitting expensive close-up meshes thirty metres away.
                lodCounts[0]=lodCounts[1]=lodCounts[2]=0;
                for(int i=0;i<visible;i++){
                    Matrix4x4 matrix=matrices[i];float dx=matrix.m03-eye.x,dy=matrix.m13-eye.y,dz=matrix.m23-eye.z;
                    float d2=dx*dx+dy*dy+dz*dz;
                    int level=d2<nearDistance*nearDistance?0:d2<55*55?1:2;
                    if(level==0)nearInstances++;
                    lodScratch[level][lodCounts[level]++]=matrix;
                    if(lodCounts[level]==511){DrawBucket(rp,k,level,lodCounts[level]);lodCounts[level]=0;draws++;}
                }
                for(int level=0;level<3;level++)if(lodCounts[level]>0){DrawBucket(rp,k,level,lodCounts[level]);draws++;}
            }
        }
        if(camera.cameraType==CameraType.Game){LastVisibleInstances=instances;LastDrawCalls=draws;LastNearInstances=nearInstances;}
    }
    void DrawBucket(RenderParams rp,int species,int lod,int count)
    {
        rp.shadowCastingMode=castShadows&&lod==0?ShadowCastingMode.On:ShadowCastingMode.Off;
        Graphics.RenderMeshInstanced(rp,flowerLibrary.GetMesh(species,lod),0,lodScratch[lod],count);
    }
}
