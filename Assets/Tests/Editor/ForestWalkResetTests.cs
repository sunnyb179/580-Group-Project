using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class ForestWalkResetTests
{
    [Test]
    public void ReplayingAViewpointClearsMovementAndSynchronizesMousePitch()
    {
        Type walkType = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("ForestWalk"))
            .First(type => type != null);
        MethodInfo reset = walkType.GetMethod("ResetMotion", BindingFlags.Public | BindingFlags.Instance);
        Assert.That(reset, Is.Not.Null, "ForestWalk needs an explicit motion reset for replayable camera tests.");

        var rig = new GameObject("Reset test rig");
        var view = new GameObject("Reset test view");
        try
        {
            view.transform.SetParent(rig.transform);
            Component walk = rig.AddComponent(walkType);
            const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
            walkType.GetField("viewCamera", fields).SetValue(walk, view.transform);
            walkType.GetField("horizontalVelocity", fields).SetValue(walk, new Vector3(8f, 0f, 4f));
            walkType.GetField("verticalSpeed", fields).SetValue(walk, -7f);
            walkType.GetField("pitch", fields).SetValue(walk, 43f);

            reset.Invoke(walk, new object[] { -12f });

            Assert.That((Vector3)walkType.GetField("horizontalVelocity", fields).GetValue(walk), Is.EqualTo(Vector3.zero));
            Assert.That((float)walkType.GetField("verticalSpeed", fields).GetValue(walk), Is.EqualTo(0f));
            Assert.That((float)walkType.GetField("pitch", fields).GetValue(walk), Is.EqualTo(-12f));
            Assert.That(Quaternion.Angle(view.transform.localRotation, Quaternion.Euler(-12f, 0f, 0f)), Is.LessThan(0.001f));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(rig);
        }
    }
}
