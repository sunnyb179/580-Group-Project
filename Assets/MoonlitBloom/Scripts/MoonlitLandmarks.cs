using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Seeded, material-batched cottage, walkable stone arch bridge and stream rocks.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MoonlitLandmarks : MonoBehaviour
{
    public MoonlitValley valley;
    public Material stoneMaterial, woodMaterial, roofMaterial, windowMaterial;
    [Tooltip("Natural rock material, separate from the building's cut stone.")]
    public Material rockMaterial;
    [Tooltip("Dedicated vertical bark texture for the natural stump and roots.")]
    public Material stumpBarkMaterial;
    public Material mossMaterial;
    public bool architecturalMoss = true;
    public bool storyProps = true;
    [Range(0, 1)] public float roofMossDensity = .42f;
    [Range(0, 1)] public float bridgeMossDensity = .70f;
    public Vector2 cottageXZ = new Vector2(96f, 77f);
    public float cottageYaw = -12f;
    public float bridgeZ = 72f;
    public bool followValleyPlacement = true;
    [Range(0f, 2f)] public float windowLightIntensity = .7f;
    [Range(0, 240)] public int rockCount = 90;
    public bool generateOnEnable = true;
    public bool includeStump = true;
    public Vector2 stumpXZ = new Vector2(176,180);
    [Range(1.0f,1.8f)] public float stumpHeight = 1.5f;
    private GameObject generated;
    private readonly List<UnityEngine.Object> resources = new List<UnityEngine.Object>();
    private readonly Dictionary<Material, Geometry> batches = new Dictionary<Material, Geometry>();
    private Material stone, wood, roof, window, moss, plaster, rock;
    private Transform cottage, cottageGroup, bridgeGroup, stumpGroup;
    private System.Random random;

    private void OnEnable() { if (generateOnEnable && valley != null) Rebuild(); }
    private void OnDisable() => Clear();

    [ContextMenu("Rebuild landmarks")]
    public void Rebuild()
    {
        Clear();
        if (valley == null) return;
        if (followValleyPlacement) { cottageXZ = valley.cottageXZ; bridgeZ = valley.bridgeZ; }
        generated = new GameObject("Moonlit Cottage, Bridge and Creek Stones");
        generated.hideFlags = HideFlags.DontSave;
        generated.transform.SetParent(transform, false);
        random = new System.Random(58061);
        stone = stoneMaterial ? stoneMaterial : MakeMaterial("Moonlit rough stone", new Color(.38f, .43f, .40f));
        rock = rockMaterial ? rockMaterial : stone;
        wood = woodMaterial ? woodMaterial : MakeMaterial("Moonlit old timber", new Color(.20f, .14f, .09f));
        roof = roofMaterial ? roofMaterial : MakeMaterial("Moonlit moss slate", new Color(.22f, .28f, .18f));
        window = windowMaterial ? windowMaterial : MakeMaterial("Moonlit warm windows", new Color(.8f, .36f, .08f), new Color(3.2f, 1.05f, .16f));
        moss = mossMaterial ? mossMaterial : MakeMaterial("Moonlit stone moss", new Color(.25f, .33f, .17f));
        plaster = MakeMaterial("Moonlit lime plaster", new Color(.65f, .63f, .52f));
        cottageGroup = Group("Cottage", generated.transform);
        bridgeGroup = Group("Bridge", generated.transform);
        BuildCottage();
        FlushBatches(cottageGroup, "Structure and roof growth");
        if (storyProps) { BuildCottageProps(); FlushBatches(Group("Story props", cottageGroup), "Shared surface"); }
        BuildBridge();
        FlushBatches(bridgeGroup, "Stone and joint growth");
        BuildRocks();
        if(includeStump){stumpGroup=Group("Ancient chopping stump",generated.transform);BuildStump();FlushBatches(stumpGroup,"Shared surface");}
    }

    private static Transform Group(string label, Transform parent)
    {
        var group = new GameObject(label).transform;
        group.SetParent(parent, false);
        return group;
    }

    private Material MakeMaterial(string label, Color color, Color? emission = null)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.name = label;
        material.hideFlags = HideFlags.DontSave;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", .18f);
        if (emission.HasValue)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission.Value);
        }
        resources.Add(material);
        return material;
    }

    private Matrix4x4 CottageMatrix => Matrix4x4.TRS(cottage.localPosition, cottage.localRotation, Vector3.one);
    private void CBox(Material mat, Vector3 center, Vector3 scale, Quaternion rotation = default)
    {
        // Quaternion.operator== compares the rotation dot product, so two zero
        // quaternions do NOT compare equal. Omitted arguments need explicit norm validation.
        if (rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w < 1e-8f)
            rotation = Quaternion.identity;
        Get(mat).Box(CottageMatrix * Matrix4x4.TRS(center, rotation, scale));
    }
    private void CBeam(Vector3 from, Vector3 to, float width, float depth = -1f)
    {
        if (depth < 0) depth = width;
        Vector3 direction = to - from;
        CBox(wood, (from + to) * .5f, new Vector3(width, direction.magnitude, depth), Quaternion.FromToRotation(Vector3.up, direction));
    }

    private void BuildCottage()
    {
        cottage = new GameObject("Cottage collision and lights").transform;
        cottage.SetParent(cottageGroup, false);
        cottage.localPosition = new Vector3(cottageXZ.x, valley.Height(cottageXZ.x, cottageXZ.y) - .15f, cottageXZ.y);
        cottage.localRotation = Quaternion.Euler(0, cottageYaw, 0);
        // A stone plinth gives the building a grounded silhouette on a gently sloped bank.
        CBox(stone, new Vector3(0, .22f, 0), new Vector3(7.65f, .9f, 5.95f));
        CBox(plaster, new Vector3(0, 2.0f, 0), new Vector3(7.14f, 3.45f, 5.5f));
        const float halfX = 3.6f, halfZ = 2.8f;
        for (int course = 0; course < 6; course++)
        {
            float y = .25f + course * .36f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 11; i++)
                {
                    float x = -3.3f + i * .65f + ((course & 1) == 0 ? 0 : .17f);
                    if (side < 0 && Mathf.Abs(x) < .72f) continue;
                    CBox(stone, new Vector3(x, y, side * halfZ), new Vector3(.60f + Next() * .07f, .31f + Next() * .035f, .23f + Next() * .06f), Quaternion.Euler(0, 0, (Next() - .5f) * 4f));
                }
                for (int i = 0; i < 8; i++)
                    CBox(stone, new Vector3(side * halfX, y, -2.45f + i * .69f), new Vector3(.24f, .32f, .63f + Next() * .05f));
            }
        }
        // Triangular front/back gables; actual closed mesh, not a floating triangular decal.
        Geometry p = Get(plaster);
        p.Triangle(CottageMatrix.MultiplyPoint3x4(new Vector3(-3.6f, 3.7f, -2.8f)), CottageMatrix.MultiplyPoint3x4(new Vector3(0, 6.35f, -2.8f)), CottageMatrix.MultiplyPoint3x4(new Vector3(3.6f, 3.7f, -2.8f)));
        p.Triangle(CottageMatrix.MultiplyPoint3x4(new Vector3(3.6f, 3.7f, 2.8f)), CottageMatrix.MultiplyPoint3x4(new Vector3(0, 6.35f, 2.8f)), CottageMatrix.MultiplyPoint3x4(new Vector3(-3.6f, 3.7f, 2.8f)));
        foreach (float x in new[] { -3.58f, 3.58f })
        foreach (float z in new[] { -2.83f, 2.83f }) CBox(wood, new Vector3(x, 2, z), new Vector3(.21f, 3.6f, .24f));
        for (int side = -1; side <= 1; side += 2)
        {
            CBox(wood, new Vector3(0, 3.65f, side * 2.84f), new Vector3(7.5f, .22f, .22f));
            CBox(wood, new Vector3(side * 3.62f, 3.65f, 0), new Vector3(.22f, .22f, 5.9f));
            CBox(wood, new Vector3(0, 2.12f, side * 2.88f), new Vector3(7.1f, .14f, .15f));
            CBeam(new Vector3(-3.7f, 3.7f, side * 2.87f), new Vector3(0, 6.4f, side * 2.87f), .19f);
            CBeam(new Vector3(0, 6.4f, side * 2.87f), new Vector3(3.7f, 3.7f, side * 2.87f), .19f);
            CBeam(new Vector3(0, 3.65f, side * 2.89f), new Vector3(0, 6.25f, side * 2.89f), .15f);
            // Diagonal timber braces make the plaster gable read as hand-built architecture.
            CBeam(new Vector3(-2.1f, 3.75f, side * 2.90f), new Vector3(-.25f, 5.45f, side * 2.90f), .11f);
            CBeam(new Vector3(2.1f, 3.75f, side * 2.90f), new Vector3(.25f, 5.45f, side * 2.90f), .11f);
        }
        // Shingles overlap in eight courses. Both roof slopes share one material and one renderer.
        float roofAngle = Mathf.Atan2(2.85f, 4.1f) * Mathf.Rad2Deg;
        for (int side = -1; side <= 1; side += 2)
        {
            Quaternion slope = Quaternion.Euler(0, 0, -side * roofAngle);
            CBox(roof, new Vector3(side * 2.02f, 4.93f, 0), new Vector3(5.10f, .12f, 6.65f), slope);
            for (int row = 0; row < 9; row++)
            for (int col = 0; col < 13; col++)
            {
                float x = .20f + row * .45f;
                float y = 6.40f - x * 2.85f / 4.1f;
                float z = -3.1f + col * .50f + ((row & 1) == 1 ? .09f : 0);
                Vector3 tile = new Vector3(side * x, y + .09f + Next() * .03f, z);
                CBox(roof, tile, new Vector3(.70f, .075f, .47f + Next() * .04f), slope);
                // Interrupted colonies follow overlapping tile edges. Most of every slate stays visible.
                if (architecturalMoss && Next() < roofMossDensity * (.65f + row * .045f))
                {
                    Matrix4x4 surface = CottageMatrix * Matrix4x4.TRS(tile, slope, Vector3.one);
                    MossIsland(Get(moss), surface, new Vector3((Next()-.5f)*.035f, .039f, (col%2==0?1:-1)*.195f),
                        new Vector2(.20f + Next() * .035f, .027f + Next() * .012f), Next() * 30);
                    if (Next() < .62f) MossIsland(Get(moss), surface, new Vector3(-side * .21f, .039f, -.01f),
                        new Vector2(.026f + Next() * .015f, .13f + Next() * .045f), Next() * 30);
                }
            }
            CBeam(new Vector3(side * 4.12f, 3.52f, -3.36f), new Vector3(side * 4.12f, 3.52f, 3.36f), .22f);
        }
        CBeam(new Vector3(0, 6.43f, -3.4f), new Vector3(0, 6.43f, 3.4f), .22f);
        // Front door: individually recessed boards, lintel, frame, hinge bars and tiny handle.
        CBox(wood, new Vector3(0, 1.28f, -2.9f), new Vector3(1.36f, 2.40f, .18f));
        for (int plank = 0; plank < 6; plank++) CBox(wood, new Vector3(-.55f + plank * .22f, 1.27f, -3.02f), new Vector3(.20f, 2.22f, .08f));
        CBox(stone, new Vector3(0, 2.57f, -2.95f), new Vector3(1.73f, .23f, .30f));
        foreach (float x in new[] { -.78f, .78f }) CBox(wood, new Vector3(x, 1.27f, -3.00f), new Vector3(.17f, 2.6f, .28f));
        CBox(wood, new Vector3(0, .63f, -3.09f), new Vector3(1.16f, .11f, .07f));
        CBox(wood, new Vector3(0, 1.90f, -3.09f), new Vector3(1.16f, .11f, .07f));
        CBox(stone, new Vector3(.40f, 1.25f, -3.17f), new Vector3(.085f, .17f, .08f));
        FrontWindow(new Vector3(-2.18f, 2.58f, -2.96f), 1.05f, 1.18f, true);
        FrontWindow(new Vector3(2.18f, 2.58f, -2.96f), 1.05f, 1.18f, true);
        FrontWindow(new Vector3(0, 4.63f, -2.95f), .96f, 1.10f, false);
        // Chimney masonry is readable in silhouette, with a dark flue instead of a solid cap.
        for (int row = 0; row < 9; row++)
        {
            Vector3 center = new Vector3(-2.05f, 4.50f + row * .29f, 1.15f);
            CBox(stone, center, new Vector3(.88f + (row & 1) * .045f, .265f, .86f));
        }
        CBox(wood, new Vector3(-2.05f, 7.1f, 1.15f), new Vector3(.68f, .12f, .65f));
        CBox(stone, new Vector3(-2.05f, 7.18f, .74f), new Vector3(1.08f, .17f, .20f));
        CBox(stone, new Vector3(-2.05f, 7.18f, 1.56f), new Vector3(1.08f, .17f, .20f));
        CBox(stone, new Vector3(-2.50f, 7.18f, 1.15f), new Vector3(.20f, .17f, .65f));
        CBox(stone, new Vector3(-1.60f, 7.18f, 1.15f), new Vector3(.20f, .17f, .65f));
        for (int step = 0; step < 3; step++) CBox(stone, new Vector3(0, -.13f - step * .12f, -3.2f - step * .42f), new Vector3(1.90f + step * .30f, .30f, .65f));
        var collision = cottage.gameObject.AddComponent<BoxCollider>();
        collision.center = new Vector3(0, 2.0f, 0);
        collision.size = new Vector3(7.2f, 4.4f, 5.7f);
        // Exactly two unshadowed lights: the visible windows carry most of the warm appearance.
        WindowLight(new Vector3(-2.18f, 2.5f, -3.55f));
        WindowLight(new Vector3(2.18f, 2.5f, -3.55f));
    }

    private void FrontWindow(Vector3 center, float width, float height, bool shutters)
    {
        CBox(wood, center, new Vector3(width + .22f, height + .22f, .18f));
        CBox(window, center + Vector3.back * .115f, new Vector3(width, height, .045f));
        CBox(wood, center + Vector3.back * .16f, new Vector3(.07f, height, .09f));
        CBox(wood, center + Vector3.back * .16f, new Vector3(width, .075f, .09f));
        CBox(wood, center + new Vector3(0, -height * .5f - .10f, -.10f), new Vector3(width + .36f, .13f, .34f));
        if (!shutters) return;
        for (int side = -1; side <= 1; side += 2)
        {
            CBox(wood, center + new Vector3(side * (width * .5f + .32f), 0, -.05f), new Vector3(.43f, height + .14f, .10f), Quaternion.Euler(0, side * 12f, 0));
            for (int slat = 0; slat < 5; slat++) CBox(wood, center + new Vector3(side * (width * .5f + .32f), -height * .4f + slat * height * .2f, -.13f), new Vector3(.38f, .045f, .08f));
        }
    }

    private static void MossIsland(Geometry mesh, Matrix4x4 surface, Vector3 center, Vector2 radius, float phase)
    {
        // A very low, smoothly rounded living seam, not a raised polygonal rock.
        // UV0=(length,across), COLOR.a and UV1.x are edge distance, UV1.y is colony variation.
        const int along = 16, across = 6;
        bool alongX = radius.x >= radius.y;
        float length = Mathf.Max(radius.x, radius.y), width = Mathf.Min(radius.x, radius.y);
        Vector3 Sample(float t, float q)
        {
            t = Mathf.Clamp01(t); q = Mathf.Clamp(q,-1,1);
            float cap = Mathf.Pow(Mathf.Max(.001f,Mathf.Sin(t*Mathf.PI)),.42f);
            float lobes = .77f + .14f*Mathf.Sin(t*Mathf.PI*8+phase) + .07f*Mathf.Sin(t*Mathf.PI*14-phase);
            float bend = Mathf.Sin(t*Mathf.PI)*Mathf.Sin(t*Mathf.PI*3+phase)*width*.19f;
            float x = (t*2-1)*length, z = bend+q*width*cap*lobes;
            float y = .001f+.007f*Mathf.Pow(Mathf.Max(0,1-q*q),.85f)*Mathf.Sqrt(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)));
            return center + (alongX ? new Vector3(x,y,z) : new Vector3(z,y,x));
        }
        int first=mesh.VertexCount;
        for(int i=0;i<=along;i++)
        for(int j=0;j<=across;j++)
        {
            float t=i/(float)along,q=j/(float)across*2-1;
            Vector3 dt=(Sample(t+.005f,q)-Sample(t-.005f,q))*100;
            Vector3 dq=(Sample(t,q+.01f)-Sample(t,q-.01f))*50;
            Vector3 n=Vector3.Cross(dq,dt);
            if(n.y<0)n=-n;
            n=n.sqrMagnitude>1e-16f?n/Mathf.Sqrt(n.sqrMagnitude):Vector3.up;
            float edge=Mathf.Min(Mathf.Min(t,1-t)*8,(1-Mathf.Abs(q))*2);
            mesh.SurfaceVertex(surface.MultiplyPoint3x4(Sample(t,q)),surface.MultiplyVector(n).normalized,
                new Vector2(t,(q+1)*.5f),Mathf.Clamp01(edge),Mathf.Repeat(phase*.173f,1));
        }
        for(int i=0;i<along;i++)
        for(int j=0;j<across;j++)
        {
            int a=first+i*(across+1)+j,b=a+across+1;
            mesh.SurfaceTriangle(a,b,b+1);mesh.SurfaceTriangle(a,b+1,a+1);
        }
    }

    private void BuildCottageProps()
    {
        Material cut = MakeMaterial("Cottage firewood cut ends", new Color(.57f, .43f, .27f));
        Material iron = MakeMaterial("Weathered bucket iron", new Color(.23f, .25f, .25f));
        iron.SetFloat("_Metallic", .48f); iron.SetFloat("_Smoothness", .35f);
        Matrix4x4 frame = CottageMatrix;
        Vector3 Point(Vector3 p) => frame.MultiplyPoint3x4(p);
        float Floor(float x, float z)
        {
            Vector3 p = Point(new Vector3(x, 0, z));
            return valley.Height(p.x, p.z) - cottage.localPosition.y;
        }
        void EndDisk(Geometry target, Vector3 p, float radius)
        {
            Vector3 middle = Point(p);
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6, b = (k + 1) * Mathf.PI / 6;
                target.Triangle(middle, Point(p + new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * radius),
                    Point(p + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * radius));
            }
        }
        float baseY = Floor(4.08f, -.75f) + .14f;
        for (int row = 0; row < 3; row++)
        for (int log = 0; log < 4 - row; log++)
        {
            if ((row == 0 && log == 3) || (row == 2 && log == 1)) continue;
            float r = .105f + Next() * .02f;
            Vector3 a = new Vector3(3.77f + log * .235f + row * .115f, baseY + row * .19f, -1.20f - Next() * .08f);
            Vector3 b = a + new Vector3((Next() - .5f) * .035f, .012f, .76f + Next() * .12f);
            Get(wood).Tube(Point(a), Point(b), r, r * .93f, 10);
            EndDisk(Get(cut), a + Vector3.back * .003f, r * .92f);
            // Broken growth arcs stay inside the visible front cut, using the existing timber surface.
            for (int ring = 1; ring <= 2; ring++)
            for (int segment = 0; segment < 9; segment++)
            {
                float t0 = segment * Mathf.PI * 2 / 10, t1 = (segment + 1) * Mathf.PI * 2 / 10;
                float rr = r * (.25f + ring * .23f);
                Vector3 p0 = a + new Vector3(Mathf.Cos(t0) * rr, Mathf.Sin(t0) * rr, -.005f);
                Vector3 p1 = a + new Vector3(Mathf.Cos(t1) * rr, Mathf.Sin(t1) * rr, -.005f);
                Get(wood).Quad(Point(p0), Point(p1), Point(p1 + (p1 - a).normalized * .003f), Point(p0 + (p0 - a).normalized * .003f));
            }
        }
        CBox(wood, new Vector3(4.12f, baseY - .08f, -1.05f), new Vector3(1.13f, .12f, .12f));
        CBox(wood, new Vector3(4.12f, baseY - .08f, -.54f), new Vector3(1.13f, .12f, .12f));

        Vector3 bucket = new Vector3(-2.72f, Floor(-2.72f, -3.46f) + .02f, -3.46f);
        const int slats = 14;
        for (int s = 0; s < slats; s++)
        {
            float a = s * Mathf.PI * 2 / slats;
            CBox(wood, bucket + new Vector3(Mathf.Sin(a) * .23f, .25f, Mathf.Cos(a) * .23f),
                new Vector3(.096f, .49f + .014f * Mathf.Sin(s * 2.1f), .035f), Quaternion.Euler(0, a * Mathf.Rad2Deg, 0));
        }
        CBox(wood, bucket + Vector3.up * .035f, new Vector3(.35f, .06f, .35f));
        for (int band = 0; band < 2; band++)
        for (int s = 0; s < 20; s++)
        {
            float a = s * Mathf.PI / 10, b = (s + 1) * Mathf.PI / 10;
            Vector3 p = bucket + new Vector3(Mathf.Sin(a) * .254f, .11f + band * .29f, Mathf.Cos(a) * .254f);
            Vector3 q = bucket + new Vector3(Mathf.Sin(b) * .254f, .11f + band * .29f, Mathf.Cos(b) * .254f);
            Get(iron).Quad(Point(p), Point(p + Vector3.up * .035f), Point(q + Vector3.up * .035f), Point(q));
        }
        for (int s = 0; s < 12; s++)
        {
            float a = s * Mathf.PI / 12, b = (s + 1) * Mathf.PI / 12;
            Vector3 p = bucket + new Vector3(Mathf.Cos(a) * .255f, .43f + Mathf.Sin(a) * .29f, 0);
            Vector3 q = bucket + new Vector3(Mathf.Cos(b) * .255f, .43f + Mathf.Sin(b) * .29f, 0);
            Get(iron).Tube(Point(p), Point(q), .012f, .012f, 6);
        }
    }

    private void WindowLight(Vector3 position)
    {
        var go = new GameObject("Warm window spill");
        go.transform.SetParent(cottage, false);
        go.transform.localPosition = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, .50f, .20f);
        light.intensity = windowLightIntensity;
        light.range = 5.5f;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.Auto;
    }

    private void BuildBridge()
    {
        float z = Mathf.Clamp(bridgeZ, 10f, valley.size - 10f);
        float cx = valley.CreekX(z);
        float halfSpan = valley.HalfWidth(z) + 2.7f;
        float leftY = valley.Height(cx - halfSpan, z), rightY = valley.Height(cx + halfSpan, z);
        float rise = 1.20f;
        const float halfDepth = 1.60f;
        const int segments = 32;
        var colliderGeometry = new Geometry();
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments, b = (i + 1f) / segments;
            float xa = cx + Mathf.Lerp(-halfSpan, halfSpan, a), xb = cx + Mathf.Lerp(-halfSpan, halfSpan, b);
            float ya = Mathf.Lerp(leftY, rightY, a) + rise * Mathf.Sin(a * Mathf.PI) + .035f;
            float yb = Mathf.Lerp(leftY, rightY, b) + rise * Mathf.Sin(b * Mathf.PI) + .035f;
            Vector3[] corners = {
                new Vector3(xa, ya, z-halfDepth), new Vector3(xb, yb, z-halfDepth),
                new Vector3(xb, yb, z+halfDepth), new Vector3(xa, ya, z+halfDepth),
                new Vector3(xa, ya-.55f, z-halfDepth), new Vector3(xb, yb-.55f, z-halfDepth),
                new Vector3(xb, yb-.55f, z+halfDepth), new Vector3(xa, ya-.55f, z+halfDepth)
            };
            Get(stone).Slab(corners);
            colliderGeometry.Slab(corners);
            if ((i & 1) != 0) continue;
            float u = (a + b) * .5f, px = (xa + xb) * .5f;
            float py = Mathf.Lerp(leftY, rightY, u) + rise * Mathf.Sin(u * Mathf.PI);
            float slope = Mathf.Atan2(rightY-leftY + rise*Mathf.PI*Mathf.Cos(u*Mathf.PI), halfSpan*2) * Mathf.Rad2Deg;
            for (int side = -1; side <= 1; side += 2)
            {
                // Stone guardrails are low enough to keep the creek visible while walking.
                Get(stone).Box(Matrix4x4.TRS(new Vector3(px, py + .40f, z + side * 1.55f), Quaternion.Euler(0, 0, slope), new Vector3(halfSpan * 4f / segments - .035f, .72f, .48f)));
                if (architecturalMoss && Next() < bridgeMossDensity)
                {
                    Matrix4x4 surface = Matrix4x4.TRS(new Vector3(px, py + .40f, z + side * 1.55f), Quaternion.Euler(0, 0, slope), Vector3.one);
                    float edge = halfSpan * 2f / segments - .04f;
                    MossIsland(Get(moss), surface, new Vector3((edge-.035f) * (Next() < .5f ? -1 : 1), .3615f, (Next() - .5f) * .025f),
                        new Vector2(.022f + Next() * .014f, .18f + Next() * .025f), Next() * 30);
                    if (Next() < .55f) MossIsland(Get(moss), surface, new Vector3(-edge * .12f, .3615f, side * .205f),
                        new Vector2(edge * .83f, .018f + Next() * .013f), Next() * 30);
                    // Tiny deck-edge fragments leave the middle walking strip unobstructed.
                    MossIsland(Get(moss), Matrix4x4.TRS(new Vector3(px,py+.0365f,z+side*1.31f),Quaternion.Euler(0,0,slope),Vector3.one),
                        Vector3.zero, new Vector2(.15f + Next() * .10f, .022f + Next() * .012f), Next() * 30);
                }
            }
        }
        var bridgeObject = new GameObject("Walkable arch collision");
        bridgeObject.transform.SetParent(bridgeGroup, false);
        Mesh collisionMesh = colliderGeometry.ToMesh("Moonlit bridge collision");
        resources.Add(collisionMesh);
        bridgeObject.AddComponent<MeshCollider>().sharedMesh = collisionMesh;
        // Deep abutments connect the arch to the bank instead of ending in mid-air.
        for (int side = -1; side <= 1; side += 2)
        {
            float x = cx + side * (halfSpan - .30f);
            float y = valley.Height(x, z);
            Get(stone).Box(Matrix4x4.TRS(new Vector3(x, y - .6f, z), Quaternion.identity, new Vector3(1.25f, 1.65f, 3.65f)));
            for (int i = 0; i < 3; i++)
            {
                float px = cx + side * (halfSpan + .55f + i * .70f);
                Get(stone).Box(Matrix4x4.TRS(new Vector3(px, valley.Height(px,z)+.025f, z), Quaternion.identity, new Vector3(.68f, .10f, 2.65f)));
            }
        }
    }

    private void BuildRocks()
    {
        Transform river = Group("Creek banks", generated.transform);
        // Independent stream seed keeps shoreline placement stable when roof/prop detail changes.
        random = new System.Random(58063);
        int zones = Mathf.Max(1, Mathf.CeilToInt((valley.size - 12) / 40));
        for (int zone = 0; zone < zones; zone++)
        {
            Transform section = Group("Reach " + zone, river);
            int count = rockCount / zones + (zone < rockCount % zones ? 1 : 0);
            for (int i = 0; i < count; i++)
            {
                float start = 6 + zone * 40;
                float z = start + Next() * Mathf.Min(40, valley.size - 6 - start);
                if (Mathf.Abs(z - bridgeZ) < 4) continue;
                float sign = (i & 1) == 0 ? -1 : 1;
                float x = valley.CreekX(z) + sign * (valley.HalfWidth(z) + Next() * 1.8f - .7f);
                float radius = .26f + Next() * .75f;
                if (MoonlitLayout.IsClear(valley, x, z, 1.1f + radius)) continue;
                float height = Mathf.Max(valley.WaterHeight(z) - .20f, valley.Height(x, z) - .12f);
                Get(rock).Rock(new Vector3(x, height, z), new Vector3(radius, radius * (.50f + Next() * .30f), radius * (.75f + Next() * .60f)), random.Next());
                if (radius <= .75f) continue;
                var go = new GameObject("Bank stone collision");
                go.transform.SetParent(section, false);
                go.transform.localPosition = new Vector3(x, height, z);
                go.AddComponent<SphereCollider>().radius = radius * .78f;
            }
            FlushBatches(section, "Natural stones");
        }
    }

    private void BuildStump()
    {
        Vector3 origin=new Vector3(stumpXZ.x,valley.Height(stumpXZ.x,stumpXZ.y)-.025f,stumpXZ.y);
        Material cut=MakeMaterial("Warm stump end grain",new Color(.68f,.54f,.35f));
        Material bark=stumpBarkMaterial?stumpBarkMaterial:MakeMaterial("Natural stump bark",new Color(.38f,.29f,.18f));
        Material grain=MakeMaterial("Soft aged growth rings",new Color(.32f,.23f,.14f));
        Material stumpMoss=MakeMaterial("Stump moss mats",new Color(.24f,.31f,.13f));
        Material steel=MakeMaterial("Forged axe steel",new Color(.48f,.52f,.55f));steel.SetFloat("_Metallic",.45f);steel.SetFloat("_Smoothness",.45f);
        Material edge=MakeMaterial("Axe honed edge",new Color(.70f,.73f,.74f));edge.SetFloat("_Metallic",.62f);edge.SetFloat("_Smoothness",.58f);
        const int sides=40,levels=7;
        float Radius(float t,float a)
        {
            float core=t<.45f?Mathf.Lerp(.85f,.70f,t/.45f):Mathf.Lerp(.70f,.77f,(t-.45f)/.55f);
            float warp=.065f*Mathf.Sin(a*3+.4f)+.035f*Mathf.Cos(a*7)+.018f*Mathf.Sin(a*17+Mathf.Sin(t*3+a)*.3f);
            float buttress=.10f*Mathf.Pow(Mathf.Max(0,Mathf.Cos(a*7+.4f)),4)*(1-t)*(1-t);
            return core*(1+warp)+buttress;
        }
        float TopRipple(float a)=>.026f*Mathf.Sin(a*3+.4f)+.012f*Mathf.Sin(a*8)+.045f*Mathf.Sin(a);
        Vector3 Surface(float t,float a)
        {
            float radius=Radius(t,a);
            return origin+new Vector3(Mathf.Cos(a)*radius+.018f*Mathf.Sin(t*3),t*stumpHeight+Mathf.Pow(t,4)*TopRipple(a),Mathf.Sin(a)*radius+.018f*Mathf.Sin(t*2));
        }
        var barkVertices=new List<Vector3>();var barkNormals=new List<Vector3>();var barkUV=new List<Vector2>();var barkIndices=new List<int>();
        void BarkQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector2 ua,Vector2 ub,Vector2 uc,Vector2 ud,Vector3 outward)
        {
            Vector3 normal=Vector3.Cross(b-a,c-a);
            if(normal.sqrMagnitude<1e-12f)return;
            if(Vector3.Dot(normal,outward)<0){Vector3 point=b;b=d;d=point;Vector2 tex=ub;ub=ud;ud=tex;normal=-normal;}
            normal/=Mathf.Sqrt(normal.sqrMagnitude);
            int start=barkVertices.Count;barkVertices.AddRange(new[]{a,b,c,d});
            for(int i=0;i<4;i++)barkNormals.Add(normal);
            barkUV.AddRange(new[]{ua,ub,uc,ud});
            barkIndices.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
        }
        // The borrowed trunk atlas is sampled along a vertical bark strip, never the cottage boards.
        for(int level=0;level<levels-1;level++)for(int s=0;s<sides;s++)
        {
            float a=s*Mathf.PI*2/sides,b=(s+1f)*Mathf.PI*2/sides,t=level/(float)(levels-1),next=(level+1f)/(levels-1);
            float u0=.59f+.115f*(s%10)/10f,u1=.59f+.115f*((s%10)+1)/10f,v0=.10f+t*.78f,v1=.10f+next*.78f;
            BarkQuad(Surface(t,a),Surface(next,a),Surface(next,b),Surface(t,b),new Vector2(u0,v0),new Vector2(u0,v1),new Vector2(u1,v1),new Vector2(u1,v0),new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)));
        }
        // Asymmetric buttress roots taper into the ground, with rounded ridges instead of black strips.
        float[] rootAngles={.13f,1.02f,1.94f,2.85f,3.77f,4.69f,5.66f};
        for(int root=0;root<rootAngles.Length;root++)
        {
            float a=rootAngles[root];Vector3 radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),tangent=new Vector3(-radial.z,0,radial.x);
            float reach=1.075f+.055f*Mathf.Sin(root*2.17f);
            Vector3 RootPoint(float t,float cross)
            {
                float angle=cross*Mathf.PI;
                Vector3 center=origin+radial*Mathf.Lerp(.63f,reach,t)+tangent*(.025f*Mathf.Sin(t*Mathf.PI+root));
                center.y+=stumpHeight*(.41f+.045f*Mathf.Sin(root))*(1-t)*(1-t)+.018f;
                return center+tangent*(Mathf.Cos(angle)*Mathf.Lerp(.19f,.026f,t))+Vector3.up*(Mathf.Sin(angle)*Mathf.Lerp(stumpHeight*.095f,.015f,t));
            }
            for(int step=0;step<5;step++)for(int cross=0;cross<5;cross++)
            {
                float t=step/5f,next=(step+1)/5f,u=cross/5f,v=(cross+1)/5f;
                BarkQuad(RootPoint(t,u),RootPoint(next,u),RootPoint(next,v),RootPoint(t,v),new Vector2(.59f+u*.115f,.12f+t*.74f),new Vector2(.59f+u*.115f,.12f+next*.74f),new Vector2(.59f+v*.115f,.12f+next*.74f),new Vector2(.59f+v*.115f,.12f+t*.74f),Vector3.up+radial*.25f);
            }
        }
        var barkMesh=new Mesh{name="Natural stump bark and root flare",hideFlags=HideFlags.DontSave};
        barkMesh.SetVertices(barkVertices);barkMesh.SetNormals(barkNormals);barkMesh.SetUVs(0,barkUV);barkMesh.SetTriangles(barkIndices,0);barkMesh.RecalculateBounds();barkMesh.RecalculateTangents();resources.Add(barkMesh);
        var barkObject=new GameObject("Natural stump bark and roots");barkObject.hideFlags=HideFlags.DontSave;barkObject.transform.SetParent(stumpGroup,false);
        barkObject.AddComponent<MeshFilter>().sharedMesh=barkMesh;var barkRenderer=barkObject.AddComponent<MeshRenderer>();barkRenderer.sharedMaterial=bark;barkRenderer.shadowCastingMode=ShadowCastingMode.On;barkRenderer.receiveShadows=true;barkRenderer.lightProbeUsage=LightProbeUsage.BlendProbes;
        Vector3 top=origin+Vector3.up*(stumpHeight-.003f);
        Vector3 CutPoint(float radius,float a)
        {
            Vector3 edgePoint=Surface(1,a);Vector3 center=origin+new Vector3(.018f*Mathf.Sin(3),stumpHeight-.014f,.018f*Mathf.Sin(2));
            return Vector3.Lerp(center,edgePoint,radius);
        }
        Vector3 cutCenter=CutPoint(0,0);
        for(int s=0;s<sides;s++)Get(cut).Triangle(cutCenter,CutPoint(1,(s+1f)*Mathf.PI*2/sides),CutPoint(1,s*Mathf.PI*2/sides));
        for(int ring=1;ring<=9;ring++)for(int s=0;s<sides;s++)
        {
            if((s+ring*7)%37==0)continue;
            float a=s*Mathf.PI*2/sides,b=(s+1f)*Mathf.PI*2/sides;
            float ra=ring*.095f*(1+.026f*Mathf.Sin(a*3+ring*.7f)),rb=ring*.095f*(1+.026f*Mathf.Sin(b*3+ring*.7f));
            float width=ring%3==0?.012f:.007f;Vector3 lift=Vector3.up*.004f;
            Get(grain).Quad(CutPoint(ra,a)+lift,CutPoint(rb,b)+lift,CutPoint(rb+width,b)+lift,CutPoint(ra+width,a)+lift);
        }
        // Thin, jagged colonies follow the trunk surface and broken rim; no oval moss stickers.
        for(int patch=0;patch<11;patch++)
        {
            float angle=patch*2.39996f+.2f,t=.17f+.65f*Mathf.PerlinNoise(patch*.71f,3.8f);
            float spread=.16f+.08f*Mathf.PerlinNoise(patch,8.3f),rise=.055f+.08f*Mathf.PerlinNoise(patch,2.4f);
            Vector3 center=Surface(t,angle)+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.009f;
            Vector3 MossPoint(int corner)
            {
                corner%=11;
                float theta=corner*Mathf.PI*2/11,wobble=.71f+.29f*Mathf.Sin(corner*2.37f+patch)*Mathf.Sin(corner*1.31f+patch*.8f);
                float a=angle+Mathf.Cos(theta)*spread*wobble,y=Mathf.Clamp01(t+Mathf.Sin(theta)*rise*wobble);
                return Surface(y,a)+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.010f;
            }
            for(int corner=0;corner<11;corner++)Get(stumpMoss).Triangle(center,MossPoint(corner+1),MossPoint(corner));
        }
        for(int patch=0;patch<6;patch++)
        {
            float a=patch*1.09f+.22f,r=.73f+.06f*Mathf.Sin(patch*2.1f);Vector3 center=CutPoint(r,a)+Vector3.up*.009f;
            Vector3 PatchPoint(int corner)
            {
                corner%=9;
                float theta=corner*Mathf.PI*2/9,w=.075f*(.7f+.3f*Mathf.Sin(corner*2.4f+patch));
                float rr=Mathf.Clamp01(r+Mathf.Cos(theta)*w),aa=a+Mathf.Sin(theta)*(.14f+.025f*Mathf.Sin(corner));
                return CutPoint(rr,aa)+Vector3.up*.010f;
            }
            for(int corner=0;corner<9;corner++)Get(stumpMoss).Triangle(center,PatchPoint(corner+1),PatchPoint(corner));
        }
        Matrix4x4 axe=Matrix4x4.TRS(top+new Vector3(.10f,-.035f,-.04f),Quaternion.Euler(0,-18,-8),Vector3.one);
        Vector2[] outline={new Vector2(-.43f,-.06f),new Vector2(.13f,.025f),new Vector2(.10f,.33f),new Vector2(-.04f,.39f),new Vector2(-.16f,.17f),new Vector2(-.38f,.12f)};
        for(int i=0;i<outline.Length;i++)
        {
            int next=(i+1)%outline.Length;Vector2 a=outline[i],b=outline[next];
            Vector3 af=axe.MultiplyPoint3x4(new Vector3(a.x,a.y,-.055f)),bf=axe.MultiplyPoint3x4(new Vector3(b.x,b.y,-.055f));
            Vector3 ab=axe.MultiplyPoint3x4(new Vector3(a.x,a.y,.055f)),bb=axe.MultiplyPoint3x4(new Vector3(b.x,b.y,.055f));
            Get(i==0?edge:steel).Quad(af,bf,bb,ab);
            Get(steel).Triangle(axe.MultiplyPoint3x4(new Vector3(-.12f,.16f,-.055f)),bf,af);
            Get(steel).Triangle(axe.MultiplyPoint3x4(new Vector3(-.12f,.16f,.055f)),ab,bb);
            if(i==0)Get(edge).Quad(af,bf,axe.MultiplyPoint3x4(new Vector3(b.x,b.y+.026f,-.056f)),axe.MultiplyPoint3x4(new Vector3(a.x,a.y+.026f,-.056f)));
        }
        Vector3 handleA=axe.MultiplyPoint3x4(new Vector3(.07f,.24f,0)),handleB=axe.MultiplyPoint3x4(new Vector3(.56f,.67f,0)),handleC=axe.MultiplyPoint3x4(new Vector3(1.09f,.91f,0));
        Get(wood).Tube(handleA,handleB,.045f,.042f,10);Get(wood).Tube(handleB,handleC,.042f,.052f,10);
        for(int i=0;i<7;i++){float t=.62f+i*.05f;Vector3 a=Vector3.Lerp(handleB,handleC,t),b=Vector3.Lerp(handleB,handleC,t+.026f);Get(bark).Tube(a,b,.055f,.055f,10);}
        var collider=new GameObject("Stump collision");collider.transform.SetParent(stumpGroup,false);collider.transform.localPosition=origin+Vector3.up*(stumpHeight*.5f);
        var box=collider.AddComponent<BoxCollider>();box.size=new Vector3(1.62f,stumpHeight,1.62f);
    }

    private float Next() => (float)random.NextDouble();
    private Geometry Get(Material material)
    {
        if (!batches.TryGetValue(material, out Geometry builder))
        {
            builder = new Geometry();
            batches.Add(material, builder);
        }
        return builder;
    }
    private void FlushBatches(Transform parent, string prefix)
    {
        foreach (var entry in batches)
        {
            if (entry.Value.VertexCount == 0) continue;
            var go = new GameObject(prefix + " - " + entry.Key.name);
            go.transform.SetParent(parent, false);
            Mesh mesh = entry.Value.ToMesh(go.name);
            resources.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = entry.Key;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            // Use baked local probes if supplied later, otherwise Unity supplies
            // the scene ambient probe. The scene's SH lighting must still be initialized.
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
        }
        batches.Clear();
    }
    public void Clear()
    {
        if (generated != null) { generated.SetActive(false); Dispose(generated); }
        generated = null;
        cottage = null;
        foreach (var resource in resources) if (resource != null) Dispose(resource);
        resources.Clear();
        batches.Clear();
    }
    private static void Dispose(UnityEngine.Object resource)
    {
        if (Application.isPlaying) Destroy(resource); else DestroyImmediate(resource);
    }

    public sealed class Geometry
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector2> edgeData = new List<Vector2>();
        private void FillSurfaceChannels()
        {
            while(colors.Count<vertices.Count){colors.Add(Color.white);edgeData.Add(Vector2.one);}
        }
        public int SurfaceVertex(Vector3 point,Vector3 normal,Vector2 uv,float edge,float variation)
        {
            FillSurfaceChannels();
            int i=vertices.Count;
            vertices.Add(point);normals.Add(normal);uvs.Add(uv);
            colors.Add(new Color(1,1,1,edge));edgeData.Add(new Vector2(edge,variation));
            return i;
        }
        public void SurfaceTriangle(int a,int b,int c)
        {
            Vector3 area=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
            if(area.sqrMagnitude<1e-18f)return;
            if(Vector3.Dot(area,normals[a]+normals[b]+normals[c])<0){int swap=b;b=c;c=swap;}
            indices.Add(a);indices.Add(b);indices.Add(c);
        }
        public int VertexCount => vertices.Count;
        public void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            int start = vertices.Count;
            Vector3 normal = Vector3.Cross(b-a,c-a).normalized;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
            uvs.Add(new Vector2(0,0)); uvs.Add(new Vector2(0,1)); uvs.Add(new Vector2(1,0));
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int start = vertices.Count;
            Vector3 normal = Vector3.Cross(b-a,c-a);
            if (normal.sqrMagnitude < 1e-10f) normal = Vector3.Cross(c-a,d-a);
            if (normal.sqrMagnitude < 1e-10f) return;
            normal.Normalize();
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for(int i=0;i<4;i++) normals.Add(normal);
            float u=Vector3.Distance(a,b)*.50f, v=Vector3.Distance(a,d)*.50f;
            uvs.Add(Vector2.zero);uvs.Add(new Vector2(u,0));uvs.Add(new Vector2(u,v));uvs.Add(new Vector2(0,v));
            indices.Add(start);indices.Add(start+1);indices.Add(start+2);indices.Add(start);indices.Add(start+2);indices.Add(start+3);
        }
        public void Box(Matrix4x4 m)
        {
            Vector3 p0=m.MultiplyPoint3x4(new Vector3(-.5f,-.5f,-.5f));
            Vector3 p1=m.MultiplyPoint3x4(new Vector3(.5f,-.5f,-.5f));
            Vector3 p2=m.MultiplyPoint3x4(new Vector3(.5f,.5f,-.5f));
            Vector3 p3=m.MultiplyPoint3x4(new Vector3(-.5f,.5f,-.5f));
            Vector3 p4=m.MultiplyPoint3x4(new Vector3(-.5f,-.5f,.5f));
            Vector3 p5=m.MultiplyPoint3x4(new Vector3(.5f,-.5f,.5f));
            Vector3 p6=m.MultiplyPoint3x4(new Vector3(.5f,.5f,.5f));
            Vector3 p7=m.MultiplyPoint3x4(new Vector3(-.5f,.5f,.5f));
            Quad(p0,p3,p2,p1);Quad(p5,p6,p7,p4);Quad(p4,p7,p3,p0);Quad(p1,p2,p6,p5);Quad(p3,p7,p6,p2);Quad(p4,p0,p1,p5);
        }
        public void Slab(Vector3[] p)
        {
            Quad(p[0],p[3],p[2],p[1]);Quad(p[4],p[5],p[6],p[7]);
            Quad(p[0],p[1],p[5],p[4]);Quad(p[3],p[7],p[6],p[2]);
            Quad(p[0],p[4],p[7],p[3]);Quad(p[1],p[2],p[6],p[5]);
        }
        public void Tube(Vector3 a,Vector3 b,float radiusA,float radiusB,int sides=10)
        {
            Quaternion frame=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);
            for(int s=0;s<sides;s++)
            {
                float aa=s*Mathf.PI*2/sides,ab=(s+1f)*Mathf.PI*2/sides;
                Vector3 na=frame*new Vector3(Mathf.Cos(aa),0,Mathf.Sin(aa)),nb=frame*new Vector3(Mathf.Cos(ab),0,Mathf.Sin(ab));
                Quad(a+na*radiusA,b+na*radiusB,b+nb*radiusB,a+nb*radiusA);
                Triangle(a,a+na*radiusA,a+nb*radiusA);Triangle(b,b+nb*radiusB,b+na*radiusB);
            }
        }
        public void Rock(Vector3 center, Vector3 scale, int seed)
        {
            // Subdivided icosahedra have no degenerate polar faces. An old latitude
            // mesh duplicated its north-pole vertices and generated zero normals.
            float t=(1f+Mathf.Sqrt(5f))*.5f;
            Vector3[] p={new Vector3(-1,t,0),new Vector3(1,t,0),new Vector3(-1,-t,0),new Vector3(1,-t,0),
                new Vector3(0,-1,t),new Vector3(0,1,t),new Vector3(0,-1,-t),new Vector3(0,1,-t),
                new Vector3(t,0,-1),new Vector3(t,0,1),new Vector3(-t,0,-1),new Vector3(-t,0,1)};
            int[] triangles={0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,
                3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
            for(int i=0;i<p.Length;i++) p[i].Normalize();
            for(int i=0;i<triangles.Length;i+=3)
                RockFace(p[triangles[i]],p[triangles[i+1]],p[triangles[i+2]],center,scale,seed,1);
        }
        private void RockFace(Vector3 da,Vector3 db,Vector3 dc,Vector3 center,Vector3 scale,int seed,int subdivisions)
        {
            if(subdivisions>0)
            {
                Vector3 ab=(da+db).normalized,bc=(db+dc).normalized,ca=(dc+da).normalized;
                RockFace(da,ab,ca,center,scale,seed,subdivisions-1);
                RockFace(db,bc,ab,center,scale,seed,subdivisions-1);
                RockFace(dc,ca,bc,center,scale,seed,subdivisions-1);
                RockFace(ab,bc,ca,center,scale,seed,subdivisions-1);
                return;
            }
            Vector3 a=RockPoint(da,center,scale,seed),b=RockPoint(db,center,scale,seed),c=RockPoint(dc,center,scale,seed);
            Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
            Vector3 avg=(a+b+c)/3f-center;
            if(Vector3.Dot(normal,avg)<0f){Vector3 swap=b;b=c;c=swap;swap=db;db=dc;dc=swap;normal=-normal;}
            int axis=Mathf.Abs(normal.x)>Mathf.Abs(normal.y)?0:1;
            if(Mathf.Abs(normal.z)>(axis==0?Mathf.Abs(normal.x):Mathf.Abs(normal.y))) axis=2;
            int start=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            normals.Add(EllipsoidNormal(da,scale));normals.Add(EllipsoidNormal(db,scale));normals.Add(EllipsoidNormal(dc,scale));
            // Dominant-axis world mapping has no spherical pole swirl and does not
            // restart the full cobble texture on every tiny polygon.
            uvs.Add(RockUV(a,axis));uvs.Add(RockUV(b,axis));uvs.Add(RockUV(c,axis));
            indices.Add(start);indices.Add(start+1);indices.Add(start+2);
        }
        private static Vector3 RockPoint(Vector3 direction,Vector3 center,Vector3 scale,int seed)
        {
            float wobble=1f+.12f*Mathf.Sin(direction.x*5.7f+direction.z*8.3f+seed*.123f)*Mathf.Cos(direction.y*6.4f+seed*.017f);
            return center+Vector3.Scale(direction*wobble,scale);
        }
        private static Vector3 EllipsoidNormal(Vector3 direction,Vector3 scale)
        {
            return new Vector3(direction.x/scale.x,direction.y/scale.y,direction.z/scale.z).normalized;
        }
        private static Vector2 RockUV(Vector3 point,int axis)
        {
            return (axis==0?new Vector2(point.z,point.y):axis==1?new Vector2(point.x,point.z):new Vector2(point.x,point.y))*.55f;
        }
        public Mesh ToMesh(string label)
        {
            var mesh=new Mesh {name=label,hideFlags=HideFlags.DontSave,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            FillSurfaceChannels();
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.SetColors(colors);mesh.SetUVs(1,edgeData);mesh.SetTriangles(indices,0);
            mesh.RecalculateBounds();mesh.RecalculateTangents();
            return mesh;
        }
    }
}
