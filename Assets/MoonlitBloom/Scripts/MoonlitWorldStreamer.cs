using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;
using Unity.Jobs;

/// <summary>
/// Bounded-active procedural extension around the authored valley, not an infinite-precision world.
/// Keeps at most 25 surrounding 80 m chunks, advances small generation slices within a shared CPU budget,
/// and cooks collision on a worker before the player reaches it.
/// The authored [0, valley.size] square is never replaced or duplicated.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class MoonlitWorldStreamer : MonoBehaviour
{
    public Transform viewer;
    public MoonlitValley valley;
    public MoonlitMeadow meadowTemplate;
    public GameObject[] treePrefabs = Array.Empty<GameObject>();
    public bool streamingEnabled = true;
    [Range(1, 2)] public int activeRadius = 2;
    [Range(0, 48)] public int treesPerChunk = 30;
    [Range(1000, 12000)] public int plantsPerChunk = 5000;
    [Range(.25f, 4f)] public float buildBudgetMs = 1.5f;

    public const float ChunkSize = 80f;
    public const float CoordinateLimit = 8000f;
    public const int MaximumActiveChunks = 25;
    public int ActiveChunkCount => chunks.Count + (building != null && building.Root != null && building.Root.activeSelf ? 1 : 0);
    public int PendingChunkCount { get; private set; }
    public int GeneratedChunkCount { get; private set; }
    public int ReleasedChunkCount { get; private set; }
    public int ActiveColliderChunkCount { get; private set; }
    public bool NearSafetyBoundary { get; private set; }
    public Vector2Int ViewerChunk => lastCenter;
    [NonSerialized] public bool captureStageTimings;
    public StreamFrameTiming LastTimings => frameTiming;
    [Serializable] public struct StreamFrameTiming
    {
        public int frame;
        public double totalMs, recenterMs, mountainsMs, groundMs, waterMs, treesMs, meadowMs, colliderMs, releaseMs, grassMs;
    }
    private StreamFrameTiming frameTiming;
    private enum Stage { Total, Recenter, Mountains, Ground, Water, Trees, Meadow, Collider, Release, Grass }
    private static readonly ProfilerMarker[] StageMarkers = {
        new ProfilerMarker("Moonlit.Stream.Total"), new ProfilerMarker("Moonlit.Stream.Recenter"),
        new ProfilerMarker("Moonlit.Stream.Mountains"), new ProfilerMarker("Moonlit.Stream.Ground"),
        new ProfilerMarker("Moonlit.Stream.Water"), new ProfilerMarker("Moonlit.Stream.Trees"),
        new ProfilerMarker("Moonlit.Stream.Meadow"), new ProfilerMarker("Moonlit.Stream.Collider"),
        new ProfilerMarker("Moonlit.Stream.Release"), new ProfilerMarker("Moonlit.Stream.Grass") };
    private readonly struct StageScope : IDisposable
    {
        readonly MoonlitWorldStreamer owner;
        readonly Stage stage;
        readonly long start;
        readonly ProfilerMarker.AutoScope marker;
        public StageScope(MoonlitWorldStreamer owner, Stage stage)
        {
            this.owner = owner; this.stage = stage;
            start = owner.captureStageTimings ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            marker = StageMarkers[(int)stage].Auto();
        }
        public void Dispose()
        {
            marker.Dispose();
            if (start == 0) return;
            if (owner.frameTiming.frame != Time.frameCount) owner.frameTiming = new StreamFrameTiming { frame = Time.frameCount };
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            switch (stage) {
                case Stage.Total: owner.frameTiming.totalMs += ms; break;
                case Stage.Recenter: owner.frameTiming.recenterMs += ms; break;
                case Stage.Mountains: owner.frameTiming.mountainsMs += ms; break;
                case Stage.Ground: owner.frameTiming.groundMs += ms; break;
                case Stage.Water: owner.frameTiming.waterMs += ms; break;
                case Stage.Trees: owner.frameTiming.treesMs += ms; break;
                case Stage.Meadow: owner.frameTiming.meadowMs += ms; break;
                case Stage.Collider: owner.frameTiming.colliderMs += ms; break;
                case Stage.Release: owner.frameTiming.releaseMs += ms; break;
                case Stage.Grass: owner.frameTiming.grassMs += ms; break;
            }
        }
    }

    private readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>(MaximumActiveChunks);
    private readonly HashSet<Vector2Int> wanted = new HashSet<Vector2Int>();
    private readonly List<Vector2Int> ordered = new List<Vector2Int>(MaximumActiveChunks);
    private readonly List<Vector2Int> removal = new List<Vector2Int>(MaximumActiveChunks);
    private GameObject generated;
    private Vector2Int lastCenter;
    private int lastRadius = -1;
    private bool refreshNeeded = true;
    private bool wasStreaming;
    private readonly MoonlitGroundBuilder groundBuilder = new MoonlitGroundBuilder();
    private readonly List<Chunk> retiring = new List<Chunk>(MaximumActiveChunks);
    private IEnumerator distantWork;
    private Chunk building;
    private Vector2Int buildingKey;
    private IEnumerator groundWork, treeWork, meadowWork, grassWork;
    private int buildPhase;
    private const MeshColliderCookingOptions Cooking = MeshColliderCookingOptions.CookForFasterSimulation
        | MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices
        | MeshColliderCookingOptions.UseFastMidphase;

    private struct BakeGroundJob : IJob
    {
        public EntityId meshId;
        public void Execute() => Physics.BakeMesh(meshId, false, Cooking);
    }

    private sealed class Chunk
    {
        public GameObject Root;
        public GameObject TreeRoot;
        public GameObject Ground;
        public Mesh GroundMesh;
        public MeshCollider GroundCollider;
        public Mesh WaterMesh;
        public MoonlitMeadow Meadow;
        public MoonlitFineGrass Grass;
        public JobHandle Bake;
        public bool BakeScheduled, Baked;
        public readonly List<Collider> TreeColliders = new List<Collider>(32);
    }

    private struct WaterVertex
    {
        public Vector3 Position;
        public Vector2 Uv;
        public WaterVertex(Vector3 position, Vector2 uv) { Position = position; Uv = uv; }
        public static WaterVertex Lerp(WaterVertex a, WaterVertex b, float t)
            => new WaterVertex(Vector3.LerpUnclamped(a.Position, b.Position, t), Vector2.LerpUnclamped(a.Uv, b.Uv, t));
    }

    private void OnEnable()
    {
        refreshNeeded = true;
        wasStreaming = false;
        if (viewer == null && Camera.main != null) viewer = Camera.main.transform;
    }

    private void OnDisable() => Clear();

    private void OnValidate()
    {
        activeRadius = Mathf.Clamp(activeRadius, 1, 2);
        treesPerChunk = Mathf.Clamp(treesPerChunk, 0, 48);
        plantsPerChunk = Mathf.Clamp(plantsPerChunk, 1000, 12000);
        buildBudgetMs = Mathf.Clamp(buildBudgetMs, .25f, 4f);
        refreshNeeded = true;
    }

    private void Update()
    {
        using (new StageScope(this, Stage.Total)) Tick();
    }

    private void Tick()
    {
        if (!Application.isPlaying) return;
        if (!streamingEnabled || valley == null || viewer == null)
        {
            if (wasStreaming || chunks.Count > 0) Clear();
            wasStreaming = false;
            return;
        }

        wasStreaming = true;
        Vector3 local = valley.transform.InverseTransformPoint(viewer.position);
        NearSafetyBoundary = Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z)) >= CoordinateLimit - ChunkSize * 2;
        // The presentation controller owns returning the player to safety; this component never teleports them.
        if (Mathf.Abs(local.x) >= CoordinateLimit || Mathf.Abs(local.z) >= CoordinateLimit) return;
        Vector2Int center = new Vector2Int(Mathf.FloorToInt(local.x / ChunkSize), Mathf.FloorToInt(local.z / ChunkSize));
        int radius = Mathf.Clamp(activeRadius, 1, 2);
        if (refreshNeeded || center != lastCenter || radius != lastRadius)
        {
            using (new StageScope(this, Stage.Recenter)) Recenter(center, radius, new Vector2(local.x, local.z));
            refreshNeeded = false;
        }

        long deadline = System.Diagnostics.Stopwatch.GetTimestamp()
            + (long)(Mathf.Clamp(buildBudgetMs, .25f, 4f) * System.Diagnostics.Stopwatch.Frequency / 1000.0);
        // JobHandle.Complete is called only after IsCompleted during traversal.
        using (new StageScope(this, Stage.Collider))
        {
            // Ground becomes walkable while trees, flowers and grass are still being prepared.
            if (building != null && building.GroundMesh != null)
            {
                PrepareCollider(building);
                if (building.GroundCollider != null)
                {
                    if (!building.Root.activeSelf) building.Root.SetActive(true);
                    SetColliders(building, IsNear(buildingKey, center));
                }
            }
            RefreshColliders(center);
        }
        DrainRetired(false, 1);
        if (distantWork != null && System.Diagnostics.Stopwatch.GetTimestamp() < deadline)
        {
            bool more;
            using (new StageScope(this, Stage.Mountains)) more = distantWork.MoveNext();
            if (!more) { (distantWork as IDisposable)?.Dispose(); distantWork = null; }
        }
        while (System.Diagnostics.Stopwatch.GetTimestamp() < deadline)
        {
            if (building == null)
            {
                bool started = false;
                for (int i = 0; i < ordered.Count; i++)
                {
                    Vector2Int key = ordered[i];
                    if (chunks.ContainsKey(key)) continue;
                    if (chunks.Count >= MaximumActiveChunks) break;
                    BeginChunk(key); started = true; break;
                }
                if (!started) break;
            }
            if (!AdvanceChunk())
            {
                if (buildPhase >= 5 && !building.Baked) break;
                continue;
            }
            chunks.Add(buildingKey, building); building = null;
            GeneratedChunkCount++;
            // Keep activation, uploading and work on the following chunk in separate frames.
            break;
        }
        UpdateColliderCount();
        PendingChunkCount = Mathf.Max(0, wanted.Count - chunks.Count);
    }

    private void Recenter(Vector2Int center, int radius, Vector2 position)
    {
        EnsureRoot();
        lastCenter = center;
        lastRadius = radius;
        (distantWork as IDisposable)?.Dispose();
        distantWork = valley.UpdateDistantMountainsIncremental(
            new Vector2((center.x+.5f)*ChunkSize,(center.y+.5f)*ChunkSize),(radius+.5f)*ChunkSize);
        wanted.Clear();
        ordered.Clear();
        for (int z = -radius; z <= radius; z++)
        for (int x = -radius; x <= radius; x++)
        {
            var key = new Vector2Int(center.x + x, center.y + z);
            Vector2 origin = new Vector2(key.x * ChunkSize, key.y * ChunkSize);
            if (InsideAuthoredCore(origin) || !WithinSafetyRange(origin)) continue;
            wanted.Add(key);
            ordered.Add(key);
        }
        ordered.Sort((a, b) =>
        {
            float da = (new Vector2((a.x + .5f) * ChunkSize, (a.y + .5f) * ChunkSize) - position).sqrMagnitude;
            float db = (new Vector2((b.x + .5f) * ChunkSize, (b.y + .5f) * ChunkSize) - position).sqrMagnitude;
            int order = da.CompareTo(db);
            if (order != 0) return order;
            order = a.y.CompareTo(b.y);
            return order != 0 ? order : a.x.CompareTo(b.x);
        });

        removal.Clear();
        foreach (KeyValuePair<Vector2Int, Chunk> pair in chunks)
            if (!wanted.Contains(pair.Key)) removal.Add(pair.Key);
        foreach (Vector2Int key in removal)
        {
            Retire(chunks[key]);
            chunks.Remove(key);
        }
        removal.Clear();
        if (building != null && !wanted.Contains(buildingKey)) CancelBuild();
        PendingChunkCount = wanted.Count - chunks.Count;
        // Disable distant collision immediately; cook missing nearby collision incrementally in Update.
        foreach (KeyValuePair<Vector2Int, Chunk> pair in chunks)
            if (!IsNear(pair.Key, center)) SetColliders(pair.Value, false);
        UpdateColliderCount();
    }

    private bool InsideAuthoredCore(Vector2 origin)
    {
        // The authored size is 240 m (three chunks). Supporting a non-aligned core would require mesh clipping.
        return origin.x >= 0 && origin.y >= 0
            && origin.x + ChunkSize <= valley.size + .001f && origin.y + ChunkSize <= valley.size + .001f;
    }

    private static bool WithinSafetyRange(Vector2 origin)
        => origin.x >= -CoordinateLimit && origin.y >= -CoordinateLimit
            && origin.x + ChunkSize <= CoordinateLimit && origin.y + ChunkSize <= CoordinateLimit;

    private static bool IsNear(Vector2Int key, Vector2Int center)
        => Mathf.Abs(key.x - center.x) <= 1 && Mathf.Abs(key.y - center.y) <= 1;

    private void EnsureRoot()
    {
        if (generated != null) return;
        generated = new GameObject("Explorable Surroundings (streamed)") { hideFlags = HideFlags.DontSave };
        generated.transform.SetParent(valley.transform, false);
    }

    private void BeginChunk(Vector2Int key)
    {
        EnsureRoot();
        building = new Chunk(); buildingKey = key; buildPhase = 0;
        var chunk = building;
        chunk.Root = new GameObject($"Valley chunk {key.x}, {key.y}") { hideFlags = HideFlags.DontSave };
        chunk.Root.SetActive(false);
        chunk.Root.transform.SetParent(generated.transform, false);
        chunk.TreeRoot = new GameObject("Canopy (prepared incrementally)");
        chunk.TreeRoot.SetActive(false); chunk.TreeRoot.transform.SetParent(chunk.Root.transform, false);
        Vector2 origin = new Vector2(key.x * ChunkSize, key.y * ChunkSize);
        int cells = Mathf.Clamp(Mathf.RoundToInt(valley.resolution * ChunkSize / Mathf.Max(1, valley.size)), 16, 96);
        groundWork = groundBuilder.Build(valley, chunk.Root.transform, origin, ChunkSize, cells);
    }

    private bool AdvanceChunk()
    {
        Vector2 origin = new Vector2(buildingKey.x * ChunkSize, buildingKey.y * ChunkSize);
        switch (buildPhase)
        {
            case 0:
                bool moreGround;
                using (new StageScope(this, Stage.Ground)) moreGround = groundWork.MoveNext();
                if (moreGround) return false;
                (groundWork as IDisposable)?.Dispose(); groundWork = null;
                building.Ground = groundBuilder.Result; building.GroundMesh = groundBuilder.ResultMesh;
                building.Bake = new BakeGroundJob { meshId = building.GroundMesh.GetEntityId() }.Schedule();
                building.BakeScheduled = true;
                JobHandle.ScheduleBatchedJobs();
                buildPhase = 1; return false;
            case 1:
                int cells = Mathf.Clamp(Mathf.RoundToInt(valley.resolution * ChunkSize / Mathf.Max(1, valley.size)), 16, 96);
                using (new StageScope(this, Stage.Water)) building.WaterMesh = MakeClippedWater(building.Root.transform, origin, cells);
                treeWork = AddTrees(building, origin, ChunkSeed(buildingKey), false);
                buildPhase = 2; return false;
            case 2:
                bool moreTrees;
                using (new StageScope(this, Stage.Trees)) moreTrees = treeWork.MoveNext();
                if (moreTrees) return false;
                (treeWork as IDisposable)?.Dispose(); treeWork = null;
                building.TreeRoot.SetActive(true);
                building.Meadow = AddMeadow(building.Root, origin, meadowTemplate != null ? meadowTemplate.seed : valley.seed);
                meadowWork = building.Meadow != null ? building.Meadow.RebuildIncremental() : null;
                buildPhase = 3; return false;
            case 3:
                bool moreMeadow = false;
                using (new StageScope(this, Stage.Meadow)) if (meadowWork != null) moreMeadow = meadowWork.MoveNext();
                if (moreMeadow) return false;
                (meadowWork as IDisposable)?.Dispose(); meadowWork = null;
                building.Grass = AddGrass(building.Root, origin);
                grassWork = building.Grass != null ? building.Grass.RebuildIncremental() : null;
                buildPhase = 4; return false;
            case 4:
                bool moreGrass = false;
                using (new StageScope(this, Stage.Grass)) if (grassWork != null) moreGrass = grassWork.MoveNext();
                if (moreGrass) return false;
                (grassWork as IDisposable)?.Dispose(); grassWork = null;
                buildPhase = 5; return false;
            default:
                if (!building.Baked) return false;
                using (new StageScope(this, Stage.Meadow)) building.Root.SetActive(true);
                return true;
        }
    }

    private int ChunkSeed(Vector2Int key)
    {
        unchecked { return valley.seed * 486187739 ^ key.x * 73856093 ^ key.y * 19349663; }
    }

    private MoonlitMeadow AddMeadow(GameObject root, Vector2 origin, int seed)
    {
        if (meadowTemplate == null) return null;
        var meadow = root.AddComponent<MoonlitMeadow>();
        meadow.valley = valley;
        meadow.deferBuild = true;
        meadow.flowerLibrary = valley.GetComponent<MoonlitFlowerLibrary>();
        meadow.flowerPrefabs = meadowTemplate.flowerPrefabs;
        meadow.foliageMaterial = meadowTemplate.foliageMaterial;
        meadow.seed = seed;
        meadow.areaOrigin = origin;
        meadow.areaSize = ChunkSize;
        meadow.plantCount = Mathf.Clamp(plantsPerChunk, 1000, 12000);
        meadow.cellSize = 20;
        meadow.plantHeight = meadowTemplate.plantHeight;
        meadow.bankClearance = meadowTemplate.bankClearance;
        meadow.nearDistance = Mathf.Min(meadowTemplate.nearDistance, 20);
        meadow.viewDistance = meadowTemplate.viewDistance;
        meadow.distantDensity = meadowTemplate.distantDensity;
        meadow.castShadows = false;
        meadow.crossedCards = meadowTemplate.crossedCards;
        // The inactive root defers OnEnable until all fields are configured.
        return meadow;
    }

    private MoonlitFineGrass AddGrass(GameObject root, Vector2 origin)
    {
        MoonlitFineGrass template = meadowTemplate != null ? meadowTemplate.GetComponent<MoonlitFineGrass>() : null;
        if (template == null) return null;
        var grass = root.AddComponent<MoonlitFineGrass>();
        grass.valley = valley; grass.viewer = template.viewer != null ? template.viewer : viewer;
        grass.grassMaterial = template.grassMaterial; grass.seed = template.seed;
        grass.areaOrigin = origin; grass.areaSize = ChunkSize; grass.deferBuild = true;
        grass.tuftCount = 14000; grass.viewDistance = 42; grass.visibleTuftBudget = 14000;
        grass.cellSize = template.cellSize; grass.fullDensityDistance = template.fullDensityDistance;
        return grass;
    }

    private IEnumerator AddTrees(Chunk chunk, Vector2 origin, int seed, bool collision)
    {
        if (treePrefabs == null || treePrefabs.Length == 0 || treesPerChunk <= 0) yield break;
        var random = new System.Random(seed ^ 0x2E6A31);
        var positions = new List<Vector2>(48);
        int requested = Mathf.Clamp(treesPerChunk, 0, 48);
        for (int attempt = 0; attempt < requested * 16 && positions.Count < requested; attempt++)
        {
            yield return null;
            float x = origin.x + 7 + (float)random.NextDouble() * (ChunkSize - 14);
            float z = origin.y + 7 + (float)random.NextDouble() * (ChunkSize - 14);
            if (Mathf.Abs(x - valley.CreekX(z)) < valley.HalfWidth(z) + 5) continue;
            if (MoonlitLayout.WorldGladeMask(valley, x, z) > .15f || MoonlitLayout.IsClear(valley, x, z, 3)) continue;
            if (random.NextDouble() > MoonlitLayout.ForestDensity(valley, x, z)) continue;
            Vector2 point = new Vector2(x, z);
            bool crowded = false;
            foreach (Vector2 existing in positions) if ((point - existing).sqrMagnitude < 36) { crowded = true; break; }
            if (crowded) continue;
            GameObject prefab = treePrefabs[random.Next(treePrefabs.Length)];
            if (prefab == null) continue;
            GameObject tree = Instantiate(prefab, chunk.TreeRoot.transform);
            tree.name = "Surrounding canopy " + positions.Count;
            tree.transform.localPosition = new Vector3(x, valley.Height(x, z) - .06f, z);
            tree.transform.localRotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            tree.transform.localScale *= .8f + (float)random.NextDouble() * .45f;
            foreach (ForestWind wind in tree.GetComponentsInChildren<ForestWind>(true)) wind.enabled = false;
            foreach (MeshRenderer renderer in tree.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    string label = materials[i].name;
                    bool bark = label.IndexOf("trunk", StringComparison.OrdinalIgnoreCase) >= 0
                        || label.IndexOf("bark", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (bark && valley.treeBarkMaterial != null) materials[i] = valley.treeBarkMaterial;
                    else if (!bark && valley.treeLeafMaterial != null) materials[i] = valley.treeLeafMaterial;
                }
                renderer.sharedMaterials = materials;
                renderer.receiveShadows = true;
            }
            LODGroup group = tree.GetComponent<LODGroup>();
            if (group != null)
            {
                LOD[] levels = group.GetLODs();
                for (int i = 0; i < levels.Length; i++)
                    levels[i].screenRelativeTransitionHeight = i == 0 ? .25f : i == 1 ? .09f : .013f;
                group.SetLODs(levels);
            }
            Collider[] existingColliders = tree.GetComponentsInChildren<Collider>(true);
            if (existingColliders.Length == 0)
            {
                var capsule = tree.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0, 2, 0);
                capsule.height = 4;
                capsule.radius = .38f;
                capsule.enabled = collision;
                chunk.TreeColliders.Add(capsule);
            }
            else foreach (Collider item in existingColliders)
            {
                item.enabled = collision;
                chunk.TreeColliders.Add(item);
            }
            positions.Add(point);
        }
    }

    private Mesh MakeClippedWater(Transform parent, Vector2 origin, int segments)
    {
        if (valley.waterMaterial == null) return null;
        float minX = origin.x, maxX = origin.x + ChunkSize;
        bool intersects = false;
        for (int row = 0; row <= segments; row++)
        {
            float z = origin.y + ChunkSize * row / segments;
            float center = valley.CreekX(z), width = valley.WaterMeshHalfWidth(z);
            if (center + width >= minX && center - width <= maxX) { intersects = true; break; }
        }
        if (!intersects) return null;

        const int across = 4;
        var vertices = new List<Vector3>(segments * across * 6);
        var uv = new List<Vector2>(segments * across * 6);
        var normals = new List<Vector3>(segments * across * 6);
        var triangles = new List<int>(segments * across * 6);
        var clipA = new WaterVertex[8];
        var clipB = new WaterVertex[8];
        for (int row = 0; row < segments; row++)
        {
            float z0 = origin.y + ChunkSize * row / segments;
            float z1 = origin.y + ChunkSize * (row + 1) / segments;
            for (int column = 0; column < across; column++)
            {
                float u0 = (float)column / across, u1 = (float)(column + 1) / across;
                WaterVertex a = CreekVertex(z0, u0), b = CreekVertex(z1, u0);
                WaterVertex c = CreekVertex(z0, u1), d = CreekVertex(z1, u1);
                AddClippedTriangle(a, b, c, minX, maxX, clipA, clipB, vertices, uv, normals, triangles);
                AddClippedTriangle(c, b, d, minX, maxX, clipA, clipB, vertices, uv, normals, triangles);
            }
        }
        if (triangles.Count == 0) return null;
        var mesh = new Mesh { name = "Clipped surrounding creek", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        var go = new GameObject("Silver creek (clipped)");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = valley.waterMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        return mesh;
    }

    private WaterVertex CreekVertex(float z, float u)
    {
        Vector3 position = valley.WaterVertexAt(z, u, out Vector2 flowUv);
        return new WaterVertex(position, flowUv);
    }

    private static void AddClippedTriangle(WaterVertex a, WaterVertex b, WaterVertex c, float minX, float maxX,
        WaterVertex[] input, WaterVertex[] output, List<Vector3> vertices, List<Vector2> uv,
        List<Vector3> normals, List<int> triangles)
    {
        input[0] = a; input[1] = b; input[2] = c;
        int count = ClipAtX(input, 3, output, minX, true);
        count = ClipAtX(output, count, input, maxX, false);
        if (count < 3) return;
        int start = vertices.Count;
        Vector3 normal = Vector3.Cross(b.Position - a.Position, c.Position - a.Position).normalized;
        for (int i = 0; i < count; i++) { vertices.Add(input[i].Position); uv.Add(input[i].Uv); normals.Add(normal); }
        for (int i = 1; i < count - 1; i++) { triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1); }
    }

    private static int ClipAtX(WaterVertex[] input, int count, WaterVertex[] output, float boundary, bool keepGreater)
    {
        if (count == 0) return 0;
        int written = 0;
        WaterVertex previous = input[count - 1];
        bool previousInside = keepGreater ? previous.Position.x >= boundary : previous.Position.x <= boundary;
        for (int i = 0; i < count; i++)
        {
            WaterVertex current = input[i];
            bool inside = keepGreater ? current.Position.x >= boundary : current.Position.x <= boundary;
            if (inside != previousInside)
            {
                float denominator = current.Position.x - previous.Position.x;
                float t = Mathf.Abs(denominator) > .000001f ? (boundary - previous.Position.x) / denominator : 0;
                WaterVertex intersection = WaterVertex.Lerp(previous, current, t);
                intersection.Position.x = boundary;
                output[written++] = intersection;
            }
            if (inside) output[written++] = current;
            previous = current;
            previousInside = inside;
        }
        return written;
    }

    private bool RefreshColliders(Vector2Int center)
    {
        foreach (Vector2Int key in ordered)
        {
            if (!IsNear(key, center) || !chunks.TryGetValue(key, out Chunk chunk)) continue;
            if (chunk.GroundCollider == null)
            {
                if (!PrepareCollider(chunk)) continue;
                SetColliders(chunk, true);
                UpdateColliderCount();
                return true; // At most one ready collider is integrated per frame.
            }
            SetColliders(chunk, true);
        }
        UpdateColliderCount();
        return false;
    }

    private bool PrepareCollider(Chunk chunk)
    {
        if (chunk.GroundCollider != null) return true;
        if (chunk.GroundMesh == null) return false;
        if (!chunk.Baked)
        {
            if (!chunk.BakeScheduled || !chunk.Bake.IsCompleted) return false;
            chunk.Bake.Complete(); chunk.BakeScheduled = false; chunk.Baked = true;
        }
        // No MeshFilter on this object: AddComponent cannot implicitly trigger a default-options re-bake.
        var collision = new GameObject("Prepared ground collision");
        collision.transform.SetParent(chunk.Root.transform, false);
        chunk.GroundCollider = collision.AddComponent<MeshCollider>();
        chunk.GroundCollider.cookingOptions = Cooking;
        chunk.GroundCollider.sharedMesh = chunk.GroundMesh;
        return true;
    }

    private static void SetColliders(Chunk chunk, bool enabled)
    {
        if (chunk.GroundCollider != null) chunk.GroundCollider.enabled = enabled;
        foreach (Collider collider in chunk.TreeColliders) if (collider != null) collider.enabled = enabled;
    }

    private void UpdateColliderCount()
    {
        int count = 0;
        foreach (Chunk chunk in chunks.Values)
            if (chunk.GroundCollider != null && chunk.GroundCollider.enabled) count++;
        if (building != null && building.GroundCollider != null && building.GroundCollider.enabled) count++;
        ActiveColliderChunkCount = count;
    }

    [ContextMenu("Refresh surrounding world")]
    public void RefreshWorld()
    {
        Clear();
        refreshNeeded = true;
    }

    public void Clear()
    {
        (distantWork as IDisposable)?.Dispose(); distantWork = null;
        CancelBuild();
        foreach (Chunk chunk in chunks.Values) Retire(chunk);
        chunks.Clear(); wanted.Clear(); ordered.Clear(); removal.Clear();
        // Shutdown may join outstanding jobs; traversal never waits for their completion.
        DrainRetired(true, int.MaxValue);
        if (generated != null) { generated.SetActive(false); Dispose(generated); }
        generated = null;
        ActiveColliderChunkCount = 0;
        PendingChunkCount = 0;
        NearSafetyBoundary = false;
        refreshNeeded = true;
        lastRadius = -1;
    }

    private void CancelBuild()
    {
        (groundWork as IDisposable)?.Dispose(); groundWork = null;
        (treeWork as IDisposable)?.Dispose(); treeWork = null;
        (meadowWork as IDisposable)?.Dispose(); meadowWork = null;
        (grassWork as IDisposable)?.Dispose(); grassWork = null;
        if (building != null) { Retire(building); building = null; }
    }

    private void Retire(Chunk chunk)
    {
        if (chunk.Root != null) chunk.Root.SetActive(false);
        retiring.Add(chunk);
    }

    private void DrainRetired(bool shutdown, int limit)
    {
        for (int i = retiring.Count - 1; i >= 0 && limit > 0; i--)
        {
            Chunk chunk = retiring[i];
            if (chunk.BakeScheduled)
            {
                if (!shutdown && !chunk.Bake.IsCompleted) continue;
                chunk.Bake.Complete(); chunk.BakeScheduled = false;
            }
            ReleaseChunk(chunk); retiring.RemoveAt(i); limit--;
        }
    }

    private void ReleaseChunk(Chunk chunk)
    {
        using (new StageScope(this, Stage.Release)) {
        if (chunk.Root != null) chunk.Root.SetActive(false); // Stops meadow rendering immediately before deferred destruction.
        if (chunk.GroundMesh != null) Dispose(chunk.GroundMesh);
        if (chunk.WaterMesh != null) Dispose(chunk.WaterMesh);
        if (chunk.Root != null) Dispose(chunk.Root);
        ReleasedChunkCount++;
        }
    }

    private static void Dispose(UnityEngine.Object value)
    {
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
