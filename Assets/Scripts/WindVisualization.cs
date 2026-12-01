using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class WindVisualization : MonoBehaviour
{
    [Flags]
    public enum View
    {
        Pathlines = 1,
        Streamlines = 2,
        Streaklines = 4,
        Arrows = 8,
        Heatmap = 16
    }

    public static readonly View[] Views = { View.Pathlines, View.Streamlines, View.Streaklines, View.Arrows, View.Heatmap };
    public static readonly string[] Labels = { "Particle trails", "Streamlines", "Streaklines", "Wind arrows", "Wind speed heatmap" };

    [SerializeField] private ForestWindField windField;
    [SerializeField] private ForestWind wind;
    [SerializeField] private ForestTerrainWater terrain;
    [SerializeField] private MoonlitValley finalTerrain;
    [SerializeField] private Transform followViewer;
    [SerializeField] private bool controlsInGraphicsMenu;
    [SerializeField, Range(.25f,3f)] private float lineScale = 1f;
    [SerializeField, Range(.25f,2f)] private float density = 1f;
    public float DisplayHeight => traceHeight;
    public float LineScale => lineScale;
    public float Density => density;
    public void ConfigureDisplay(float height, float width, float count)
    {
        traceHeight = Mathf.Clamp(height, 1f, 20f);
        lineScale = Mathf.Clamp(width, .25f, 3f);
        bool reset = !Mathf.Approximately(density, count);
        density = Mathf.Clamp(count, .25f, 2f);
        if (reset) lastRevision = int.MinValue;
        meshDirty = true;
    }
    [SerializeField] private Material overlayMaterial;
    [SerializeField] private View visibleViews = View.Pathlines;
    [SerializeField] private Vector2 area = new(26f, 18f);
    [SerializeField] private float traceHeight = 2.5f;
    [SerializeField, Min(1f)] private float maximumLegendSpeed = 16f;

    private const int HistoryLength = 32;
    private const int StreakLength = 28;
    private const float EmissionInterval = 0.12f;
    private static readonly Color32 Slow = new(64, 126, 255, 255);
    private static readonly Color32 Fast = new(255, 178, 65, 255);
    private static readonly Color32 TrailColor = new(169, 241, 255, 235);
    private static readonly Color32 StreamColor = new(151, 255, 179, 220);
    private static readonly Color32 StreakColor = new(244, 143, 255, 235);

    private sealed class Tracer
    {
        public readonly Vector2[] History = new Vector2[HistoryLength];
        public Vector2 Position;
        public int Head;
        public int Count;
        public int Generation;

        public void Add(Vector2 point)
        {
            Position = point;
            History[Head] = point;
            Head = (Head + 1) % History.Length;
            Count = Mathf.Min(Count + 1, History.Length);
        }
    }

    private sealed class Streak
    {
        public readonly List<Vector2> Points = new(StreakLength);
        public Vector2 Source;
    }

    private Tracer[] tracers = Array.Empty<Tracer>();
    private Streak[] streaks = Array.Empty<Streak>();
    private readonly List<Vector3> vertices = new(12000);
    private readonly List<Color32> colors = new(12000);
    private readonly List<int> indices = new(18000);
    private Mesh mesh;
    private bool meshDirty;
    private float lastTime = -1f;
    private float lastEmission;
    private float inletDirection;
    private float traceAccumulator;
    private float meshOriginY;
    private Matrix4x4 worldToMesh;
    private Vector2 domainCenter;
    private Vector2 domainSize;
    private bool flowsAlongX;
    private int streakColumns;
    private int streakRows;
    private int sourceInstanceId;
    private int lastRevision = int.MinValue;
    private ForestTerrainWater surfaceTerrain;
    private int surfaceSignature;
    private int surfaceResolution;
    private float surfaceSize;
    private float surfaceCellWidth;
    private Matrix4x4 worldToTerrain;
    private float[] surfaceHeights;
    private Vector3[] surfaceVertices;
    private Vector2[] surfacePoints;
    private int[] surfaceTriangles;
    private Color32[] heatmapColors;
    private float lastHeatmapTime = float.NegativeInfinity;

    private Vector2 Center => domainCenter;
    private Vector2 HalfArea => domainSize * 0.5f;
    private bool LargeDomain => Mathf.Max(domainSize.x, domainSize.y) > 40f;
    private float FlowLength => flowsAlongX ? domainSize.x : domainSize.y;
    private float CrossLength => flowsAlongX ? domainSize.y : domainSize.x;

    public bool IsVisible(View view) => (visibleViews & view) != 0;

    public void SetVisible(View view, bool visible)
    {
        if (visible == IsVisible(view)) return;
        visibleViews = visible ? visibleViews | view : visibleViews & ~view;
        if (visible && lastTime >= 0f)
        {
            if (view == View.Pathlines) ResetTracers();
            if (view == View.Streaklines) ResetStreaks(lastTime);
        }
        if (isActiveAndEnabled) meshDirty = true;
    }

    private void OnEnable()
    {
        if (!Application.isPlaying || overlayMaterial == null) return;
        mesh = new Mesh
        {
            name = "Wind visualization",
            hideFlags = HideFlags.DontSave,
            indexFormat = IndexFormat.UInt32
        };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        GetComponent<MeshRenderer>().sharedMaterial = overlayMaterial;
        lastTime = -1f;
        lastRevision = int.MinValue;
        sourceInstanceId = 0;
        surfaceSignature = 0;
        meshDirty = false;
    }

    private void OnDisable()
    {
        if (mesh == null) return;
        GetComponent<MeshFilter>().sharedMesh = null;
        Destroy(mesh);
        mesh = null;
        meshDirty = false;
    }

    private void FixedUpdate()
    {
        if (mesh == null) return;
        if (!TryGetSimulation(out float time, out int revision, out int sourceId))
        {
            if (lastTime >= 0f) mesh.Clear();
            lastTime = -1f;
            meshDirty = false;
            return;
        }

        bool domainChanged = RefreshDomain();
        if (lastTime < 0f || time < lastTime || revision != lastRevision ||
            sourceId != sourceInstanceId || domainChanged)
        {
            lastRevision = revision;
            sourceInstanceId = sourceId;
            ResetTraces(time);
            lastTime = time;
            meshDirty = true;
            return;
        }
        if (time <= lastTime) return;

        float dt = time - lastTime;
        lastTime = time;
        traceAccumulator += dt;
        if (traceAccumulator < (LargeDomain ? 0.05f : 0.033f)) return;
        dt = traceAccumulator;
        traceAccumulator = 0f;

        if (IsVisible(View.Pathlines)) AdvanceTracers(dt);
        if (IsVisible(View.Streaklines)) AdvanceStreaks(dt, time);
        meshDirty = true;
    }

    private void LateUpdate()
    {
        if (!meshDirty || mesh == null) return;
        Rebuild();
        meshDirty = false;
    }

    private void ResetTraces(float time)
    {
        Vector2 velocity = SampleWind(Center);
        flowsAlongX = Mathf.Abs(velocity.x) >= Mathf.Abs(velocity.y);
        inletDirection = (flowsAlongX ? velocity.x : velocity.y) >= 0f ? 1f : -1f;
        int tracerCount = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp(Mathf.CeilToInt(domainSize.x * domainSize.y / 128f), 54, 192) * density), 16, 384);
        if (tracers.Length != tracerCount) tracers = new Tracer[tracerCount];
        streakColumns = LargeDomain ? Mathf.Clamp(Mathf.CeilToInt(FlowLength / 40f), 1, 4) : 1;
        streakRows = Mathf.Clamp(Mathf.RoundToInt((LargeDomain ? Mathf.Clamp(Mathf.CeilToInt(CrossLength / 12f), 5, 12) : 5) * density), 2, 20);
        int streakCount = streakColumns * streakRows;
        if (streaks.Length != streakCount) streaks = new Streak[streakCount];
        traceAccumulator = 0f;
        lastHeatmapTime = float.NegativeInfinity;
        ResetTracers();
        ResetStreaks(time);
    }

    private bool TryGetSimulation(out float time, out int revision, out int sourceId)
    {
        time = 0f;
        revision = 0;
        sourceId = 0;
        if (windField != null)
        {
            if (!windField.isActiveAndEnabled || !windField.IsReady) return false;
            time = windField.SimulationTime;
            revision = windField.Revision;
            sourceId = windField.GetInstanceID();
            return true;
        }
        if (wind == null || !wind.isActiveAndEnabled || !wind.TryGetWindTime(out time)) return false;
        sourceId = wind.GetInstanceID();
        return true;
    }

    private Vector2 SampleWind(Vector2 point) => windField != null
        ? windField.SampleWind(point)
        : wind.SampleWind(point);

    private bool RefreshDomain()
    {
        ForestTerrainWater nextTerrain = windField != null ? windField.Terrain : terrain;
        Vector2 nextSize = new(Mathf.Max(0.1f, area.x), Mathf.Max(0.1f, area.y));
        Vector2 nextCenter = new(transform.position.x, transform.position.z);
        if (windField != null)
        {
            nextSize = Vector2.one * windField.Size;
            nextCenter = windField.Origin + nextSize * 0.5f;
        }
        else if (nextTerrain != null)
        {
            float size = nextTerrain.size;
            Vector3 center = nextTerrain.transform.TransformPoint(new Vector3(size * 0.5f, 0f, size * 0.5f));
            nextCenter = new Vector2(center.x, center.z);
            nextSize = new Vector2(size * Mathf.Abs(nextTerrain.transform.lossyScale.x),
                size * Mathf.Abs(nextTerrain.transform.lossyScale.z));
        }

        if (finalTerrain)
        {
            nextTerrain = null;
            nextSize = area;
            Vector3 eye = followViewer ? followViewer.position : transform.position;
            nextCenter = new Vector2(Mathf.Round(eye.x / 8f) * 8f, Mathf.Round(eye.z / 8f) * 8f);
        }
        int signature = finalTerrain
            ? HashCode.Combine(finalTerrain.GetInstanceID(), finalTerrain.seed, finalTerrain.size,
                finalTerrain.hillHeight, finalTerrain.creekWidth, nextCenter, nextSize, finalTerrain.transform.localToWorldMatrix)
            : GetSurfaceSignature(nextTerrain);
        bool changed = nextCenter != domainCenter || nextSize != domainSize ||
            nextTerrain != surfaceTerrain || signature != surfaceSignature;
        domainCenter = nextCenter;
        domainSize = nextSize;
        surfaceTerrain = nextTerrain;
        if (signature != surfaceSignature || (surfaceTerrain != null && surfaceHeights == null))
        {
            surfaceSignature = signature;
            CacheSurface();
        }
        return changed;
    }

    private static int GetSurfaceSignature(ForestTerrainWater source)
    {
        if (source == null) return 0;
        return HashCode.Combine(source.GetInstanceID(), source.seed, source.resolution, source.size,
            source.hillHeight, source.creekWidth, source.transform.localToWorldMatrix);
    }

    private void CacheSurface()
    {
        surfaceHeights = null;
        surfaceVertices = null;
        surfacePoints = null;
        surfaceTriangles = null;
        heatmapColors = null;
        lastHeatmapTime = float.NegativeInfinity;
        if (finalTerrain)
        {
            surfaceResolution = 48;
            surfaceSize = Mathf.Max(domainSize.x, domainSize.y);
            surfaceCellWidth = surfaceSize / surfaceResolution;
            Vector2 origin = domainCenter - Vector2.one * surfaceSize * .5f;
            worldToTerrain = Matrix4x4.Translate(new Vector3(-origin.x, 0f, -origin.y));
            int length = (surfaceResolution + 1) * (surfaceResolution + 1);
            surfaceHeights = new float[length]; surfaceVertices = new Vector3[length];
            surfacePoints = new Vector2[length]; heatmapColors = new Color32[length];
            for (int z = 0; z <= surfaceResolution; z++)
            for (int x = 0; x <= surfaceResolution; x++)
            {
                Vector3 point = new Vector3(origin.x + x * surfaceCellWidth, 0f, origin.y + z * surfaceCellWidth);
                Vector3 local = finalTerrain.transform.InverseTransformPoint(point);
                float y = finalTerrain.Height(local.x, local.z);
                if (Mathf.Abs(local.x - finalTerrain.CreekX(local.z)) < finalTerrain.HalfWidth(local.z) + surfaceCellWidth * 2f)
                    y = Mathf.Max(y, finalTerrain.WaterHeight(local.z));
                local.y = y;
                point.y = finalTerrain.transform.TransformPoint(local).y;
                int i = z * (surfaceResolution + 1) + x;
                surfaceVertices[i] = point; surfaceHeights[i] = point.y; surfacePoints[i] = new Vector2(point.x, point.z);
            }
            BuildSurfaceTriangles();
            return;
        }
        if (surfaceTerrain == null) return;

        surfaceResolution = Mathf.Clamp(surfaceTerrain.resolution, 64, 240);
        surfaceSize = surfaceTerrain.size;
        surfaceCellWidth = surfaceSize / surfaceResolution;
        worldToTerrain = surfaceTerrain.transform.worldToLocalMatrix;
        Matrix4x4 terrainToWorld = surfaceTerrain.transform.localToWorldMatrix;
        int count = (surfaceResolution + 1) * (surfaceResolution + 1);
        surfaceHeights = new float[count];
        surfaceVertices = new Vector3[count];
        surfacePoints = new Vector2[count];
        heatmapColors = new Color32[count];
        for (int z = 0; z <= surfaceResolution; z++)
        for (int x = 0; x <= surfaceResolution; x++)
        {
            float px = x * surfaceCellWidth;
            float pz = z * surfaceCellWidth;
            float height = surfaceTerrain.Height(px, pz);
            // Lift creek-edge cells as well, so their triangles clear the water.
            if (Mathf.Abs(px - surfaceTerrain.CreekX(pz)) <= surfaceTerrain.HalfWidth(pz) + surfaceCellWidth * 3f)
                height = Mathf.Max(height, surfaceTerrain.WaterHeight(pz));
            int index = z * (surfaceResolution + 1) + x;
            Vector3 position = terrainToWorld.MultiplyPoint3x4(new Vector3(px, height, pz));
            surfaceHeights[index] = position.y;
            surfaceVertices[index] = position;
            surfacePoints[index] = new Vector2(position.x, position.z);
        }

        BuildSurfaceTriangles();
    }

    private void BuildSurfaceTriangles()
    {
        surfaceTriangles = new int[surfaceResolution * surfaceResolution * 6];
        int triangle = 0;
        // Match the ground mesh diagonal instead of spanning over its ridges.
        for (int z = 0; z < surfaceResolution; z++)
        for (int x = 0; x < surfaceResolution; x++)
        {
            int a = z * (surfaceResolution + 1) + x;
            int b = a + surfaceResolution + 1;
            surfaceTriangles[triangle++] = a;
            surfaceTriangles[triangle++] = b;
            surfaceTriangles[triangle++] = a + 1;
            surfaceTriangles[triangle++] = a + 1;
            surfaceTriangles[triangle++] = b;
            surfaceTriangles[triangle++] = b + 1;
        }
    }

    private void ResetTracers()
    {
        for (int i = 0; i < tracers.Length; i++)
        {
            tracers[i] ??= new Tracer();
            tracers[i].Generation = 0;
            SpawnTracer(tracers[i], i, true);
        }
    }

    private void ResetStreaks(float time)
    {
        lastEmission = time - EmissionInterval;
        for (int i = 0; i < streaks.Length; i++)
        {
            streaks[i] ??= new Streak();
            Streak streak = streaks[i];
            streak.Points.Clear();
            int column = i / streakRows;
            int row = i % streakRows;
            float across = Mathf.Lerp(-0.9f, 0.9f, row / (float)(streakRows - 1));
            float downwind = streakColumns == 1 ? -1f + 0.4f / FlowLength
                : Mathf.Lerp(-0.94f, 0.65f, column / (float)(streakColumns - 1));
            streak.Source = FlowPoint(downwind * inletDirection, across);
        }
    }

    private void SpawnTracer(Tracer tracer, int index, bool scatter)
    {
        float lane = Mathf.Repeat(index * 0.618034f + tracer.Generation * 0.381966f, 1f);
        float depth = scatter ? Mathf.Repeat(index * 0.754878f, 1f) * 1.8f - 0.9f : -inletDirection * 0.97f;
        tracer.Head = 0;
        tracer.Count = 0;
        tracer.Add(FlowPoint(depth, lane * 1.9f - 0.95f));
        tracer.Generation++;
    }

    private Vector2 FlowPoint(float downwind, float across) => Center +
        (flowsAlongX ? new Vector2(downwind * HalfArea.x, across * HalfArea.y)
            : new Vector2(across * HalfArea.x, downwind * HalfArea.y));

    private bool Contains(Vector2 point)
    {
        Vector2 delta = point - Center;
        return Mathf.Abs(delta.x) <= HalfArea.x && Mathf.Abs(delta.y) <= HalfArea.y;
    }

    private Vector2 Advect(Vector2 point, float dt)
    {
        Vector2 midpoint = point + SampleWind(point) * (0.5f * dt);
        return point + SampleWind(midpoint) * dt;
    }

    private void AdvanceTracers(float dt)
    {
        for (int i = 0; i < tracers.Length; i++)
        {
            Tracer tracer = tracers[i];
            Vector2 next = Advect(tracer.Position, dt);
            if (Contains(next)) tracer.Add(next);
            else SpawnTracer(tracer, i, false);
        }
    }

    private void AdvanceStreaks(float dt, float time)
    {
        bool emit = time - lastEmission >= EmissionInterval;
        if (emit) lastEmission = time;
        foreach (Streak streak in streaks)
        {
            for (int i = streak.Points.Count - 1; i >= 0; i--)
            {
                Vector2 point = Advect(streak.Points[i], dt);
                if (Contains(point)) streak.Points[i] = point;
                else streak.Points.RemoveAt(i);
            }
            if (!emit) continue;
            if (streak.Points.Count == StreakLength) streak.Points.RemoveAt(0);
            streak.Points.Add(streak.Source);
        }
    }

    private void Rebuild()
    {
        if (mesh == null) return;
        vertices.Clear();
        colors.Clear();
        indices.Clear();
        meshOriginY = transform.position.y;
        worldToMesh = transform.worldToLocalMatrix;

        if (TryGetSimulation(out _, out _, out _) && lastTime >= 0f)
        {
            if (IsVisible(View.Heatmap)) DrawHeatmap();
            if (IsVisible(View.Arrows)) DrawArrows();
            if (IsVisible(View.Streamlines)) DrawStreamlines();
            if (IsVisible(View.Streaklines) && streaks.Length > 0) DrawStreaklines();
            if (IsVisible(View.Pathlines) && tracers.Length > 0) DrawPathlines();
        }

        mesh.Clear();
        if (indices.Count == 0) return;
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
    }

    private void DrawPathlines()
    {
        float halfWidth = (LargeDomain ? 0.0325f : 0.019f) * lineScale;
        for (int i = 0; i < tracers.Length; i++)
        {
            Tracer tracer = tracers[i];
            float height = traceHeight + (i % 3 - 1) * 0.52f;
            int start = (tracer.Head - tracer.Count + HistoryLength) % HistoryLength;
            int firstVertex = vertices.Count;
            for (int j = 0; j < tracer.Count; j++)
            {
                Vector2 point = tracer.History[(start + j) % HistoryLength];
                Vector2 before = tracer.History[(start + Mathf.Max(0, j - 1)) % HistoryLength];
                Vector2 after = tracer.History[(start + Mathf.Min(tracer.Count - 1, j + 1)) % HistoryLength];
                Vector2 tangent = after - before;
                Vector2 side = new Vector2(-tangent.y, tangent.x).normalized * halfWidth;
                float y = SampleSurfaceHeight(point) + height;
                Color32 color = TrailColor;
                color.a = (byte)(TrailColor.a * j / Mathf.Max(1, tracer.Count - 1));
                vertices.Add(worldToMesh.MultiplyPoint3x4(new Vector3(point.x - side.x, y, point.y - side.y)));
                vertices.Add(worldToMesh.MultiplyPoint3x4(new Vector3(point.x + side.x, y, point.y + side.y)));
                colors.Add(color);
                colors.Add(color);
                if (j > 0)
                {
                    int current = firstVertex + j * 2;
                    AddQuadIndices(current - 2, current - 1, current + 1, current);
                }
            }
            Vector2 dot = Vector2.one * (LargeDomain ? 0.075f : 0.049f);
            Quad(tracer.Position - dot, tracer.Position + new Vector2(dot.x, -dot.y),
                tracer.Position + dot, tracer.Position + new Vector2(-dot.x, dot.y),
                height, TrailColor, TrailColor, TrailColor, TrailColor);
        }
    }

    private void DrawStreamlines()
    {
        float height = traceHeight + 0.82f;
        int lanes = Mathf.Clamp(Mathf.RoundToInt((LargeDomain ? Mathf.Clamp(Mathf.CeilToInt(CrossLength / 5f), 9, 32) : 9) * density), 3, 48);
        float stepLength = Mathf.Max(0.32f, FlowLength / 160f);
        int steps = Mathf.Clamp(Mathf.CeilToInt(FlowLength * 1.35f / stepLength), 96, 216);
        for (int lane = 0; lane < lanes; lane++)
        {
            Vector2 point = FlowPoint(-inletDirection * (1f - 0.3f / FlowLength),
                Mathf.Lerp(-0.95f, 0.95f, lane / (float)(lanes - 1)));
            for (int step = 0; step < steps; step++)
            {
                Vector2 velocity = SampleWind(point);
                if (velocity.sqrMagnitude < 0.0001f) break;
                Vector2 next = point + stepLength * SampleWind(point + stepLength * 0.5f * velocity.normalized).normalized;
                if (!Contains(next)) break;
                if (step % 3 != 2) Segment(point, next, height, LargeDomain ? 0.065f : 0.034f, StreamColor);
                if (step % 15 == 10) Arrowhead(next, next - point, height, LargeDomain ? 0.4f : 0.24f, StreamColor);
                point = next;
            }
        }
    }

    private void DrawStreaklines()
    {
        float height = traceHeight - 0.78f;
        foreach (Streak streak in streaks)
        {
            for (int i = 1; i < streak.Points.Count; i++)
            {
                Color32 color = StreakColor;
                color.a = (byte)Mathf.Lerp(85f, StreakColor.a, i / (float)(streak.Points.Count - 1));
                Segment(streak.Points[i - 1], streak.Points[i], height, LargeDomain ? 0.09f : 0.065f, color);
            }
        }
    }

    private void DrawArrows()
    {
        int columns = Mathf.Clamp(Mathf.RoundToInt((LargeDomain ? Mathf.Clamp(Mathf.CeilToInt(domainSize.x / 6f), 13, 32) : 13) * density), 5, 48);
        int rows = Mathf.Clamp(Mathf.RoundToInt((LargeDomain ? Mathf.Clamp(Mathf.CeilToInt(domainSize.y / 6f), 9, 32) : 9) * density), 5, 48);
        for (int z = 0; z < rows; z++)
        for (int x = 0; x < columns; x++)
        {
            Vector2 point = GridPoint((x + 0.5f) / columns, (z + 0.5f) / rows);
            Vector2 velocity = SampleWind(point);
            float speed = velocity.magnitude;
            if (speed < 0.001f) continue;
            Vector2 shaft = velocity.normalized * Mathf.Min(speed * 0.105f, 1.65f);
            Color32 color = SpeedColor(speed, 245);
            Vector2 tip = point + shaft * 0.5f;
            float height = finalTerrain ? traceHeight : surfaceTerrain != null ? .3f : .16f;
            Segment(point - shaft * 0.5f, tip - shaft * 0.12f, height, LargeDomain ? 0.09f : 0.05f, color);
            Arrowhead(tip, shaft, height, Mathf.Min(shaft.magnitude * 0.45f, LargeDomain ? 0.45f : 0.33f), color);
        }
    }

    private void DrawHeatmap()
    {
        if (surfaceVertices != null)
        {
            DrawTerrainHeatmap();
            return;
        }
        const int columns = 32;
        const int rows = 22;
        for (int z = 0; z <= rows; z++)
        for (int x = 0; x <= columns; x++)
        {
            Vector2 point = GridPoint(x / (float)columns, z / (float)rows);
            AddVertex(point, 0.06f, SpeedColor(SampleWind(point).magnitude, 112));
            if (x == 0 || z == 0) continue;
            int d = vertices.Count - 1;
            int a = d - columns - 2;
            AddQuadIndices(a, a + 1, d, d - 1);
        }
    }

    private void DrawTerrainHeatmap()
    {
        bool updateColors = lastTime - lastHeatmapTime >= 0.1f;
        if (updateColors) lastHeatmapTime = lastTime;
        for (int i = 0; i < surfaceVertices.Length; i++)
        {
            if (updateColors) heatmapColors[i] = SpeedColor(SampleWind(surfacePoints[i]).magnitude, 100);
            vertices.Add(worldToMesh.MultiplyPoint3x4(surfaceVertices[i] + Vector3.up * 0.08f));
            colors.Add(heatmapColors[i]);
        }

        indices.AddRange(surfaceTriangles);
    }

    private Vector2 GridPoint(float x, float z) => Center + Vector2.Scale(new Vector2(x - 0.5f, z - 0.5f), domainSize);

    private Color32 SpeedColor(float speed, byte alpha)
    {
        Color32 color = Color32.Lerp(Slow, Fast, Mathf.Clamp01(speed / Mathf.Max(1f, maximumLegendSpeed)));
        color.a = alpha;
        return color;
    }

    private void Segment(Vector2 a, Vector2 b, float height, float width, Color32 color)
    {
        Vector2 direction = b - a;
        if (direction.sqrMagnitude < 0.000001f) return;
        Vector2 side = new Vector2(-direction.y, direction.x).normalized * (width * lineScale * 0.5f);
        int sections = surfaceHeights != null && height < 1f
            ? Mathf.Clamp(Mathf.CeilToInt(direction.magnitude / (surfaceCellWidth * 0.7f)), 1, 8)
            : 1;
        for (int i = 0; i < sections; i++)
        {
            Vector2 start = Vector2.Lerp(a, b, i / (float)sections);
            Vector2 end = Vector2.Lerp(a, b, (i + 1f) / sections);
            Quad(start - side, end - side, end + side, start + side, height, color, color, color, color);
        }
    }

    private void Arrowhead(Vector2 tip, Vector2 direction, float height, float size, Color32 color)
    {
        Vector2 axis = direction.normalized * size * lineScale;
        Vector2 side = new Vector2(-axis.y, axis.x) * 0.48f;
        int start = vertices.Count;
        AddVertex(tip, height, color);
        AddVertex(tip - axis - side, height, color);
        AddVertex(tip - axis + side, height, color);
        indices.Add(start);
        indices.Add(start + 1);
        indices.Add(start + 2);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float height, Color32 ca, Color32 cb, Color32 cc, Color32 cd)
    {
        int start = vertices.Count;
        AddVertex(a, height, ca);
        AddVertex(b, height, cb);
        AddVertex(c, height, cc);
        AddVertex(d, height, cd);
        AddQuadIndices(start, start + 1, start + 2, start + 3);
    }

    private void AddVertex(Vector2 point, float height, Color32 color)
    {
        Vector3 worldPosition = new(point.x, SampleSurfaceHeight(point) + height, point.y);
        vertices.Add(worldToMesh.MultiplyPoint3x4(worldPosition));
        colors.Add(color);
    }

    private float SampleSurfaceHeight(Vector2 point)
    {
        if (surfaceHeights == null) return meshOriginY;
        Vector3 local = worldToTerrain.MultiplyPoint3x4(new Vector3(point.x, 0f, point.y));
        float gx = Mathf.Clamp01(local.x / surfaceSize) * surfaceResolution;
        float gz = Mathf.Clamp01(local.z / surfaceSize) * surfaceResolution;
        int x = Mathf.Min(Mathf.FloorToInt(gx), surfaceResolution - 1);
        int z = Mathf.Min(Mathf.FloorToInt(gz), surfaceResolution - 1);
        float tx = gx - x;
        float tz = gz - z;
        int a = z * (surfaceResolution + 1) + x;
        int b = a + surfaceResolution + 1;
        if (tx + tz <= 1f)
            return surfaceHeights[a] + tx * (surfaceHeights[a + 1] - surfaceHeights[a])
                + tz * (surfaceHeights[b] - surfaceHeights[a]);
        return surfaceHeights[b + 1] + (1f - tx) * (surfaceHeights[b] - surfaceHeights[b + 1])
            + (1f - tz) * (surfaceHeights[a + 1] - surfaceHeights[b + 1]);
    }

    private void AddQuadIndices(int a, int b, int c, int d)
    {
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
        indices.Add(a);
        indices.Add(c);
        indices.Add(d);
    }

    private void OnGUI()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || controlsInGraphicsMenu) return;
        DrawControls(new Vector2(16f, 16f));
    }

    public void DrawControls(Vector2 position)
    {
        if (ForestGraphicsSettings.MenuOpen || Cursor.lockState == CursorLockMode.Locked) return;

        bool showLegend = IsVisible(View.Heatmap) || IsVisible(View.Arrows);
        float height = showLegend ? 180f : 142f;
        GUILayout.BeginArea(new Rect(position.x, position.y, 200f, height), GUI.skin.box);
        GUILayout.Label("Wind visualization");
        for (int i = 0; i < Views.Length; i++)
        {
            View view = Views[i];
            bool wasVisible = IsVisible(view);
            bool show = GUILayout.Toggle(wasVisible, Labels[i]);
            if (show != wasVisible) SetVisible(view, show);
        }
        if (showLegend) DrawLegend();
        GUILayout.EndArea();
    }

    private void DrawLegend()
    {
        Rect bar = GUILayoutUtility.GetRect(165f, 8f);
        const int segments = 20;
        Color previous = GUI.color;
        for (int i = 0; i < segments; i++)
        {
            GUI.color = SpeedColor(maximumLegendSpeed * i / (segments - 1f), 255);
            GUI.DrawTexture(new Rect(bar.x + i * bar.width / segments, bar.y, bar.width / segments + 1f, bar.height), Texture2D.whiteTexture);
        }
        GUI.color = previous;
        GUILayout.BeginHorizontal();
        GUILayout.Label("0");
        GUILayout.FlexibleSpace();
        GUILayout.Label($"{maximumLegendSpeed:g} m/s");
        GUILayout.EndHorizontal();
    }
}
