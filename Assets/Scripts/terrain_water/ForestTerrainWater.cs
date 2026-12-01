using System;
using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public sealed partial class ForestTerrainWater : MonoBehaviour
{
    private static readonly int FlowTimeId = Shader.PropertyToID("_FlowTime");

    public int seed = 580;
    [Range(64, 240)] public int resolution = 180;
    [Min(40)] public float size = 160;
    [Range(1, 24)] public float hillHeight = 13;
    [Range(2, 8)] public float creekWidth = 4;
    [SerializeField, Min(0f)] private float creekSlope = .014f;
    [SerializeField, Range(0f, 1f)] private float creekHighlightStrength;
    [Range(0, 600)] public int treeCount = 5;
    public GameObject[] treePrefabs;
    public Shader surfaceShader;
    [SerializeField] private bool enableWind = false;
    [SerializeField, HideInInspector] private bool fittedBanks;
    [SerializeField, HideInInspector] private Transform authoredLandscape;
    [SerializeField, HideInInspector] private MeshFilter authoredCreek;
    public MeshFilter CreekSurface => authoredCreek;
    [NonSerialized] private GameObject generated;
    private readonly List<UnityEngine.Object> resources = new();
    private ForestWindField creekWindField;
    private Material creekMaterial;
    private Mesh creekMesh;
    private Vector3[] creekVertices;
    private Vector3[] creekWindUvRates;
    private Vector2[] creekWindDrift;

    private void OnEnable()
    {
        Rebuild();
    }

    private void OnDisable()
    {
        Clear();
    }

    private void Update()
    {
        if (creekMaterial && creekHighlightStrength > 0f)
            creekMaterial.SetFloat(FlowTimeId, Application.IsPlaying(gameObject) ? Time.timeSinceLevelLoad : 0f);
    }

    private void FixedUpdate()
    {
        if (!Application.isPlaying || !creekMesh || creekWindDrift == null ||
            !creekWindField || !creekWindField.IsReady) return;

        Matrix4x4 localToWorld = transform.localToWorldMatrix;
        float driftStep = Time.fixedDeltaTime * 0.08f;
        for (int i = 0; i < creekWindDrift.Length; i++)
        {
            Vector3 point = localToWorld.MultiplyPoint3x4(creekVertices[i]);
            Vector2 wind = Vector2.ClampMagnitude(creekWindField.SampleWind(new Vector2(point.x, point.z)), 12f);
            Vector3 rates = creekWindUvRates[i];
            var creekWind = new Vector2((wind.x - rates.x * wind.y) * rates.y, rates.z * wind.y);
            creekWindDrift[i] += creekWind * driftStep;
        }
        creekMesh.uv2 = creekWindDrift;
    }

    public float CreekX(float z) => size * .5f + Mathf.Sin(z / size * 7.5f + .4f) * size * .105f
        + Mathf.Sin(z / size * 17f) * size * .025f;
    public float WaterHeight(float z) => 2.2f + z * creekSlope;
    public float HalfWidth(float z) => creekWidth * .5f * (1 + .16f * Mathf.Sin(z * .13f));

    public float Height(float x, float z)
    {
        float noise = 0, amplitude = 1, frequency = 1, weight = 0;
        // Each octave adds finer detail with half the previous amplitude.
        for (int octave = 0; octave < 4; octave++)
        {
            noise += Mathf.PerlinNoise(x / size * 3 * frequency + seed * .17f,
                z / size * 3 * frequency + seed * .31f) * amplitude;
            weight += amplitude;
            amplitude *= .5f;
            frequency *= 2;
        }
        float distance = Mathf.Abs(x - CreekX(z));
        // Blend the riverbed into the banks before adding the surrounding hills.
        float valley = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(HalfWidth(z), 23, distance));
        if (!fittedBanks)
        {
            float originalBank = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(HalfWidth(z) * .65f, HalfWidth(z) + 2.5f, distance));
            return WaterHeight(z) - .95f + originalBank * 1.65f + valley * (2 + noise / weight * hillHeight);
        }
        float bank = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(HalfWidth(z) - 2f, HalfWidth(z) + 2f, distance));
        return WaterHeight(z) - .9f + bank * 1.8f + valley * (2 + noise / weight * hillHeight);
    }


    public void Rebuild()
    {
        Clear();
        if (authoredLandscape && authoredCreek)
        {
            if (Application.IsPlaying(gameObject))
            {
                // Animate private copies of the water UVs and material. The authored geometry stays intact.
                savedWaterMesh = authoredCreek.sharedMesh;
                savedWaterMaterial = authoredCreek.GetComponent<MeshRenderer>().sharedMaterial;
                creekMesh = Instantiate(savedWaterMesh);
                creekMaterial = Instantiate(authoredCreek.GetComponent<MeshRenderer>().sharedMaterial);
                resources.Add(creekMesh);
                resources.Add(creekMaterial);
                authoredCreek.sharedMesh = creekMesh;
                authoredCreek.GetComponent<MeshRenderer>().sharedMaterial = creekMaterial;
                BindWaterWind(creekMesh.vertices, creekMesh.uv);
            }
            return;
        }
        BuildPreview();
    }

    private void BuildPreview(bool plantTrees = true)
    {
        if (!surfaceShader || size < 40 || resolution < 2) return;
        // Recreate meshes on load instead of saving them in the scene.
        generated = new GameObject("Generated Terrain");
        generated.hideFlags = HideFlags.HideAndDontSave;
        generated.transform.SetParent(transform, false);
        var groundMaterial = MakeMaterial("Forest Ground", false);
        var waterMaterial = MakeMaterial("Creek Water", true);
        creekMaterial = waterMaterial;
        int n = Mathf.Clamp(resolution, 64, 240);
        var vertices = new Vector3[(n + 1) * (n + 1)];
        var colors = new Color[vertices.Length];
        for (int z = 0; z <= n; z++)
        for (int x = 0; x <= n; x++)
        {
            int i = z * (n + 1) + x;
            float px = x * size / n, pz = z * size / n;
            vertices[i] = new Vector3(px, Height(px, pz), pz);
            float bank = Mathf.InverseLerp(HalfWidth(pz) + 1, HalfWidth(pz) + 5, Mathf.Abs(px - CreekX(pz)));
            float patch = Mathf.PerlinNoise(px * .13f, pz * .13f);
            Color grass = Color.Lerp(new Color(.16f, .23f, .09f), new Color(.34f, .40f, .17f), patch);
            colors[i] = Color.Lerp(new Color(.40f, .34f, .23f), grass, bank);
        }
        var ground = MakeMesh("Ground", vertices, colors, GridTriangles(n, n), groundMaterial);
        ground.AddComponent<MeshCollider>().sharedMesh = ground.GetComponent<MeshFilter>().sharedMesh;

        const int segments = 320;
        var waterVertices = new Vector3[(segments + 1) * 2];
        var waterColors = new Color[waterVertices.Length];
        var waterUV = new Vector2[waterVertices.Length];
        float distanceAlongCreek = 0f;
        Vector3 previousCenter = default;
        for (int i = 0; i <= segments; i++)
        {
            float z = size * i / segments;
            var center = new Vector3(CreekX(z), WaterHeight(z), z);
            if (i > 0) distanceAlongCreek += Vector3.Distance(previousCenter, center);
            previousCenter = center;
            float halfWidth = HalfWidth(z) + (fittedBanks ? .65f : 0f); // Small skirt below the bank covers the triangulated shoreline.
            for (int side = 0; side < 2; side++)
            {
                int index = i * 2 + side;
                waterVertices[index] = center + Vector3.right * ((side * 2 - 1) * halfWidth);
                waterColors[index] = new Color(.12f, .39f, .41f, 1);
                waterUV[index] = new Vector2(side, distanceAlongCreek);
            }
        }
        waterMaterial.SetFloat("_FlowHighlightStrength", creekHighlightStrength);
        var creek = MakeMesh("Creek", waterVertices, waterColors, GridTriangles(1, segments), waterMaterial);
        creekMesh = creek.GetComponent<MeshFilter>().sharedMesh;
        creekMesh.uv = waterUV;
        BindWaterWind(waterVertices, waterUV);
        if (plantTrees) PlantForest(generated.transform, false);
    }

    private void BindWaterWind(Vector3[] waterVertices, Vector2[] waterUV)
    {
        int segments = waterVertices.Length / 2 - 1;
        if (Application.isPlaying && enableWind && creekHighlightStrength > 0 &&
            TryGetComponent(out creekWindField))
        {
            creekVertices = waterVertices;
            creekWindDrift = new Vector2[waterVertices.Length];
            creekWindUvRates = new Vector3[waterVertices.Length];
            for (int i = 0; i <= segments; i++)
            {
                int previous = 2 * Mathf.Max(0, i - 1);
                int next = 2 * Mathf.Min(segments, i + 1);
                int left = 2 * i;
                float dz = waterVertices[next].z - waterVertices[previous].z;
                float inverseWidth = 1f / (waterVertices[left + 1].x - waterVertices[left].x);
                float arcRate = (waterUV[next].y - waterUV[previous].y) / dz;
                // Subtract the bank's sideways slope so wind along the creek stays in its lane.
                for (int side = 0; side < 2; side++)
                {
                    float bankSlope = (waterVertices[next + side].x - waterVertices[previous + side].x) / dz;
                    creekWindUvRates[left + side] = new Vector3(bankSlope, inverseWidth, arcRate);
                }
            }
        }

    }

    private void PlantForest(Transform parent, bool authored)
    {
        if (treePrefabs == null || treePrefabs.Length == 0) return;
        var random = new System.Random(seed);
        var forest = new GameObject("Trees");
        forest.transform.SetParent(parent, false);
        var positions = new List<Vector2>();
        for (int attempt = 0; attempt < treeCount * 30 && positions.Count < treeCount; attempt++)
        {
            float x = 4 + (float)random.NextDouble() * (size - 8);
            float z = 4 + (float)random.NextDouble() * (size - 8);
            if (Mathf.Abs(x - CreekX(z)) < HalfWidth(z) + 5) continue;
            var position = new Vector2(x, z);
            // Keep at least five units between trees.
            if (positions.Exists(other => (other - position).sqrMagnitude < 25)) continue;
            var prefab = treePrefabs[random.Next(treePrefabs.Length)];
            if (!prefab) continue;
            GameObject tree;
#if UNITY_EDITOR
            if (authored) tree = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, forest.transform);
            else
#endif
                tree = Instantiate(prefab, forest.transform);
            tree.name = prefab.name;
            tree.transform.localPosition = new Vector3(x, Height(x, z) - .08f, z);
            tree.transform.localRotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            tree.transform.localScale *= .8f + (float)random.NextDouble() * .55f;

            if ((authored || Application.isPlaying) && enableWind)
            {
                if (!tree.TryGetComponent<ForestWind>(out _))
                {
                    tree.AddComponent<ForestWind>();
                }
            }

            positions.Add(position);
        }
    }

    private Material MakeMaterial(string label, bool water)
    {
        var material = new Material(surfaceShader) { name = label, hideFlags = HideFlags.HideAndDontSave };
        material.SetFloat("_Water", water ? 1 : 0);
        resources.Add(material);
        return material;
    }

    private GameObject MakeMesh(string label, Vector3[] vertices, Color[] colors, int[] triangles, Material material)
    {
        var mesh = new Mesh { name = label, hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        resources.Add(mesh);
        var meshObject = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
        meshObject.transform.SetParent(generated.transform, false);
        meshObject.GetComponent<MeshFilter>().sharedMesh = mesh;
        meshObject.GetComponent<MeshRenderer>().sharedMaterial = material;
        return meshObject;
    }

    private static int[] GridTriangles(int width, int length)
    {
        var triangles = new int[width * length * 6];
        int index = 0;
        for (int z = 0; z < length; z++)
        for (int x = 0; x < width; x++)
        {
            int a = z * (width + 1) + x, b = a + width + 1;
            triangles[index++] = a;
            triangles[index++] = b;
            triangles[index++] = a + 1;
            triangles[index++] = a + 1;
            triangles[index++] = b;
            triangles[index++] = b + 1;
        }
        return triangles;
    }

    private Mesh savedWaterMesh;
    private Material savedWaterMaterial;
    private void Clear()
    {
        if (authoredCreek && savedWaterMesh)
        {
            authoredCreek.sharedMesh = savedWaterMesh;
            authoredCreek.GetComponent<MeshRenderer>().sharedMaterial = savedWaterMaterial;
        }
        savedWaterMesh = null;
        savedWaterMaterial = null;
        creekWindField = null;
        creekMaterial = null;
        creekMesh = null;
        creekVertices = null;
        creekWindUvRates = null;
        creekWindDrift = null;
        if (generated) Dispose(generated);
        foreach (var resource in resources)
        {
            if (resource) Dispose(resource);
        }
        resources.Clear();
    }
    private static void Dispose(UnityEngine.Object obj)
    {
        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }
}
