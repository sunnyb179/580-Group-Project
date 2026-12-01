using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ForestTerrainWater))]
public sealed partial class ForestWindField : MonoBehaviour
{
    public enum WindPattern { Gusts, Steady, Noise }
    [SerializeField, Min(0f)] private float windSpeed = 8f;
    [SerializeField, Range(0f, 360f)] private float windDirection;
    [SerializeField] private WindPattern pattern;
    public WindPattern Pattern => pattern;
    public float Speed => windSpeed;
    public float Direction => windDirection;
    [SerializeField] private Vector2 gustPosition01 = new(0.2f, 0.5f);
    [SerializeField, Min(0f)] private float gustAcceleration = 12f;
    [SerializeField, Min(0.1f)] private float gustWidth = 6f;
    [SerializeField, Min(0.1f)] private float gustDuration = 1f;

    private ForestTerrainWater terrain;
    private ForestWind.SharedField simulation;
    [Header("Wind comparison experiment")]
    public bool noiseComparison;
    public int noiseSeed = 580;
    private bool reportedInvalidConfiguration;
    private bool configurationValid;

    public ForestTerrainWater Terrain => terrain != null ? terrain : terrain = GetComponent<ForestTerrainWater>();
    public Vector2 Origin => Terrain != null
        ? new Vector2(Terrain.transform.position.x, Terrain.transform.position.z)
        : Vector2.zero;
    public float Size => Terrain != null ? Mathf.Max(0.64f, Terrain.size) : 128f;
    public Vector2 BackgroundWind => new Vector2(Mathf.Cos(windDirection * Mathf.Deg2Rad), Mathf.Sin(windDirection * Mathf.Deg2Rad)) * Mathf.Max(0f, windSpeed);
    public Vector2 GustPosition01 => new(Mathf.Clamp01(gustPosition01.x), Mathf.Clamp01(gustPosition01.y));
    public float GustAcceleration => Mathf.Max(0f, gustAcceleration);
    public float GustWidth => Mathf.Max(0.1f, gustWidth);
    public float GustDuration => Mathf.Max(0.1f, gustDuration);
    public float CellWidth => simulation?.Grid.CellWidth ?? Size / 64f;
    public float SimulationTime => simulation?.Time ?? 0f;
    public int Revision => simulation?.Revision ?? 0;
    public int TreeCount => simulation?.Users ?? 0;
    public bool IsReady => configurationValid && isActiveAndEnabled && ForestWind.IsSceneField(this, simulation);

    private void OnEnable()
    {
        if (Application.isPlaying) AcquireSimulation();
    }

    private void OnDisable()
    {
        ForestWind.ReleaseSceneField(this, simulation);
        simulation = null;
        configurationValid = false;
        reportedInvalidConfiguration = false;
    }

    private void FixedUpdate()
    {
        ForestWind.SharedField current = AcquireSimulation();
        if (current != null) current.Step(Time.fixedDeltaTime);
    }

    internal ForestWind.SharedField AcquireSimulation()
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return null;
        if (Terrain == null || Terrain.gameObject.scene != gameObject.scene ||
            Quaternion.Angle(Terrain.transform.rotation, Quaternion.identity) > 0.01f ||
            (Terrain.transform.lossyScale - Vector3.one).sqrMagnitude > 0.000001f)
        {
            configurationValid = false;
            ReportInvalid("ForestWindField requires an unrotated terrain with unit world scale in the same scene.");
            return null;
        }

        if (!ForestWind.IsSceneField(this, simulation))
            simulation = ForestWind.AcquireSceneField(this);
        if (simulation == null)
        {
            configurationValid = false;
            ReportInvalid("Only one enabled ForestWindField is supported per scene.");
            return null;
        }

        reportedInvalidConfiguration = false;
        configurationValid = true;
        ForestWind.ConfigureSceneField(simulation, this);
        return simulation;
    }

    public Vector2 SampleWind(Vector2 worldXZ)
    {
        return IsReady ? simulation.Sample(worldXZ) : Vector2.zero;
    }

    [ContextMenu("Replay Gust")]
    public void ReplayGust()
    {
        ForestWind.SharedField current = AcquireSimulation();
        current?.Reset();
    }

    public void ConfigureWind(float speed, Vector2 centerWorld, float width, float acceleration, float duration)
    {
        windSpeed = Mathf.Max(0, speed);
        gustPosition01 = (centerWorld-Origin)/Size;
        gustWidth = Mathf.Max(.1f, width);
        gustAcceleration = Mathf.Max(0, acceleration);
        gustDuration = Mathf.Max(.1f, duration);
        AcquireSimulation();
    }

    public void SetWind(float speed, float direction, WindPattern shape, float width, float acceleration, float duration)
    {
        bool reset = pattern != shape;
        pattern = shape;
        windDirection = Mathf.Repeat(direction, 360f);
        ConfigureWind(speed, Origin + GustPosition01 * Size, width, acceleration, duration);
        if (reset) ReplayGust();
    }

    private void ReportInvalid(string message)
    {
        if (reportedInvalidConfiguration) return;
        reportedInvalidConfiguration = true;
        Debug.LogError(message, this);
    }

    internal static ForestWindField FindInScene(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (ForestWindField candidate in root.GetComponentsInChildren<ForestWindField>(true))
            if (candidate.isActiveAndEnabled) return candidate;
        return null;
    }
}
