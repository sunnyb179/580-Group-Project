using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

public sealed class RelativeDatamoshHistory : CameraHistoryItem
{
    public struct FrameState
    {
        public Matrix4x4 view;
        public Matrix4x4 projection;
        public Vector3 position;
        public double time;
        public int frame;
        public int resetVersion;
        public int componentId;
        public int featureVersion;
        public DatamoshMode mode;
        public bool orthographic;
    }

    private int colorId;
    private int activationId;
    private int depthId;
    private bool initialized;
    private RenderTextureDescriptor descriptor;

    public bool HasFrame { get; private set; }
    public FrameState Previous { get; private set; }
    public FrameState MotionReference { get; private set; }
    public float DeltaTime { get; private set; }
    public bool InputWasValid { get; private set; }
    public DatamoshCadenceClock CadenceClock { get; } = new DatamoshCadenceClock();
    public RTHandle CurrentColor => GetCurrentFrameRT(colorId);
    public RTHandle PreviousColor => GetPreviousFrameRT(colorId);
    public RTHandle CurrentActivation => GetCurrentFrameRT(activationId);
    public RTHandle PreviousActivation => GetPreviousFrameRT(activationId);
    public RTHandle CurrentDepth => GetCurrentFrameRT(depthId);
    public RTHandle PreviousDepth => GetPreviousFrameRT(depthId);

    public override void OnCreate(BufferedRTHandleSystem owner, uint typeId)
    {
        base.OnCreate(owner, typeId);
        colorId = MakeId(0);
        activationId = MakeId(1);
        depthId = MakeId(2);
        initialized = true;
    }

    public bool Prepare(RenderTextureDescriptor colorDescriptor)
    {
        colorDescriptor.depthStencilFormat = GraphicsFormat.None;
        colorDescriptor.msaaSamples = 1;
        colorDescriptor.bindMS = false;
        colorDescriptor.useMipMap = false;
        colorDescriptor.autoGenerateMips = false;
        colorDescriptor.mipCount = 1;
        colorDescriptor.enableRandomWrite = false;
        colorDescriptor.memoryless = RenderTextureMemoryless.None;
        colorDescriptor.useDynamicScale = false;

        bool changed = CurrentColor == null || CurrentActivation == null ||
            CurrentActivation.rt.graphicsFormat != GraphicsFormat.R16G16_SFloat ||
            descriptor.width != colorDescriptor.width || descriptor.height != colorDescriptor.height ||
            descriptor.graphicsFormat != colorDescriptor.graphicsFormat ||
            descriptor.dimension != colorDescriptor.dimension || descriptor.volumeDepth != colorDescriptor.volumeDepth;
        if (!changed)
            return false;

        Reset();
        descriptor = colorDescriptor;
        AllocHistoryFrameRT(colorId, 2, ref colorDescriptor, FilterMode.Bilinear, "Datamosh Feedback Color");

        var activationDescriptor = colorDescriptor;
        activationDescriptor.graphicsFormat = GraphicsFormat.R16G16_SFloat;
        AllocHistoryFrameRT(activationId, 2, ref activationDescriptor, FilterMode.Bilinear, "Datamosh Activation And Validity");

        var depthDescriptor = colorDescriptor;
        depthDescriptor.graphicsFormat = GraphicsFormat.R32_SFloat;
        AllocHistoryFrameRT(depthId, 2, ref depthDescriptor, FilterMode.Point, "Datamosh Previous Eye Depth");
        return true;
    }

    public void Commit(FrameState frame, FrameState motionReference, float deltaTime, bool inputWasValid, bool repeated)
    {
        if (repeated)
            return;
        Previous = frame;
        MotionReference = motionReference;
        DeltaTime = deltaTime;
        InputWasValid = inputWasValid;
        HasFrame = true;
    }

    public override void Reset()
    {
        if (initialized)
        {
            ReleaseHistoryFrameRT(colorId);
            ReleaseHistoryFrameRT(activationId);
            ReleaseHistoryFrameRT(depthId);
        }
        HasFrame = false;
        Previous = default;
        MotionReference = default;
        DeltaTime = 0f;
        InputWasValid = false;
        CadenceClock.Reset();
    }
}
