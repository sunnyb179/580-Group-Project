using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class MoonlitValley
{
    // Reused between rebuilds. The live mesh remains intact until a complete replacement is ready.
    Vector3[] horizonVertices, horizonNormals;
    Color[] horizonColors;
    int[] horizonIndices;

    public IEnumerator UpdateDistantMountainsIncremental(Vector2 center, float innerExtent)
    {
        if (!generated) yield break;
        const int around = 160, deep = 24;
        const int count = (around + 1) * (deep + 1);
        if (horizonVertices == null)
        {
            horizonVertices = new Vector3[count]; horizonNormals = new Vector3[count];
            horizonColors = new Color[count]; horizonIndices = new int[around * deep * 6];
            yield return null;
        }
        float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            int r = i / (around + 1), a = i % (around + 1);
            float angle = a / (float)around * Mathf.PI * 2;
            float radius = Mathf.Lerp(innerExtent, 1150, Mathf.Pow(r / (float)deep, 1.5f));
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            direction /= Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            float x = center.x + direction.x * radius, z = center.y + direction.y * radius;
            float y = Height(x, z) - .05f;
            horizonVertices[i] = new Vector3(x, y, z);
            horizonNormals[i] = new Vector3(Height(x - .5f, z) - Height(x + .5f, z), 1,
                Height(x, z - .5f) - Height(x, z + .5f)).normalized;
            horizonColors[i] = new Color(.26f, .34f, .23f, 1);
            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            if ((i & 31) == 31) yield return null;
        }
        int written = 0;
        for (int r = 0; r < deep; r++) for (int a = 0; a < around; a++)
        {
            int i = r * (around + 1) + a;
            AddHorizonTriangle(i, i + 1, i + around + 1, ref written);
            AddHorizonTriangle(i + 1, i + around + 2, i + around + 1, ref written);
            if ((a & 63) == 63) yield return null;
        }
        yield return null;
        if (!generated) yield break;
        if (!distantMesh)
        {
            distantMesh = new Mesh { name = "Distant continuous terrain" };
            var go = CreateMesh("Layered distant mountains", distantMesh, groundMaterial, generated.transform);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        distantMesh.Clear(); distantMesh.vertices = horizonVertices; distantMesh.colors = horizonColors;
        distantMesh.normals = horizonNormals; distantMesh.SetTriangles(horizonIndices, 0, written, 0, false);
        distantMesh.bounds = new Bounds(new Vector3(center.x, (minY + maxY) * .5f, center.y),
            new Vector3(2300, Mathf.Max(.01f, maxY - minY), 2300));
    }

    void AddHorizonTriangle(int a, int b, int c, ref int written)
    {
        Vector3 midpoint = (horizonVertices[a] + horizonVertices[b] + horizonVertices[c]) / 3;
        if (midpoint.x >= 0 && midpoint.z >= 0 && midpoint.x <= size && midpoint.z <= size) return;
        horizonIndices[written++] = a; horizonIndices[written++] = b; horizonIndices[written++] = c;
    }
}
