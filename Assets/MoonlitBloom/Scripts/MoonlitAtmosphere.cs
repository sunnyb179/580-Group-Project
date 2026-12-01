using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>A lightweight sky and local atmosphere for the moonlit valley; owns all generated resources.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class MoonlitAtmosphere : MonoBehaviour
{
    public MoonlitValley valley;
    public Material skyMaterial;
    public Material mistMaterial;
    public Material glowMaterial;
    public bool includeWoodland = true;
    public Vector2 gladeCenter = new Vector2(185, 181);
    [Range(0, 31)] public int effectsLayer;
    [Tooltip("World-space direction TO the moon. A directional light should face the opposite direction.")]
    public Vector3 moonDirection = new Vector3(.38f, .50f, .78f);
    [Range(.25f, 2f)] public float skyExposure = 1f;
    [Range(0, 20)] public int mistPatchCount = 0;
    [Range(0f, .5f)] public float mistOpacity = .18f;
    public Color mistColor = new Color(.40f, .37f, .55f);
    public Color mistHighColor = new Color(.57f, .43f, .58f);
    [Range(0, 320)] public int fireflyCount = 144;
    [Range(.3f, 3f)] public float fireflyBrightness = 1.25f;
    public int seed = 58091;
    [SerializeField, HideInInspector] private bool firefliesVisible = true;
    private readonly List<MeshRenderer> fireflyRenderers = new List<MeshRenderer>(5);
    public bool FirefliesVisible {
        get => firefliesVisible;
        set {
            if (firefliesVisible == value) return;
            firefliesVisible = value;
            for (int i = 0; i < fireflyRenderers.Count; i++)
                if (fireflyRenderers[i]) fireflyRenderers[i].enabled = value;
        }
    }
    public int FireflyRendererCount => fireflyRenderers.Count;
    public int VisibleFireflyRendererCount {
        get {
            int count = 0;
            for (int i = 0; i < fireflyRenderers.Count; i++)
                if (fireflyRenderers[i] && fireflyRenderers[i].enabled && fireflyRenderers[i].gameObject.activeInHierarchy) count++;
            return count;
        }
    }

    private readonly List<UnityEngine.Object> resources = new List<UnityEngine.Object>();
    [NonSerialized] private GameObject generated;
    [NonSerialized] private Material runtimeSky;
    [NonSerialized] private Material previousSky;
    [NonSerialized] private Material runtimeMist;
    [NonSerialized] private Material runtimeGlow;
    private bool rebuildRequested;
    private Vector3 appliedMoon;
    private float appliedExposure = -1f;
    private float appliedMist = -1f;
    private float appliedGlow = -1f;
    private Color appliedMistColor, appliedMistHighColor;

    private static readonly int MoonDirectionId = Shader.PropertyToID("_MoonDirection");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int BrightnessId = Shader.PropertyToID("_Brightness");

    private void OnEnable() => Rebuild();
    private void OnDisable() => Clear();
    private void OnValidate() => rebuildRequested = true;

    private void Update()
    {
        if (rebuildRequested)
        {
            rebuildRequested = false;
            Rebuild();
        }
        ApplyParameters();
    }

    [ContextMenu("Rebuild moonlit atmosphere")]
    public void Rebuild()
    {
        Clear();
        rebuildRequested = false;
        if (valley == null || !isActiveAndEnabled) return;

        generated = new GameObject("Generated Moonlit Atmosphere");
        generated.hideFlags = HideFlags.HideAndDontSave;
        generated.transform.SetParent(transform, false);

        runtimeSky = CreateMaterial(skyMaterial, "Moonlit Bloom/Night Sky", "Moonlit Sky (runtime)");
        runtimeMist = CreateMaterial(mistMaterial, "Moonlit Bloom/Valley Mist", "Valley Mist (runtime)");
        runtimeGlow = CreateMaterial(glowMaterial, "Moonlit Bloom/Firefly Glow", "Firefly Glow (runtime)");
        if (runtimeSky != null)
        {
            previousSky = RenderSettings.skybox;
            RenderSettings.skybox = runtimeSky;
        }
        ApplyParameters();

        var random = new System.Random(seed);
        if (runtimeMist != null && mistPatchCount > 0) BuildMist(random);
        if (runtimeGlow != null && fireflyCount > 0) BuildFireflies(random);
    }

    private Material CreateMaterial(Material source, string shaderName, string label)
    {
        Shader shader = source != null ? source.shader : Shader.Find(shaderName);
        if (shader == null) return null;
        var material = source != null ? new Material(source) : new Material(shader);
        material.name = label;
        material.hideFlags = HideFlags.HideAndDontSave;
        resources.Add(material);
        return material;
    }

    private void ApplyParameters()
    {
        Vector3 direction = moonDirection.sqrMagnitude > .0001f
            ? moonDirection.normalized : new Vector3(.38f, .5f, .78f).normalized;
        if (runtimeSky != null && ((direction - appliedMoon).sqrMagnitude > .000001f || appliedExposure != skyExposure))
        {
            runtimeSky.SetVector(MoonDirectionId, new Vector4(direction.x, direction.y, direction.z, 0));
            runtimeSky.SetFloat(ExposureId, skyExposure);
            appliedMoon = direction;
            appliedExposure = skyExposure;
        }
        if (runtimeMist != null && (appliedMist != mistOpacity || appliedMistColor != mistColor || appliedMistHighColor != mistHighColor))
        {
            runtimeMist.SetFloat(OpacityId, mistOpacity);
            runtimeMist.SetColor("_MistColor", mistColor);
            runtimeMist.SetColor("_HighMistColor", mistHighColor);
            appliedMist = mistOpacity;
            appliedMistColor = mistColor; appliedMistHighColor = mistHighColor;
        }
        if (runtimeGlow != null && appliedGlow != fireflyBrightness)
        {
            runtimeGlow.SetFloat(BrightnessId, fireflyBrightness);
            appliedGlow = fireflyBrightness;
        }
    }

    private Vector3 LocalPosition(float x, float y, float z)
        => transform.InverseTransformPoint(valley.transform.TransformPoint(new Vector3(x, y, z)));

    private void BuildMist(System.Random random)
    {
        // Each patch is only two softly feathered crossing ribbons, not a stack of full-screen planes.
        int count = Mathf.Clamp(mistPatchCount, 0, 20);
        for (int i = 0; i < count; i++)
        {
            int creekCount = includeWoodland ? Mathf.Max(1, count / 3) : count;
            bool woodland = i >= creekCount;
            int woodlandLayer = (i - creekCount + 5) % 5;
            float z = Mathf.Lerp(48, 148, (i + .25f) / creekCount);
            z += Range(random, -3f, 3f);
            float x = valley.CreekX(z) + Range(random, -4f, 4f);
            if (woodland)
            {
                // Separate trail, clearing edge, middle trees, and back trees in depth.
                // Keeping all patches on the same clearing floor hid them behind flowers.
                Vector2 anchor = woodlandLayer == 0 ? new Vector2(158, 140) :
                    gladeCenter + (woodlandLayer == 1 ? new Vector2(-12, 3) :
                    woodlandLayer == 2 ? new Vector2(2, 20) :
                    woodlandLayer == 3 ? new Vector2(-4, 35) : new Vector2(14, 9));
                x = anchor.x + Range(random, -3, 3);
                z = anchor.y + Range(random, -3, 3);
            }
            float depthScale = Mathf.Lerp(.8f, 1.15f, (float)i / Mathf.Max(1, count - 1));
            bool backTrees = woodland && woodlandLayer >= 2;
            float y = woodland ? valley.Height(x,z) + Range(random, backTrees ? 2.6f : 1.5f, backTrees ? 3.8f : 2.4f)
                : valley.WaterHeight(z) + Range(random, .55f, 1.1f);
            float width = Range(random, woodland ? 24f : 18f, woodland ? 34f : 26f) * depthScale;
            float height = Range(random, woodland ? 5f : 2.2f, woodland ? 7f : 3.7f) * depthScale;
            // Concentrate extra extinction in middle/back trees, preserving the clear foreground.
            float forestDensity = backTrees ? (woodlandLayer == 3 ? 1.9f : 1.7f) : woodland ? 1.2f : 1f;
            Vector3 center = LocalPosition(x, y, z);
            var vertices = new List<Vector3>(8);
            var uv = new List<Vector2>(8);
            var colors = new List<Color>(8);
            var triangles = new List<int>(12);
            for (int cross = 0; cross < 2; cross++)
            {
                float angle = (cross == 0 ? 35f : 125f) * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * width * .5f;
                Vector3 up = Vector3.up * height;
                int index = vertices.Count;
                vertices.Add(center - side - up * .28f);
                vertices.Add(center + side - up * .28f);
                vertices.Add(center + side + up * .72f);
                vertices.Add(center - side + up * .72f);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0));
                uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                // R chooses a cool-lilac / dusty-rose mix per patch. This adds depth without
                // another material or a stack of full-screen colored planes.
                float hue = woodland ? Range(random, .30f, .78f) : Range(random, .05f, .28f);
                var color = new Color(hue, 1, 1, forestDensity * (cross == 0 ? 1f : .62f));
                for (int j = 0; j < 4; j++) colors.Add(color);
                triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 1);
                triangles.Add(index); triangles.Add(index + 3); triangles.Add(index + 2);
            }
            var mesh = new Mesh { name = "Low mist ribbon " + i, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            resources.Add(mesh);
            MakeRenderer("Creek mist " + i, mesh, runtimeMist);
        }
    }

    private void BuildFireflies(System.Random random)
    {
        // Three local meshes keep culling useful. Flight and twinkling run entirely in the vertex shader.
        int groups = includeWoodland ? 5 : 3;
        int total = Mathf.Clamp(fireflyCount, 0, 320);
        for (int group = 0; group < groups; group++)
        {
            int count = total / groups + (group < total % groups ? 1 : 0);
            if (count == 0) continue;
            var vertices = new List<Vector3>(count * 4);
            var uv = new List<Vector2>(count * 4);
            var motion = new List<Vector4>(count * 4);
            var colors = new List<Color>(count * 4);
            var triangles = new List<int>(count * 6);
            for (int i = 0; i < count; i++)
            {
                float z = includeWoodland ? Range(random, 22 + Mathf.Min(group,1)*36, 56 + Mathf.Min(group,1)*36)
                    : Mathf.Lerp(valley.size*.035f,valley.size*.86f,(group+(float)random.NextDouble())/groups);
                float side = random.NextDouble() < .5 ? -1f : 1f;
                float x = valley.CreekX(z) + side * (valley.HalfWidth(z) + Range(random, .9f, 12f));
                if (includeWoodland && group >= 2)
                {
                    Vector2 p;
                    if (group == 4)
                    {
                        float a=Range(random,0,Mathf.PI*2),r=Range(random,.35f,.88f);
                        p=gladeCenter+new Vector2(Mathf.Cos(a)*25*r,Mathf.Sin(a)*29*r);
                    }
                    else p=(group==2?new Vector2(148,117):new Vector2(169,149))
                        +new Vector2(Range(random,-8,8),Range(random,-10,10));
                    x=p.x;z=p.y;
                }
                x = Mathf.Clamp(x, 2, valley.size - 2);
                float y = valley.Height(x, z) + Range(random, .45f, 2.5f);
                Vector3 center = LocalPosition(x, y, z);
                Vector4 data = new Vector4(Range(random, 0, 30), Range(random, .45f, 1.3f),
                    Range(random, .045f, .095f), Range(random, .65f, 1.5f));
                Color color = Color.Lerp(new Color(1f, .70f, .19f, 1f), new Color(.91f, 1f, .53f, 1f),
                    Range(random, 0, .50f));
                int index = vertices.Count;
                for (int j = 0; j < 4; j++) { vertices.Add(center); motion.Add(data); colors.Add(color); }
                uv.Add(new Vector2(-1, -1)); uv.Add(new Vector2(1, -1));
                uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(-1, 1));
                triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 1);
                triangles.Add(index); triangles.Add(index + 3); triangles.Add(index + 2);
            }
            var mesh = new Mesh { name = "Firefly cluster " + group, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetUVs(1, motion);
            mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(4f); // Covers animated flight as well as camera-facing quad expansion.
            mesh.bounds = bounds;
            resources.Add(mesh);
            var renderer = MakeRenderer("Fireflies " + group, mesh, runtimeGlow);
            fireflyRenderers.Add(renderer); renderer.enabled = firefliesVisible;
        }
    }

    private MeshRenderer MakeRenderer(string label, Mesh mesh, Material material)
    {
            var child = new GameObject(label) { hideFlags = HideFlags.HideAndDontSave, layer = Mathf.Clamp(effectsLayer,0,31) };
        child.transform.SetParent(generated.transform, false);
        child.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = child.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return renderer;
    }

    public void Clear()
    {
        fireflyRenderers.Clear();
        if (runtimeSky != null && RenderSettings.skybox == runtimeSky) RenderSettings.skybox = previousSky;
        if (generated != null)
        {
            generated.SetActive(false);
            Dispose(generated);
        }
        generated = null;
        foreach (UnityEngine.Object resource in resources) if (resource != null) Dispose(resource);
        resources.Clear();
        runtimeSky = null; runtimeMist = null; runtimeGlow = null; previousSky = null;
        appliedMoon = Vector3.zero;
        appliedExposure = appliedMist = appliedGlow = -1f;
    }

    private static float Range(System.Random random, float min, float max)
        => Mathf.Lerp(min, max, (float)random.NextDouble());

    private static void Dispose(UnityEngine.Object value)
    {
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
