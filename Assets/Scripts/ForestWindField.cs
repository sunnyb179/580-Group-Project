using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(ForestTerrainWater))]
public sealed partial class ForestWindField : MonoBehaviour
{
    [SerializeField, Min(0f)] private float windSpeed = 8f;
    [SerializeField] private Vector2 gustPosition01 = new(0.2f, 0.5f);
    [SerializeField, Min(0f)] private float gustAcceleration = 12f;
    [SerializeField, Min(0.1f)] private float gustWidth = 6f;
    [SerializeField, Min(0.1f)] private float gustDuration = 1f;

    private ForestTerrainWater terrain;
    private ForestWind.SharedField simulation;
    private bool reportedInvalidConfiguration;
    private bool configurationValid;

    public ForestTerrainWater Terrain => terrain != null ? terrain : terrain = GetComponent<ForestTerrainWater>();
    public Vector2 Origin => Terrain != null
        ? new Vector2(Terrain.transform.position.x, Terrain.transform.position.z)
        : Vector2.zero;
    public float Size => Terrain != null ? Mathf.Max(0.64f, Terrain.size) : 128f;
    public Vector2 BackgroundWind => new(Mathf.Max(0f, windSpeed), 0f);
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
