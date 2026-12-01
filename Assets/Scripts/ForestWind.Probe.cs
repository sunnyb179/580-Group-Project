using UnityEngine;

public sealed partial class ForestWind
{
    // Read the same vertex before and after the existing CPU deformation.
    public bool ReadProbe(MeshFilter filter, int vertex, out Vector3 rest, out Vector3 posed)
    {
        rest = posed = Vector3.zero;
        foreach (var part in swayMeshes)
        {
            if (part.Filter != filter || vertex < 0 || vertex >= part.Rest.Length) continue;
            ApplySway(false, true);
            rest = transform.TransformPoint(part.Rest[vertex]);
            posed = filter.transform.TransformPoint(part.Vertices[vertex]);
            return true;
        }
        return false;
    }
}
