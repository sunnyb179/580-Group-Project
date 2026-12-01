using UnityEngine;

public sealed partial class ForestWind
{
    private LODGroup distanceGroup;
    private LOD[] distanceLevels;
    private bool distanceManaged;
    private bool outsideRange;
    private int posedLod = -1;

    internal bool RenderAtDistance(bool inside, Vector3 eye, float projectionScale, bool orthographic)
    {
        if (!distanceManaged)
        {
            distanceGroup = GetComponent<LODGroup>();
            distanceLevels = distanceGroup && distanceGroup.enabled ? distanceGroup.GetLODs() : null;
            foreach (var part in swayMeshes)
            {
                part.WasForcedOff = part.Renderer.forceRenderingOff;
                part.Lod = -1;
                if (distanceLevels == null) continue;
                for (int i = 0; i < distanceLevels.Length; i++)
                    if (System.Array.IndexOf(distanceLevels[i].renderers, part.Renderer) >= 0)
                    {
                        part.Lod = i;
                        break;
                    }
            }
            distanceManaged = true;
        }

        bool hide = !inside;
        if (outsideRange != hide)
        {
            outsideRange = hide;
            foreach (var part in swayMeshes)
                if (part.Renderer) part.Renderer.forceRenderingOff = outsideRange || part.WasForcedOff;
        }
        if (!inside) return false;

        int lod = -1;
        if (distanceLevels != null && distanceLevels.Length > 0)
        {
            // Match the prefab's screen-height thresholds, retaining its last mesh up to the selected radius.
            Vector3 scale = transform.lossyScale;
            float height = distanceGroup.size * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)) * projectionScale;
            if (!orthographic)
                height /= Mathf.Max(.01f, Vector3.Distance(eye, transform.TransformPoint(distanceGroup.localReferencePoint)));
            lod = 0;
            while (lod + 1 < distanceLevels.Length && height < distanceLevels[lod].screenRelativeTransitionHeight) lod++;
            if (lod != posedLod) distanceGroup.ForceLOD(lod);
        }
        posedLod = lod;
        leafFlutterDetail = 1f;
        lastGeometryFrame = Time.frameCount;
        ApplyDistancePose(lod);
        return true;
    }

    internal void ReleaseDistanceRendering()
    {
        if (!distanceManaged) return;
        if (distanceGroup && distanceGroup.enabled && distanceGroup.gameObject.activeInHierarchy) distanceGroup.ForceLOD(-1);
        foreach (var part in swayMeshes)
            if (part.Renderer) part.Renderer.forceRenderingOff = part.WasForcedOff;
        distanceManaged = false;
        outsideRange = false;
        posedLod = -1;
    }
}
