using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Deterministic, geometric creek-bank ecology, combined by surface and spatial zone.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MoonlitEcology : MonoBehaviour
{
    public MoonlitValley valley;
    public Material stoneMaterial;
    public Material woodMaterial;
    public Material mossMaterial;
    public Material leafMaterial;
    public Material soilMaterial;
    [Range(0, 2)] public float hillsideDetail = 1;
    [Range(20, 140)] public int fernClusters = 140;
    [Range(80, 400)] public int pebbleCount = 280;
    [Range(4, 20)] public int mossyBoulderCount = 12;
    [Range(2, 8)] public int fallenLogCount = 5;
    [Range(4, 30)] public int mushroomClusters = 18;
    [Range(0, 32)] public int hillsideGroups = 14;
    [Range(0, 200)] public int woodlandFernCount = 180;
    [Range(0, 20)] public int woodlandRockCount = 12;
    public int seed = 58103;
    public Color fernColor = new Color(.22f, .37f, .17f);
    public Color mossColor = new Color(.29f, .39f, .16f);
    public int TriangleCount { get; private set; }
    public int DrawMeshCount { get; private set; }
    public int FernCount { get; private set; }
    public int PebbleCount { get; private set; }
    public int BoulderCount { get; private set; }
    public int LogCount { get; private set; }
    public int HillsideGroupCount { get; private set; }
    public int TallFernCount { get; private set; }
    public int WoodlandFernCount { get; private set; }
    public int WoodlandRockCount { get; private set; }

    private const float SectorSize = 40;
    private const int SurfaceCount = 6;
    private const int Stone = 0, Bark = 1, Moss = 2, Fern = 3, Endgrain = 4, Soil = 5;
    private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
    private readonly List<Vector2> treeCenters = new List<Vector2>();
    private readonly List<Vector2> fernCenters = new List<Vector2>();
    private readonly List<Vector2> largeCenters = new List<Vector2>();
    private readonly List<Vector3> stoneFootprints = new List<Vector3>();
    private readonly List<Vector2> woodlandRocks = new List<Vector2>();
    private GameObject generated;
    private Dictionary<Vector2Int, Geometry[]> geometry;
    private readonly Dictionary<Vector2Int, Transform> sectorParents = new Dictionary<Vector2Int, Transform>();
    private bool rebuildPending;

    private sealed class Geometry
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uv = new List<Vector2>();
        public readonly List<int> Indices = new List<int>();

        public int Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            int result = Positions.Count;
            Positions.Add(position); Normals.Add(normal.normalized); Uv.Add(uv);
            return result;
        }

        public void Triangle(int a, int b, int c)
        {
            Vector3 area = Vector3.Cross(Positions[b] - Positions[a], Positions[c] - Positions[a]);
            if (area.sqrMagnitude < 1e-13f) return;
            // Normals declare the intended outside. This keeps every primitive's winding explicit and consistent.
            if (Vector3.Dot(area, Normals[a] + Normals[b] + Normals[c]) < 0)
            { int swap = b; b = c; c = swap; }
            Indices.Add(a); Indices.Add(b); Indices.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        { Triangle(a, b, c); Triangle(a, c, d); }
    }

    private void OnEnable() => Rebuild();
    private void OnDisable() => Clear();
    private void OnValidate() => rebuildPending = true;
    private void Update()
    {
        if (!rebuildPending) return;
        rebuildPending = false;
        Rebuild();
    }

    [ContextMenu("Rebuild creek ecology")]
    public void Rebuild()
    {
        Clear();
        rebuildPending = false;
        if (valley == null || !isActiveAndEnabled) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;

        generated = new GameObject("Valley Ecology (generated)") { hideFlags = HideFlags.DontSave };
        generated.transform.SetParent(valley.transform, false);
        geometry = new Dictionary<Vector2Int, Geometry[]>();

        Material[] materials =
        {
            LitMaterial(lit, stoneMaterial, "Wet rounded stone", new Color(.65f,.68f,.64f), .34f, true),
            LitMaterial(lit, woodMaterial, "Fallen weathered bark", new Color(.48f,.38f,.27f), .22f, true),
            LitMaterial(lit, mossMaterial, "Soft living moss", mossColor, .13f, true),
            LitMaterial(lit, leafMaterial, "Fern pinnae", fernColor, .22f, false),
            LitMaterial(lit, null, "Warm cut wood and woodland fungi", new Color(.49f,.32f,.18f), .20f, false),
            LitMaterial(lit, soilMaterial, "Exposed woodland earth", new Color(.42f,.35f,.26f), .10f, true)
        };
        materials[Fern].SetFloat("_Cull", (float)CullMode.Off);

        foreach (Transform item in valley.GetComponentsInChildren<Transform>(true))
        {
            if (!item.name.StartsWith("Canopy ", StringComparison.Ordinal)) continue;
            Vector3 p = valley.transform.InverseTransformPoint(item.position);
            if (p.z >= 16 && p.z < 120 && Mathf.Abs(p.x - valley.CreekX(p.z)) < valley.HalfWidth(p.z) + 6)
                treeCenters.Add(new Vector2(p.x, p.z));
        }

        var random = new System.Random(seed);
        BuildBoulders(random);
        BuildLogs(random);
        BuildFerns(random);
        BuildPebbles(random);
        BuildFungiAndTwigs(random);
        BuildHillsideGroups(random);
        BuildWoodlandEdges(random);

        string[] labels = { "Pebbles and stone", "Bark and branches", "Fragmented moss", "Ferns and low grass", "Endgrain and fungi", "Earth clods" };
        var keys = new List<Vector2Int>(geometry.Keys);
        keys.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        foreach (Vector2Int key in keys)
        for (int surface = 0; surface < SurfaceCount; surface++)
        {
            Geometry data = geometry[key][surface];
            if (data.Indices.Count == 0) continue;
            var mesh = new Mesh { name = labels[surface] + " sector " + key, hideFlags = HideFlags.DontSave };
            if (data.Positions.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(data.Positions); mesh.SetNormals(data.Normals); mesh.SetUVs(0, data.Uv);
            mesh.SetTriangles(data.Indices, 0); mesh.RecalculateBounds(); mesh.RecalculateTangents();
            owned.Add(mesh);
            var go = new GameObject(labels[surface]);
            go.transform.SetParent(Sector(key), false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[surface];
            renderer.shadowCastingMode = surface == Fern ? ShadowCastingMode.Off : ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            TriangleCount += data.Indices.Count / 3;
            DrawMeshCount++;
        }
        geometry = null; // Construction arrays are not retained alongside the uploaded meshes.
        fernCenters.Clear(); largeCenters.Clear(); treeCenters.Clear(); stoneFootprints.Clear();
    }

    private Material LitMaterial(Shader shader, Material source, string label, Color color, float smoothness, bool textures)
    {
        var result = new Material(shader) { name = label, hideFlags = HideFlags.DontSave };
        result.SetColor("_BaseColor", color);
        result.SetFloat("_Smoothness", smoothness);
        result.SetFloat("_Metallic", 0);
        result.SetColor("_EmissionColor", Color.black);
        result.DisableKeyword("_EMISSION");
        if (textures && source != null)
        {
            string baseName = source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            if (source.HasProperty(baseName) && source.GetTexture(baseName) != null)
            {
                result.SetTexture("_BaseMap", source.GetTexture(baseName));
                result.SetTextureScale("_BaseMap", source.GetTextureScale(baseName));
            }
            string normalName = source.HasProperty("_BumpMap") ? "_BumpMap" : "_NormalMap";
            if (source.HasProperty(normalName) && source.GetTexture(normalName) != null)
            {
                result.SetTexture("_BumpMap", source.GetTexture(normalName));
                result.SetFloat("_BumpScale", .65f);
                result.EnableKeyword("_NORMALMAP");
            }
        }
        owned.Add(result);
        return result;
    }

    private static Vector2Int SectorKey(float x, float z)
        => new Vector2Int(Mathf.FloorToInt(x / SectorSize), Mathf.FloorToInt(z / SectorSize));

    private Transform Sector(Vector2Int key)
    {
        if (sectorParents.TryGetValue(key, out Transform result)) return result;
        result = new GameObject("Sector " + key.x + "," + key.y).transform;
        result.SetParent(generated.transform, false);
        sectorParents.Add(key, result);
        return result;
    }

    private Geometry Bucket(int surface, float z, float x)
    {
        Vector2Int key = SectorKey(x, z);
        if (!geometry.TryGetValue(key, out Geometry[] surfaces))
        {
            surfaces = new Geometry[SurfaceCount];
            for (int i = 0; i < SurfaceCount; i++) surfaces[i] = new Geometry();
            geometry.Add(key, surfaces);
        }
        return surfaces[surface];
    }

    private bool Allowed(Vector2 p, float radius, bool wetEdge = false, bool shoreline = true)
    {
        if (p.x < 3 + radius || p.x > valley.size - 3 - radius || p.y < 8 || p.y > valley.size - 6) return false;
        if (MoonlitLayout.IsClear(valley,p.x,p.y,1.1f+radius)) return false;
        if (Mathf.Abs(p.x - valley.PathX(p.y)) < 1.1f + radius) return false;
        if ((p - valley.cottageXZ).sqrMagnitude < (6 + radius) * (6 + radius)) return false;
        if (Mathf.Abs(p.y - valley.bridgeZ) < 3.5f + radius
            && Mathf.Abs(p.x - valley.CreekX(valley.bridgeZ)) < valley.HalfWidth(valley.bridgeZ) + 5 + radius) return false;
        float creekDistance = Mathf.Abs(p.x - valley.CreekX(p.y));
        // Decorations form a narrow ecological shoreline; the open flower meadows remain uncluttered.
        if (shoreline && creekDistance > valley.HalfWidth(p.y) + 6.5f - radius * .25f) return false;
        if (creekDistance < valley.HalfWidth(p.y) + (wetEdge ? -.30f : .5f) + radius * .35f) return false;
        return true;
    }

    private bool ClearOfLarge(Vector2 p, float radius)
    {
        foreach (Vector2 existing in largeCenters) if ((p - existing).sqrMagnitude < (radius + 1.2f) * (radius + 1.2f)) return false;
        return true;
    }

    private void BuildBoulders(System.Random random)
    {
        int requested = Mathf.Clamp(mossyBoulderCount, 4, 20);
        // Four asymmetrical outcrops, rather than one large stone every few metres.
        float[] anchorZ = { 27f, 43f, 64f, 99f };
        float[] anchorSide = { 1f, -1f, 1f, 1f };
        for (int attempt = 0; attempt < requested * 20 && BoulderCount < requested; attempt++)
        {
            int outcrop = attempt % anchorZ.Length;
            float z = anchorZ[outcrop] + Range(random, -2.7f, 2.7f), side = anchorSide[outcrop];
            float bankOffset = side < 0 ? Range(random, 4.1f, 5.3f) : Range(random, .35f, 3.2f);
            float x = valley.CreekX(z) + side * (valley.HalfWidth(z) + bankOffset);
            Vector2 p = new Vector2(x, z);
            float size = random.NextDouble() < .3 ? Range(random, 1.05f, 1.45f) : Range(random, .42f, .85f);
            Vector3 scale = new Vector3(size * Range(random, .8f, 1.15f), size * Range(random, .48f, .8f), size * Range(random, .75f, 1.18f));
            float radius = Mathf.Max(scale.x, scale.z);
            if (!Allowed(p, radius, true)) continue;
            bool buriedInAnother = false;
            foreach (Vector3 stone in stoneFootprints)
                if ((p - new Vector2(stone.x, stone.y)).sqrMagnitude < Mathf.Pow((radius + stone.z) * .67f, 2))
                { buriedInAnother = true; break; }
            if (buriedInAnother) continue;
            Quaternion rotation = Quaternion.Euler(Range(random, -9, 9), Range(random, 0, 360), Range(random, -9, 9));
            Vector3 center = new Vector3(x, valley.Height(x, z) + scale.y * .34f, z);
            float phase = Range(random, 0, 30);
            AddRock(Bucket(Stone, z, x), center, scale, rotation, 16, 7, phase, false);
            AddRock(Bucket(Moss, z, x), center, scale, rotation, 16, 5, phase, true);
            var colliderRoot = new GameObject("Mossy boulder collision");
            colliderRoot.transform.SetParent(Sector(SectorKey(x, z)), false);
            colliderRoot.transform.localPosition = center;
            colliderRoot.transform.localRotation = rotation;
            colliderRoot.transform.localScale = scale;
            colliderRoot.AddComponent<SphereCollider>().radius = .88f;
            largeCenters.Add(p);
            stoneFootprints.Add(new Vector3(p.x, p.y, radius));
            BoulderCount++;
        }
    }

    private void BuildPebbles(System.Random random)
    {
        int requested = Mathf.Clamp(pebbleCount, 80, 400);
        int clusters = Mathf.CeilToInt(requested / 18f);
        for (int cluster = 0; cluster < clusters * 2 && PebbleCount < requested; cluster++)
        {
            float anchorZ = Range(random, 16, 112);
            float side = random.NextDouble() < .5 ? 1 : -1;
            if (stoneFootprints.Count > 0 && random.NextDouble() < .65)
            {
                Vector3 rock = stoneFootprints[random.Next(stoneFootprints.Count)];
                anchorZ = rock.y;
                side = Mathf.Sign(rock.x - valley.CreekX(rock.y));
            }
            int placed = 0;
            for (int attempt = 0; attempt < 80 && placed < 18 && PebbleCount < requested; attempt++)
            {
                float z = anchorZ + Range(random, -2.5f, 2.5f);
                float x = valley.CreekX(z) + side * (valley.HalfWidth(z) + Range(random, -.15f, 1.45f));
                float radius = random.NextDouble() < .18 ? Range(random, .26f, .37f) : Range(random, .065f, .21f);
                Vector2 p = new Vector2(x, z);
                if (!Allowed(p, radius, true)) continue;
                Vector3 scale = new Vector3(radius * Range(random, .8f, 1.55f), radius * Range(random, .42f, .8f), radius * Range(random, .75f, 1.4f));
                Vector3 center = new Vector3(x, valley.Height(x, z) + scale.y * .35f, z);
                AddRock(Bucket(Stone, z, x), center, scale, Quaternion.Euler(Range(random, -12, 12), Range(random, 0, 360), Range(random, -12, 12)), radius > .19f ? 10 : 8, radius > .19f ? 4 : 3, Range(random, 0, 30), false);
                PebbleCount++;
                placed++;
            }
        }
    }

    private void BuildFerns(System.Random random)
    {
        int requested = Mathf.Clamp(fernClusters, 20, 140);
        for (int attempt = 0; attempt < requested * 16 && FernCount < requested; attempt++)
        {
            Vector2 p;
            if (stoneFootprints.Count > 0 && random.NextDouble() < .42)
            {
                Vector3 rock = stoneFootprints[random.Next(stoneFootprints.Count)];
                float angle = Range(random, 0, Mathf.PI * 2), radius = rock.z + Range(random, .8f, 1.9f);
                p = new Vector2(rock.x, rock.y) + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            else if (treeCenters.Count > 0 && random.NextDouble() < .25)
            {
                Vector2 tree = treeCenters[random.Next(treeCenters.Count)];
                float angle = Range(random, 0, Mathf.PI * 2), radius = Range(random, .9f, 3.8f);
                p = tree + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            else
            {
                float z = Range(random, 19, 111), side = random.NextDouble() < .54 ? 1 : -1;
                p = new Vector2(valley.CreekX(z) + side * (valley.HalfWidth(z) + Range(random, 1.1f, 5.7f)), z);
            }
            float size = Range(random, .35f, 1.20f);
            if (!Allowed(p, size * .7f) || !ClearOfLarge(p, size * .35f)) continue;
            bool crowded = false;
            foreach (Vector2 other in fernCenters) if ((p - other).sqrMagnitude < .75f) { crowded = true; break; }
            if (crowded) continue;
            Vector3 root = new Vector3(p.x, valley.Height(p.x, p.y) - .015f, p.y);
            float rotation = Range(random, 0, Mathf.PI * 2);
            Geometry data = Bucket(Fern, p.y, p.x);
            if (FernCount % 4 == 1) AddSwordFern(data,root,size,random);
            else if (FernCount % 4 == 2) AddMaidenhair(data,root,size,random);
            else for (int frond = 0; frond < 6; frond++)
            {
                float angle = rotation + frond * Mathf.PI / 3 + Range(random, -.15f, .15f);
                Vector3 forward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 sideways = Vector3.Cross(Vector3.up, forward);
                float length = size * Range(random, .7f, 1.13f);
                float height = size * Range(random, .60f, .88f);
                var curve = new Vector3[6];
                for (int i = 0; i < curve.Length; i++) curve[i] = FernCurve(root, forward, length, height, (float)i / (curve.Length - 1));
                AddTube(data, curve, .012f * size, .003f * size, 4, false, 0);
                for (int pair = 0; pair < 8; pair++)
                {
                    float t = .15f + pair * .095f;
                    Vector3 center = FernCurve(root, forward, length, height, t);
                    float spread = length * .27f * Mathf.Pow(Mathf.Sin(t * Mathf.PI), .85f) * (1 - t * .35f);
                    float width = spread * .28f;
                    Vector3 tangent = (FernCurve(root, forward, length, height, Mathf.Min(1, t + .02f)) - center).normalized;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 tip = center + sideways * (spread * side) + forward * (spread * .18f) + Vector3.up * (spread * .07f);
                        Vector3 mid = Vector3.Lerp(center, tip, .45f);
                        Vector3 normal = Vector3.Cross(tangent, sideways * side).normalized;
                        if (normal.y < 0) normal = -normal;
                        // A raised midrib makes each tapered pinna catch a narrow moonlit edge.
                        int a = data.Vertex(center, normal, new Vector2(.5f, 0));
                        int b = data.Vertex(mid - tangent * width, (normal + tangent * .23f).normalized, new Vector2(0, .45f));
                        int c = data.Vertex(tip, normal, new Vector2(.5f, 1));
                        int d = data.Vertex(mid + tangent * width, (normal - tangent * .23f).normalized, new Vector2(1, .45f));
                        int ridge = data.Vertex(mid + normal * width * .20f, normal, new Vector2(.5f, .45f));
                        data.Triangle(a, b, ridge); data.Triangle(b, c, ridge);
                        data.Triangle(c, d, ridge); data.Triangle(d, a, ridge);
                    }
                }
                Vector3 last = FernCurve(root, forward, length, height, .86f);
                Vector3 end = FernCurve(root, forward, length, height, 1);
                int la = data.Vertex(last - sideways * .032f * size, Vector3.up, Vector2.zero);
                int lb = data.Vertex(last + sideways * .032f * size, Vector3.up, Vector2.right);
                int lc = data.Vertex(end, Vector3.up, Vector2.up);
                data.Triangle(la, lb, lc);
            }
            fernCenters.Add(p);
            FernCount++;
        }
    }

    private static Vector3 FernCurve(Vector3 root, Vector3 forward, float length, float height, float t)
        => root + forward * (length * Mathf.Pow(t, .92f)) + Vector3.up * (height * Mathf.Sin(t * Mathf.PI * .85f));

    private void BuildLogs(System.Random random)
    {
        int requested = Mathf.Clamp(fallenLogCount, 2, 8);
        for (int attempt = 0; attempt < requested * 30 && LogCount < requested; attempt++)
        {
            float z = Range(random, 23, 105), side = random.NextDouble() < .5 ? 1 : -1;
            float x = valley.CreekX(z) + side * (valley.HalfWidth(z) + Range(random, 3.9f, 5.7f));
            float length = Range(random, 3.1f, 4.9f), radius = Range(random, .26f, .42f);
            float angle = Range(random, -.30f, .30f);
            Vector2 direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            Vector2 center = new Vector2(x, z);
            bool valid = ClearOfLarge(center, length * .6f);
            for (int i = 0; i <= 8 && valid; i++) valid &= Allowed(center + direction * (length * (i / 8f - .5f)), radius + .15f);
            if (!valid) continue;
            var curve = new Vector3[7];
            Vector2 start = center - direction * length * .5f, finish = center + direction * length * .5f;
            float y0 = valley.Height(start.x, start.y) + radius * .58f;
            float y1 = valley.Height(finish.x, finish.y) + radius * .58f;
            for (int i = 0; i < curve.Length; i++)
            {
                float t = (float)i / (curve.Length - 1);
                Vector2 p = Vector2.Lerp(start, finish, t);
                curve[i] = new Vector3(p.x, Mathf.Lerp(y0, y1, t) + Mathf.Sin(t * Mathf.PI) * .055f, p.y);
            }
            float phase = Range(random, 0, 20);
            Geometry bark = Bucket(Bark, z, x);
            AddTube(bark, curve, radius, radius * .78f, 16, false, phase);
            AddWoodEnd(Bucket(Endgrain, z, x), bark, curve[0], (curve[0] - curve[1]).normalized, radius, phase);
            AddWoodEnd(Bucket(Endgrain, z, x), bark, curve[6], (curve[6] - curve[5]).normalized, radius * .78f, phase);
            for (int branch = 0; branch < 3; branch++)
            {
                Vector3 attachment = Vector3.Lerp(curve[1], curve[5], .15f + branch * .3f);
                Vector3 branchDirection = new Vector3(direction.y * (branch % 2 == 0 ? 1 : -1), Range(random, .35f, .9f), -direction.x).normalized;
                float branchLength = Range(random, .35f, .85f);
                var twig = new[] { attachment, attachment + branchDirection * branchLength * .65f,
                    attachment + branchDirection * branchLength + Vector3.up * .08f };
                AddTube(bark, twig, radius * .22f, radius * .065f, 6, true, phase + branch);
            }
            // Moss grows on the upward-facing strips of the trunk without sharing a coplanar bark surface.
            AddLogMoss(Bucket(Moss, z, x), curve, radius, phase);
            var colliderRoot = new GameObject("Fallen log collision");
            colliderRoot.transform.SetParent(Sector(SectorKey(x, z)), false);
            colliderRoot.transform.localPosition = (curve[0] + curve[6]) * .5f;
            colliderRoot.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (curve[6] - curve[0]).normalized);
            var collider = colliderRoot.AddComponent<CapsuleCollider>();
            collider.height = Vector3.Distance(curve[0], curve[6]);
            collider.radius = radius * .85f;
            largeCenters.Add(center);
            LogCount++;
        }
    }

    private void BuildFungiAndTwigs(System.Random random)
    {
        int clusters = Mathf.Clamp(mushroomClusters, 4, 30);
        for (int cluster = 0; cluster < clusters; cluster++)
        {
            float z = Range(random, 21, 110), side = random.NextDouble() < .5 ? 1 : -1;
            Vector2 anchor = new Vector2(valley.CreekX(z) + side * (valley.HalfWidth(z) + Range(random, 2.7f, 5.4f)), z);
            for (int item = 0; item < 3; item++)
            {
                Vector2 p = anchor + new Vector2(Range(random, -.45f, .45f), Range(random, -.45f, .45f));
                if (!Allowed(p, .18f) || !ClearOfLarge(p, .15f)) continue;
                Vector3 root = new Vector3(p.x, valley.Height(p.x, p.y), p.y);
                float height = Range(random, .13f, .30f), radius = height * Range(random, .55f, .85f);
                Geometry cap = Bucket(Endgrain, p.y, p.x);
                AddTube(cap, new[] { root, root + new Vector3(.01f, height, .015f) }, radius * .18f, radius * .12f, 6, true, 0);
                AddMushroomCap(cap, root + new Vector3(.01f, height, .015f), radius);
            }
        }
        for (int i = 0; i < 24; i++)
        {
            float z = Range(random, 20, 110), side = random.NextDouble() < .5 ? 1 : -1;
            float x = valley.CreekX(z) + side * (valley.HalfWidth(z) + Range(random, 2.7f, 5.2f));
            float a = Range(random, 0, Mathf.PI * 2), length = Range(random, .45f, 1.25f);
            Vector2 p = new Vector2(x, z), end = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * length;
            if (!Allowed(p, .1f) || !Allowed(end, .1f)) continue;
            Vector3 start3 = new Vector3(x, valley.Height(x, z) + .025f, z);
            Vector3 end3 = new Vector3(end.x, valley.Height(end.x, end.y) + .025f, end.y);
            Geometry data = Bucket(Bark, z, x);
            AddTube(data, new[] { start3, Vector3.Lerp(start3, end3, .5f) + Vector3.up * .04f, end3 }, .035f, .012f, 5, true, i);
            Vector3 fork = Vector3.Lerp(start3, end3, .65f);
            AddTube(data, new[] { fork, fork + new Vector3(Mathf.Sin(a), .06f, -Mathf.Cos(a)) * .28f }, .018f, .005f, 5, true, i);
        }
    }

    private void BuildHillsideGroups(System.Random random)
    {
        int requested = Mathf.Clamp(hillsideGroups, 0, 32);
        int perSide = Mathf.Max(1, Mathf.CeilToInt(requested * .5f));
        var anchors = new List<Vector2>(requested);
        for (int slot = 0; slot < requested; slot++)
        {
            float side = slot % 2 == 0 ? -1 : 1;
            int depthSlot = slot / 2;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                float z = Mathf.Lerp(32, Mathf.Min(230, valley.size - 26), (depthSlot + .35f) / perSide) + Range(random, -8, 8);
                float x = valley.CreekX(z) + side * Range(random, 34, 68);
                Vector2 anchor = new Vector2(x, z);
                if (!Allowed(anchor, 2.5f, false, false) || valley.MeadowOpenness(x, z) > .20f
                    || MoonlitLayout.WorldGladeMask(valley,x,z) > .28f) continue;
                Vector3 normal = new Vector3(valley.Height(x - .5f, z) - valley.Height(x + .5f, z), 1,
                    valley.Height(x, z - .5f) - valley.Height(x, z + .5f)).normalized;
                if (normal.y < .36f) continue;
                bool crowded = false;
                foreach (Vector2 other in anchors) if ((other - anchor).sqrMagnitude < 144) { crowded = true; break; }
                if (crowded) continue;

                // One embedded, irregular boulder gives each low-frequency plant group a readable structure.
                Vector3 scale = new Vector3(Range(random, 1.05f, 1.8f), Range(random, .8f, 1.35f), Range(random, 1.0f, 1.65f));
                Vector3 center = new Vector3(x, valley.Height(x, z) + scale.y * .12f, z);
                Quaternion rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), .5f)
                    * Quaternion.Euler(0, Range(random, 0, 360), 0);
                float phase = Range(random, 0, 30);
                AddRock(Bucket(Stone, z, x), center, scale, rotation, 14, 6, phase, false);
                AddRock(Bucket(Moss, z, x), center, scale, rotation, 14, 4, phase, true);
                var colliderRoot = new GameObject("Hillside boulder collision");
                colliderRoot.transform.SetParent(Sector(SectorKey(x, z)), false);
                colliderRoot.transform.localPosition = center;
                colliderRoot.transform.localRotation = rotation;
                colliderRoot.transform.localScale = scale;
                colliderRoot.AddComponent<SphereCollider>().radius = .86f;
                largeCenters.Add(anchor);

                BuildHillsideApron(anchor, normal, random);

                for (int fern = 0; fern < 3; fern++)
                {
                    float angle = Range(random, 0, Mathf.PI * 2);
                    float distance = Range(random, 1.9f, 3.8f);
                    Vector2 p = anchor + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                    if (!Allowed(p, 1.3f, false, false) || valley.MeadowOpenness(p.x, p.y) > .24f || GroundNormal(p).y < .62f) continue;
                    float height = fern == 0 && slot % 4 == 0 ? Range(random, 2.1f, 2.5f) : Range(random, 1.4f, 1.9f);
                    AddTallFern(Bucket(Fern, p.y, p.x), new Vector3(p.x, valley.Height(p.x, p.y) - .02f, p.y), height, random);
                    TallFernCount++;
                }
                Vector2 bush = anchor + new Vector2(side * 2.2f, Range(random, -1.5f, 1.5f));
                if (Allowed(bush, 1.1f, false, false) && valley.MeadowOpenness(bush.x, bush.y) < .24f)
                    AddShrub(Bucket(Fern, bush.y, bush.x), Bucket(Bark, bush.y, bush.x),
                        new Vector3(bush.x, valley.Height(bush.x, bush.y), bush.y), Range(random, 1.35f, 1.9f), random);
                anchors.Add(anchor);
                HillsideGroupCount++;
                break;
            }
        }
    }

    private void BuildHillsideApron(Vector2 anchor, Vector3 normal, System.Random random)
    {
        float detail = Mathf.Clamp(hillsideDetail, 0, 2);
        Vector2 downhill = new Vector2(normal.x, normal.z);
        if (downhill.sqrMagnitude < .02f) downhill = new Vector2(Mathf.Cos(anchor.x), Mathf.Sin(anchor.x));
        downhill.Normalize();
        Vector2 across = new Vector2(-downhill.y, downhill.x);
        // Satellite stones and clods collect below the outcrop, while foliage prefers its side pockets.
        for (int item = 0; item < Mathf.RoundToInt(29 * detail); item++)
        {
            float distance = Range(random, 1.2f, 4.8f);
            Vector2 p = anchor + downhill * distance + across * Range(random, -1.9f, 1.9f);
            bool satellite = item < 4, earth = item >= 4 && item < 10;
            float size = satellite ? Range(random, .32f, .70f) : earth ? Range(random, .13f, .38f) : Range(random, .07f, .22f);
            if (!Allowed(p, size, false, false) || MoonlitLayout.WorldGladeMask(valley,p.x,p.y) > .35f) continue;
            Vector3 n = GroundNormal(p);
            Vector3 scale = new Vector3(size * Range(random, .85f, 1.35f), size * (earth ? .28f : Range(random, .42f, .70f)), size);
            Vector3 center = new Vector3(p.x, valley.Height(p.x, p.y) + scale.y * .10f, p.y);
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0, Range(random, 0, 360), 0);
            float phase = Range(random, 0, 30);
            AddRock(Bucket(earth ? Soil : Stone,p.y,p.x),center,scale,rotation,satellite?10:8,satellite?4:3,phase,false);
            if (satellite && item % 2 == 0) AddRock(Bucket(Moss,p.y,p.x),center,scale,rotation,10,4,phase,true);
        }
        for (int tuft = 0; tuft < Mathf.RoundToInt(18 * detail); tuft++)
        {
            float a = Range(random, 0, Mathf.PI * 2), radius = Range(random, 1.6f, 4.9f);
            Vector2 p = anchor + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            bool fern = tuft % 4 == 0;
            float height = fern ? Range(random, .32f, .76f) : Range(random, .14f, .37f);
            if (!Allowed(p, height * .65f, false, false) || GroundNormal(p).y < .50f
                || MoonlitLayout.WorldGladeMask(valley,p.x,p.y) > .35f) continue;
            Vector3 root = new Vector3(p.x, valley.Height(p.x,p.y)-.01f,p.y);
            Geometry leaves = Bucket(Fern,p.y,p.x);
            if (fern) AddMaidenhair(leaves,root,height,random);
            else AddLowGrass(leaves,root,height,random);
        }
    }

    private static void AddLowGrass(Geometry data, Vector3 root, float height, System.Random random)
    {
        const int segments = 4;
        for (int blade = 0; blade < 7; blade++)
        {
            float angle = blade * 2.39996f + Range(random,-.22f,.22f);
            Vector3 forward = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Vector3 widthDirection = Vector3.Cross(Vector3.up,forward);
            float h = height * Range(random,.65f,1.25f), bend = h * Range(random,.35f,.80f);
            Vector3 start = root + forward * height * Range(random,.02f,.16f);
            int first = data.Positions.Count;
            for (int s = 0; s <= segments; s++)
            {
                float t = s / (float)segments;
                Vector3 center = start + forward * (bend*t*t) + Vector3.up * (h*(t-.22f*t*t));
                Vector3 tangent = forward*(2*bend*t)+Vector3.up*(h*(1-.44f*t));
                Vector3 n = Vector3.Cross(widthDirection,tangent).normalized;
                if (n.y < 0) n = -n;
                float width = h * .065f * Mathf.Pow(1-t,.6f);
                data.Vertex(center-widthDirection*width,n,new Vector2(0,t));
                data.Vertex(center+n*(width*.24f),n,new Vector2(.5f,t));
                data.Vertex(center+widthDirection*width,n,new Vector2(1,t));
                if(s==0)continue;
                int a=first+(s-1)*3;
                data.Quad(a,a+3,a+4,a+1);data.Quad(a+1,a+4,a+5,a+2);
            }
        }
    }

    private static void AddTallFern(Geometry data, Vector3 root, float height, System.Random random)
    {
        // Keep the original random draws and frond envelope; only the local botanical mesh changes.
        float rotation = Range(random, 0, Mathf.PI * 2);
        float[] steps = { 0, .12f, .27f, .43f, .60f, .79f, 1 };
        for (int frond = 0; frond < 6; frond++)
        {
            float angle = rotation + frond * Mathf.PI / 3 + Range(random, -.12f, .12f);
            Vector3 forward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 sideways = Vector3.Cross(Vector3.up, forward);
            float length = height * Range(random, .57f, .77f), peak = height * Range(random, .85f, 1.02f);
            var curve = new Vector3[steps.Length];
            for (int segment = 0; segment < curve.Length; segment++)
                curve[segment] = FernCurve(root, forward, length, peak, steps[segment]);
            // Thin, softly segmented rachises no longer resemble heavy rigid garden stakes.
            AddTube(data, curve, height * .0048f, height * .0012f, 4, false, 0);
            for (int pair = 0; pair < 6; pair++)
            {
                float t = .075f + pair * .16f;
                float spread = length * .29f * Mathf.Pow(Mathf.Sin(t * Mathf.PI), .8f) * (1 - t * .3f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float attachment = t + side * .006f;
                    Vector3 center = FernCurve(root, forward, length, peak, attachment);
                    Vector3 tangent = (FernCurve(root, forward, length, peak, attachment + .01f)
                        - FernCurve(root, forward, length, peak, attachment - .01f)).normalized;
                    Vector3 tip = center + sideways * (spread * side) + forward * spread * .28f
                        + Vector3.up * spread * (.08f - .22f * t);
                    AddFoldedLeaf(data, center, tip, tangent, spread * .16f);
                }
            }
        }
    }

    // Deliberate botanical groups on the woodland trail and clearing rim, with three distinct
    // silhouettes: feathery fronds, wide curled sword leaves, and fine maidenhair leaf fans.
    private void BuildWoodlandEdges(System.Random random)
    {
        for(int attempt=0;attempt<woodlandRockCount*35 && WoodlandRockCount<woodlandRockCount;attempt++)
        {
            Vector2 p=WoodlandCandidate(random,attempt);
            float size=Range(random,.48f,1.10f);
            if(!Allowed(p,size,false,false) || !WoodlandEdge(p) || !ClearOfLarge(p,size))continue;
            Vector3 normal=GroundNormal(p);
            if(normal.y<.66f)continue;
            Vector3 scale=new Vector3(size*Range(random,.9f,1.5f),size*Range(random,.55f,.85f),size);
            Vector3 center=new Vector3(p.x,valley.Height(p.x,p.y)+scale.y*.06f,p.y);
            Quaternion rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,normal),.5f)
                *Quaternion.Euler(0,Range(random,0,360),0);
            float phase=Range(random,0,30);
            AddRock(Bucket(Stone, p.y, p.x),center,scale,rotation,12,5,phase,false);
            AddRock(Bucket(Moss, p.y, p.x),center,scale,rotation,12,4,phase,true);
            var hit=new GameObject("Woodland moss rock collision");hit.transform.SetParent(Sector(SectorKey(p.x,p.y)),false);
            hit.transform.localPosition=center;hit.transform.localRotation=rotation;hit.transform.localScale=scale;
            hit.AddComponent<SphereCollider>().radius=.78f;
            woodlandRocks.Add(p);largeCenters.Add(p);WoodlandRockCount++;
        }
        for(int attempt=0;attempt<woodlandFernCount*30 && WoodlandFernCount<woodlandFernCount;attempt++)
        {
            Vector2 p;
            if(woodlandRocks.Count>0 && random.NextDouble()<.48)
            {
                float angle=Range(random,0,Mathf.PI*2),r=Range(random,1.1f,2.8f);
                p=woodlandRocks[random.Next(woodlandRocks.Count)]+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*r;
            }
            else p=WoodlandCandidate(random,attempt);
            float height=Range(random,.27f,1.05f);
            if(random.NextDouble()<.24)height=Range(random,1.1f,1.8f);
            if(WoodlandFernCount%23==0)height=Range(random,2.1f,2.5f);
            if(!Allowed(p,height*.40f,false,false) || !WoodlandEdge(p) || GroundNormal(p).y<.62f
                || !ClearOfLarge(p,height*.17f))continue;
            bool crowded=false;
            foreach(Vector2 previous in fernCenters)if((p-previous).sqrMagnitude<.38f){crowded=true;break;}
            if(crowded)continue;
            Vector3 root=new Vector3(p.x,valley.Height(p.x,p.y)-.015f,p.y);
            int form=WoodlandFernCount%3;
            if(form==0)AddTallFern(Bucket(Fern, p.y, p.x),root,height,random);
            else if(form==1)AddSwordFern(Bucket(Fern, p.y, p.x),root,height,random);
            else AddMaidenhair(Bucket(Fern, p.y, p.x),root,height,random);
            fernCenters.Add(p);WoodlandFernCount++;
        }
    }

    Vector2 WoodlandCandidate(System.Random random,int index)
    {
        if(index%3==0)
        {
            float a=Range(random,0,Mathf.PI*2),r=Range(random,.82f,1.16f);
            return MoonlitLayout.GladeCenter+new Vector2(Mathf.Cos(a)*25*r,Mathf.Sin(a)*29*r);
        }
        Vector2[] anchors={new Vector2(137,107),new Vector2(151,118),new Vector2(160,135),new Vector2(171,151),new Vector2(186,165),new Vector2(188,199)};
        Vector2 anchor=anchors[index%anchors.Length];
        return anchor+new Vector2(Range(random,-7,7),Range(random,-7,7));
    }
    bool WoodlandEdge(Vector2 p)
    {
        float trail=MoonlitLayout.TrailDistance(valley,p.x,p.y);
        float mask=MoonlitLayout.GladeMask(p.x,p.y);
        return (trail>1.4f && trail<6.5f && mask<.93f) || (mask>.08f && mask<.75f);
    }
    Vector3 GroundNormal(Vector2 p)=>new Vector3(valley.Height(p.x-.4f,p.y)-valley.Height(p.x+.4f,p.y),.8f,
        valley.Height(p.x,p.y-.4f)-valley.Height(p.x,p.y+.4f)).normalized;

    static void AddSwordFern(Geometry data,Vector3 root,float height,System.Random random)
    {
        float rotation=Range(random,0,Mathf.PI*2);
        for(int leaf=0;leaf<8;leaf++)
        {
            float angle=rotation+leaf*Mathf.PI*.25f+Range(random,-.12f,.12f);
            Vector3 forward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            Vector3 side=Vector3.Cross(Vector3.up,forward);
            float length=height*Range(random,.55f,.85f),peak=height*Range(random,.72f,1.05f);
            int first=data.Positions.Count;
            const int segments=9;
            for(int step=0;step<=segments;step++)
            {
                float t=(float)step/segments;
                Vector3 center=FernCurve(root,forward,length,peak,t);
                float width=height*.085f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.7f);
                width*=1+.10f*Mathf.Sin(t*35+leaf);
                Vector3 normal=(Vector3.up-forward*(.18f+Mathf.Cos(t*Mathf.PI)*.25f)).normalized;
                data.Vertex(center-side*width, (normal-side*.27f).normalized,new Vector2(0,t));
                data.Vertex(center+normal*width*.25f,normal,new Vector2(.5f,t));
                data.Vertex(center+side*width, (normal+side*.27f).normalized,new Vector2(1,t));
                if(step==0)continue;
                int a=first+(step-1)*3;
                data.Quad(a,a+3,a+4,a+1);data.Quad(a+1,a+4,a+5,a+2);
            }
        }
    }

    static void AddMaidenhair(Geometry data,Vector3 root,float height,System.Random random)
    {
        float rotation=Range(random,0,Mathf.PI*2);
        for(int frond=0;frond<5;frond++)
        {
            float a=rotation+frond*Mathf.PI*.4f;
            Vector3 forward=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),side=Vector3.Cross(Vector3.up,forward);
            float length=height*Range(random,.65f,.95f),peak=height*Range(random,.80f,1.05f);
            Vector3[] curve=new Vector3[5];
            for(int i=0;i<5;i++)curve[i]=FernCurve(root,forward,length,peak,i*.25f);
            AddTube(data,curve,height*.008f,height*.002f,4,false,0);
            for(int pair=0;pair<6;pair++)
            {
                float t=.20f+pair*.12f;
                Vector3 basePoint=FernCurve(root,forward,length,peak,t);
                float leafLength=height*.18f*Mathf.Sin(t*Mathf.PI);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 tip=basePoint+side*sign*leafLength+forward*leafLength*.3f;
                    Vector3 axis=(tip-basePoint).normalized;
                    Vector3 tangent=Vector3.Cross(Vector3.up,axis).normalized;
                    Vector3 center=Vector3.Lerp(basePoint,tip,.68f);
                    int rootIndex=data.Vertex(basePoint,Vector3.up,new Vector2(.5f,0));
                    int previous=-1;
                    for(int fan=0;fan<=5;fan++)
                    {
                        float theta=Mathf.Lerp(-1.1f,1.1f,fan/5f);
                        Vector3 p=center+axis*(Mathf.Cos(theta)*leafLength*.40f)+tangent*(Mathf.Sin(theta)*leafLength*.62f);
                        p.y+=leafLength*.10f*Mathf.Cos(theta*2);
                        int vertex=data.Vertex(p,(Vector3.up+tangent*Mathf.Sin(theta)*.2f).normalized,new Vector2(fan/5f,1));
                        if(previous>=0)data.Triangle(rootIndex,previous,vertex);
                        previous=vertex;
                    }
                }
            }
        }
    }

    private static void AddShrub(Geometry leaf, Geometry wood, Vector3 root, float height, System.Random random)
    {
        for (int branch = 0; branch < 7; branch++)
        {
            float angle = branch * Mathf.PI * 2 / 7 + Range(random, -.2f, .2f);
            Vector3 forward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 sideways = Vector3.Cross(Vector3.up, forward);
            float branchHeight = height * Range(random, .65f, 1f);
            Vector3 middle = root + forward * height * .20f + Vector3.up * branchHeight * .5f;
            Vector3 end = root + forward * height * .47f + Vector3.up * branchHeight;
            AddTube(wood, new[] { root, middle, end }, .035f, .010f, 5, true, 0);
            for (int pair = 0; pair < 5; pair++)
            {
                float t = .19f + pair * .17f;
                // Leaves follow the whole branch, rather than starting above its bare midpoint.
                Vector3 center = t < .5f ? Vector3.Lerp(root,middle,t*2) : Vector3.Lerp(middle,end,(t-.5f)*2);
                float length = height * Range(random, .16f, .24f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 tip = center + sideways * length * side + forward * length * .35f + Vector3.up * length * .22f;
                    AddFoldedLeaf(leaf, center, tip, forward, length * .23f);
                }
            }
        }
    }

    private static void AddFoldedLeaf(Geometry data, Vector3 root, Vector3 tip, Vector3 widthDirection, float width)
    {
        Vector3 axis = tip-root;
        float length=axis.magnitude;
        if(length<.0001f || width<.00001f)return;
        axis/=length;
        widthDirection-=axis*Vector3.Dot(widthDirection,axis);
        if(widthDirection.sqrMagnitude<1e-8f)widthDirection=Vector3.Cross(axis,Vector3.up);
        if(widthDirection.sqrMagnitude<1e-8f)widthDirection=Vector3.right;
        widthDirection.Normalize();
        Vector3 normal=Vector3.Cross(axis,widthDirection).normalized;
        if(normal.y<0)normal=-normal;
        float twist=Mathf.Sin(root.x*1.7f+root.z*.9f+tip.y*3);
        float Profile(float t)
        {
            // Two narrow, rounded pinna lobes separated by a shallow cleft; no broad diamond face.
            if(t<.24f)return Mathf.Lerp(.018f,.85f,Mathf.SmoothStep(0,1,t/.24f));
            if(t<.47f)return Mathf.Lerp(.85f,.32f,Mathf.SmoothStep(0,1,(t-.24f)/.23f));
            if(t<.73f)return Mathf.Lerp(.32f,.58f,Mathf.SmoothStep(0,1,(t-.47f)/.26f));
            return Mathf.Lerp(.58f,0,Mathf.SmoothStep(0,1,(t-.73f)/.27f));
        }
        Vector3 Point(float t,float q)
        {
            t=Mathf.Clamp01(t);
            float arch=Mathf.Sin(t*Mathf.PI);
            Vector3 center=Vector3.Lerp(root,tip,t)+normal*(length*(.045f*arch-.025f*t*t*t*t))
                +widthDirection*(width*.13f*arch*twist);
            float w=width*Profile(t);
            return center+widthDirection*(w*q)+normal*(w*(.14f*twist*t*q-.12f*q*q));
        }
        int Vertex(float t,float q)
        {
            Vector3 dt=(Point(t+.003f,q)-Point(t-.003f,q))*160;
            Vector3 dq=(Point(t,q+.005f)-Point(t,q-.005f))*100;
            Vector3 n=Vector3.Cross(dt,dq);
            if(Vector3.Dot(n,normal)<0)n=-n;
            n=n.sqrMagnitude>1e-16f?n/Mathf.Sqrt(n.sqrMagnitude):normal;
            // A small smooth normal contribution avoids a hard fold along the narrow central rib.
            n=(n+normal*.24f).normalized;
            return data.Vertex(Point(t,q),n,new Vector2((q+1)*.5f,t));
        }
        int centerIndex=Vertex(.46f,0);
        int[] edge={Vertex(0,0),Vertex(.24f,-1),Vertex(.47f,-1),Vertex(.73f,-1),
            Vertex(1,0),Vertex(.73f,1),Vertex(.47f,1),Vertex(.24f,1)};
        for(int i=0;i<edge.Length;i++)data.Triangle(centerIndex,edge[i],edge[(i+1)%edge.Length]);
    }

    private static Vector3 StoneDirection(float theta, float phi)
        => new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));

    private static float StoneBump(Vector3 direction, float phase)
        => 1 + .065f * Mathf.Sin(direction.x * 5.3f + direction.z * 3.1f + phase)
            + .035f * Mathf.Sin(direction.y * 7.7f - direction.z * 4.8f + phase * .7f);

    private static void AddRock(Geometry data, Vector3 center, Vector3 scale, Quaternion rotation,
        int segments, int rings, float phase, bool moss)
    {
        if (moss) { AddBrokenRockMoss(data,center,scale,rotation,phase); return; }
        int top = RockVertex(data, center, scale, rotation, Vector3.up, phase, moss, new Vector2(.5f, 0));
        int firstRing = data.Positions.Count;
        for (int ring = 1; ring <= rings; ring++)
        for (int segment = 0; segment <= segments; segment++)
        {
            float u = (float)segment / segments, theta = u * Mathf.PI * 2;
            float maxPhi = moss ? Mathf.PI * (.46f + .035f * Mathf.Sin(theta * 3 + phase) + .025f * Mathf.Sin(theta * 7)) : Mathf.PI;
            float phi = maxPhi * ring / (moss ? rings : rings + 1);
            RockVertex(data, center, scale, rotation, StoneDirection(theta, phi), phase, moss,
                new Vector2(u * 2, phi / Mathf.PI));
        }
        for (int segment = 0; segment < segments; segment++) data.Triangle(top, firstRing + segment, firstRing + segment + 1);
        for (int ring = 0; ring < rings - 1; ring++)
        for (int segment = 0; segment < segments; segment++)
        {
            int a = firstRing + ring * (segments + 1) + segment, b = a + 1, c = a + segments + 2, d = a + segments + 1;
            data.Quad(a, b, c, d);
        }
        if (moss) return;
        int bottom = RockVertex(data, center, scale, rotation, Vector3.down, phase, false, new Vector2(.5f, 1));
        int lastRing = firstRing + (rings - 1) * (segments + 1);
        for (int segment = 0; segment < segments; segment++) data.Triangle(bottom, lastRing + segment + 1, lastRing + segment);
    }

    private static void AddBrokenRockMoss(Geometry data, Vector3 center, Vector3 scale, Quaternion rotation, float phase)
    {
        // Each small colony has its own irregular border; exposed gaps remain between colonies.
        // Sampling the original rock function prevents floating decals or a uniform hemispherical cap.
        const int sides = 10;
        for (int patch = 0; patch < 8; patch++)
        {
            float theta = patch * 2.39996f + phase;
            float phi = patch == 0 ? .10f : .30f + .13f * (patch % 4) + .12f * Mathf.Sin(phase + patch);
            Vector3 direction = StoneDirection(theta,phi);
            Basis(direction,out Vector3 u,out Vector3 v);
            float radius = .15f + .07f * (1 + Mathf.Sin(phase * .7f + patch * 3.1f));
            int middle=RockVertex(data,center,scale,rotation,direction,phase,true,new Vector2(.5f,.5f));
            int first=data.Positions.Count;
            for(int s=0;s<=sides;s++)
            {
                float a=s*Mathf.PI*2/sides;
                float edge=.80f+.15f*Mathf.Sin(a*3+phase+patch)+.11f*Mathf.Cos(a*5-phase);
                Vector3 d=(direction+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*(radius*edge)).normalized;
                int index=RockVertex(data,center,scale,rotation,d,phase,true,new Vector2(.5f+Mathf.Cos(a)*.5f,.5f+Mathf.Sin(a)*.5f));
                if(s>0)data.Triangle(middle,index-1,index);
            }
        }
    }

    private static int RockVertex(Geometry data, Vector3 center, Vector3 scale, Quaternion rotation,
        Vector3 direction, float phase, bool moss, Vector2 uv)
    {
        float bump = StoneBump(direction, phase);
        Vector3 surface = Vector3.Scale(direction * bump, scale);
        Vector3 normal = new Vector3(direction.x / scale.x, direction.y / scale.y, direction.z / scale.z).normalized;
        if (moss) surface += normal * (.018f + .009f * (1 + Mathf.Sin(direction.x * 13 + direction.z * 11 + phase)));
        return data.Vertex(center + rotation * surface, rotation * normal, uv);
    }

    private static void Basis(Vector3 direction, out Vector3 right, out Vector3 up)
    {
        Vector3 reference = Mathf.Abs(direction.y) > .95f ? Vector3.right : Vector3.up;
        right = Vector3.Cross(direction, reference).normalized;
        up = Vector3.Cross(right, direction).normalized;
    }

    private static void AddTube(Geometry data, Vector3[] centers, float startRadius, float endRadius,
        int sides, bool caps, float irregularity)
    {
        if (centers.Length < 2) return;
        int first = data.Positions.Count;
        float length = 0;
        for (int ring = 0; ring < centers.Length; ring++)
        {
            if (ring > 0) length += Vector3.Distance(centers[ring - 1], centers[ring]);
            Vector3 direction = (centers[Mathf.Min(centers.Length - 1, ring + 1)] - centers[Mathf.Max(0, ring - 1)]).normalized;
            Basis(direction, out Vector3 right, out Vector3 up);
            float radius = Mathf.Lerp(startRadius, endRadius, (float)ring / (centers.Length - 1));
            for (int side = 0; side <= sides; side++)
            {
                float u = (float)side / sides, angle = u * Mathf.PI * 2;
                Vector3 normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                float variation = irregularity == 0 ? 1 : 1 + .08f * Mathf.Sin(angle * 3 + irregularity) + .04f * Mathf.Sin(angle * 7 + ring * .3f);
                data.Vertex(centers[ring] + normal * (radius * variation), normal, new Vector2(u, length * .6f));
            }
        }
        for (int ring = 0; ring < centers.Length - 1; ring++)
        for (int side = 0; side < sides; side++)
        {
            int a = first + ring * (sides + 1) + side, b = a + 1, c = a + sides + 2, d = a + sides + 1;
            data.Quad(a, b, c, d);
        }
        if (!caps) return;
        AddDisk(data, centers[0], (centers[0] - centers[1]).normalized, startRadius, sides, 0);
        AddDisk(data, centers[centers.Length - 1], (centers[centers.Length - 1] - centers[centers.Length - 2]).normalized, endRadius, sides, 0);
    }

    private static void AddDisk(Geometry data, Vector3 center, Vector3 normal, float radius, int segments, float phase)
    {
        Basis(normal, out Vector3 right, out Vector3 up);
        int middle = data.Vertex(center, normal, new Vector2(.5f, .5f));
        int first = data.Positions.Count;
        for (int i = 0; i <= segments; i++)
        {
            float angle = (float)i / segments * Mathf.PI * 2;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float r = radius * (1 + .05f * Mathf.Sin(angle * 3 + phase));
            data.Vertex(center + (right * direction.x + up * direction.y) * r, normal, direction * .5f + Vector2.one * .5f);
        }
        for (int i = 0; i < segments; i++) data.Triangle(middle, first + i, first + i + 1);
    }

    private static void AddWoodEnd(Geometry endgrain, Geometry bark, Vector3 center, Vector3 normal, float radius, float phase)
    {
        center += normal * .004f;
        AddDisk(endgrain, center, normal, radius * .94f, 14, phase);
        Basis(normal, out Vector3 right, out Vector3 up);
        for (int ring = 1; ring <= 4; ring++)
        {
            float r = radius * (.13f + ring * .16f);
            int first = bark.Positions.Count;
            for (int segment = 0; segment <= 14; segment++)
            {
                float angle = segment * Mathf.PI * 2 / 14;
                Vector3 direction = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                float wobble = 1 + .04f * Mathf.Sin(angle * 3 + phase + ring);
                bark.Vertex(center + normal * .002f + direction * (r * wobble), normal, new Vector2(0, segment / 14f));
                bark.Vertex(center + normal * .002f + direction * (r * wobble + .006f), normal, new Vector2(1, segment / 14f));
            }
            for (int segment = 0; segment < 14; segment++)
            { int a = first + segment * 2; bark.Quad(a, a + 1, a + 3, a + 2); }
        }
    }

    private static void AddLogMoss(Geometry data, Vector3[] curve, float radius, float phase)
    {
        int first = data.Positions.Count;
        const int across = 5;
        for (int ring = 0; ring < curve.Length; ring++)
        {
            Vector3 direction = (curve[Mathf.Min(curve.Length - 1, ring + 1)] - curve[Mathf.Max(0, ring - 1)]).normalized;
            Basis(direction, out Vector3 right, out Vector3 up);
            float r = Mathf.Lerp(radius, radius * .78f, (float)ring / (curve.Length - 1));
            for (int side = 0; side <= across; side++)
            {
                float angle = Mathf.Lerp(-.65f, .65f, (float)side / across) + .12f * Mathf.Sin(ring * 1.7f + phase);
                Vector3 normal = up * Mathf.Cos(angle) + right * Mathf.Sin(angle);
                data.Vertex(curve[ring] + normal * (r * 1.06f + .018f), normal, new Vector2(side / (float)across, ring * .4f));
            }
        }
        for (int ring = 0; ring < curve.Length - 1; ring++)
        for (int side = 0; side < across; side++)
        { int a = first + ring * (across + 1) + side; data.Quad(a, a + 1, a + across + 2, a + across + 1); }
    }

    private static void AddMushroomCap(Geometry data, Vector3 center, float radius)
    {
        const int segments = 10;
        float[] radii = { .60f, 1f, .97f, .8f };
        float[] heights = { .41f, .1f, -.06f, -.15f };
        int top = data.Vertex(center + Vector3.up * radius * .53f, Vector3.up, new Vector2(.5f, .5f));
        int first = data.Positions.Count;
        for (int ring = 0; ring < radii.Length; ring++)
        for (int segment = 0; segment <= segments; segment++)
        {
            float angle = segment * Mathf.PI * 2 / segments;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 normal = (outward * .6f + Vector3.up * (ring < 2 ? 1 : -.5f)).normalized;
            data.Vertex(center + outward * (radius * radii[ring]) + Vector3.up * (radius * heights[ring]), normal,
                new Vector2(.5f + outward.x * radii[ring] * .5f, .5f + outward.z * radii[ring] * .5f));
        }
        for (int segment = 0; segment < segments; segment++) data.Triangle(top, first + segment, first + segment + 1);
        for (int ring = 0; ring < radii.Length - 1; ring++)
        for (int segment = 0; segment < segments; segment++)
        { int a = first + ring * (segments + 1) + segment; data.Quad(a, a + 1, a + segments + 2, a + segments + 1); }
        AddDisk(data, center - Vector3.up * radius * .15f, Vector3.down, radius * .8f, segments, 0);
    }

    public void Clear()
    {
        if (generated != null) { generated.SetActive(false); Dispose(generated); }
        generated = null;
        foreach (UnityEngine.Object item in owned) if (item != null) Dispose(item);
        owned.Clear();
        geometry = null;
        sectorParents.Clear();
        treeCenters.Clear(); fernCenters.Clear(); largeCenters.Clear(); stoneFootprints.Clear();
        woodlandRocks.Clear();
        TriangleCount = DrawMeshCount = FernCount = PebbleCount = BoulderCount = LogCount = 0;
        HillsideGroupCount = TallFernCount = 0;
        WoodlandFernCount = WoodlandRockCount = 0;
    }

    private static float Range(System.Random random, float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    private static void Dispose(UnityEngine.Object value)
    { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
}
