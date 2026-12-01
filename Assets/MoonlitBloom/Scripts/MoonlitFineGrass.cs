using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Dense, short geometric grass under the flower meadow; one shared six-blade mesh.</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MoonlitFineGrass : MonoBehaviour
{
    public MoonlitValley valley;
    [Tooltip("Optional player transform used for Game-camera grass LOD.")]
    public Transform viewer;
    public Material grassMaterial;
    public int seed = 58019;
    public Vector2 areaOrigin;
    public float areaSize;
    public bool deferBuild;
    [Range(10000, 220000)] public int tuftCount = 190000;
    [Range(6f, 20f)] public float cellSize = 10f;
    [Range(5f, 20f)] public float fullDensityDistance = 20f;
    [Range(20f, 70f)] public float viewDistance = 52f;
    [Range(4000, 50000)] public int visibleTuftBudget = 42000;

    public int InstanceCount { get; private set; }
    public int LastVisibleTufts { get; private set; }
    public int LastDrawCalls { get; private set; }
    public int TrianglesPerTuft => 18;

    private const int BatchCapacity = 511;
    private readonly List<Cell> cells = new();
    private readonly List<Cell> visible = new();
    private readonly Plane[] frustum = new Plane[6];
    private static readonly Comparison<Cell> ByDistance = CompareCells;
    private Mesh mesh;
    private Material material;
    private bool rebuildPending = true;
    private Matrix4x4 builtMatrix;

    private sealed class Cell
    {
        public Bounds Bounds;
        public Matrix4x4[] Matrices;
        public float Distance;
        public int VisibleCount;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering -= RenderCamera;
        RenderPipelineManager.beginCameraRendering += RenderCamera;
        rebuildPending = true;
        if (valley != null&&!deferBuild&&cells.Count==0) Rebuild();
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= RenderCamera;
        if(!deferBuild)Clear();
    }

    private void OnDestroy() => Clear();

    private void OnValidate()
    {
        tuftCount = Mathf.Clamp(tuftCount, 10000, 220000);
        cellSize = Mathf.Clamp(cellSize, 6f, 20f);
        fullDensityDistance = Mathf.Clamp(fullDensityDistance, 5f, 20f);
        viewDistance = Mathf.Max(fullDensityDistance + 10f, viewDistance);
        visibleTuftBudget = Mathf.Clamp(visibleTuftBudget, 4000, 50000);
        rebuildPending = true;
    }

    private void Update()
    {
        if (valley == null||deferBuild) return;
        if (cells.Count > 0 && builtMatrix != valley.transform.localToWorldMatrix) rebuildPending = true;
        if (rebuildPending) Rebuild();
    }

    [ContextMenu("Rebuild Fine Grass")]
    public void Rebuild()
    {
        var work=RebuildIncremental();while(work.MoveNext()){};
    }
    public IEnumerator RebuildIncremental()
    {
        Clear();
        if (valley == null || !SystemInfo.supportsInstancing) yield break;
        Shader shader = grassMaterial != null ? grassMaterial.shader : Shader.Find("Moonlit Bloom/Foliage");
        if (shader == null) yield break;
        mesh = CreateTuftMesh();
        material = grassMaterial != null ? new Material(grassMaterial) : new Material(shader);
        material.name = "Moonlit fine grass (runtime)";
        material.hideFlags = HideFlags.HideAndDontSave;
        material.enableInstancing = true;
        material.SetTexture("_BaseMap", Texture2D.whiteTexture);
        material.SetTextureScale("_BaseMap", Vector2.one);
        material.SetTextureOffset("_BaseMap", Vector2.zero);
        material.SetColor("_BaseColor", new Color(0.23f, 0.38f, 0.22f));
        material.SetColor("_PetalTint", Color.white);
        material.SetFloat("_GrassMode", 1f);
        material.SetFloat("_PetalLift", 0f);
        material.SetFloat("_AmbientLift", 0.025f);
        material.SetFloat("_SwayAmount", 0.12f);
        material.SetFloat("_Cutoff", 0.1f);
        material.SetVector("_RootOS", Vector4.zero);
        material.SetVector("_TipOS", new Vector4(0f, 1f, 0f, 0f));

        float size = Mathf.Max(4f, areaSize>0?areaSize:valley.size);
        float span = Mathf.Clamp(cellSize, 6f, 20f);
        int side = Mathf.CeilToInt(size / span);
        var matrices = new List<Matrix4x4>[side * side];
        var bounds = new Bounds[side * side];
        var random = new System.Random(seed);
        builtMatrix = valley.transform.localToWorldMatrix;
        int requested = Mathf.Clamp(tuftCount, 10000, 220000);
        for (int attempt = 0; attempt < requested * 10 && InstanceCount < requested; attempt++)
        {
            if((attempt&63)==0)yield return null;
            Vector2 xz = SamplePosition(random, size);
            float x = xz.x, z = xz.y;
            if (x < areaOrigin.x+0.01f || z < areaOrigin.y+0.01f || x > areaOrigin.x+size-.01f || z > areaOrigin.y+size-.01f) continue;
            if (Mathf.Abs(x - valley.CreekX(z)) < valley.HalfWidth(z) + 0.42f) continue;
            if (MoonlitLayout.IsClear(valley,x,z,.80f)) continue;
            if ((xz - valley.cottageXZ).sqrMagnitude < 34f) continue;
            if (Mathf.Abs(z - valley.bridgeZ) < 3.1f && Mathf.Abs(x - valley.CreekX(z)) < valley.HalfWidth(z) + 4.8f) continue;
            float y = valley.Height(x, z);
            float dx = valley.Height(x + 0.3f, z) - valley.Height(x - 0.3f, z);
            float dz = valley.Height(x, z + 0.3f) - valley.Height(x, z - 0.3f);
            Vector3 normal = new Vector3(-dx, 0.6f, -dz).normalized;
            if (normal.y < 0.7f) continue;
            float growth = Mathf.PerlinNoise(x * 0.24f + 19.3f, z * 0.23f + valley.seed * 0.013f);
            float family=(float)random.NextDouble();
            float height = family<.72f?Mathf.Lerp(.11f,.31f,growth):family<.94f?Mathf.Lerp(.30f,.64f,growth):Mathf.Lerp(.62f,.95f,growth);
            height*=Mathf.Lerp(.78f,1.22f,(float)random.NextDouble());
            float width = Mathf.Lerp(0.14f, 0.24f, (float)random.NextDouble())*(family>.94f?1.5f:1);
            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), 0.6f);
            Quaternion rotation = tilt * Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            Vector3 position = new Vector3(x, y - 0.006f, z);
            int index = Mathf.Min(side - 1, (int)((x-areaOrigin.x) / span)) + side * Mathf.Min(side - 1, (int)((z-areaOrigin.y) / span));
            if (matrices[index] == null)
            {
                matrices[index] = new List<Matrix4x4>(256);
                bounds[index] = new Bounds(builtMatrix.MultiplyPoint3x4(position), Vector3.zero);
            }
            else bounds[index].Encapsulate(builtMatrix.MultiplyPoint3x4(position));
            matrices[index].Add(builtMatrix * Matrix4x4.TRS(position, rotation, new Vector3(width, height, width)));
            InstanceCount++;
        }
        for (int i = 0; i < matrices.Length; i++)
        {
            if (matrices[i] == null) continue;
            Bounds padded = bounds[i];
            padded.Expand(2f * Mathf.Max(1f, valley.transform.lossyScale.magnitude));
            cells.Add(new Cell { Bounds = padded, Matrices = matrices[i].ToArray() });
            yield return null;
        }
        // Reserve once; camera callbacks only clear/refill and sort this list.
        if (visible.Capacity < cells.Count) visible.Capacity = cells.Count;
    }

    private Vector2 SamplePosition(System.Random random, float size)
    {
        if(areaSize>0)return areaOrigin+new Vector2((float)random.NextDouble()*size,(float)random.NextDouble()*size);
        float mode = (float)random.NextDouble();
        float x, z;
        if(size>140&&mode<.28f){
            float angle=(float)random.NextDouble()*Mathf.PI*2,r=Mathf.Sqrt((float)random.NextDouble());
            x=MoonlitLayout.GladeCenter.x+Mathf.Cos(angle)*r*32;z=MoonlitLayout.GladeCenter.y+Mathf.Sin(angle)*r*36;
        }
        else if(size>140&&mode<.42f){
            z=Mathf.Lerp(98,165,(float)random.NextDouble());x=Mathf.Lerp(127,181,(float)random.NextDouble());
        }
        else if (size > 140f && mode < 0.66f)
        {
            bool left = random.NextDouble() < 0.72;
            z = Mathf.Lerp(20f, 76f, (float)random.NextDouble())
                + ((float)random.NextDouble() + (float)random.NextDouble() - 1f) * 6f;
            float offset = Mathf.Lerp(0.95f, left ? 11f : 8f, (float)random.NextDouble());
            x = left ? valley.PathX(z) - offset : valley.CreekX(z) + valley.HalfWidth(z) + offset;
        }
        else if (size > 140f && mode < 0.80f)
        {
            z = Mathf.Lerp(12f, 135f, (float)random.NextDouble());
            float offset = Mathf.Lerp(25f, 68f, (float)random.NextDouble());
            x = valley.CreekX(z) + (random.NextDouble() < 0.5 ? -offset : offset);
        }
        else if(size>140f&&mode<.94f)
        {
            // Continue the understory around the clearing instead of leaving its wooded slopes bare.
            float angle=(float)random.NextDouble()*Mathf.PI*2;
            float radius=Mathf.Sqrt(Mathf.Lerp(30f*30f,64f*64f,(float)random.NextDouble()));
            x=MoonlitLayout.GladeCenter.x+Mathf.Cos(angle)*radius;
            z=MoonlitLayout.GladeCenter.y+Mathf.Sin(angle)*radius;
        }
        else if (size > 140f && mode < 0.97f)
        {
            z = Mathf.Lerp(12f, 146f, (float)random.NextDouble());
            x = valley.CreekX(z) + Mathf.Lerp(-43f, 43f, (float)random.NextDouble());
        }
        else
        {
            x = 0.5f + (float)random.NextDouble() * (size - 1f);
            z = 0.5f + (float)random.NextDouble() * (size - 1f);
        }
        return new Vector2(x, z);
    }

    private static Mesh CreateTuftMesh()
    {
        const int blades = 6;
        var vertices = new Vector3[blades * 5];
        var uv = new Vector2[vertices.Length];
        var indices = new int[blades * 9];
        for (int blade = 0; blade < blades; blade++)
        {
            float angle = blade * 2.399963f;
            Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 across = new Vector3(-outward.z, 0f, outward.x);
            float height = 0.76f + 0.24f * ((blade * 7 % 11) / 10f);
            Vector3 root = outward * (0.08f + 0.025f * (blade % 3));
            Vector3 middle = root + Vector3.up * (height * 0.57f) + outward * (0.065f + blade * 0.011f);
            Vector3 tip = root + Vector3.up * height + outward * (0.23f + blade * 0.022f);
            int v = blade * 5;
            float width = 0.048f + 0.006f * (blade % 3);
            vertices[v] = root - across * width;
            vertices[v + 1] = root + across * width;
            vertices[v + 2] = middle - across * width * 0.68f;
            vertices[v + 3] = middle + across * width * 0.68f;
            vertices[v + 4] = tip;
            uv[v] = new Vector2(0f, 0f); uv[v + 1] = new Vector2(1f, 0f);
            uv[v + 2] = new Vector2(0.16f, 0.57f); uv[v + 3] = new Vector2(0.84f, 0.57f);
            uv[v + 4] = new Vector2(0.5f, 1f);
            int t = blade * 9;
            indices[t] = v; indices[t + 1] = v + 2; indices[t + 2] = v + 1;
            indices[t + 3] = v + 1; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
            indices[t + 6] = v + 2; indices[t + 7] = v + 4; indices[t + 8] = v + 3;
        }
        var result = new Mesh { name = "Six curved fine grass blades", hideFlags = HideFlags.HideAndDontSave };
        result.vertices = vertices; result.uv = uv; result.triangles = indices;
        result.RecalculateNormals(); result.RecalculateBounds();
        result.UploadMeshData(true);
        return result;
    }

    private void RenderCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!isActiveAndEnabled || camera == null || mesh == null || material == null || cells.Count == 0 || !gameObject.scene.isLoaded) return;
        if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
        if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
#if UNITY_EDITOR
        if (camera.cameraType == CameraType.SceneView && UnityEditor.SceneVisibilityManager.instance.IsHidden(gameObject)) return;
        ulong sceneMask = UnityEditor.SceneManagement.EditorSceneManager.GetSceneCullingMask(gameObject.scene);
#endif
        GeometryUtility.CalculateFrustumPlanes(camera, frustum);
        Vector3 eye = camera.cameraType == CameraType.Game && viewer != null
            && (viewer.position - camera.transform.position).sqrMagnitude < 144f ? viewer.position : camera.transform.position;
        float far = Mathf.Max(fullDensityDistance + 10f, viewDistance);
        float nearLimit = fullDensityDistance + 4f;
        int nearAvailable = 0, distantAvailable = 0;
        visible.Clear();
        foreach (Cell cell in cells)
        {
            if (!GeometryUtility.TestPlanesAABB(frustum, cell.Bounds)) continue;
            cell.Distance = Vector3.Distance(eye, cell.Bounds.ClosestPoint(eye));
            if (cell.Distance >= far) continue;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fullDensityDistance, far, cell.Distance));
            float density = (1f - t) * (1f - t);
            cell.VisibleCount = Mathf.FloorToInt(cell.Matrices.Length * density);
            if (cell.VisibleCount > 0)
            {
                visible.Add(cell);
                if (cell.Distance <= nearLimit) nearAvailable += cell.VisibleCount;
                else distantAvailable += cell.VisibleCount;
            }
        }
        visible.Sort(ByDistance);
        int remaining = Mathf.Max(1, visibleTuftBudget), total = 0, draws = 0;
        // Keep some of the bounded draw budget for visible slopes instead of consuming all of it
        // in the foreground. Unused distant capacity automatically returns to the near grass.
        int nearBudget = Mathf.Min(nearAvailable, Mathf.FloorToInt(remaining * 0.78f));
        int distantBudget = Mathf.Min(distantAvailable, remaining - nearBudget);
        nearBudget += Mathf.Min(nearAvailable - nearBudget, remaining - nearBudget - distantBudget);
        float nearFraction = nearAvailable > 0 ? nearBudget / (float)nearAvailable : 0f;
        float distantFraction = distantAvailable > 0 ? distantBudget / (float)distantAvailable : 0f;
        foreach (Cell cell in visible)
        {
            int count = Mathf.Min(Mathf.FloorToInt(cell.VisibleCount
                * (cell.Distance <= nearLimit ? nearFraction : distantFraction)), remaining);
            if (count <= 0) continue;
            var parameters = new RenderParams(material)
            {
                camera = camera, worldBounds = cell.Bounds, layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
                lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.Camera
            };
#if UNITY_EDITOR
            parameters.overrideSceneCullingMask = true; parameters.sceneCullingMask = sceneMask;
#endif
            for (int start = 0; start < count; start += BatchCapacity)
            {
                Graphics.RenderMeshInstanced(parameters, mesh, 0, cell.Matrices, Mathf.Min(BatchCapacity, count - start), start);
                draws++;
            }
            total += count;
            remaining -= count;
        }
        if (camera.cameraType == CameraType.Game) { LastVisibleTufts = total; LastDrawCalls = draws; }
    }

    private static int CompareCells(Cell a, Cell b) => a.Distance.CompareTo(b.Distance);

    [ContextMenu("Clear Fine Grass")]
    public void Clear()
    {
        cells.Clear(); visible.Clear();
        Dispose(mesh); Dispose(material);
        mesh = null; material = null;
        InstanceCount = LastVisibleTufts = LastDrawCalls = 0;
        rebuildPending = false;
    }

    private static void Dispose(UnityEngine.Object resource)
    {
        if (resource == null) return;
        if (Application.isPlaying) Destroy(resource);
        else DestroyImmediate(resource);
    }
}
