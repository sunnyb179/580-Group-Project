using UnityEngine;

public sealed partial class ForestWind
{
    private float leafFlutterDetail = 1f;
    private int lastGeometryFrame = -1;

    internal bool CanRenderGeometry => isActiveAndEnabled && swayMeshes.Count > 0;

    internal bool GeometryIntersects(Plane[] planes)
    {
        foreach (SwayMesh part in swayMeshes)
            if (part.Renderer != null && part.Renderer.enabled &&
                part.Renderer.gameObject.activeInHierarchy &&
                GeometryUtility.TestPlanesAABB(planes, part.Renderer.bounds)) return true;
        return false;
    }

    internal bool RenderGeometry(bool visibleOnly, float flutterDetail, int frame, bool force = false)
    {
        if (swayMeshes.Count == 0 || !force && (!CanRenderGeometry || lastGeometryFrame == frame))
            return false;
        lastGeometryFrame = frame;
        leafFlutterDetail = Mathf.Clamp01(flutterDetail);
        ApplySway(visibleOnly, !visibleOnly);
        return true;
    }
}
