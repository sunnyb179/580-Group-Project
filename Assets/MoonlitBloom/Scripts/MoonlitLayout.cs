using UnityEngine;

/// <summary>One world-space composition shared by terrain, plants, props and streamed extensions.</summary>
public static class MoonlitLayout
{
    public const float RiverRunLegLength = 640f;
    public const float RiverRunSpeed = 16f;

    public static Vector3 RiverRunLocalPoint(MoonlitValley valley, float startZ, float travelled,
        float legLength, out float heading)
    {
        float distance = Mathf.Clamp(travelled, 0f, 2f * legLength);
        heading = distance <= legLength ? 1f : -1f;
        float z = startZ + Mathf.Min(distance, 2f * legLength - distance);
        float x = valley.PathX(z);
        return new Vector3(x, valley.Height(x, z) + 1.04f, z);
    }

    public static readonly Vector2 GladeCenter = new Vector2(185,181);
    public static readonly Vector2 StumpCenter = new Vector2(176,180);
    public static readonly Vector2 CampCenter = new Vector2(97,69);
    // Small focal plants use the same lattice as the meadow, never extra GameObjects.
    static readonly Vector2[] flowerFocalOffsets = { new Vector2(-7,-8), new Vector2(10,-3), new Vector2(-3,11) };
    public const float FlowerSpacing = .72f;
    // Two changes of direction conceal the clearing until the final forest doorway.
    static readonly Vector2[] woodland = {
        new Vector2(134,91),new Vector2(134,105),new Vector2(144,114),
        new Vector2(155,118),new Vector2(162,128),new Vector2(158,139),
        new Vector2(167,149),new Vector2(178,155),new Vector2(186,167),
        new Vector2(190,180),new Vector2(188,198),new Vector2(180,218),
        new Vector2(163,236),new Vector2(145,251),new Vector2(132,268)
    };
    static float SegmentDistance(Vector2 p,Vector2 a,Vector2 b,out Vector2 nearest)
    {
        Vector2 d=b-a;float t=Mathf.Clamp01(Vector2.Dot(p-a,d)/Mathf.Max(.001f,d.sqrMagnitude));
        nearest=a+d*t;return (p-nearest).magnitude;
    }
    public static float TrailDistance(MoonlitValley v,float x,float z)
    {
        Vector2 ignored;return TrailDistance(v,x,z,out ignored);
    }
    public static float TrailDistance(MoonlitValley v,float x,float z,out Vector2 nearest)
    {
        Vector2 p=new Vector2(x,z);
        // The west riverbank trail remains continuous beyond the authored valley.
        nearest=new Vector2(v.PathX(z),z);float best=Mathf.Abs(x-nearest.x);
        if(z>280 || z<16 || x<78 || x>205)return best;
        Vector2 q;
        float d=SegmentDistance(p,new Vector2(v.PathX(v.bridgeZ),v.bridgeZ),new Vector2(v.CreekX(v.bridgeZ)+v.HalfWidth(v.bridgeZ)+3,v.bridgeZ),out q);
        if(d<best){best=d;nearest=q;}
        d=SegmentDistance(p,new Vector2(v.CreekX(v.bridgeZ)+v.HalfWidth(v.bridgeZ)+3,v.bridgeZ),woodland[0],out q);
        if(d<best){best=d;nearest=q;}
        d=SegmentDistance(p,new Vector2(v.PathX(65),65),CampCenter,out q);
        if(d<best){best=d;nearest=q;}
        d=SegmentDistance(p,CampCenter,v.cottageXZ+new Vector2(0,-3.4f),out q);
        if(d<best){best=d;nearest=q;}
        d=SegmentDistance(p,new Vector2(190,176),new Vector2(182,175),out q);
        if(d<best){best=d;nearest=q;}
        d=SegmentDistance(p,new Vector2(182,175),StumpCenter,out q);
        if(d<best){best=d;nearest=q;}
        for(int i=0;i<woodland.Length-1;i++){
            d=SegmentDistance(p,woodland[i],woodland[i+1],out q);if(d<best){best=d;nearest=q;}
        }
        return best;
    }
    public static float GladeMask(float x,float z)
    {
        float dx=(x-GladeCenter.x)/25f,dz=(z-GladeCenter.y)/29f;
        float radius=Mathf.Sqrt(dx*dx+dz*dz);
        float irregular=(Mathf.PerlinNoise(x*.062f+14,z*.052f+31)-.5f)*.20f;
        return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f,1.26f,radius+irregular));
    }
    public static Vector2 NearestGlade(MoonlitValley v,float z)
    {
        int n=Mathf.RoundToInt((z-181)/360f);if(n==0)return GladeCenter;
        float gz=181+n*360f;float side=(n&1)==0?1:-1;
        return new Vector2(v.CreekX(gz)+side*(50+Mathf.Sin(n*3.71f)*10),gz);
    }
    public static float WorldGladeMask(MoonlitValley v,float x,float z)
    {
        Vector2 c=NearestGlade(v,z);if(c==GladeCenter)return GladeMask(x,z);
        float dx=(x-c.x)/28,dz=(z-c.y)/34;
        float radius=Mathf.Sqrt(dx*dx+dz*dz)+(Mathf.PerlinNoise(x*.05f,z*.05f)-.5f)*.24f;
        return 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,1.25f,radius));
    }
    public static float ForestDensity(MoonlitValley v,float x,float z)
    {
        Vector2 c=NearestGlade(v,z);float r=Vector2.Distance(new Vector2(x,z),c);
        float ring=Mathf.SmoothStep(0,1,Mathf.InverseLerp(25,34,r))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(48,65,r)));
        float approach=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(20,38,Vector2.Distance(new Vector2(x,z),new Vector2(154,132)))));
        float patch=Mathf.SmoothStep(.12f,.76f,Mathf.PerlinNoise(x*.024f+17,z*.024f+3));
        return Mathf.Max(ring,approach,patch*.64f)*(1-WorldGladeMask(v,x,z));
    }
    public static float FlowerDensity(MoonlitValley v,float x,float z)
    {
        float glade=WorldGladeMask(v,x,z),bank=Mathf.Abs(x-v.CreekX(z))-v.HalfWidth(z);
        float riverside=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,29,bank)))*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.6f,2.8f,bank));
        float clump=Mathf.SmoothStep(.1f,1,Mathf.InverseLerp(.24f,.72f,Mathf.PerlinNoise(x*.12f+37,z*.1f+19)));
        float density=Mathf.Max(glade*.92f,riverside*.58f,.035f+clump*.16f);
        density*=Mathf.Lerp(.32f,1,clump)*(1-ForestDensity(v,x,z)*.72f);
        return density;
    }
    public readonly struct FlowerStyle
    {
        public readonly int Species;
        public readonly float UniformScale,Yaw,DensityMultiplier,Foreground,Glade;
        public readonly bool Hero;
        public FlowerStyle(int species,float scale,float yaw,float density,float foreground,float glade,bool hero)
        {Species=species;UniformScale=scale;Yaw=yaw;DensityMultiplier=density;Foreground=foreground;Glade=glade;Hero=hero;}
    }
    static float FlowerEase(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
    public static bool IsFlowerHero(MoonlitValley v,float x,float z)
    {
        Vector2 center=NearestGlade(v,z);
        int gx=Mathf.FloorToInt(x/FlowerSpacing),gz=Mathf.FloorToInt(z/FlowerSpacing);
        for(int i=0;i<flowerFocalOffsets.Length;i++){
            Vector2 p=center+flowerFocalOffsets[i];
            if(gx==Mathf.FloorToInt(p.x/FlowerSpacing)&&gz==Mathf.FloorToInt(p.y/FlowerSpacing))return true;
        }
        return false;
    }
    /// <summary>Static world-space flower art direction, identical in the core and every streamed chunk.</summary>
    public static FlowerStyle SampleFlowerStyle(MoonlitValley v,float x,float z,float choice,float variation,float facing,bool hero)
    {
        Vector2 center=NearestGlade(v,z),point=new Vector2(x,z);
        float glade=WorldGladeMask(v,x,z),trail=TrailDistance(v,x,z);
        float warp=(Mathf.PerlinNoise(x*.044f+81,z*.041f+17)-.5f)*7f;
        // Smooth, slightly bent depth bands from the southern woodland entrance.
        // There are no chunk indices, camera coordinates or hard horizontal stripes.
        float foreground=glade*(1-FlowerEase(-9,2,z-center.y+warp));
        float low=Mathf.Max(foreground,(1-FlowerEase(1.4f,3.8f,trail))*.85f);
        float heroDistance=float.MaxValue;
        for(int i=0;i<flowerFocalOffsets.Length;i++)heroDistance=Mathf.Min(heroDistance,Vector2.Distance(point,center+flowerFocalOffsets[i]));
        float halo=1-FlowerEase(.65f,1.85f,heroDistance);
        low=Mathf.Max(low,halo);
        float community=FlowerEase(.32f,.68f,Mathf.PerlinNoise((x+warp*.6f)*.055f+23,z*.052f+47));
        float whitePatch=FlowerEase(.40f,.66f,Mathf.PerlinNoise(x*.065f+101,z*.060f+23));
        float spirePatch=FlowerEase(.57f,.71f,Mathf.PerlinNoise(x*.105f+79,z*.096f+37));
        float bells=(.008f+.11f*spirePatch)*(1-low)*(1-low)*(1-halo)*FlowerEase(2.8f,5.5f,trail);
        float lilies=(.06f+.17f*whitePatch)*Mathf.Lerp(1,.055f,low)*(1-halo*.9f);
        float cups=Mathf.Lerp(.27f+.34f*community,.22f+.22f*community,low);
        int kind=choice<bells?3:choice<bells+lilies?0:choice<bells+lilies+cups?1:2;
        float scale=Mathf.Lerp(.90f,1.065f,variation)*Mathf.Lerp(1,.91f,low);
        Vector2 entrance=center+new Vector2(0,-15);
        float preferred=Mathf.Atan2(entrance.x-x,entrance.y-z)*Mathf.Rad2Deg;
        float yaw=Mathf.LerpAngle(facing*360,preferred+(facing-.5f)*110,glade*.82f);
        // This factor can only remove ordinary candidates. Mid-field mass keeps its
        // existing density; lower foreground and focal breathing space cost no budget.
        float density=Mathf.Lerp(1,.62f,foreground)*Mathf.Lerp(1,.46f,halo);
        if(hero){kind=0;scale=Mathf.Lerp(1.02f,1.08f,variation);yaw=preferred+(facing-.5f)*30;}
        return new FlowerStyle(kind,scale,yaw,density,foreground,glade,hero);
    }
    public static bool IsClear(MoonlitValley v,float x,float z,float trailWidth=.92f)
    {
        Vector2 p=new Vector2(x,z);
        return TrailDistance(v,x,z)<trailWidth || (p-v.cottageXZ).sqrMagnitude<31
            || (p-CampCenter).sqrMagnitude<20.25f || (p-StumpCenter).sqrMagnitude<10.2f
            || (Mathf.Abs(z-v.bridgeZ)<2.6f&&Mathf.Abs(x-v.CreekX(z))<v.HalfWidth(z)+4);
    }
    public static Vector2 TourPoint(MoonlitValley v,float t)
    {
        Vector2 a=new Vector2(v.PathX(v.bridgeZ),v.bridgeZ),b=new Vector2(v.CreekX(v.bridgeZ)+v.HalfWidth(v.bridgeZ)+3,v.bridgeZ);
        float length=46+Vector2.Distance(a,b)+Vector2.Distance(b,woodland[0]);
        for(int i=0;i<9;i++)length+=Vector2.Distance(woodland[i],woodland[i+1]);
        float distance=Mathf.Clamp01(t)*length;
        if(distance<46){float z=26+distance;return new Vector2(v.PathX(z)-.3f,z);}
        distance-=46;float segment=Vector2.Distance(a,b);
        if(distance<segment)return Vector2.Lerp(a,b,distance/segment);distance-=segment;
        segment=Vector2.Distance(b,woodland[0]);if(distance<segment)return Vector2.Lerp(b,woodland[0],distance/segment);distance-=segment;
        for(int i=0;i<9;i++){segment=Vector2.Distance(woodland[i],woodland[i+1]);if(distance<segment)return Vector2.Lerp(woodland[i],woodland[i+1],distance/segment);distance-=segment;}
        return woodland[9];
    }
}
