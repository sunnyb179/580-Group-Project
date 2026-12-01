using System;

[Serializable]
public struct DatamoshSettingsSnapshot
{
    public DatamoshMode mode;
    public DatamoshDebugView debugView;
    public DatamoshControl control;
    public float manualStrength;
    public float historyWeight;
    public float datamoshFieldOfView;
    public float fieldOfViewGradient;
    public bool invertFieldOfView;
    public DatamoshCadence cadence;
    public float updatesPerSecond;
    public int frameInterval;
    public bool compensateRotation;
    public bool localMotion;
    public bool applyMotionLag;
    public bool temporalPersistence;
    public bool depthRejection;
    public bool useObjectMotion;
    public float onsetSpeed;
    public float fullEffectSpeed;
    public float lagAmount;
    public float releaseHalfLife;
    public float maxDisplacement;
    public float depthTolerance;

    public static DatamoshSettingsSnapshot Defaults { get; } = new DatamoshSettingsSnapshot
    {
        mode = DatamoshMode.RelativeMotion,
        debugView = DatamoshDebugView.Composite,
        control = DatamoshControl.Speed,
        manualStrength = 0.75f,
        historyWeight = 0.9f,
        datamoshFieldOfView = 1f,
        fieldOfViewGradient = 0.1f,
        invertFieldOfView = false,
        cadence = DatamoshCadence.EveryFrame,
        updatesPerSecond = 24f,
        frameInterval = 3,
        compensateRotation = true,
        localMotion = true,
        applyMotionLag = true,
        temporalPersistence = true,
        depthRejection = true,
        useObjectMotion = true,
        onsetSpeed = 0.025f,
        fullEffectSpeed = 0.25f,
        lagAmount = 0.3f,
        releaseHalfLife = 0.18f,
        maxDisplacement = 0.06f,
        depthTolerance = 0.025f
    };
}
