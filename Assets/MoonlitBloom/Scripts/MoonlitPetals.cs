using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Small curved flower petals, lit as real surfaces and animated entirely on the GPU.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MoonlitPetals : MonoBehaviour
{
    public MoonlitValley valley;
    public Material petalMaterial;
    public bool includeWoodland = true;
    public Vector2 gladeCenter = new Vector2(185, 181);
    [Range(0, 140)] public int petalCount = 110;
    [Range(.035f, .16f)] public float petalSize = .085f;
    [Range(.1f, 1.6f)] public float motionSpeed = .65f;
    [Range(.1f, 2f)] public float driftDistance = .8f;
    public int seed = 58217;
    public int InstanceCount { get; private set; }
    public int DrawMeshCount { get; private set; }

    [SerializeField, HideInInspector] private bool petalsVisible = true;
    public bool PetalsVisible
    {
        get => petalsVisible;
        set
        {
            petalsVisible = value;
            if (generated != null && generated.activeSelf != value)
                generated.SetActive(value);
        }
    }

    private GameObject generated;
    private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
    private bool rebuildPending;

    // Rounded, tapered, curled outline. These are actual vertices, not a glowing billboard texture.
    private static readonly Vector3[] Outline =
    {
        new Vector3(0,-.55f,0), new Vector3(-.18f,-.37f,.01f), new Vector3(-.35f,-.10f,.02f),
        new Vector3(-.48f,.18f,.06f), new Vector3(-.42f,.42f,.11f), new Vector3(-.23f,.55f,.14f),
        new Vector3(0,.58f,.16f), new Vector3(.24f,.54f,.14f), new Vector3(.43f,.41f,.10f),
        new Vector3(.47f,.17f,.05f), new Vector3(.34f,-.12f,.01f), new Vector3(.16f,-.38f,0)
    };

    private void OnEnable() => Rebuild();
    private void OnDisable() => Clear();
    private void OnValidate() => rebuildPending = true;
    private void Update()
    {
        if (!rebuildPending) return;
        rebuildPending = false;
        Rebuild();
    }

    [ContextMenu("Rebuild drifting petals")]
    public void Rebuild()
    {
        Clear();
        rebuildPending = false;
        if (valley == null || !isActiveAndEnabled || petalCount <= 0) return;
        Shader shader = petalMaterial != null ? petalMaterial.shader : Shader.Find("Moonlit Bloom/Drifting Petals");
        if (shader == null) return;
        var material = petalMaterial != null ? new Material(petalMaterial) : new Material(shader);
        material.name = "Lit drifting petals (runtime)";
        material.hideFlags = HideFlags.DontSave;
        material.SetFloat("_MotionSpeed", motionSpeed);
        material.SetFloat("_DriftDistance", driftDistance);
        owned.Add(material);
        generated = new GameObject("Drifting Petals (generated)") { hideFlags = HideFlags.DontSave };
        generated.transform.SetParent(valley.transform, false);
        generated.SetActive(petalsVisible);

        var random = new System.Random(seed);
        int total = Mathf.Clamp(petalCount, 0, 140);
        int groups = includeWoodland ? 5 : 3;
        int assigned=0;
        for (int group = 0; group < groups; group++)
        {
            int weight=group==0?14:group==1?12:group==2?14:20;
            int count=includeWoodland?(group==4?total-assigned:Mathf.RoundToInt(total*weight*.01f))
                :total/groups+(group<total%groups?1:0);
            assigned+=count;
            if (count == 0) continue;
            var positions = new List<Vector3>(count * 13);
            var normals = new List<Vector3>(count * 13);
            var uv = new List<Vector2>(count * 13);
            var offsets = new List<Vector4>(count * 13);
            var motion = new List<Vector4>(count * 13);
            var colors = new List<Color>(count * 13);
            var triangles = new List<int>(count * 36);
            int placed = 0;
            for (int attempt = 0; attempt < count * 10 && placed < count; attempt++)
            {
                // Two loose plumes per spatial group leave gaps instead of covering the whole meadow in confetti.
                float anchorZ = 33f + group * 25f + (random.NextDouble() < .5 ? 0 : 11f);
                float z = anchorZ + Range(random, -5f, 5f);
                float side = random.NextDouble() < .5 ? -1 : 1;
                float x = valley.CreekX(z) + side * (valley.HalfWidth(z) + Range(random, 2.8f, 7.8f));
                if (includeWoodland && group >= 2)
                {
                    Vector2 p;
                    if(group==4)
                    {
                        float a=Range(random,0,Mathf.PI*2),r=Range(random,.12f,.70f);
                        p=gladeCenter+new Vector2(Mathf.Cos(a)*25*r,Mathf.Sin(a)*29*r);
                    }
                    else p=(group==2?new Vector2(150,118):new Vector2(170,150))
                        +new Vector2(Range(random,-7,7),Range(random,-7,7));
                    x=p.x;z=p.y;
                    if ((p-MoonlitLayout.StumpCenter).sqrMagnitude<10) continue;
                }
                if (new Vector2(x - valley.cottageXZ.x, z - valley.cottageXZ.y).sqrMagnitude < 49) continue;
                if (Mathf.Abs(z - valley.bridgeZ) < 3.5f && Mathf.Abs(x - valley.CreekX(z)) < valley.HalfWidth(z) + 5) continue;
                // Large flowers reach head height: keep a few readable petals above their crowns.
                float airHeight=includeWoodland&&group>=2?Range(random,1.55f,3.5f):Range(random,1.1f,2.5f);
                Vector3 center = new Vector3(x, valley.Height(x, z) + airHeight, z);
                float size = petalSize * Range(random, .65f, 1.25f);
                float width = Range(random, .65f, .95f);
                float phase = Range(random, 0, Mathf.PI * 2);
                Vector4 flight = new Vector4(Range(random, .65f, 1.35f), Range(random, .5f, 1.1f), Range(random, .2f, .55f), phase * 2.37f);
                double choice = random.NextDouble();
                Color color = choice < .50 ? new Color(.72f, .64f, .91f)
                    : choice < .94 ? new Color(.93f, .94f, .97f) : new Color(.91f, .71f, .79f);
                int first = positions.Count;
                AppendVertex(center, new Vector3(0, .04f, -.015f), size, width, phase, flight, color,
                    positions, normals, uv, offsets, motion, colors);
                for (int i = 0; i < Outline.Length; i++)
                    AppendVertex(center, Outline[i], size, width, phase, flight, color,
                        positions, normals, uv, offsets, motion, colors);
                for (int i = 0; i < Outline.Length; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + 1 + (i + 1) % Outline.Length);
                    triangles.Add(first + 1 + i);
                }
                placed++;
                InstanceCount++;
            }
            if (placed == 0) continue;
            var mesh = new Mesh { name = "Curved petals " + group, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uv);
            mesh.SetUVs(1, offsets); mesh.SetUVs(2, motion); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(driftDistance * 2.8f + 1.6f);
            mesh.bounds = bounds;
            owned.Add(mesh);
            var go = new GameObject("Petal plume " + group);
            go.transform.SetParent(generated.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            DrawMeshCount++;
        }
    }

    private static void AppendVertex(Vector3 center, Vector3 shape, float size, float width, float phase,
        Vector4 flight, Color color, List<Vector3> positions, List<Vector3> normals, List<Vector2> uv,
        List<Vector4> offsets, List<Vector4> motion, List<Color> colors)
    {
        positions.Add(center);
        normals.Add(new Vector3(-shape.x * .3f, -.12f, 1).normalized);
        uv.Add(new Vector2(shape.x + .5f, (shape.y + .55f) / 1.13f));
        offsets.Add(new Vector4(shape.x * size * width, shape.y * size, shape.z * size, phase));
        motion.Add(flight);
        colors.Add(color);
    }

    public void Clear()
    {
        if (generated != null) { generated.SetActive(false); Dispose(generated); }
        generated = null;
        foreach (UnityEngine.Object item in owned) if (item != null) Dispose(item);
        owned.Clear();
        InstanceCount = DrawMeshCount = 0;
    }

    private static float Range(System.Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    private static void Dispose(UnityEngine.Object value)
    { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
}
