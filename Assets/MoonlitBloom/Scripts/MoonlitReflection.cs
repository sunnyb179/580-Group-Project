using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Optional, bounded-cost reflection of the creek's gently sloping plane. One camera and one
/// persistent texture; no renderer feature and no rendering from inside a rendering callback.
/// Unity 6.3's documented SingleCameraRequest path supports the active URP RenderGraph renderer.
/// https://docs.unity3d.com/6000.3/Documentation/Manual/urp/User-Render-Requests.html
/// Plane reflection / oblique clipping reference: Unity-Technologies/BoatAttack,
/// Packages/com.verasl.water-system/Scripts/Rendering/PlanarReflections.cs.
/// Shader interface: q = mul(_MoonlitReflectionVP, float4(positionWS, 1)); uv = q.xy/q.w*.5+.5.
/// The matrix produces Unity texture UV orientation, NOT GPU raster clip orientation. In particular,
/// D3D render-texture sampling must not inherit GetGPUProjectionMatrix(..., true)'s Y inversion.
/// This matches BoatAttack's ComputeScreenPos convention, which cancels _ProjectionParams.x.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(900)]
public sealed class MoonlitReflection : MonoBehaviour
{
    public MoonlitValley valley;
    [Tooltip("Only the tagged MainCamera is accepted. Leave empty to resolve Camera.main.")]
    public Camera sourceCamera;
    public bool reflectionEnabled = true;
    [Range(.25f, .5f)] public float resolutionScale = .5f;
    [Range(256, 1280)] public int maximumWidth = 960;
    [Range(3, 12)] public int updateEveryFrames = 3;
    [Range(1, 30)] public int maximumUpdatesPerSecond = 30;
    [Range(80, 250)] public float reflectionDistance = 220f;
    [Range(.01f, .2f)] public float clipPlaneOffset = .055f;
    public LayerMask reflectLayers = -1;
    [Tooltip("-1 uses the pipeline's default renderer. Use the scene's Forward renderer, without expensive custom features.")]
    public int rendererIndex = -1;
    public bool previewInEditMode = true;

    public bool IsReady { get; private set; }
    public int RenderCount { get; private set; }
    public string LastFailure { get; private set; }
    public RenderTexture ReflectionTexture => reflectionTexture;
    public Camera ReflectionCamera => reflectionCamera;

    static readonly int TextureId = Shader.PropertyToID("_MoonlitPlanarReflection");
    static readonly int MatrixId = Shader.PropertyToID("_MoonlitReflectionVP");
    static readonly int ParamsId = Shader.PropertyToID("_MoonlitReflectionParams");
    static MoonlitReflection owner;
    static bool submittingRequest;
    readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
    Camera reflectionCamera;
    UniversalAdditionalCameraData reflectionData;
    RenderTexture reflectionTexture;
    Matrix4x4 reflectionVP;
    int lastRenderFrame = -1000;
    double nextRenderTime;
    bool failed;

    void OnEnable()
    {
        if (owner == null) owner = this;
        lastRenderFrame = -1000;
        nextRenderTime = 0;
        failed = false;
        LastFailure = null;
        // This callback only binds existing data. It NEVER issues another render request.
        RenderPipelineManager.beginCameraRendering += BindForCamera;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BindForCamera;
        Clear();
    }

    void OnDestroy() => Clear();

    void OnValidate()
    {
        resolutionScale = Mathf.Clamp(resolutionScale, .25f, .5f);
        maximumWidth = Mathf.Clamp(maximumWidth, 256, 1280);
        updateEveryFrames = Mathf.Clamp(updateEveryFrames, 3, 12);
        maximumUpdatesPerSecond = Mathf.Clamp(maximumUpdatesPerSecond, 1, 30);
        reflectionDistance = Mathf.Clamp(reflectionDistance, 80, 250);
        // Inspector changes may arrive during rendering. Defer all camera/texture work.
        lastRenderFrame = -1000;
        nextRenderTime = 0;
        failed = false;
    }

    void LateUpdate()
    {
        if (owner == null) owner = this;
        if (owner != this || submittingRequest) return;
        if (!reflectionEnabled || (!Application.isPlaying && !previewInEditMode) || failed)
        {
            SetUnavailable();
            return;
        }
        var main = Camera.main;
        if (sourceCamera == null) sourceCamera = main;
        if (sourceCamera == null || sourceCamera != main || !sourceCamera.isActiveAndEnabled ||
            sourceCamera.cameraType != CameraType.Game || sourceCamera.stereoEnabled || valley == null)
        {
            SetUnavailable();
            return;
        }
        GetPlane(out Vector3 planePosition, out Vector3 planeNormal);
        if (Vector3.Dot(sourceCamera.transform.position - planePosition, planeNormal) < .08f)
        {
            SetUnavailable(); // Above-water effect only; do not reflect underwater cameras.
            return;
        }
        double now = Time.realtimeSinceStartupAsDouble;
        if (now < nextRenderTime || (Application.isPlaying && Time.frameCount - lastRenderFrame < updateEveryFrames)) return;

        // LateUpdate is outside URP's render loop. SingleCameraRequest synchronously completes
        // its independent context before the ordinary cameras run; no nested RenderGraph use.
        bool oldInvertCulling = GL.invertCulling;
        try
        {
            EnsureResources(sourceCamera);
            ConfigureCamera(sourceCamera, planePosition, planeNormal);
            request.destination = reflectionTexture;
            if (!RenderPipeline.SupportsRenderRequest(reflectionCamera, request))
                throw new InvalidOperationException("The active render pipeline does not support URP SingleCameraRequest.");

            submittingRequest = true;
            GL.invertCulling = !oldInvertCulling;
            RenderPipeline.SubmitRenderRequest(reflectionCamera, request);
            // Keep the matrix paired with the captured frame when updates are throttled.
            // This is a sampling projection: CPU projection's XY/W map to Unity texture UVs.
            // Using GPU projection with renderIntoTexture=true inverted Y a second time on D3D,
            // making visible water sample the lower sky hemisphere instead of the reflected scene.
            reflectionVP = reflectionCamera.projectionMatrix * reflectionCamera.worldToCameraMatrix;
            IsReady = true;
            ++RenderCount;
            lastRenderFrame = Time.frameCount;
            nextRenderTime = now + 1.0 / Mathf.Clamp(maximumUpdatesPerSecond, 1, 30);
            Publish();
        }
        catch (Exception e)
        {
            failed = true; // A renderer failure must not produce one exception every frame.
            LastFailure = e.GetType().Name + ": " + e.Message;
            SetUnavailable();
            Debug.LogWarning("Moonlit reflection stopped; Rebuild after correcting the renderer. " + LastFailure, this);
        }
        finally
        {
            GL.invertCulling = oldInvertCulling;
            submittingRequest = false;
        }
    }

    void GetPlane(out Vector3 position, out Vector3 normal)
    {
        float waterY = valley.WaterHeight(0);
        float slope = valley.WaterHeight(1) - waterY;
        position = valley.transform.TransformPoint(new Vector3(0, waterY, 0));
        // Inverse-transpose also preserves correctness if the whole valley is scaled.
        normal = valley.transform.worldToLocalMatrix.transpose.MultiplyVector(new Vector3(0, 1, -slope)).normalized;
    }

    void EnsureResources(Camera source)
    {
        if (reflectionCamera == null)
        {
            var go = new GameObject("Moonlit Creek Reflection") { hideFlags = HideFlags.HideAndDontSave };
            reflectionCamera = go.AddComponent<Camera>();
            reflectionCamera.enabled = false;
            reflectionCamera.cameraType = CameraType.Reflection;
            reflectionData = go.AddComponent<UniversalAdditionalCameraData>();
        }
        float scale = Mathf.Clamp(resolutionScale, .25f, .5f);
        float widthLimit = Mathf.Clamp(maximumWidth, 256, 1280);
        int sourceWidth = Mathf.Max(1, source.pixelWidth);
        int sourceHeight = Mathf.Max(1, source.pixelHeight);
        scale = Mathf.Min(scale, widthLimit / sourceWidth);
        int width = Mathf.Max(32, Mathf.RoundToInt(sourceWidth * scale));
        int height = Mathf.Max(32, Mathf.RoundToInt(sourceHeight * scale));
        if (reflectionTexture != null && reflectionTexture.width == width && reflectionTexture.height == height && reflectionTexture.IsCreated()) return;
        ReleaseTexture();
        var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float)
            ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.DefaultHDR;
        reflectionTexture = new RenderTexture(width, height, 16, format, RenderTextureReadWrite.Linear)
        {
            name = "Moonlit Creek Reflection HDR",
            hideFlags = HideFlags.HideAndDontSave,
            antiAliasing = 1,
            useMipMap = true,
            autoGenerateMips = true,
            useDynamicScale = false,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        if (!reflectionTexture.Create()) throw new InvalidOperationException("Could not allocate the reflection texture.");
    }

    void ConfigureCamera(Camera source, Vector3 position, Vector3 normal)
    {
        reflectionCamera.CopyFrom(source);
        reflectionCamera.enabled = false;
        reflectionCamera.cameraType = CameraType.Reflection; // Dense instanced meadows skip this type.
        reflectionCamera.targetTexture = reflectionTexture;
        reflectionCamera.rect = new Rect(0, 0, 1, 1);
        reflectionCamera.aspect = source.aspect;
        reflectionCamera.allowHDR = true;
        reflectionCamera.allowMSAA = false;
        reflectionCamera.allowDynamicResolution = false;
        reflectionCamera.useOcclusionCulling = false;
        reflectionCamera.depthTextureMode = DepthTextureMode.None;
        reflectionCamera.clearFlags = CameraClearFlags.Skybox;
        reflectionCamera.farClipPlane = Mathf.Min(source.farClipPlane, Mathf.Clamp(reflectionDistance, 80, 250));
        reflectionCamera.cullingMask = source.cullingMask & reflectLayers.value & ~((1 << 4) | (1 << 5));
        reflectionCamera.ResetProjectionMatrix();
        reflectionCamera.ResetCullingMatrix();
        reflectionData.renderType = CameraRenderType.Base;
        reflectionData.SetRenderer(rendererIndex);
        reflectionData.renderShadows = false;
        reflectionData.renderPostProcessing = false;
        reflectionData.requiresDepthOption = CameraOverrideOption.Off;
        reflectionData.requiresColorOption = CameraOverrideOption.Off;
        reflectionData.antialiasing = AntialiasingMode.None;
        reflectionData.allowXRRendering = false;
        reflectionData.volumeLayerMask = 0;

        float distance = -Vector3.Dot(normal, position);
        Matrix4x4 mirror = ReflectionMatrix(normal, distance);
        Vector3 reflectedPosition = mirror.MultiplyPoint(source.transform.position);
        Vector3 reflectedForward = mirror.MultiplyVector(source.transform.forward);
        // A reflection cannot be represented by a Quaternion (it changes handedness).
        // Keep the native Camera transform upright, as BoatAttack does when it reflects
        // only transform.forward. The handedness change belongs in the explicit view
        // matrix below; feeding mirrored up into LookRotation instead adds a 180-degree
        // roll to native skybox/camera setup, which does not share URP's matrix path.
        Vector3 uprightUp = -mirror.MultiplyVector(source.transform.up);
        reflectionCamera.transform.SetPositionAndRotation(reflectedPosition, Quaternion.LookRotation(reflectedForward, uprightUp));
        reflectionCamera.worldToCameraMatrix = source.worldToCameraMatrix * mirror;

        Vector3 clipPosition = position + normal * Mathf.Clamp(clipPlaneOffset, .01f, .2f);
        Matrix4x4 view = reflectionCamera.worldToCameraMatrix;
        Vector3 cameraPosition = view.MultiplyPoint(clipPosition);
        Vector3 cameraNormal = view.MultiplyVector(normal).normalized;
        Vector4 clipPlane = new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z, -Vector3.Dot(cameraPosition, cameraNormal));
        reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(clipPlane);
    }

    static Matrix4x4 ReflectionMatrix(Vector3 n, float d)
    {
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = 1 - 2 * n.x * n.x; m.m01 = -2 * n.x * n.y; m.m02 = -2 * n.x * n.z; m.m03 = -2 * d * n.x;
        m.m10 = -2 * n.y * n.x; m.m11 = 1 - 2 * n.y * n.y; m.m12 = -2 * n.y * n.z; m.m13 = -2 * d * n.y;
        m.m20 = -2 * n.z * n.x; m.m21 = -2 * n.z * n.y; m.m22 = 1 - 2 * n.z * n.z; m.m23 = -2 * d * n.z;
        return m;
    }

    void BindForCamera(ScriptableRenderContext context, Camera camera)
    {
        if (owner != this) return;
        if (camera == sourceCamera && IsReady && reflectionEnabled && !failed) Publish();
        else Shader.SetGlobalVector(ParamsId, Vector4.zero);
    }

    void Publish()
    {
        if (reflectionTexture == null) return;
        Shader.SetGlobalTexture(TextureId, reflectionTexture);
        Shader.SetGlobalMatrix(MatrixId, reflectionVP);
        // x: valid; yz: inverse texture dimensions; w: reserved.
        Shader.SetGlobalVector(ParamsId, new Vector4(1, 1f / reflectionTexture.width, 1f / reflectionTexture.height, 0));
    }

    void SetUnavailable()
    {
        IsReady = false;
        if (owner == this) Shader.SetGlobalVector(ParamsId, Vector4.zero);
    }

    /// <summary>Release old data and request a fresh capture on the next LateUpdate, never recursively.</summary>
    public void Rebuild()
    {
        Clear();
        if (owner == null && isActiveAndEnabled) owner = this;
        failed = false;
        LastFailure = null;
        lastRenderFrame = -1000;
        nextRenderTime = 0;
    }

    public void Clear()
    {
        SetUnavailable();
        if (owner == this)
        {
            Shader.SetGlobalTexture(TextureId, Texture2D.blackTexture);
            Shader.SetGlobalMatrix(MatrixId, Matrix4x4.identity);
            owner = null;
        }
        ReleaseTexture();
        if (reflectionCamera != null) SafeDestroy(reflectionCamera.gameObject);
        reflectionCamera = null;
        reflectionData = null;
        RenderCount = 0;
    }

    void ReleaseTexture()
    {
        if (reflectionCamera != null) reflectionCamera.targetTexture = null;
        request.destination = null;
        if (reflectionTexture == null) return;
        reflectionTexture.Release();
        SafeDestroy(reflectionTexture);
        reflectionTexture = null;
    }

    static void SafeDestroy(UnityEngine.Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
