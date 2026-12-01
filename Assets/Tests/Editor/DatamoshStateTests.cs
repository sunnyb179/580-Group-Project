using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

internal static class DatamoshStateTestAccess
{
    public static Type RuntimeType(string name)
    {
        Type type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(name)).FirstOrDefault(value => value != null);
        Assert.That(type, Is.Not.Null, "Missing runtime type: " + name);
        return type;
    }

    public static object Call(object instance, string method, params object[] arguments)
    {
        MethodInfo info = instance.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.That(info, Is.Not.Null, "Missing method: " + method);
        return info.Invoke(instance, arguments);
    }

    public static void Set(object instance, string name, object value)
    {
        FieldInfo field = instance.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, "Missing setting: " + name);
        field.SetValue(instance, value is string && field.FieldType.IsEnum ? Enum.Parse(field.FieldType, (string)value) : value);
    }

    public static object Field(object instance, string name) => instance.GetType().GetField(name).GetValue(instance);
    public static object Property(object instance, string name) => instance.GetType().GetProperty(name).GetValue(instance);

    public static object Defaults()
    {
        Type type = RuntimeType("DatamoshSettingsSnapshot");
        PropertyInfo property = type.GetProperty("Defaults", BindingFlags.Public | BindingFlags.Static);
        if (property != null) return property.GetValue(null);
        FieldInfo field = type.GetField("Defaults", BindingFlags.Public | BindingFlags.Static);
        Assert.That(field, Is.Not.Null, "Missing settings defaults.");
        return field.GetValue(null);
    }
}

public sealed class DatamoshSettingsStateTests
{
    private GameObject cameraObject;
    private Component effect;

    [SetUp]
    public void SetUp()
    {
        cameraObject = new GameObject("Datamosh Settings Test") { hideFlags = HideFlags.HideAndDontSave };
        cameraObject.AddComponent<Camera>();
        effect = cameraObject.AddComponent(DatamoshStateTestAccess.RuntimeType("RelativeDatamosh"));
    }

    [TearDown]
    public void TearDown()
    {
        if (cameraObject != null) UnityEngine.Object.DestroyImmediate(cameraObject);
    }

    [Test]
    public void SnapshotRoundTripRestoresEveryUserSetting()
    {
        var settings = new Dictionary<string, object>
        {
            { "mode", "ClassicFeedback" }, { "debugView", "History" }, { "control", "Slider" },
            { "manualStrength", 0.37f }, { "historyWeight", 0.82f }, { "datamoshFieldOfView", 0.62f },
            { "fieldOfViewGradient", 0.76f }, { "invertFieldOfView", true }, { "cadence", "FrameInterval" },
            { "updatesPerSecond", 12f }, { "frameInterval", 7 }, { "compensateRotation", false },
            { "localMotion", false }, { "applyMotionLag", false }, { "temporalPersistence", false },
            { "depthRejection", false }, { "useObjectMotion", false }, { "onsetSpeed", 0.06f },
            { "fullEffectSpeed", 0.6f }, { "lagAmount", 0.65f }, { "releaseHalfLife", 0.35f },
            { "maxDisplacement", 0.1f }, { "depthTolerance", 0.08f }
        };
        foreach (var setting in settings) DatamoshStateTestAccess.Set(effect, setting.Key, setting.Value);
        object snapshot = DatamoshStateTestAccess.Call(effect, "CaptureSettings");
        DatamoshStateTestAccess.Call(effect, "RestoreDefaults");
        DatamoshStateTestAccess.Call(effect, "ApplySettings", snapshot);

        foreach (var setting in settings)
        {
            object actual = DatamoshStateTestAccess.Field(effect, setting.Key);
            Assert.That(setting.Value is string ? actual.ToString() : actual, Is.EqualTo(setting.Value), setting.Key);
        }
    }

    [Test]
    public void RestoreDefaultsLeavesOffModeAndDiagnosticViews()
    {
        DatamoshStateTestAccess.Set(effect, "mode", "Off");
        DatamoshStateTestAccess.Set(effect, "debugView", "Depth");
        DatamoshStateTestAccess.Call(effect, "RestoreDefaults");

        Assert.That(DatamoshStateTestAccess.Field(effect, "mode").ToString(), Is.EqualTo("RelativeMotion"));
        Assert.That(DatamoshStateTestAccess.Field(effect, "debugView").ToString(), Is.EqualTo("Composite"));
    }

    [Test]
    public void SnapshotContainsConfigurationAndNoRuntimeState()
    {
        Type type = DatamoshStateTestAccess.RuntimeType("DatamoshSettingsSnapshot");
        Assert.That(type.IsValueType, Is.True);
        string[] snapshotFields = type.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(field => field.Name).ToArray();
        string[] componentFields = effect.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(field => field.Name).ToArray();
        CollectionAssert.AreEquivalent(componentFields, snapshotFields);

        object snapshot = DatamoshStateTestAccess.Call(effect, "CaptureSettings");
        DatamoshStateTestAccess.Call(effect, "SetFeedbackSuspended", true);
        int resetBefore = (int)DatamoshStateTestAccess.Property(effect, "ResetVersion");
        DatamoshStateTestAccess.Call(effect, "ApplySettings", snapshot);
        Assert.That(DatamoshStateTestAccess.Property(effect, "FeedbackSuspended"), Is.EqualTo(true));
        Assert.That(DatamoshStateTestAccess.Property(effect, "ResetVersion"), Is.EqualTo(resetBefore + 1));
    }

    [Test]
    public void ApplyingSettingsClampsRangesAndKeepsMotionThresholdsOrdered()
    {
        object snapshot = DatamoshStateTestAccess.Defaults();
        DatamoshStateTestAccess.Set(snapshot, "manualStrength", -1f);
        DatamoshStateTestAccess.Set(snapshot, "historyWeight", 2f);
        DatamoshStateTestAccess.Set(snapshot, "fieldOfViewGradient", 3f);
        DatamoshStateTestAccess.Set(snapshot, "updatesPerSecond", 100f);
        DatamoshStateTestAccess.Set(snapshot, "frameInterval", 0);
        DatamoshStateTestAccess.Set(snapshot, "onsetSpeed", 0.3f);
        DatamoshStateTestAccess.Set(snapshot, "fullEffectSpeed", 0.1f);
        DatamoshStateTestAccess.Set(snapshot, "lagAmount", 2f);
        DatamoshStateTestAccess.Call(effect, "ApplySettings", snapshot);

        Assert.That(DatamoshStateTestAccess.Field(effect, "manualStrength"), Is.EqualTo(0f));
        Assert.That(DatamoshStateTestAccess.Field(effect, "historyWeight"), Is.EqualTo(1f));
        Assert.That(DatamoshStateTestAccess.Field(effect, "fieldOfViewGradient"), Is.EqualTo(1f));
        Assert.That(DatamoshStateTestAccess.Field(effect, "updatesPerSecond"), Is.EqualTo(60f));
        Assert.That(DatamoshStateTestAccess.Field(effect, "frameInterval"), Is.EqualTo(1));
        Assert.That((float)DatamoshStateTestAccess.Field(effect, "fullEffectSpeed"), Is.GreaterThan(0.3f));
        Assert.That(DatamoshStateTestAccess.Field(effect, "lagAmount"), Is.EqualTo(0.9f));
    }
}

public sealed class DatamoshMotionStateTests
{
    private GameObject player;
    private GameObject objectRoot;
    private Camera viewCamera;
    private Component motion;
    private Behaviour walker;
    private CharacterController collision;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;

    [SetUp]
    public void SetUp()
    {
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        player = new GameObject("Datamosh Motion Test") { hideFlags = HideFlags.HideAndDontSave };
        player.transform.position = new Vector3(2f, 3f, 4f);
        walker = (Behaviour)player.AddComponent(DatamoshStateTestAccess.RuntimeType("ForestWalk"));
        collision = player.GetComponent<CharacterController>();
        var cameraObject = new GameObject("Test Camera") { hideFlags = HideFlags.HideAndDontSave };
        cameraObject.transform.SetParent(player.transform, false);
        cameraObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        viewCamera = cameraObject.AddComponent<Camera>();
        viewCamera.fieldOfView = 60f;
        Component effect = cameraObject.AddComponent(DatamoshStateTestAccess.RuntimeType("RelativeDatamosh"));
        objectRoot = new GameObject("Test Object") { hideFlags = HideFlags.HideAndDontSave };
        objectRoot.transform.position = new Vector3(5f, 3f, 12f);
        objectRoot.SetActive(false);
        motion = player.AddComponent(DatamoshStateTestAccess.RuntimeType("DatamoshTestMotion"));
        DatamoshStateTestAccess.Set(motion, "player", player.transform);
        DatamoshStateTestAccess.Set(motion, "viewCamera", viewCamera);
        DatamoshStateTestAccess.Set(motion, "manualController", walker);
        DatamoshStateTestAccess.Set(motion, "collisionController", collision);
        DatamoshStateTestAccess.Set(motion, "movingObject", objectRoot.transform);
        DatamoshStateTestAccess.Set(motion, "effect", effect);
        DatamoshStateTestAccess.Call(motion, "Replay");
    }

    [TearDown]
    public void TearDown()
    {
        if (player != null) UnityEngine.Object.DestroyImmediate(player);
        if (objectRoot != null) UnityEngine.Object.DestroyImmediate(objectRoot);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    [Test]
    public void DisablingManualMotionDoesNotTeleportOrChangeTheLens()
    {
        Vector3 exploredPosition = new Vector3(11f, 4f, 15f);
        player.transform.position = exploredPosition;
        viewCamera.fieldOfView = 75f;
        DatamoshStateTestAccess.Call(motion, "OnDisable");
        DatamoshStateTestAccess.Call(motion, "OnEnable");

        Assert.That(player.transform.position, Is.EqualTo(exploredPosition));
        Assert.That(viewCamera.fieldOfView, Is.EqualTo(75f));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void AutomaticDemosRestoreControllerStatesFromTheirEntry(bool walkerEnabled, bool collisionEnabled)
    {
        walker.enabled = walkerEnabled;
        collision.enabled = collisionEnabled;
        SetDemo("Strafe");
        Assert.That(walker.enabled, Is.False);
        Assert.That(collision.enabled, Is.False);
        SetDemo("Rotate");
        SetDemo("Manual");

        Assert.That(walker.enabled, Is.EqualTo(walkerEnabled));
        Assert.That(collision.enabled, Is.EqualTo(collisionEnabled));
    }

    [Test]
    public void ReEnablingAnAutomaticDemoReacquiresAndRestoresItsControls()
    {
        SetDemo("Strafe");
        DatamoshStateTestAccess.Call(motion, "OnDisable");
        Assert.That(walker.enabled, Is.True);
        Assert.That(collision.enabled, Is.True);
        walker.enabled = false;
        DatamoshStateTestAccess.Call(motion, "OnEnable");

        Assert.That(DatamoshStateTestAccess.Property(motion, "CurrentDemo").ToString(), Is.EqualTo("Strafe"));
        Assert.That(walker.enabled, Is.False);
        Assert.That(collision.enabled, Is.False);
        SetDemo("Manual");
        Assert.That(walker.enabled, Is.False);
        Assert.That(collision.enabled, Is.True);
    }

    [Test]
    public void MotionDefaultsReturnToManualAndTheSavedBaseline()
    {
        SetDemo("TrackObject");
        player.transform.position += Vector3.right * 5f;
        viewCamera.fieldOfView = 90f;
        DatamoshStateTestAccess.Set(motion, "warmupSeconds", 9f);
        DatamoshStateTestAccess.Set(motion, "motionSeconds", 20f);
        DatamoshStateTestAccess.Set(motion, "strafeDistance", 15f);
        DatamoshStateTestAccess.Call(motion, "RestoreDefaults");

        Assert.That(DatamoshStateTestAccess.Property(motion, "CurrentDemo").ToString(), Is.EqualTo("Manual"));
        Assert.That(player.transform.position, Is.EqualTo(new Vector3(2f, 3f, 4f)));
        Assert.That(viewCamera.fieldOfView, Is.EqualTo(60f));
        Assert.That(objectRoot.activeSelf, Is.False);
        Assert.That(walker.enabled, Is.True);
        Assert.That(collision.enabled, Is.True);
        Assert.That(DatamoshStateTestAccess.Field(motion, "warmupSeconds"), Is.EqualTo(0.5f));
        Assert.That(DatamoshStateTestAccess.Field(motion, "motionSeconds"), Is.EqualTo(6f));
        Assert.That(DatamoshStateTestAccess.Field(motion, "strafeDistance"), Is.EqualTo(3f));
    }

    private void SetDemo(string name)
    {
        object value = Enum.Parse(DatamoshStateTestAccess.RuntimeType("DatamoshDemo"), name);
        DatamoshStateTestAccess.Call(motion, "SetDemo", value);
    }
}
