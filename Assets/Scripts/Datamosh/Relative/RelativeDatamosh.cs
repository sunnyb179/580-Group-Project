using UnityEngine;

public enum DatamoshMode
{
    Off,
    ClassicFeedback,
    RelativeMotion
}

public enum DatamoshDebugView
{
    Composite,
    TotalMotion,
    RelativeMotion,
    Activation,
    History,
    Validity,
    Depth,
    FieldOfViewMask
}

public enum DatamoshControl
{
    Speed,
    Slider
}

public enum DatamoshCadence
{
    EveryFrame,
    FixedRate,
    FrameInterval
}

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class RelativeDatamosh : MonoBehaviour
{
    public DatamoshMode mode = DatamoshSettingsSnapshot.Defaults.mode;
    public DatamoshDebugView debugView = DatamoshSettingsSnapshot.Defaults.debugView;

    [Header("Test controls")]
    public DatamoshControl control = DatamoshSettingsSnapshot.Defaults.control;
    [Range(0f, 1f)] public float manualStrength = DatamoshSettingsSnapshot.Defaults.manualStrength;
    [Range(0f, 1f)] public float historyWeight = DatamoshSettingsSnapshot.Defaults.historyWeight;
    [Range(0f, 1f)] public float datamoshFieldOfView = DatamoshSettingsSnapshot.Defaults.datamoshFieldOfView;
    [Range(0f, 1f)] public float fieldOfViewGradient = DatamoshSettingsSnapshot.Defaults.fieldOfViewGradient;
    public bool invertFieldOfView = DatamoshSettingsSnapshot.Defaults.invertFieldOfView;
    public DatamoshCadence cadence = DatamoshSettingsSnapshot.Defaults.cadence;
    [Range(1f, 60f)] public float updatesPerSecond = DatamoshSettingsSnapshot.Defaults.updatesPerSecond;
    [Range(1, 12)] public int frameInterval = DatamoshSettingsSnapshot.Defaults.frameInterval;

    [Header("Independent experiments")]
    public bool compensateRotation = DatamoshSettingsSnapshot.Defaults.compensateRotation;
    public bool localMotion = DatamoshSettingsSnapshot.Defaults.localMotion;
    public bool applyMotionLag = DatamoshSettingsSnapshot.Defaults.applyMotionLag;
    public bool temporalPersistence = DatamoshSettingsSnapshot.Defaults.temporalPersistence;
    public bool depthRejection = DatamoshSettingsSnapshot.Defaults.depthRejection;
    public bool useObjectMotion = DatamoshSettingsSnapshot.Defaults.useObjectMotion;

    [Header("Relative motion")]
    [Min(0f)] public float onsetSpeed = DatamoshSettingsSnapshot.Defaults.onsetSpeed;
    [Min(0.001f)] public float fullEffectSpeed = DatamoshSettingsSnapshot.Defaults.fullEffectSpeed;
    [Range(0f, 0.9f)] public float lagAmount = DatamoshSettingsSnapshot.Defaults.lagAmount;
    [Min(0.001f)] public float releaseHalfLife = DatamoshSettingsSnapshot.Defaults.releaseHalfLife;
    [Range(0.001f, 0.15f)] public float maxDisplacement = DatamoshSettingsSnapshot.Defaults.maxDisplacement;
    [Range(0.001f, 0.2f)] public float depthTolerance = DatamoshSettingsSnapshot.Defaults.depthTolerance;

    public int ResetVersion { get; private set; }
    public bool FeedbackSuspended { get; private set; }
    public int LastRenderedFrame { get; internal set; } = -1;
    public int HistoryWidth { get; internal set; }
    public int HistoryHeight { get; internal set; }
    public bool HistoryReady { get; internal set; }
    public string LastResetReason { get; internal set; } = "Not initialized";
    public string RendererStatus { get; internal set; } = "Waiting for renderer";
    public int MoshUpdateCount { get; internal set; }
    public int LastMoshFrame { get; internal set; } = -1;
    public bool MoshUpdatedThisFrame { get; internal set; }

    private bool validated;
    private int validatedConfiguration;

    public void SetMode(DatamoshMode value)
    {
        if (mode == value) return;
        mode = value;
        RequestReset();
    }

    public void SetControl(DatamoshControl value)
    {
        if (control == value) return;
        control = value;
        RequestReset();
    }

    public void SetCadence(DatamoshCadence value)
    {
        if (cadence == value) return;
        cadence = value;
        RequestReset();
    }

    public void RequestReset()
    {
        validatedConfiguration = ConfigurationHash();
        validated = true;
        unchecked { ResetVersion++; }
        HistoryReady = false;
        LastResetReason = "Requested";
        MoshUpdateCount = 0;
        LastMoshFrame = -1;
        MoshUpdatedThisFrame = false;
    }

    public void SetFeedbackSuspended(bool value)
    {
        if (FeedbackSuspended == value) return;
        FeedbackSuspended = value;
        RequestReset();
    }

    public void RestoreDefaults()
    {
        ApplySettings(DatamoshSettingsSnapshot.Defaults);
    }

    public DatamoshSettingsSnapshot CaptureSettings()
    {
        return new DatamoshSettingsSnapshot
        {
            mode = mode,
            debugView = debugView,
            control = control,
            manualStrength = manualStrength,
            historyWeight = historyWeight,
            datamoshFieldOfView = datamoshFieldOfView,
            fieldOfViewGradient = fieldOfViewGradient,
            invertFieldOfView = invertFieldOfView,
            cadence = cadence,
            updatesPerSecond = updatesPerSecond,
            frameInterval = frameInterval,
            compensateRotation = compensateRotation,
            localMotion = localMotion,
            applyMotionLag = applyMotionLag,
            temporalPersistence = temporalPersistence,
            depthRejection = depthRejection,
            useObjectMotion = useObjectMotion,
            onsetSpeed = onsetSpeed,
            fullEffectSpeed = fullEffectSpeed,
            lagAmount = lagAmount,
            releaseHalfLife = releaseHalfLife,
            maxDisplacement = maxDisplacement,
            depthTolerance = depthTolerance
        };
    }

    public void ApplySettings(DatamoshSettingsSnapshot settings)
    {
        mode = settings.mode;
        debugView = settings.debugView;
        control = settings.control;
        manualStrength = settings.manualStrength;
        historyWeight = settings.historyWeight;
        datamoshFieldOfView = settings.datamoshFieldOfView;
        fieldOfViewGradient = settings.fieldOfViewGradient;
        invertFieldOfView = settings.invertFieldOfView;
        cadence = settings.cadence;
        updatesPerSecond = settings.updatesPerSecond;
        frameInterval = settings.frameInterval;
        compensateRotation = settings.compensateRotation;
        localMotion = settings.localMotion;
        applyMotionLag = settings.applyMotionLag;
        temporalPersistence = settings.temporalPersistence;
        depthRejection = settings.depthRejection;
        useObjectMotion = settings.useObjectMotion;
        onsetSpeed = settings.onsetSpeed;
        fullEffectSpeed = settings.fullEffectSpeed;
        lagAmount = settings.lagAmount;
        releaseHalfLife = settings.releaseHalfLife;
        maxDisplacement = settings.maxDisplacement;
        depthTolerance = settings.depthTolerance;
        ClampSettings();
        RequestReset();
    }

    private void OnEnable()
    {
        RequestReset();
    }

    private void OnDisable()
    {
        RequestReset();
        RendererStatus = "Disabled";
    }

    private void OnValidate()
    {
        ClampSettings();
        if (!validated || validatedConfiguration != ConfigurationHash())
            RequestReset();
    }

    private void ClampSettings()
    {
        manualStrength = Mathf.Clamp01(manualStrength);
        historyWeight = Mathf.Clamp01(historyWeight);
        datamoshFieldOfView = Mathf.Clamp01(datamoshFieldOfView);
        fieldOfViewGradient = Mathf.Clamp01(fieldOfViewGradient);
        updatesPerSecond = Mathf.Clamp(updatesPerSecond, 1f, 60f);
        frameInterval = Mathf.Clamp(frameInterval, 1, 12);
        onsetSpeed = Mathf.Max(0f, onsetSpeed);
        fullEffectSpeed = Mathf.Max(onsetSpeed + 0.001f, fullEffectSpeed);
        releaseHalfLife = Mathf.Max(0.001f, releaseHalfLife);
        lagAmount = Mathf.Clamp(lagAmount, 0f, 0.9f);
        maxDisplacement = Mathf.Clamp(maxDisplacement, 0.001f, 0.15f);
        depthTolerance = Mathf.Clamp(depthTolerance, 0.001f, 0.2f);
    }

    private int ConfigurationHash()
    {
        int switches = System.HashCode.Combine(mode, compensateRotation, localMotion, applyMotionLag,
            temporalPersistence, depthRejection, useObjectMotion, lagAmount);
        int motion = System.HashCode.Combine(switches, onsetSpeed, fullEffectSpeed,
            releaseHalfLife, maxDisplacement, depthTolerance);
        return System.HashCode.Combine(motion, control, cadence, updatesPerSecond, frameInterval);
    }
}
