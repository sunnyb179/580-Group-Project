using System.Collections.Generic;
using UnityEngine;

/// <summary>One botanical vocabulary, shared by the authored meadow and streamed countryside.</summary>
[ExecuteAlways, DefaultExecutionOrder(-145), DisallowMultipleComponent]
public sealed class MoonlitFlowerLibrary : MonoBehaviour
{
    public const int SpeciesCount=4;
    public Material botanicalMaterial;
    [Tooltip("DCC-authored imported meshes, indexed species * 3 + LOD. Imported assets are borrowed, never destroyed by this component.")]
    public Mesh[] authoredMeshes=new Mesh[SpeciesCount*3];
    private readonly Mesh[,] meshes=new Mesh[SpeciesCount,3];
    private Material fallbackMaterial;
    private static readonly float[] Heights={1.50f,1.10f,.85f,1.80f};
    private static readonly string[] Names={"Moon lily","Velvet cup","Double daisy","Bell spire"};
    private static readonly Color Leaf=new Color(.14f,.235f,.16f),Stem=new Color(.18f,.245f,.15f);
    private static readonly Color Ivory=new Color(.92f,.86f,.70f),Purple=new Color(.67f,.48f,.83f),Blue=new Color(.56f,.62f,.88f),Gold=new Color(.88f,.61f,.24f);
    private void OnEnable()=>EnsureBuilt();
    private void OnDisable()=>Clear();
    public float GetHeight(int species)=>Heights[Mathf.Clamp(species,0,SpeciesCount-1)];
    public Mesh GetMesh(int species,int lod)
    {
        species=Mathf.Clamp(species,0,SpeciesCount-1);lod=Mathf.Clamp(lod,0,2);
        EnsureBuilt();Mesh authored=AuthoredMesh(species,lod);return authored?authored:meshes[species,lod];
    }
    private Mesh AuthoredMesh(int species,int lod)
    {
        int index=species*3+lod;
        return authoredMeshes!=null&&index<authoredMeshes.Length?authoredMeshes[index]:null;
    }
    public void EnsureBuilt()
    {
        if(!botanicalMaterial)
        {
            Shader shader=Shader.Find("Moonlit Bloom/Botanical");
            if(shader){fallbackMaterial=new Material(shader){name="Botanical fallback",hideFlags=HideFlags.DontSave,enableInstancing=true};botanicalMaterial=fallbackMaterial;}
        }
        for(int species=0;species<4;species++)for(int lod=0;lod<3;lod++)
        {
            if(AuthoredMesh(species,lod))
            {
                if(meshes[species,lod]){Dispose(meshes[species,lod]);meshes[species,lod]=null;}
            }
            else if(!meshes[species,lod])meshes[species,lod]=Build(species,lod);
        }
    }
    private Mesh Build(int species,int lod)
    {
        var g=new Geometry();float h=Heights[species];
        int steps=lod==0?6:lod==1?3:2,sides=lod==0?5:3;
        float stalk=h*(species==3?.97f:species==0?.76f:.84f);
        Vector3 lean=new Vector3(species==3?.20f:.07f,0,.025f);
        Tube(g,Vector3.zero,Vector3.up*stalk+lean,.018f,.007f,steps,sides,Stem,lean*.35f);
        int leaves=lod==0?6:lod==1?4:2;
        for(int i=0;i<leaves;i++)
        {
            float t=.12f+i*.085f;
            Vector3 start=Vector3.up*(stalk*t)+lean*(t*t);
            Quaternion frame=Quaternion.Euler(-12f,i*143f+25f,0);
            Petal(g,start,frame,h*(species==2?.29f:.27f),h*.078f,.10f,-.15f,Leaf,0,lod==0?5:lod==1?3:2,lod==0?2:1);
        }
        Vector3 tip=Vector3.up*stalk+lean;
        if(species==0)
        {
            Quaternion face=Quaternion.Euler(-12,17,0);
            int longSteps=lod==0?8:lod==1?4:2,wide=lod==0?4:lod==1?2:1;
            for(int p=0;p<6;p++)Petal(g,tip,face*Quaternion.Euler(0,p*60f,0),.36f,.160f,.33f,-.18f,Ivory,1,longSteps,wide);
            Heart(g,tip+face*Vector3.up*.04f,.045f,Gold,lod==0?12:6);
            if(lod<2)for(int p=0;p<6;p++)
            {
                float a=p*Mathf.PI/3;Vector3 end=tip+face*new Vector3(Mathf.Cos(a)*.10f,.22f,Mathf.Sin(a)*.10f);
                Tube(g,tip+face*Vector3.up*.02f,end,.004f,.003f,lod==0?2:1,3,Ivory,Vector3.zero);
                Heart(g,end,.012f,Gold,lod==0?5:3);
            }
        }
        else if(species==1)
        {
            Cup(g,tip,Quaternion.Euler(-15,0,8),1f,lod);
            if(lod==0){Vector3 side=new Vector3(-.25f,stalk*.67f,.05f);Tube(g,Vector3.up*stalk*.43f,side,.008f,.004f,3,4,Stem,new Vector3(-.04f,0,0));Cup(g,side,Quaternion.Euler(-15,35,18),.52f,1);}
        }
        else if(species==2)
        {
            Quaternion face=Quaternion.Euler(-12,0,8);
            int petals=lod==0?12:lod==1?10:8;
            for(int p=0;p<petals;p++)Petal(g,tip,face*Quaternion.Euler(0,p*360f/petals,0),.25f,.063f,.050f,-.030f,Blue,1,lod==0?6:lod==1?3:2,lod==0?2:1);
            if(lod<2)for(int p=0;p<8;p++)Petal(g,tip+face*Vector3.up*.017f,face*Quaternion.Euler(0,p*45f+20,0),.17f,.050f,.060f,-.025f,Color.Lerp(Blue,Ivory,.20f),1,lod==0?5:2,lod==0?2:1);
            Heart(g,tip+face*Vector3.up*.035f,.047f,Gold,lod==0?14:6);
        }
        else
        {
            int flowers=lod==0?4:lod==1?3:2;
            for(int i=0;i<flowers;i++)
            {
                float t=lod==2?.48f+i*.43f:.39f+i*.18f;
                Vector3 branch=Vector3.up*(stalk*t)+lean*(t*t);
                float sign=(i%2==0)?1:-1;
                Vector3 neck=branch+new Vector3(sign*.19f,.10f,.025f);
                if(lod<2)Tube(g,branch,neck,.008f,.004f,lod==0?2:1,lod==0?4:3,Stem,new Vector3(0,.08f,0));
                Bell(g,neck,Quaternion.FromToRotation(Vector3.up,new Vector3(sign*.48f,-.52f,-.78f).normalized),i==flowers-1?.8f:1f,lod);
            }
        }
        return g.Create(Names[species]+" LOD"+lod,h);
    }
    private static void Cup(Geometry g,Vector3 center,Quaternion frame,float scale,int lod)
    {
        for(int p=0;p<5;p++)Petal(g,center,frame*Quaternion.Euler(0,p*72f,0),.29f*scale,.158f*scale,.24f*scale,-.10f*scale,Purple,1,lod==0?8:lod==1?4:2,lod==0?4:lod==1?2:1);
        Heart(g,center+frame*Vector3.up*.025f*scale,.035f*scale,Gold,lod==0?10:6);
    }
    private static void Bell(Geometry g,Vector3 neck,Quaternion frame,float scale,int lod)
    {
        int sides=lod==0?18:lod==1?8:5,rings=lod==0?5:lod==1?4:3;
        int[,] id=new int[rings,sides];
        for(int r=0;r<rings;r++)for(int s=0;s<sides;s++)
        {
            float t=r/(float)(rings-1),a=s*Mathf.PI*2/sides;
            if(lod==0)t=r==0?0:r==1?.15f:r==2?.44f:r==3?.78f:1;
            Vector3 point=BellPoint(t,a);
            float t0=Mathf.Max(0,t-.001f),t1=Mathf.Min(1,t+.001f);
            Vector3 dt=(BellPoint(t1,a)-BellPoint(t0,a))/(t1-t0);
            Vector3 da=(BellPoint(t,a+.001f)-BellPoint(t,a-.001f))/.002f;
            Vector3 n=frame*UnitNormal(Vector3.Cross(dt,da));
            Color pigment=Color.Lerp(Stem,Color.Lerp(Purple*.80f,Purple,t),Mathf.SmoothStep(0,1,t*7));
            id[r,s]=g.Vertex(neck+frame*point*scale,n,new Vector2(s/(float)sides,t),pigment,1);
        }
        int cap=g.Vertex(neck,frame*Vector3.down,Vector2.zero,Purple*.66f,1);
        for(int s=0;s<sides;s++)
        {
            int n=(s+1)%sides;g.Face(cap,id[0,n],id[0,s]);
            for(int r=0;r<rings-1;r++)g.Quad(id[r,s],id[r+1,s],id[r+1,n],id[r,n]);
        }
        if(lod==0)for(int s=0;s<3;s++)
        {
            float a=s*Mathf.PI*2/3;Vector3 end=neck+frame*new Vector3(Mathf.Cos(a)*.035f,.26f,Mathf.Sin(a)*.035f)*scale;
            Tube(g,neck+frame*Vector3.up*.14f*scale,end,.003f,.002f,1,3,Ivory,Vector3.zero);
            Heart(g,end,.008f*scale,Gold,3);
        }
    }
    private static Vector3 BellPoint(float t,float a)
    {
        // Fast, rounded shoulder; broad body; a short outward-curled five-lobed lip.
        float radius=.025f+.128f*(1-Mathf.Exp(-t*9))-.018f*Mathf.Sin(t*Mathf.PI)+.055f*Mathf.Pow(t,8);
        radius+=.014f*Mathf.Cos(a*5)*Mathf.Pow(t,7);
        return new Vector3(Mathf.Cos(a)*radius,t*.24f+.016f*Mathf.Cos(a*5)*Mathf.Pow(t,6),Mathf.Sin(a)*radius);
    }
    private static void Petal(Geometry g,Vector3 root,Quaternion frame,float length,float width,float rise,float curl,Color color,float type,int segments,int across)
    {
        // Every LOD retains the broad mid-petal sample; endpoint-only sampling collapses the silhouette.
        segments=Mathf.Max(2,segments);
        var ids=new int[segments+1,across+1];
        for(int t=0;t<=segments;t++)for(int s=0;s<=across;s++)
        {
            float a=t/(float)segments,b=s/(float)across*2f-1f;
            PetalPoint(a,b,length,width,rise,curl,type<.5f,out Vector3 point,out Vector3 normal);
            Color shade=Color.Lerp(color*.77f,color,a);shade.a=1;
            ids[t,s]=g.Vertex(root+frame*point,frame*normal,new Vector2((b+1f)*.5f,a),shade,type);
        }
        for(int t=0;t<segments;t++)for(int s=0;s<across;s++)g.Quad(ids[t,s],ids[t+1,s],ids[t+1,s+1],ids[t,s+1]);
    }
    private static void PetalPoint(float t,float s,float length,float width,float rise,float curl,bool leaf,out Vector3 point,out Vector3 normal)
    {
        point=PetalSample(t,s,length,width,rise,curl,leaf);
        float t0=Mathf.Max(0,t-.001f),t1=Mathf.Min(1,t+.001f);
        Vector3 dt=(PetalSample(t1,s,length,width,rise,curl,leaf)-PetalSample(t0,s,length,width,rise,curl,leaf))/(t1-t0);
        Vector3 ds=(PetalSample(t,s+.001f,length,width,rise,curl,leaf)-PetalSample(t,s-.001f,length,width,rise,curl,leaf))/.002f;
        normal=UnitNormal(Vector3.Cross(dt,ds));
    }
    private static Vector3 PetalSample(float t,float s,float length,float width,float rise,float curl,bool leaf)
    {
        float longitudinal=.5f-.5f*Mathf.Cos(t*Mathf.PI);
        float w=Mathf.Max(.02f,Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),leaf?.82f:.65f));
        float y=rise*longitudinal+curl*longitudinal*longitudinal+.15f*length*Mathf.Sin(longitudinal*Mathf.PI)+width*(leaf?-.16f:.25f)*s*s*w;
        return new Vector3(width*s*w,y,.018f+length*longitudinal);
    }
    private static bool IsFinite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
    private static Vector3 UnitNormal(Vector3 value)
    {
        // Vector3.normalized discards small, valid derivative crosses below 1e-5.
        // Rescale before normalizing so even the narrow petal endpoints retain their curvature.
        float scale=Mathf.Max(Mathf.Abs(value.x),Mathf.Max(Mathf.Abs(value.y),Mathf.Abs(value.z)));
        if(!IsFinite(scale)||scale<=1e-30f)throw new System.InvalidOperationException("Botanical surface has an invalid or degenerate normal.");
        value/=scale;
        return value/Mathf.Sqrt(Vector3.Dot(value,value));
    }
    private static void Tube(Geometry g,Vector3 start,Vector3 end,float radiusStart,float radiusEnd,int steps,int sides,Color color,Vector3 bend)
    {
        int[,] ids=new int[steps+1,sides];
        for(int step=0;step<=steps;step++)
        {
            float t=step/(float)steps;Vector3 center=Vector3.Lerp(start,end,t)+bend*Mathf.Sin(t*Mathf.PI);
            Vector3 direction=(end-start+bend*(Mathf.PI*Mathf.Cos(t*Mathf.PI))).normalized;
            Quaternion frame=Quaternion.FromToRotation(Vector3.up,direction);
            for(int s=0;s<sides;s++){float a=s*Mathf.PI*2/sides;Vector3 normal=frame*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));ids[step,s]=g.Vertex(center+normal*Mathf.Lerp(radiusStart,radiusEnd,t),normal,new Vector2(s/(float)sides,t),color,0);}
        }
        for(int step=0;step<steps;step++)for(int s=0;s<sides;s++)g.Quad(ids[step,s],ids[step+1,s],ids[step+1,(s+1)%sides],ids[step,(s+1)%sides]);
    }
    private static void Heart(Geometry g,Vector3 center,float radius,Color color,int sides)
    {
        int tip=g.Vertex(center+Vector3.up*radius*.32f,Vector3.up,Vector2.one*.5f,color,2);
        int[] edge=new int[sides];for(int s=0;s<sides;s++){float a=s*Mathf.PI*2/sides;Vector3 n=new Vector3(Mathf.Cos(a),1.5f,Mathf.Sin(a)).normalized;edge[s]=g.Vertex(center+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius),n,new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.5f+Vector2.one*.5f,color,2);}
        for(int s=0;s<sides;s++)g.Face(tip,edge[s],edge[(s+1)%sides]);
    }
    public void Clear()
    {
        for(int s=0;s<4;s++)for(int l=0;l<3;l++){if(meshes[s,l])Dispose(meshes[s,l]);meshes[s,l]=null;}
        if(fallbackMaterial){if(botanicalMaterial==fallbackMaterial)botanicalMaterial=null;Dispose(fallbackMaterial);}fallbackMaterial=null;
    }
    private static void Dispose(Object value){if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
    private sealed class Geometry
    {
        readonly List<Vector3> p=new List<Vector3>(),n=new List<Vector3>();readonly List<Color> c=new List<Color>();readonly List<Vector2> uv=new List<Vector2>(),kind=new List<Vector2>();readonly List<int> tri=new List<int>();
        public int Vertex(Vector3 position,Vector3 normal,Vector2 texcoord,Color color,float type){int i=p.Count;p.Add(position);n.Add(normal);uv.Add(texcoord);color.a=1;c.Add(color);kind.Add(new Vector2(type,0));return i;}
        public void Face(int a,int b,int d){Vector3 cross=Vector3.Cross(p[b]-p[a],p[d]-p[a]);if(cross.sqrMagnitude<1e-14f)return;if(Vector3.Dot(cross,n[a]+n[b]+n[d])<0){int t=b;b=d;d=t;}tri.Add(a);tri.Add(b);tri.Add(d);}
        public void Quad(int a,int b,int d,int e){Face(a,b,d);Face(a,d,e);}
        public Mesh Create(string label,float height)
        {
            float max=0;foreach(Vector3 v in p)max=Mathf.Max(max,v.y);float ratio=height/Mathf.Max(.1f,max);
            for(int i=0;i<p.Count;i++)
            {
                p[i]=new Vector3(p[i].x,p[i].y*ratio,p[i].z);
                n[i]=UnitNormal(new Vector3(n[i].x,n[i].y/ratio,n[i].z));
                Vector3 normal=n[i];float normalLength=normal.magnitude;
                if(!IsFinite(normal.x)||!IsFinite(normal.y)||!IsFinite(normal.z)||normalLength<.9f||normalLength>1.1f)
                    throw new System.InvalidOperationException(label+" has an invalid normal at vertex "+i+".");
                kind[i]=new Vector2(kind[i].x,Mathf.Clamp01(p[i].y/height));
            }
            var mesh=new Mesh{name=label,hideFlags=HideFlags.DontSave};mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetColors(c);mesh.SetUVs(0,uv);mesh.SetUVs(1,kind);mesh.SetTriangles(tri,0);mesh.RecalculateBounds();Bounds b=mesh.bounds;b.Expand(new Vector3(.35f,.1f,.35f));mesh.bounds=b;return mesh;
        }
    }
}
