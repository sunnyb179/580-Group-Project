using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Reusable scratch buffers; each advance samples at most 32 terrain vertices.</summary>
public sealed class MoonlitGroundBuilder
{
    Vector3[] vertices, normals;
    Vector2[] uv;
    Color[] colors;
    int[] indices;
    int bufferCells;
    public GameObject Result { get; private set; }
    public Mesh ResultMesh { get; private set; }

    public IEnumerator Build(MoonlitValley valley, Transform parent, Vector2 origin, float span, int cells)
    {
        Result = null; ResultMesh = null;
        int count = (cells + 1) * (cells + 1);
        if (vertices == null || bufferCells != cells)
        {
            bufferCells = cells;
            vertices = new Vector3[count]; normals = new Vector3[count];
            uv = new Vector2[count]; colors = new Color[count]; indices = new int[cells * cells * 6];
            int t = 0;
            for (int z = 0; z < cells; z++) for (int x = 0; x < cells; x++)
            {
                int i = z * (cells + 1) + x;
                indices[t++] = i; indices[t++] = i + cells + 1; indices[t++] = i + 1;
                indices[t++] = i + 1; indices[t++] = i + cells + 1; indices[t++] = i + cells + 2;
            }
            yield return null;
        }
        float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            float x = origin.x + (i % (cells + 1)) * span / cells;
            float z = origin.y + (i / (cells + 1)) * span / cells;
            float y = valley.Height(x, z);
            vertices[i] = new Vector3(x, y, z); uv[i] = new Vector2(x * .18f, z * .18f);
            // Identical sampling to the authored mesh, including normals at shared chunk edges.
            normals[i] = new Vector3(valley.Height(x - .2f, z) - valley.Height(x + .2f, z), .4f,
                valley.Height(x, z - .2f) - valley.Height(x, z + .2f)).normalized;
            colors[i] = valley.SampleGroundColor(x, z);
            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            if ((i & 31) == 31) yield return null;
        }
        yield return null;
        var mesh = new Mesh { name = "Streamed Moonlit ground", hideFlags = HideFlags.DontSave };
        if (count > 65535) mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = vertices; mesh.uv = uv; mesh.colors = colors; mesh.normals = normals;
        mesh.SetTriangles(indices, 0, false);
        mesh.bounds = new Bounds(new Vector3(origin.x + span * .5f, (minY + maxY) * .5f, origin.y + span * .5f),
            new Vector3(span, Mathf.Max(.01f, maxY - minY), span));
        ResultMesh = mesh;
        var go = new GameObject("Rolling flower hills"); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = valley.groundMaterial;
        Result = go;
    }
}
