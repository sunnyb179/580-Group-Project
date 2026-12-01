using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[ExecuteAlways, DisallowMultipleComponent]
public sealed class CreekReflection : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Camera mirrorCamera;
    [SerializeField] private MeshFilter water;
    [SerializeField, Range(.2f, 1f)] private float resolutionScale = .5f;
    [SerializeField] private LayerMask reflectedLayers = ~((1 << 4) | (1 << 2) | (1 << 5));
    [SerializeField, Min(0f)] private float clipOffset = .025f;
    private static readonly int Map = Shader.PropertyToID("_CreekMirrorMap");
    private static readonly int VP = Shader.PropertyToID("_CreekMirrorVP");
    private static readonly int Active = Shader.PropertyToID("_CreekMirrorActive");
    private static readonly Unity.Profiling.ProfilerMarker DrawMirror = new("Creek.RenderReflection");
    private readonly UniversalRenderPipeline.SingleCameraRequest request = new();
    private MaterialPropertyBlock properties;
    private Renderer surface;
    private Mesh planeMesh;
    private Vector3 localPoint, localNormal;
    private RenderTexture target;
    private bool rendering;

    private void OnEnable()
    {
        properties ??= new MaterialPropertyBlock();
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    private void BeforeCamera(ScriptableRenderContext context, Camera source)
    {
        if (rendering || !water || !mirrorCamera || source == mirrorCamera) return;
        if (source != playerCamera && (Application.isPlaying || source.cameraType != CameraType.SceneView)) return;
        if (!surface) surface = water.GetComponent<Renderer>();
        if (!surface || !surface.enabled || !water.sharedMesh) return;
        if (planeMesh != water.sharedMesh)
        {
            planeMesh = water.sharedMesh;
            // The first face belongs to the baked, sloping water strip.
            var points = planeMesh.vertices;
            if (points.Length < 4) return;
            localPoint = points[0];
            localNormal = Vector3.Cross(points[2] - points[0], points[1] - points[0]).normalized;
        }
        Vector3 point = water.transform.TransformPoint(localPoint);
        Vector3 normal = water.transform.worldToLocalMatrix.transpose.MultiplyVector(localNormal).normalized;
        if (Vector3.Dot(source.transform.position - point, normal) <= .015f)
        {
            SetActive(false);
            return;
        }
        int width = Mathf.Max(1, Mathf.RoundToInt(source.pixelWidth * resolutionScale));
        int height = Mathf.Max(1, Mathf.RoundToInt(source.pixelHeight * resolutionScale));
        if (!target || target.width != width || target.height != height)
        {
            ReleaseTarget();
            target = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Creek reflection", hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            target.Create();
        }
        rendering = true;
        try
        {
            mirrorCamera.cullingMask = source.cullingMask & reflectedLayers & ~(1 << water.gameObject.layer);
            mirrorCamera.clearFlags = source.clearFlags;
            mirrorCamera.backgroundColor = source.backgroundColor;
            mirrorCamera.nearClipPlane = source.nearClipPlane;
            mirrorCamera.farClipPlane = source.farClipPlane;
            mirrorCamera.orthographic = source.orthographic;
            mirrorCamera.orthographicSize = source.orthographicSize;
            mirrorCamera.fieldOfView = source.fieldOfView;
            mirrorCamera.aspect = source.aspect;
            Vector3 eye = source.transform.position;
            mirrorCamera.transform.SetPositionAndRotation(eye - 2f * Vector3.Dot(eye-point, normal) * normal,
                Quaternion.LookRotation(Vector3.Reflect(source.transform.forward, normal), -Vector3.Reflect(source.transform.up, normal)));
            mirrorCamera.projectionMatrix = source.projectionMatrix;
            Matrix4x4 view = mirrorCamera.worldToCameraMatrix;
            Vector3 p = view.MultiplyPoint(point + normal * clipOffset);
            Vector3 n = view.MultiplyVector(normal).normalized;
            var clip = new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
            mirrorCamera.projectionMatrix = mirrorCamera.CalculateObliqueMatrix(clip);
            request.destination = target;
            using (DrawMirror.Auto())
                RenderPipeline.SubmitRenderRequest(mirrorCamera, request);
            surface.GetPropertyBlock(properties);
            properties.SetTexture(Map, target);
            properties.SetMatrix(VP, mirrorCamera.projectionMatrix * view);
            properties.SetFloat(Active, 1f);
            surface.SetPropertyBlock(properties);
        }
        finally { rendering = false; }
    }

    private void SetActive(bool value)
    {
        if (!surface) return;
        surface.GetPropertyBlock(properties);
        properties.SetFloat(Active, value ? 1f : 0f);
        surface.SetPropertyBlock(properties);
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        SetActive(false);
        ReleaseTarget();
    }

    private void ReleaseTarget()
    {
        if (!target) return;
        request.destination = null;
        target.Release();
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
        target = null;
    }
}
