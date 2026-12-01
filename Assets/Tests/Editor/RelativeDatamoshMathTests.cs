using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class RelativeDatamoshMathTests
{
    private Type motionMath;

    [SetUp]
    public void FindRuntimeMath()
    {
        motionMath = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("DatamoshMotionMath"))
            .FirstOrDefault(type => type != null);
        Assert.That(motionMath, Is.Not.Null, "DatamoshMotionMath has not been implemented.");
    }

    [TestCase(15f, 0f, 60f, 60f)]
    [TestCase(0f, -8f, 60f, 60f)]
    [TestCase(0f, 0f, 60f, 82f)]
    [TestCase(12f, -5f, 60f, 75f)]
    public void RotationAndFieldOfViewDoNotCreateRelativeMotion(
        float yaw, float pitch, float previousFov, float currentFov)
    {
        Quaternion previousRotation = Quaternion.identity;
        Quaternion currentRotation = Quaternion.Euler(pitch, yaw, 0f);
        Matrix4x4 previousProjection = Projection(previousFov);
        Matrix4x4 currentProjection = Projection(currentFov);
        Vector3 point = new Vector3(2f, 1f, 20f);
        Vector2 currentUv = Project(point, Vector3.zero, currentRotation, currentProjection);
        Vector2 previousUv = Project(point, Vector3.zero, previousRotation, previousProjection);
        Matrix4x4 mapping = Invoke<Matrix4x4>("BuildRotationProjectionMapping",
            currentRotation, currentProjection, previousRotation, previousProjection);

        Vector2 mapped = Invoke<Vector2>("MapUv", mapping, currentUv);
        Vector2 relative = Invoke<Vector2>("RelativeMotion", currentUv, previousUv, mapping.inverse);

        AssertVector(mapped, previousUv);
        Assert.That(relative.magnitude, Is.LessThan(0.00002f));
    }

    [Test]
    public void CameraTranslationPreservesNearAndFarParallax()
    {
        Matrix4x4 projection = Projection(60f);
        Vector3 cameraPosition = new Vector3(1f, 0f, 0f);
        Vector3 nearPoint = new Vector3(0f, 0f, 5f);
        Vector3 farPoint = new Vector3(0f, 0f, 25f);
        Vector2 nearMotion = RelativeForStationaryPoint(nearPoint, cameraPosition, projection);
        Vector2 farMotion = RelativeForStationaryPoint(farPoint, cameraPosition, projection);

        Assert.That(nearMotion.x, Is.LessThan(0f));
        Assert.That(farMotion.x, Is.LessThan(0f));
        Assert.That(nearMotion.magnitude / farMotion.magnitude, Is.EqualTo(5f).Within(0.0001f));
    }

    [Test]
    public void EqualObjectAndCameraTranslationCancelRelativeMotion()
    {
        Matrix4x4 projection = Projection(60f);
        Vector3 delta = new Vector3(1.2f, 0.3f, 0.7f);
        Vector3 previousObject = new Vector3(2f, 1f, 12f);
        Vector2 previousUv = Project(previousObject, Vector3.zero, Quaternion.identity, projection);
        Vector2 currentUv = Project(previousObject + delta, delta, Quaternion.identity, projection);

        Vector2 relative = Invoke<Vector2>("RelativeMotion", currentUv, previousUv, Matrix4x4.identity);

        Assert.That(relative.magnitude, Is.LessThan(0.00002f));
    }

    [Test]
    public void UnitTransportRecoversTheTruePreviousCorrespondence()
    {
        Quaternion currentRotation = Quaternion.Euler(-4f, 11f, 0f);
        Matrix4x4 previousProjection = Projection(60f);
        Matrix4x4 currentProjection = Projection(70f);
        Vector3 currentCamera = new Vector3(0.7f, 0.1f, 0.4f);
        Vector3 previousObject = new Vector3(1f, 0.8f, 13f);
        Vector3 currentObject = previousObject + new Vector3(-0.4f, 0.2f, 0f);
        Vector2 currentUv = Project(currentObject, currentCamera, currentRotation, currentProjection);
        Vector2 previousUv = Project(previousObject, Vector3.zero, Quaternion.identity, previousProjection);
        Matrix4x4 mapping = Invoke<Matrix4x4>("BuildRotationProjectionMapping",
            currentRotation, currentProjection, Quaternion.identity, previousProjection);
        Vector2 relative = Invoke<Vector2>("RelativeMotion", currentUv, previousUv, mapping.inverse);

        Vector2 sampledUv = Invoke<Vector2>("HistoryUv", currentUv, relative, mapping, 1f);
        Vector2 rotationOnlyUv = Invoke<Vector2>("HistoryUv", currentUv, relative, mapping, 0f);

        AssertVector(sampledUv, previousUv);
        AssertVector(rotationOnlyUv, Invoke<Vector2>("MapUv", mapping, currentUv));
        Assert.That(relative.magnitude, Is.GreaterThan(0.001f));
    }

    [Test]
    public void RetentionOverOneSecondMatchesAtThirtyAndSixtyFrames()
    {
        const float halfLife = 0.5f;
        float atThirty = 1f;
        float atSixty = 1f;
        for (int frame = 0; frame < 30; frame++)
            atThirty *= Invoke<float>("Retention", 1f / 30f, halfLife);
        for (int frame = 0; frame < 60; frame++)
            atSixty *= Invoke<float>("Retention", 1f / 60f, halfLife);

        Assert.That(atThirty, Is.EqualTo(atSixty).Within(0.000002f));
        Assert.That(atThirty, Is.EqualTo(0.25f).Within(0.000002f));
        Assert.That(Invoke<float>("Retention", 1f / 60f, 0f), Is.EqualTo(0f));
    }

    [Test]
    public void ScreenSpeedUsesTimeAndScreenHeightInsteadOfPixelCount()
    {
        Vector2 sixtyFrameMotion = new Vector2(0.003f, -0.002f);
        float atSixty = Invoke<float>("ScreenSpeed", sixtyFrameMotion, 16f / 9f, 1f / 60f);
        float atThirty = Invoke<float>("ScreenSpeed", sixtyFrameMotion * 2f, 16f / 9f, 1f / 30f);
        float atWiderAspect = Invoke<float>("ScreenSpeed",
            new Vector2(sixtyFrameMotion.x * 0.5f, sixtyFrameMotion.y), 32f / 9f, 1f / 60f);

        Assert.That(atThirty, Is.EqualTo(atSixty).Within(0.000001f));
        Assert.That(atWiderAspect, Is.EqualTo(atSixty).Within(0.000001f));
        Assert.That(Invoke<float>("ScreenSpeed", sixtyFrameMotion, 16f / 9f, 0f), Is.EqualTo(0f));
    }

    private Vector2 RelativeForStationaryPoint(Vector3 point, Vector3 cameraPosition, Matrix4x4 projection)
    {
        Vector2 previousUv = Project(point, Vector3.zero, Quaternion.identity, projection);
        Vector2 currentUv = Project(point, cameraPosition, Quaternion.identity, projection);
        return Invoke<Vector2>("RelativeMotion", currentUv, previousUv, Matrix4x4.identity);
    }

    private T Invoke<T>(string name, params object[] arguments)
    {
        MethodInfo method = motionMath.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null, "Missing public math method: " + name);
        return (T)method.Invoke(null, arguments);
    }

    private static Matrix4x4 Projection(float fieldOfView)
    {
        return Matrix4x4.Perspective(fieldOfView, 16f / 9f, 0.1f, 1000f);
    }

    private static Vector2 Project(Vector3 point, Vector3 cameraPosition,
        Quaternion cameraRotation, Matrix4x4 projection)
    {
        Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) *
            Matrix4x4.TRS(cameraPosition, cameraRotation, Vector3.one).inverse;
        Vector4 clip = projection * view * new Vector4(point.x, point.y, point.z, 1f);
        return new Vector2(clip.x / clip.w, clip.y / clip.w) * 0.5f + Vector2.one * 0.5f;
    }

    private static void AssertVector(Vector2 actual, Vector2 expected)
    {
        Assert.That(Vector2.Distance(actual, expected), Is.LessThan(0.00002f));
    }
}
