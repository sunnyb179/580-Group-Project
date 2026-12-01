using System;

public enum DatamoshLabPreset
{
    SpeedMotion,
    VideoTrails,
    Peripheral,
    Classic
}

public sealed class DatamoshLabActions
{
    private readonly RelativeDatamosh effect;
    private readonly DatamoshTestMotion motion;
    private DatamoshSettingsSnapshot? savedA;
    private DatamoshSettingsSnapshot? savedB;

    public bool HasA => savedA.HasValue;
    public bool HasB => savedB.HasValue;
    public string Status { get; private set; } = "Hover a control for help, or open Help for the full manual.";

    public DatamoshLabActions(RelativeDatamosh effect, DatamoshTestMotion motion)
    {
        this.effect = effect != null ? effect : throw new ArgumentNullException(nameof(effect));
        this.motion = motion != null ? motion : throw new ArgumentNullException(nameof(motion));
    }

    public void ResetLab()
    {
        effect.RestoreDefaults();
        motion.RestoreDefaults();
        Status = "Lab reset: Relative / Speed, Manual at start. Stored A/B settings kept.";
    }

    public void Replay()
    {
        motion.Replay();
        Status = "Current demo replayed with unchanged effect settings and fresh history.";
    }

    public void ReturnToStart()
    {
        motion.ResetViewpoint();
        Status = "Returned to Manual at the starting viewpoint. Effect settings kept.";
    }

    public void ClearHistory()
    {
        effect.RequestReset();
        Status = "History cleared. Viewpoint, demo progress and settings kept.";
    }

    public void StoreA()
    {
        savedA = effect.CaptureSettings();
        Status = "Settings stored in A for this Play session. No image or camera pose saved.";
    }

    public void StoreB()
    {
        savedB = effect.CaptureSettings();
        Status = "Settings stored in B for this Play session. No image or camera pose saved.";
    }

    public bool RecallA() => Recall(savedA, "A");
    public bool RecallB() => Recall(savedB, "B");

    private bool Recall(DatamoshSettingsSnapshot? saved, string slot)
    {
        if (!saved.HasValue) return false;
        effect.ApplySettings(saved.Value);
        motion.Replay();
        Status = $"Settings {slot} restored. Replaying the current demo with fresh history.";
        return true;
    }

    public void ApplyPreset(DatamoshLabPreset preset)
    {
        DatamoshSettingsSnapshot settings = DatamoshSettingsSnapshot.Defaults;
        DatamoshDemo demo = DatamoshDemo.Strafe;
        switch (preset)
        {
            case DatamoshLabPreset.SpeedMotion:
                break;
            case DatamoshLabPreset.VideoTrails:
            case DatamoshLabPreset.Peripheral:
                settings.control = DatamoshControl.Slider;
                settings.manualStrength = 0.85f;
                settings.historyWeight = 0.95f;
                settings.cadence = DatamoshCadence.FixedRate;
                settings.updatesPerSecond = 24f;
                if (preset == DatamoshLabPreset.Peripheral)
                {
                    settings.datamoshFieldOfView = 0.45f;
                    settings.fieldOfViewGradient = 0.3f;
                    demo = DatamoshDemo.MoveAndRotate;
                }
                break;
            case DatamoshLabPreset.Classic:
                settings.mode = DatamoshMode.ClassicFeedback;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(preset));
        }
        effect.ApplySettings(settings);
        motion.SetDemo(demo);
        Status = "Preset applied to all effect settings; its demo started with fresh history.";
    }
}
