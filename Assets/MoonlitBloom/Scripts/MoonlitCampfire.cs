using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways,DisallowMultipleComponent]
public sealed class MoonlitCampfire : MonoBehaviour
{
    public MoonlitValley valley;
    public Vector2 campXZ=new Vector2(97,69);
    public Material stoneMaterial,woodMaterial,flameMaterial,smokeMaterial;
    [Range(0,3)]public float lightIntensity=.85f;
    private GameObject generated;
    private Light fireLight;
    private readonly List<Object> owned=new List<Object>();
    private readonly Dictionary<Material,MoonlitLandmarks.Geometry> batches=new Dictionary<Material,MoonlitLandmarks.Geometry>();
    private void OnEnable(){if(valley)Rebuild();}
    private void OnDisable()=>Clear();
    private void Update(){if(fireLight)fireLight.intensity=lightIntensity*(.92f+.055f*Mathf.Sin(Time.time*7.1f)+.025f*Mathf.Sin(Time.time*13.3f));}
    [ContextMenu("Rebuild woodland camp")]
    public void Rebuild()
    {
        Clear();if(!valley)return;
        generated=new GameObject("Riverbank campfire and toasted marshmallows"){hideFlags=HideFlags.DontSave};generated.transform.SetParent(valley.transform,false);
        Vector3 center=new Vector3(campXZ.x,valley.Height(campXZ.x,campXZ.y)+.025f,campXZ.y);
        Material stone=stoneMaterial?stoneMaterial:Lit("Camp pebbles",new Color(.34f,.36f,.33f));
        Material wood=woodMaterial?woodMaterial:Lit("Camp wood",new Color(.25f,.17f,.10f));
        Material charred=Lit("Charred logs",new Color(.075f,.055f,.042f));
        Material endgrain=Lit("Warm split timber",new Color(.35f,.24f,.13f));
        Material sweet=Lit("Toasted marshmallow",new Color(.91f,.79f,.57f));
        Material toast=Lit("Marshmallow golden spots",new Color(.54f,.30f,.12f));
        Material ember=Lit("Glowing coal bed",new Color(.055f,.025f,.012f));ember.EnableKeyword("_EMISSION");ember.SetColor("_EmissionColor",new Color(.85f,.10f,.008f));
        Get(charred).Rock(center,new Vector3(.65f,.035f,.65f),711);
        for(int s=0;s<17;s++)
        {
            float a=s*Mathf.PI*2/17,rad=.88f+.035f*Mathf.Sin(s*2.3f);
            Vector3 p=center+new Vector3(Mathf.Cos(a)*rad,.10f,Mathf.Sin(a)*rad);
            Get(stone).Rock(p,new Vector3(.20f+.03f*Mathf.Sin(s),.14f,.18f),700+s);
        }
        for(int s=0;s<7;s++)
        {
            float a=s*Mathf.PI*2/7;Vector3 d=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            Vector3 from=center-d*.46f+Vector3.up*(.10f+s*.015f),to=center+d*.40f+Vector3.up*(.21f+s*.008f);
            Get(charred).Tube(from,to,.085f,.068f,10);
            Get(endgrain).Tube(from-d*.009f,from+d*.003f,.073f,.073f,10);
            Get(ember).Rock(center+d*.29f+Vector3.up*.055f,new Vector3(.09f,.035f,.07f),750+s);
        }
        for(int s=0;s<3;s++)
        {
            float a=(-.75f+s*.80f)*Mathf.PI;Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            Vector3 root=center+radial*1.14f+Vector3.up*.025f,tip=center+radial*.30f+Vector3.up*(.76f+s*.07f),mid=Vector3.Lerp(root,tip,.54f)+radial*.06f;
            Get(wood).Tube(root,mid,.014f,.011f,6);Get(wood).Tube(mid,tip,.011f,.008f,6);
            Vector3 axis=(tip-mid).normalized;
            for(int piece=0;piece<(s==1?2:1);piece++)
            {
                Vector3 p=tip-axis*(.055f+piece*.15f);
                // A rounded-end cylinder, with warm small toasted patches rather than a glowing sweet.
                Get(sweet).Tube(p-axis*.055f,p+axis*.055f,.055f,.055f,12);
                Get(sweet).Tube(p-axis*.068f,p-axis*.055f,.041f,.055f,12);
                Get(sweet).Tube(p+axis*.055f,p+axis*.068f,.055f,.041f,12);
                Get(toast).Rock(p+Vector3.down*.045f,new Vector3(.021f,.012f,.025f),780+s+piece);
            }
        }
        foreach(var entry in batches)
        {
            Mesh mesh=entry.Value.ToMesh(entry.Key.name);owned.Add(mesh);RendererObject(entry.Key.name,mesh,entry.Key,true);
        }
        batches.Clear();
        Material fire=Effect(flameMaterial,"Camp flame",false),smoke=Effect(smokeMaterial,"Thin camp smoke",true);
        if(fire)RendererObject("Warm flame tongues and rising embers",EffectMesh(center,false),fire,false);
        if(smoke)RendererObject("Thin drifting smoke",EffectMesh(center,true),smoke,false);
        var lamp=new GameObject("Gentle firelight");lamp.transform.SetParent(generated.transform,false);lamp.transform.localPosition=center+Vector3.up*.62f;
        fireLight=lamp.AddComponent<Light>();fireLight.type=LightType.Point;fireLight.color=new Color(1,.42f,.12f);fireLight.range=6;fireLight.intensity=lightIntensity;fireLight.shadows=LightShadows.None;
    }
    private Mesh EffectMesh(Vector3 center,bool smoke)
    {
        var p=new List<Vector3>();var uv=new List<Vector2>();var data=new List<Vector4>();var colors=new List<Color>();var indices=new List<int>();
        if(!smoke)for(int tongue=0;tongue<8;tongue++)
        {
            float a=tongue*Mathf.PI/4;Vector3 right=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));Vector3 offset=new Vector3(Mathf.Sin(a)*.12f,0,Mathf.Cos(a)*.12f);
            int start=p.Count;
            for(int row=0;row<=4;row++)for(int side=0;side<2;side++)
            {
                float t=row*.25f,width=(.075f+.06f*Mathf.Sin(t*Mathf.PI))*(1-t)+.003f;
                p.Add(center+offset+Vector3.up*(.15f+t*(.55f+.12f*Mathf.Sin(tongue*2)))+right*((side*2-1)*width+.06f*t*t));
                uv.Add(new Vector2(side,t));data.Add(new Vector4(tongue*.173f,0,0,0));colors.Add(Color.Lerp(new Color(1,.21f,.015f,1),new Color(1,.67f,.13f,0),t));
            }
            for(int row=0;row<4;row++){int i=start+row*2;indices.Add(i);indices.Add(i+2);indices.Add(i+3);indices.Add(i);indices.Add(i+3);indices.Add(i+1);}
        }
        for(int particle=0;particle<(smoke?12:9);particle++)
        {
            int start=p.Count;float phase=particle*.6180339f;
            for(int corner=0;corner<4;corner++)
            {
                p.Add(center+Vector3.up*(smoke?.45f:.20f));uv.Add(new Vector2(corner==1||corner==2?1:0,corner>=2?1:0));
                data.Add(new Vector4(phase,smoke?.22f+.04f*(particle%3):.012f,smoke?1:2,0));colors.Add(smoke?new Color(.29f,.31f,.32f,.16f):new Color(1,.28f,.035f,.8f));
            }
            indices.Add(start);indices.Add(start+2);indices.Add(start+1);indices.Add(start);indices.Add(start+3);indices.Add(start+2);
        }
        var mesh=new Mesh{name=smoke?"Smoke billboards":"Flames and sparks",hideFlags=HideFlags.DontSave};mesh.SetVertices(p);mesh.SetUVs(0,uv);mesh.SetUVs(1,data);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.bounds=new Bounds(center+Vector3.up*2,new Vector3(6,5,6));owned.Add(mesh);return mesh;
    }
    private void RendererObject(string name,Mesh mesh,Material material,bool shadows)
    {
        var go=new GameObject(name);go.transform.SetParent(generated.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;r.receiveShadows=shadows;
    }
    private Material Lit(string name,Color color){var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,hideFlags=HideFlags.DontSave};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.16f);owned.Add(m);return m;}
    private Material Effect(Material source,string name,bool smoke)
    {
        Shader shader=source?source.shader:Shader.Find("Moonlit Bloom/Campfire");if(!shader)return null;
        var m=source?new Material(source):new Material(shader);m.name=name;m.hideFlags=HideFlags.DontSave;m.SetFloat("_Smoke",smoke?1:0);owned.Add(m);return m;
    }
    private MoonlitLandmarks.Geometry Get(Material m){if(!batches.TryGetValue(m,out var g)){g=new MoonlitLandmarks.Geometry();batches.Add(m,g);}return g;}
    public void Clear(){if(generated){generated.SetActive(false);Dispose(generated);}generated=null;fireLight=null;foreach(var item in owned)if(item)Dispose(item);owned.Clear();batches.Clear();}
    private static void Dispose(Object item){if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);}
}
