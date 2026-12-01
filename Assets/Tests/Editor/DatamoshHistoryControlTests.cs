using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class DatamoshHistoryControlTests
{
    [TestCase("debugView", false)]
    [TestCase("manualStrength", false)]
    [TestCase("historyWeight", false)]
    [TestCase("datamoshFieldOfView", false)]
    [TestCase("fieldOfViewGradient", false)]
    [TestCase("invertFieldOfView", false)]
    [TestCase("cadence", true)]
    [TestCase("control", true)]
    [TestCase("compensateRotation", true)]
    public void InspectorInvalidatesOnlyEffectChanges(string fieldName, bool shouldReset)
    {
        Type type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("RelativeDatamosh"))
            .First(candidate => candidate != null);
        var go = new GameObject("History control test");
        try
        {
            Component effect = go.AddComponent(type);
            MethodInfo validate = type.GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance);
            validate.Invoke(effect, null);
            PropertyInfo version = type.GetProperty("ResetVersion");
            int before = (int)version.GetValue(effect);
            FieldInfo field = type.GetField(fieldName);
            object value = field.FieldType == typeof(bool) ? (object)!(bool)field.GetValue(effect)
                : field.FieldType == typeof(float) ? 0.31f : Enum.ToObject(field.FieldType, 1);
            field.SetValue(effect, value);
            validate.Invoke(effect, null);
            int after = (int)version.GetValue(effect);
            Assert.That(after != before, Is.EqualTo(shouldReset),
                "Inspecting history must not destroy it; changing effect behavior must invalidate it.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
