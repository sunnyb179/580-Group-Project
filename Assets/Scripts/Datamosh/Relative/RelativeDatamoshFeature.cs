using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

[DisallowMultipleRendererFeature("Relative Datamosh")]
public sealed class RelativeDatamoshFeature : ScriptableRendererFeature
{
    public Shader shader;

    private Material material;
    private DatamoshPass pass;
    private int version;

    public override void Create()
    {
        version++;
        EnsureMaterial();
        pass = new DatamoshPass();
    }

    private bool EnsureMaterial()
    {
        Shader selected = shader != null ? shader : Shader.Find("Hidden/Datamoshing/RelativeMotion");
        if (selected == null || !selected.isSupported)
            return false;
        if (material == null || material.shader != selected)
        {
            CoreUtils.Destroy(material);
            material = CoreUtils.CreateEngineMaterial(selected);
        }
        return material != null;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        Camera camera = renderingData.cameraData.camera;
        if (camera.cameraType != CameraType.Game ||
            !camera.TryGetComponent<RelativeDatamosh>(out var settings) || !settings.isActiveAndEnabled)
            return;

        string unsupported = null;
        if (renderingData.cameraData.renderType != CameraRenderType.Base)
            unsupported = "Requires a Base camera";
        else if (camera.stereoEnabled)
            unsupported = "XR is not supported";
        else if (camera.orthographic)
            unsupported = "Requires a perspective camera";
        else if (renderingData.cameraData.antialiasing == AntialiasingMode.TemporalAntiAliasing)
            unsupported = "Disable TAA for this effect";
        else if (camera.allowDynamicResolution)
            unsupported = "Dynamic resolution is not supported";
        else if (camera.rect != new Rect(0f, 0f, 1f, 1f))
            unsupported = "Requires a full camera viewport";
        else if (SystemInfo.supportedRenderTargetCount < 3)
            unsupported = "Requires three render targets";
        else if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var additional) &&
                 additional.cameraStack != null && additional.cameraStack.Count > 0)
            unsupported = "Camera stacks are not supported";

        if (unsupported != null || !EnsureMaterial())
        {
            settings.HistoryReady = false;
            settings.MoshUpdatedThisFrame = false;
            settings.RendererStatus = unsupported ?? "Datamosh shader is unavailable";
            return;
        }
        if (settings.mode == DatamoshMode.Off)
        {
            settings.HistoryReady = false;
            settings.MoshUpdatedThisFrame = false;
            settings.RendererStatus = "Off";
            return;
        }

        pass ??= new DatamoshPass();
        pass.Setup(material, version);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        material = null;
    }

    private sealed class DatamoshPass : ScriptableRenderPass
    {
        private static readonly int BlitTexture = Shader.PropertyToID("_BlitTexture");
        private static readonly int BlitScaleBias = Shader.PropertyToID("_BlitScaleBias");
        private static readonly int DepthTexture = Shader.PropertyToID("_CameraDepthTexture");
        private static readonly int MotionTexture = Shader.PropertyToID("_MotionVectorTexture");
        private static readonly int HistoryColor = Shader.PropertyToID("_DatamoshHistoryColor");
        private static readonly int HistoryActivation = Shader.PropertyToID("_DatamoshHistoryActivation");
        private static readonly int HistoryDepth = Shader.PropertyToID("_DatamoshHistoryDepth");
        private static readonly int ResultColor = Shader.PropertyToID("_DatamoshResultColor");
        private static readonly int ResultActivation = Shader.PropertyToID("_DatamoshResultActivation");
        private static readonly int ResultDepth = Shader.PropertyToID("_DatamoshResultDepth");
        private static readonly int RotationToPrevious = Shader.PropertyToID("_DatamoshRotationToPrevious");
        private static readonly int RotationToCurrent = Shader.PropertyToID("_DatamoshRotationToCurrent");
        private static readonly int InverseViewProjection = Shader.PropertyToID("_DatamoshInverseViewProjection");
        private static readonly int PreviousViewProjection = Shader.PropertyToID("_DatamoshPreviousViewProjection");
        private static readonly int PreviousView = Shader.PropertyToID("_DatamoshPreviousView");
        private static readonly int Settings0 = Shader.PropertyToID("_DatamoshSettings0");
        private static readonly int Settings1 = Shader.PropertyToID("_DatamoshSettings1");
        private static readonly int Settings2 = Shader.PropertyToID("_DatamoshSettings2");
        private static readonly int Settings3 = Shader.PropertyToID("_DatamoshSettings3");
        private static readonly int Flags0 = Shader.PropertyToID("_DatamoshFlags0");
        private static readonly int Flags1 = Shader.PropertyToID("_DatamoshFlags1");
        private static readonly int Controls = Shader.PropertyToID("_DatamoshControls");
        private static readonly int FieldOfView = Shader.PropertyToID("_DatamoshFov");

        private Material effectMaterial;
        private int featureVersion;

        private sealed class PassData
        {
            public Material material;
            public TextureHandle source, depth, motion, historyColor, historyActivation, historyDepth;
            public TextureHandle resultColor, resultActivation, resultDepth;
            public Matrix4x4 rotationToPrevious, rotationToCurrent, inverseViewProjection, previousViewProjection, previousView;
            public Vector4 settings0, settings1, settings2, settings3, flags0, flags1, controls, fieldOfView;
            public RelativeDatamoshHistory history;
            public RelativeDatamoshHistory.FrameState frame;
            public RelativeDatamoshHistory.FrameState motionReference;
            public RelativeDatamosh settings;
            public int width, height;
            public bool display, repeated;
        }

        public DatamoshPass()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Motion);
            requiresIntermediateTexture = true;
        }

        public void Setup(Material value, int valueVersion)
        {
            effectMaterial = value;
            featureVersion = valueVersion;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var cameraData = frameData.Get<UniversalCameraData>();
            var resources = frameData.Get<UniversalResourceData>();
            if (!cameraData.camera.TryGetComponent<RelativeDatamosh>(out var settings))
                return;
            if (resources.isActiveTargetBackBuffer || !resources.activeColorTexture.IsValid() ||
                !resources.cameraDepthTexture.IsValid() || !resources.motionVectorColor.IsValid() || cameraData.historyManager == null)
            {
                settings.HistoryReady = false;
                settings.RendererStatus = "Required color, depth, motion or camera history is unavailable";
                return;
            }

            TextureHandle source = resources.activeColorTexture;
            TextureDesc sourceDescriptor = graph.GetTextureDesc(source);
            var descriptor = cameraData.cameraTargetDescriptor;
            if (sourceDescriptor.width > 0) descriptor.width = sourceDescriptor.width;
            if (sourceDescriptor.height > 0) descriptor.height = sourceDescriptor.height;
            descriptor.graphicsFormat = sourceDescriptor.colorFormat;
            descriptor.dimension = sourceDescriptor.dimension;
            descriptor.volumeDepth = sourceDescriptor.slices;
            if (descriptor.width <= 0 || descriptor.height <= 0 || descriptor.graphicsFormat == GraphicsFormat.None)
            {
                settings.HistoryReady = false;
                settings.RendererStatus = "Invalid camera color descriptor";
                return;
            }

            cameraData.historyManager.RequestAccess<RelativeDatamoshHistory>();
            var history = cameraData.historyManager.GetHistoryForWrite<RelativeDatamoshHistory>();
            bool reallocated = history.Prepare(descriptor);
            Matrix4x4 view = cameraData.GetViewMatrix();
            Matrix4x4 projection = GL.GetGPUProjectionMatrix(cameraData.camera.nonJitteredProjectionMatrix, true);
            var frame = new RelativeDatamoshHistory.FrameState
            {
                view = view,
                projection = projection,
                position = view.inverse.GetColumn(3),
                time = Time.unscaledTimeAsDouble,
                frame = Time.frameCount,
                resetVersion = settings.ResetVersion,
                componentId = settings.GetInstanceID(),
                featureVersion = featureVersion,
                mode = settings.mode,
                orthographic = cameraData.camera.orthographic
            };

            string resetReason = GetResetReason(history, frame, reallocated, out bool repeated);
            bool inject = repeated ? history.CadenceClock.ShouldUpdate : history.CadenceClock.Step(
                frame.frame, frame.time, settings.cadence, settings.updatesPerSecond, settings.frameInterval, resetReason != null);
            bool valid = resetReason == null && (!repeated || history.InputWasValid);
            if (resetReason != null)
                settings.LastResetReason = resetReason;
            RelativeDatamoshHistory.FrameState previous = repeated ? history.MotionReference : valid ? history.Previous : frame;
            float dt = repeated ? history.DeltaTime : valid ? (float)(frame.time - previous.time) : Mathf.Max(Time.unscaledDeltaTime, 1f / 60f);
            dt = Mathf.Max(dt, 0.0001f);
            Vector3 displacement = frame.position - previous.position;
            displacement.y = 0f;
            float globalActivation = valid ? Mathf.Clamp01(displacement.magnitude / (dt * 16f)) : 0f;

            Matrix4x4 rotationMapping = previous.projection * RotationOnly(previous.view) *
                RotationOnly(view).inverse * projection.inverse;
            Matrix4x4 inverseViewProjection = (GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(), true) * view).inverse;
            // URP swaps the camera history buffers on every render, including another repaint of the same game frame.
            bool readHistory = valid || repeated;
            TextureHandle previousColor = readHistory ? graph.ImportTexture(history.PreviousColor) : graph.defaultResources.blackTexture;
            TextureHandle previousActivation = readHistory ? graph.ImportTexture(history.PreviousActivation) : graph.defaultResources.blackTexture;
            TextureHandle previousDepth = readHistory ? graph.ImportTexture(history.PreviousDepth) : graph.defaultResources.blackTexture;
            TextureHandle currentColor = graph.ImportTexture(history.CurrentColor);
            TextureHandle currentActivation = graph.ImportTexture(history.CurrentActivation);
            TextureHandle currentDepth = graph.ImportTexture(history.CurrentDepth);

            // Only the feedback pass writes persistent history. Display and downstream effects use a separate color target.
            var displayDescriptor = sourceDescriptor;
            displayDescriptor.name = "Datamosh Display";
            displayDescriptor.msaaSamples = MSAASamples.None;
            displayDescriptor.bindTextureMS = false;
            displayDescriptor.clearBuffer = false;
            TextureHandle displayColor = graph.CreateTexture(displayDescriptor);

            for (int passIndex = 0; passIndex < 2; passIndex++)
            {
                bool display = passIndex == 1;
                using var builder = graph.AddRasterRenderPass<PassData>(display ? "Datamosh Display" : "Datamosh Feedback", out var data);
                data.material = effectMaterial;
                data.source = source;
                data.depth = resources.cameraDepthTexture;
                data.motion = resources.motionVectorColor;
                data.historyColor = previousColor;
                data.historyActivation = previousActivation;
                data.historyDepth = previousDepth;
                data.resultColor = currentColor;
                data.resultActivation = currentActivation;
                data.resultDepth = currentDepth;
                data.rotationToPrevious = rotationMapping;
                data.rotationToCurrent = rotationMapping.inverse;
                data.inverseViewProjection = inverseViewProjection;
                data.previousViewProjection = previous.projection * previous.view;
                data.previousView = previous.view;
                data.settings0 = new Vector4((int)settings.mode, valid ? 1f : 0f, dt, (float)descriptor.width / descriptor.height);
                data.settings1 = new Vector4(settings.onsetSpeed, settings.fullEffectSpeed, 0f, settings.releaseHalfLife);
                data.settings2 = new Vector4(settings.applyMotionLag ? settings.lagAmount : 0f,
                    settings.maxDisplacement, settings.depthTolerance, 0f);
                data.settings3 = new Vector4(0f, (int)settings.debugView, 0f, 0f);
                data.flags0 = new Vector4(settings.compensateRotation ? 1f : 0f, settings.localMotion ? 1f : 0f,
                    settings.temporalPersistence ? 1f : 0f, settings.depthRejection ? 1f : 0f);
                data.flags1 = new Vector4(settings.useObjectMotion ? 1f : 0f, settings.FeedbackSuspended ? 1f : 0f,
                    globalActivation, repeated ? 1f : 0f);
                data.controls = new Vector4(settings.control == DatamoshControl.Slider ? 1f : 0f,
                    Mathf.Clamp01(settings.manualStrength), Mathf.Clamp01(settings.historyWeight), inject ? 1f : 0f);
                data.fieldOfView = new Vector4(Mathf.Clamp01(settings.datamoshFieldOfView),
                    settings.invertFieldOfView ? 1f : 0f, Mathf.Clamp01(settings.fieldOfViewGradient), 0f);
                data.history = history;
                data.frame = frame;
                data.motionReference = previous;
                data.settings = settings;
                data.width = descriptor.width;
                data.height = descriptor.height;
                data.display = display;
                data.repeated = repeated;

                builder.UseTexture(source, AccessFlags.Read);
                builder.UseTexture(data.depth, AccessFlags.Read);
                builder.UseTexture(data.motion, AccessFlags.Read);
                builder.UseTexture(previousColor, AccessFlags.Read);
                builder.UseTexture(previousActivation, AccessFlags.Read);
                builder.UseTexture(previousDepth, AccessFlags.Read);
                if (display)
                {
                    builder.UseTexture(currentColor, AccessFlags.Read);
                    builder.UseTexture(currentActivation, AccessFlags.Read);
                    builder.UseTexture(currentDepth, AccessFlags.Read);
                    builder.SetRenderAttachment(displayColor, 0, AccessFlags.Write);
                }
                else
                {
                    builder.SetRenderAttachment(currentColor, 0, AccessFlags.Write);
                    builder.SetRenderAttachment(currentActivation, 1, AccessFlags.Write);
                    builder.SetRenderAttachment(currentDepth, 2, AccessFlags.Write);
                    builder.AllowPassCulling(false);
                }
                builder.SetRenderFunc(static (PassData data, RasterGraphContext context) => Execute(data, context));
            }
            resources.cameraColor = displayColor;
        }

        private static Matrix4x4 RotationOnly(Matrix4x4 view)
        {
            view.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
            return view;
        }

        private static string GetResetReason(RelativeDatamoshHistory history, RelativeDatamoshHistory.FrameState current, bool resized,
            out bool repeated)
        {
            repeated = false;
            if (resized) return "History allocated or resized";
            if (!history.HasFrame) return "First rendered frame";
            var previous = history.Previous;
            if (previous.componentId != current.componentId || previous.featureVersion != current.featureVersion)
                return "Renderer or component changed";
            if (previous.mode != current.mode) return "Mode changed";
            if (previous.resetVersion != current.resetVersion) return "Reset requested";
            if (previous.orthographic != current.orthographic) return "Projection type changed";
            if (current.frame == previous.frame)
            {
                if (!SameMatrix(previous.view, current.view) || !SameMatrix(previous.projection, current.projection))
                    return "Camera changed during the same frame";
                repeated = true;
                return null;
            }
            if (current.frame != previous.frame + 1) return "Camera rendering interrupted";
            if (current.time <= previous.time || current.time - previous.time > 0.5) return "Render time discontinuity";
            if (Vector3.Distance(previous.position, current.position) > 10f) return "Camera position cut";
            Matrix4x4 relativeRotation = RotationOnly(previous.view) * RotationOnly(current.view).inverse;
            float cosine = Mathf.Clamp((relativeRotation.m00 + relativeRotation.m11 + relativeRotation.m22 - 1f) * 0.5f, -1f, 1f);
            if (Mathf.Acos(cosine) * Mathf.Rad2Deg > 60f) return "Camera rotation cut";
            return null;
        }

        private static bool SameMatrix(Matrix4x4 a, Matrix4x4 b)
        {
            for (int i = 0; i < 16; i++)
                if (Mathf.Abs(a[i] - b[i]) > 0.000001f)
                    return false;
            return true;
        }

        private static void Execute(PassData data, RasterGraphContext context)
        {
            MaterialPropertyBlock properties = context.renderGraphPool.GetTempMaterialPropertyBlock();
            properties.SetTexture(BlitTexture, data.source);
            properties.SetVector(BlitScaleBias, new Vector4(1f, 1f, 0f, 0f));
            properties.SetTexture(DepthTexture, data.depth);
            properties.SetTexture(MotionTexture, data.motion);
            properties.SetTexture(HistoryColor, data.historyColor);
            properties.SetTexture(HistoryActivation, data.historyActivation);
            properties.SetTexture(HistoryDepth, data.historyDepth);
            if (data.display)
            {
                properties.SetTexture(ResultColor, data.resultColor);
                properties.SetTexture(ResultActivation, data.resultActivation);
                properties.SetTexture(ResultDepth, data.resultDepth);
            }
            properties.SetMatrix(RotationToPrevious, data.rotationToPrevious);
            properties.SetMatrix(RotationToCurrent, data.rotationToCurrent);
            properties.SetMatrix(InverseViewProjection, data.inverseViewProjection);
            properties.SetMatrix(PreviousViewProjection, data.previousViewProjection);
            properties.SetMatrix(PreviousView, data.previousView);
            properties.SetVector(Settings0, data.settings0);
            properties.SetVector(Settings1, data.settings1);
            properties.SetVector(Settings2, data.settings2);
            properties.SetVector(Settings3, data.settings3);
            properties.SetVector(Flags0, data.flags0);
            properties.SetVector(Flags1, data.flags1);
            properties.SetVector(Controls, data.controls);
            properties.SetVector(FieldOfView, data.fieldOfView);
            context.cmd.DrawProcedural(Matrix4x4.identity, data.material, data.display ? 1 : 0, MeshTopology.Triangles, 3, 1, properties);
            if (!data.display)
            {
                data.history.Commit(data.frame, data.motionReference, data.settings0.z, data.settings0.y > 0f, data.repeated);
                data.settings.LastRenderedFrame = data.frame.frame;
                data.settings.HistoryWidth = data.width;
                data.settings.HistoryHeight = data.height;
                data.settings.HistoryReady = true;
                data.settings.MoshUpdateCount = data.history.CadenceClock.UpdateCount;
                data.settings.LastMoshFrame = data.history.CadenceClock.LastUpdateFrame;
                data.settings.MoshUpdatedThisFrame = data.history.CadenceClock.ShouldUpdate;
                data.settings.RendererStatus = data.flags1.y > 0f ? "Feedback suspended" : data.repeated ? "Reused rendered frame" : "Rendering";
            }
        }
    }
}
