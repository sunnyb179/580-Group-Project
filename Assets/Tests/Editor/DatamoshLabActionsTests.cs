using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class DatamoshLabActionsTests
{
    private GameObject cameraObject;
    private GameObject host;
    private Component effect;
    private Component motion;
    private object actions;

    private static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Select(assembly => assembly.GetType(name)).FirstOrDefault(type => type != null);

    [SetUp]
    public void SetUp()
    {
        Type actionsType = Find("DatamoshLabActions");
        Assert.That(actionsType, Is.Not.Null, "Lab actions must be independent from the GUI.");
        cameraObject = new GameObject("Lab actions camera", typeof(Camera));
        effect = cameraObject.AddComponent(Find("RelativeDatamosh"));
        host = new GameObject("Lab actions host");
        motion = host.AddComponent(Find("DatamoshTestMotion"));
        Set(motion, "effect", effect);
        Set(motion, "viewCamera", cameraObject.GetComponent<Camera>());
        Set(motion, "player", cameraObject.transform);
        actions = Activator.CreateInstance(actionsType, effect, motion);
        Call(motion, "Replay");
    }

    [TearDown]
    public void TearDown()
    {
        if (host != null) UnityEngine.Object.DestroyImmediate(host);
        if (cameraObject != null) UnityEngine.Object.DestroyImmediate(cameraObject);
    }

    [Test]
    public void ResetLabRestoresManualViewAndEffectButPreservesStoredSettings()
    {
        Set(effect, "historyWeight", 0.63f);
        Call(actions, "StoreA");
        Set(effect, "mode", Enum.Parse(Find("DatamoshMode"), "Off"));
        Set(motion, "strafeDistance", 17f);
        Call(motion, "SetDemo", Enum.Parse(Find("DatamoshDemo"), "Rotate"));
        cameraObject.transform.position = new Vector3(5f, 6f, 7f);
        Call(actions, "ResetLab");
        Assert.That(Get(effect, "mode").ToString(), Is.EqualTo("RelativeMotion"));
        Assert.That(Get(effect, "control").ToString(), Is.EqualTo("Speed"));
        Assert.That(Get(motion, "CurrentDemo").ToString(), Is.EqualTo("Manual"));
        Assert.That(Get(motion, "strafeDistance"), Is.EqualTo(3f));
        Assert.That(cameraObject.transform.position, Is.EqualTo(Vector3.zero));
        Assert.That(Get(actions, "HasA"), Is.True);
        Call(actions, "RecallA");
        Assert.That(Get(effect, "historyWeight"), Is.EqualTo(0.63f));
    }

    [Test]
    public void EmptyRecallDoesNothingAndStoredSlotsReplayTheCurrentDemo()
    {
        object version = Get(effect, "ResetVersion");
        Assert.That(Call(actions, "RecallA"), Is.False);
        Assert.That(Get(effect, "ResetVersion"), Is.EqualTo(version));
        Set(effect, "historyWeight", 0.72f);
        Call(actions, "StoreA");
        Set(effect, "historyWeight", 0.96f);
        Call(actions, "StoreB");
        Call(motion, "SetDemo", Enum.Parse(Find("DatamoshDemo"), "Strafe"));
        cameraObject.transform.position = Vector3.one * 4f;
        Assert.That(Call(actions, "RecallA"), Is.True);
        Assert.That(Get(effect, "historyWeight"), Is.EqualTo(0.72f));
        Assert.That(Get(motion, "CurrentDemo").ToString(), Is.EqualTo("Strafe"));
        Assert.That(cameraObject.transform.position, Is.EqualTo(Vector3.zero));
        Assert.That(Get(effect, "ResetVersion"), Is.Not.EqualTo(version));
        Call(actions, "RecallB");
        Assert.That(Get(effect, "historyWeight"), Is.EqualTo(0.96f));
    }

    [Test]
    public void PresetReplacesStaleConfigurationAndChoosesItsDemo()
    {
        Set(effect, "depthRejection", false);
        Set(effect, "mode", Enum.Parse(Find("DatamoshMode"), "Off"));
        Set(effect, "debugView", Enum.Parse(Find("DatamoshDebugView"), "Depth"));
        Call(actions, "ApplyPreset", Enum.Parse(Find("DatamoshLabPreset"), "Peripheral"));
        Assert.That(Get(effect, "mode").ToString(), Is.EqualTo("RelativeMotion"));
        Assert.That(Get(effect, "debugView").ToString(), Is.EqualTo("Composite"));
        Assert.That(Get(effect, "depthRejection"), Is.True);
        Assert.That(Get(effect, "cadence").ToString(), Is.EqualTo("FixedRate"));
        Assert.That(Get(effect, "datamoshFieldOfView"), Is.EqualTo(0.45f));
        Assert.That(Get(motion, "CurrentDemo").ToString(), Is.EqualTo("MoveAndRotate"));
    }

    [Test]
    public void ClearHistoryKeepsPoseDemoAndSettings()
    {
        Call(motion, "SetDemo", Enum.Parse(Find("DatamoshDemo"), "Rotate"));
        cameraObject.transform.position = Vector3.one;
        Set(effect, "historyWeight", 0.81f);
        object version = Get(effect, "ResetVersion");
        Call(actions, "ClearHistory");
        Assert.That(Get(effect, "ResetVersion"), Is.Not.EqualTo(version));
        Assert.That(cameraObject.transform.position, Is.EqualTo(Vector3.one));
        Assert.That(Get(motion, "CurrentDemo").ToString(), Is.EqualTo("Rotate"));
        Assert.That(Get(effect, "historyWeight"), Is.EqualTo(0.81f));
    }

    private static object Get(object target, string name) => target.GetType().GetField(name)?.GetValue(target)
        ?? target.GetType().GetProperty(name)?.GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name).SetValue(target, value);
    private static object Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public).Invoke(target, args);
}
