using System.Collections.Generic;
using UnityEngine;

public sealed partial class ForestWindField
{
    [Header("Geometry updates")]
    [SerializeField] private Camera viewCamera;
    [SerializeField, Range(8, 80)] private int geometryUpdatesPerFrame = 12;
    [SerializeField, Min(0f)] private float nearbyDistance = 25f;
    [SerializeField] private Vector2 leafFlutterFadeDistances = new(20f, 60f);

    private struct GeometryCandidate
    {
        public ForestWind Tree;
        public float DistanceSquared;
        public bool InView;
    }

    private readonly List<GeometryCandidate> geometryCandidates = new(128);
    private readonly Plane[] viewPlanes = new Plane[6];
    private readonly int[] nearestIndices = new int[4];
    private readonly float[] nearestDistances = new float[4];
    private readonly List<GameObject> cameraRoots = new(16);
    private readonly List<Camera> sceneCameras = new(8);
    private Camera cachedViewCamera;
    private float nextCameraSearch;
    private int visibleCursor;
    private int offscreenCursor;
    private int borrowCursor;

    public int GeometryUpdatesLastFrame { get; private set; }

    private void LateUpdate()
    {
        GeometryUpdatesLastFrame = 0;
        if (!IsReady) return;
        Camera camera = ResolveViewCamera();
        bool hasCamera = camera != null;
        Vector3 eye = hasCamera ? camera.transform.position : Vector3.zero;
        if (hasCamera) GeometryUtility.CalculateFrustumPlanes(camera, viewPlanes);

        geometryCandidates.Clear();
        for (int i = 0; i < nearestIndices.Length; i++)
        {
            nearestIndices[i] = -1;
            nearestDistances[i] = float.PositiveInfinity;
        }

        foreach (ForestWind tree in simulation.Trees)
        {
            if (tree == null || !tree.CanRenderGeometry) continue;
            float distance = hasCamera ? (tree.transform.position - eye).sqrMagnitude : float.PositiveInfinity;
            bool inView = hasCamera && tree.GeometryIntersects(viewPlanes);
            int index = geometryCandidates.Count;
            geometryCandidates.Add(new GeometryCandidate { Tree = tree, DistanceSquared = distance, InView = inView });
            if (!inView || distance > nearbyDistance * nearbyDistance) continue;
            for (int slot = 0; slot < nearestIndices.Length; slot++)
            {
                if (distance >= nearestDistances[slot]) continue;
                for (int shift = nearestIndices.Length - 1; shift > slot; shift--)
                {
                    nearestIndices[shift] = nearestIndices[shift - 1];
                    nearestDistances[shift] = nearestDistances[shift - 1];
                }
                nearestIndices[slot] = index;
                nearestDistances[slot] = distance;
                break;
            }
        }

        int budget = Mathf.Max(8, geometryUpdatesPerFrame);
        foreach (int index in nearestIndices)
            if (index >= 0 && RenderCandidate(index)) GeometryUpdatesLastFrame++;

        int remaining = budget - GeometryUpdatesLastFrame;
        int offscreenBudget = Mathf.Min(2, remaining);
        GeometryUpdatesLastFrame += RenderRotation(ref visibleCursor, 1, remaining - offscreenBudget);
        GeometryUpdatesLastFrame += RenderRotation(ref offscreenCursor, 0, offscreenBudget);
        GeometryUpdatesLastFrame += RenderRotation(ref borrowCursor, -1, budget - GeometryUpdatesLastFrame);
    }

    private int RenderRotation(ref int cursor, int visibility, int budget)
    {
        int count = geometryCandidates.Count;
        if (count == 0 || budget <= 0) return 0;
        cursor %= count;
        int rendered = 0;
        for (int scanned = 0; scanned < count && rendered < budget; scanned++)
        {
            int index = cursor;
            cursor = (cursor + 1) % count;
            GeometryCandidate candidate = geometryCandidates[index];
            if (visibility >= 0 && candidate.InView != (visibility == 1)) continue;
            if (RenderCandidate(index)) rendered++;
        }
        return rendered;
    }

    private bool RenderCandidate(int index)
    {
        GeometryCandidate candidate = geometryCandidates[index];
        return candidate.Tree.RenderGeometry(candidate.InView, FlutterDetail(candidate.DistanceSquared), Time.frameCount);
    }

    private float FlutterDetail(float distanceSquared)
    {
        float start = Mathf.Max(0f, leafFlutterFadeDistances.x);
        float end = Mathf.Max(start + 0.01f, leafFlutterFadeDistances.y);
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, Mathf.Sqrt(distanceSquared)));
    }

    private Camera ResolveViewCamera()
    {
        if (IsUsableCamera(viewCamera)) return viewCamera;
        if (IsUsableCamera(cachedViewCamera)) return cachedViewCamera;
        if (Time.unscaledTime < nextCameraSearch) return null;
        nextCameraSearch = Time.unscaledTime + 0.5f;
        cachedViewCamera = null;
        cameraRoots.Clear();
        gameObject.scene.GetRootGameObjects(cameraRoots);
        foreach (GameObject root in cameraRoots)
        {
            sceneCameras.Clear();
            root.GetComponentsInChildren(true, sceneCameras);
            foreach (Camera candidate in sceneCameras)
            {
                if (!IsUsableCamera(candidate)) continue;
                if (cachedViewCamera == null) cachedViewCamera = candidate;
                if (candidate.CompareTag("MainCamera")) return cachedViewCamera = candidate;
            }
        }
        return cachedViewCamera;
    }

    private bool IsUsableCamera(Camera camera)
    {
        return camera != null && camera.isActiveAndEnabled && camera.cameraType == CameraType.Game &&
            camera.gameObject.scene == gameObject.scene;
    }

    [ContextMenu("Refresh All Tree Geometry")]
    public void RefreshGeometry()
    {
        if (AcquireSimulation() == null) return;
        Camera camera = ResolveViewCamera();
        Vector3 eye = camera != null ? camera.transform.position : Vector3.zero;
        foreach (ForestWind tree in simulation.Trees)
        {
            if (tree == null) continue;
            float distance = camera != null ? (tree.transform.position - eye).sqrMagnitude : float.PositiveInfinity;
            tree.RenderGeometry(false, FlutterDetail(distance), Time.frameCount, true);
        }
    }
}
