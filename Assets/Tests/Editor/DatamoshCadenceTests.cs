using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public sealed class DatamoshCadenceTests
{
    private Type clockType;
    private Type cadenceType;
    private MethodInfo step;
    private object clock;

    [SetUp]
    public void FindRuntimeClock()
    {
        clockType = FindType("DatamoshCadenceClock");
        Assert.That(clockType, Is.Not.Null, "DatamoshCadenceClock has not been implemented.");
        cadenceType = FindType("DatamoshCadence");
        Assert.That(cadenceType, Is.Not.Null, "DatamoshCadence enum is missing.");
        step = clockType.GetMethod("Step", BindingFlags.Public | BindingFlags.Instance, null,
            new[] { typeof(int), typeof(double), cadenceType, typeof(float), typeof(int), typeof(bool) }, null);
        Assert.That(step, Is.Not.Null, "The public Step signature does not match the cadence contract.");
        clock = Activator.CreateInstance(clockType);
    }

    [TestCase(60)]
    [TestCase(144)]
    public void TwentyFourHzKeepsItsPhaseAtDifferentRenderRates(int renderFps)
    {
        const int duration = 5;
        const double rate = 24.0;
        Assert.That(Tick(0, 0.0, "FixedRate"), Is.True);
        int scheduledUpdate = 0;
        for (int frame = 1; frame <= renderFps * duration; frame++)
        {
            double time = (double)frame / renderFps;
            if (!Tick(frame, time, "FixedRate"))
                continue;

            scheduledUpdate++;
            double deadline = scheduledUpdate / rate;
            Assert.That(time, Is.GreaterThanOrEqualTo(deadline - 1e-9), "Update was emitted early.");
            Assert.That(time - deadline, Is.LessThanOrEqualTo(1.0 / renderFps + 1e-9), "The clock lost phase.");
            Assert.That(Read<int>("LastUpdateFrame"), Is.EqualTo(frame));
            Assert.That(Read<double>("LastUpdateTime"), Is.EqualTo(time).Within(1e-9));
        }
        Assert.That(scheduledUpdate, Is.EqualTo(120));
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(121), "The first seed is one update.");
    }

    [Test]
    public void FixedRateCannotEmitMoreUpdatesThanRenderedFrames()
    {
        for (int frame = 0; frame <= 12; frame++)
        {
            Assert.That(Tick(frame, frame / 12.0, "FixedRate"), Is.True);
            Assert.That(Read<int>("UpdateCount"), Is.EqualTo(frame + 1));
        }
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(13));
    }

    [Test]
    public void FrameIntervalCountsObservedCameraFramesInsteadOfFrameNumberGaps()
    {
        int[] frames = { 10, 11, 50, 80, 81, 400, 900 };
        bool[] expected = { true, false, false, true, false, false, true };
        for (int i = 0; i < frames.Length; i++)
            Assert.That(Tick(frames[i], i / 60.0, "FrameInterval", interval: 3), Is.EqualTo(expected[i]));
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(3));
        Assert.That(Read<int>("LastUpdateFrame"), Is.EqualTo(900));
    }

    [Test]
    public void RepaintingAnUpdateOrHoldKeepsItsDecisionWithoutAdvancingTheClock()
    {
        Assert.That(Tick(10, 0.0, "FrameInterval"), Is.True);
        Assert.That(Tick(10, 0.8, "FrameInterval"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        Assert.That(Read<double>("LastUpdateTime"), Is.EqualTo(0.0));

        Assert.That(Tick(11, 0.01, "FrameInterval"), Is.False);
        Assert.That(Tick(11, 0.9, "FrameInterval"), Is.False);
        Assert.That(Tick(12, 0.02, "FrameInterval"), Is.False);
        Assert.That(Tick(13, 0.03, "FrameInterval"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(2));
        Assert.That(Read<double>("LastUpdateTime"), Is.EqualTo(0.03).Within(1e-9));
    }

    [Test]
    public void EveryFrameUpdatesOncePerDistinctCameraFrame()
    {
        Assert.That(Read<bool>("ShouldUpdate"), Is.False);
        Assert.That(Read<int>("UpdateCount"), Is.Zero);
        for (int frame = 1; frame <= 4; frame++)
        {
            Assert.That(Tick(frame, frame / 60.0, "EveryFrame"), Is.True);
            Assert.That(Tick(frame, frame / 60.0, "EveryFrame"), Is.True);
            Assert.That(Read<int>("UpdateCount"), Is.EqualTo(frame));
        }
    }

    [Test]
    public void ChangingCadenceSeedsANewSequenceAtTheChangeTime()
    {
        Tick(0, 0.0, "EveryFrame");
        Tick(1, 0.01, "EveryFrame");
        Assert.That(Tick(2, 0.02, "FixedRate"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        Assert.That(Read<int>("LastUpdateFrame"), Is.EqualTo(2));
        Assert.That(Tick(3, 0.03, "FixedRate"), Is.False);
        Assert.That(Tick(4, 0.062, "FixedRate"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(2));
    }

    [Test]
    public void ExplicitResetSeedsEvenWhenTheFrameHasAlreadyBeenSeen()
    {
        Tick(0, 0.0, "EveryFrame");
        Tick(1, 0.01, "EveryFrame");
        Assert.That(Tick(1, 0.01, "FixedRate", reset: true), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        Assert.That(Read<int>("LastUpdateFrame"), Is.EqualTo(1));
        Assert.That(Read<double>("LastUpdateTime"), Is.EqualTo(0.01).Within(1e-9));
        Assert.That(Tick(2, 0.02, "FixedRate"), Is.False);
    }

    [Test]
    public void ALongStallDropsMissedSlotsWithoutABurstOrPhaseDrift()
    {
        Tick(0, 0.0, "FixedRate");
        Assert.That(Tick(100, 10.005, "FixedRate"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(2));
        Assert.That(Tick(101, 10.02, "FixedRate"), Is.False);
        Assert.That(Tick(102, 241.0 / 24.0, "FixedRate"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(3));
    }

    [Test]
    public void TimeMovingBackwardsReseedsInsteadOfWaitingForTheOldDeadline()
    {
        Tick(10, 5.0, "FixedRate");
        Tick(11, 5.02, "FixedRate");
        Assert.That(Tick(12, 1.0, "FixedRate"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        Assert.That(Tick(13, 1.01, "FixedRate"), Is.False);
        Assert.That(Tick(14, 1.05, "FixedRate"), Is.True);
    }

    [Test]
    public void ChangingTheFixedRateStartsANewPeriod()
    {
        Tick(0, 0.0, "FixedRate");
        Assert.That(Tick(1, 0.01, "FixedRate", rate: 12f), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        Assert.That(Tick(2, 0.08, "FixedRate", rate: 12f), Is.False);
        Assert.That(Tick(3, 0.1, "FixedRate", rate: 12f), Is.True);
    }

    [Test]
    public void ChangingTheFrameIntervalStartsANewSequence()
    {
        Tick(0, 0.0, "FrameInterval", interval: 3);
        Assert.That(Tick(1, 0.01, "FrameInterval", interval: 2), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        Assert.That(Tick(2, 0.02, "FrameInterval", interval: 2), Is.False);
        Assert.That(Tick(3, 0.03, "FrameInterval", interval: 2), Is.True);
    }

    [Test]
    public void SeparateCamerasDoNotShareTheirCadenceState()
    {
        object first = clock;
        Tick(1, 0.0, "EveryFrame");
        Tick(2, 0.01, "EveryFrame");
        clock = Activator.CreateInstance(clockType);
        Assert.That(Tick(2, 0.01, "FrameInterval"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        clock = first;
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(2));
        Assert.That(Read<int>("LastUpdateFrame"), Is.EqualTo(2));
    }

    [Test]
    public void ResetClearsTheScheduleAndAllowsTheSameFrameToSeedAgain()
    {
        Tick(0, 5.0, "FixedRate");
        Tick(1, 5.05, "FixedRate");
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(2));

        MethodInfo reset = clockType.GetMethod("Reset", BindingFlags.Public | BindingFlags.Instance,
            null, Type.EmptyTypes, null);
        Assert.That(reset, Is.Not.Null, "The reusable cadence clock needs a public Reset method.");
        reset.Invoke(clock, null);
        Assert.That(Read<int>("UpdateCount"), Is.Zero);
        Assert.That(Read<int>("LastUpdateFrame"), Is.EqualTo(-1));
        Assert.That(Read<double>("LastUpdateTime"), Is.Zero);
        Assert.That(Read<bool>("ShouldUpdate"), Is.False);

        Assert.That(Tick(1, 5.05, "FixedRate"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
        Assert.That(Tick(2, 5.085, "FixedRate"), Is.False, "A reset must discard the old phase.");
        Assert.That(Tick(3, 5.1, "FixedRate"), Is.True);
    }

    [Test]
    public void RepeatedHistoryCleanupReusesItsClockAndLeavesItReadyToSeed()
    {
        Type historyType = FindType("RelativeDatamoshHistory");
        Assert.That(historyType, Is.Not.Null);
        object history = Activator.CreateInstance(historyType);
        PropertyInfo cadenceClock = historyType.GetProperty("CadenceClock");
        MethodInfo reset = historyType.GetMethod("Reset", Type.EmptyTypes);
        Assert.That(cadenceClock, Is.Not.Null);
        Assert.That(reset, Is.Not.Null);
        object retainedClock = cadenceClock.GetValue(history);
        clock = retainedClock;
        Tick(1, 0.0, "FixedRate");
        Tick(2, 0.06, "FixedRate");

        for (int cleanup = 0; cleanup < 32; cleanup++)
        {
            reset.Invoke(history, null);
            Assert.That(cadenceClock.GetValue(history), Is.SameAs(retainedClock),
                "URP can clean unused history every rendered frame; reuse the existing clock.");
            Assert.That(Read<int>("UpdateCount"), Is.Zero);
            Assert.That(Read<bool>("ShouldUpdate"), Is.False);
        }
        Assert.That(Tick(2, 0.06, "FixedRate"), Is.True);
        Assert.That(Read<int>("UpdateCount"), Is.EqualTo(1));
    }

    private bool Tick(int frame, double time, string cadence, float rate = 24f, int interval = 3, bool reset = false)
    {
        bool result = (bool)step.Invoke(clock,
            new[] { (object)frame, time, Enum.Parse(cadenceType, cadence), rate, interval, reset });
        Assert.That(Read<bool>("ShouldUpdate"), Is.EqualTo(result));
        return result;
    }

    private T Read<T>(string name)
    {
        PropertyInfo property = clockType.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(property, Is.Not.Null, "Missing public property: " + name);
        return (T)property.GetValue(clock);
    }

    private static Type FindType(string name)
    {
        return AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(name))
            .FirstOrDefault(type => type != null);
    }
}
