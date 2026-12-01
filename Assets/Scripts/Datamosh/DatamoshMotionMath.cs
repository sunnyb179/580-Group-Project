using UnityEngine;

public static class DatamoshMotionMath
{
    public static Matrix4x4 BuildRotationProjectionMapping(
        Quaternion currentRotation, Matrix4x4 currentProjection,
        Quaternion previousRotation, Matrix4x4 previousProjection)
    {
        Matrix4x4 handedness = Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
        Matrix4x4 currentView = handedness * Matrix4x4.Rotate(Quaternion.Inverse(currentRotation));
        Matrix4x4 previousView = handedness * Matrix4x4.Rotate(Quaternion.Inverse(previousRotation));
        return previousProjection * previousView * currentView.inverse * currentProjection.inverse;
    }

    public static Vector2 MapUv(Matrix4x4 mapping, Vector2 uv)
    {
        Vector4 clip = mapping * new Vector4(uv.x * 2f - 1f, uv.y * 2f - 1f, 1f, 1f);
        if (Mathf.Abs(clip.w) < 0.000001f)
            return new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        return new Vector2(clip.x, clip.y) / clip.w * 0.5f + Vector2.one * 0.5f;
    }

    public static Vector2 RelativeMotion(Vector2 currentUv, Vector2 previousUv,
        Matrix4x4 previousToCurrent)
    {
        return currentUv - MapUv(previousToCurrent, previousUv);
    }

    public static Vector2 HistoryUv(Vector2 currentUv, Vector2 relativeMotion,
        Matrix4x4 currentToPrevious, float transport)
    {
        return MapUv(currentToPrevious, currentUv - relativeMotion * transport);
    }

    public static float ScreenSpeed(Vector2 relativeMotion, float aspect, float deltaTime)
    {
        if (deltaTime <= 0f)
            return 0f;
        return new Vector2(relativeMotion.x * aspect, relativeMotion.y).magnitude / deltaTime;
    }

    public static float Retention(float deltaTime, float halfLife)
    {
        if (halfLife <= 0f)
            return 0f;
        return Mathf.Pow(2f, -Mathf.Max(0f, deltaTime) / halfLife);
    }
}
