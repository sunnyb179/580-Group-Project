using System;

public sealed class DatamoshCadenceClock
{
    public int UpdateCount { get; private set; }
    public int LastUpdateFrame { get; private set; } = -1;
    public double LastUpdateTime { get; private set; }
    public bool ShouldUpdate { get; private set; }

    private bool initialized;
    private int lastSeenFrame;
    private double lastSeenTime;
    private DatamoshCadence cadence;
    private float rate;
    private int interval;
    private int framesSinceUpdate;
    private double phaseStart;
    private double nextSlot;

    public void Reset()
    {
        initialized = false;
        lastSeenFrame = -1;
        lastSeenTime = 0.0;
        cadence = default;
        rate = 0f;
        interval = 0;
        framesSinceUpdate = 0;
        phaseStart = 0.0;
        nextSlot = 0.0;
        UpdateCount = 0;
        LastUpdateFrame = -1;
        LastUpdateTime = 0.0;
        ShouldUpdate = false;
    }

    public bool Step(int frame, double time, DatamoshCadence cadence, float updatesPerSecond,
        int frameInterval, bool reset = false)
    {
        if (initialized && frame == lastSeenFrame && !reset)
            return ShouldUpdate;

        float requestedRate = float.IsNaN(updatesPerSecond) || float.IsInfinity(updatesPerSecond)
            ? 1f : Math.Max(1f, updatesPerSecond);
        int requestedInterval = Math.Max(1, frameInterval);
        bool configurationChanged = cadence != this.cadence ||
            (cadence == DatamoshCadence.FixedRate && requestedRate != rate) ||
            (cadence == DatamoshCadence.FrameInterval && requestedInterval != interval);

        if (!initialized || reset || configurationChanged || time < lastSeenTime)
        {
            initialized = true;
            this.cadence = cadence;
            rate = requestedRate;
            interval = requestedInterval;
            lastSeenFrame = frame;
            lastSeenTime = time;
            phaseStart = time;
            nextSlot = 1.0;
            framesSinceUpdate = 0;
            UpdateCount = 1;
            LastUpdateFrame = frame;
            LastUpdateTime = time;
            ShouldUpdate = true;
            return true;
        }

        lastSeenFrame = frame;
        lastSeenTime = time;
        switch (cadence)
        {
            case DatamoshCadence.FixedRate:
                // Anchor deadlines to the seed instead of restarting a period on each rendered update.
                double elapsedSlots = Math.Floor((time - phaseStart) * rate + 1e-9);
                ShouldUpdate = elapsedSlots >= nextSlot;
                if (ShouldUpdate)
                    nextSlot = elapsedSlots + 1.0; // Drop overdue slots; never issue a catch-up burst.
                break;
            case DatamoshCadence.FrameInterval:
                framesSinceUpdate++;
                ShouldUpdate = framesSinceUpdate >= interval;
                if (ShouldUpdate)
                    framesSinceUpdate = 0;
                break;
            default:
                ShouldUpdate = true;
                break;
        }

        if (ShouldUpdate)
        {
            UpdateCount++;
            LastUpdateFrame = frame;
            LastUpdateTime = time;
        }
        return ShouldUpdate;
    }
}
