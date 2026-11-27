using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>Runtime day/night preview. The scene's starting environment is the night preset.</summary>
[DisallowMultipleComponent]
public sealed class LightEnvironmentController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Light mainLight;
    [SerializeField] private Material daySkybox;
    [Tooltip("Optional: the scene's cloud object, not a prefab asset.")]
    [SerializeField] private GameObject dayClouds;
    [Tooltip("Optional: the same Warp Material used by SpeedDatamosh. Clears old frame blending on a switch.")]
    [SerializeField] private Material feedbackMaterial;

    [Header("Day preset")]
    [SerializeField] private Color dayLightColor = new Color(1f, 0.95f, 0.84f);
    [SerializeField, Min(0f)] private float dayLightIntensity = 1.2f;
    [SerializeField] private Vector3 dayLightRotation = new Vector3(50f, -30f, 0f);
    [SerializeField] private Color dayAmbientColor = new Color(0.55f, 0.60f, 0.68f);
    [SerializeField, Range(0f, 1f)] private float dayReflectionIntensity = 0.7f;
    [SerializeField] private bool showControls = true;

    public bool IsDay { get; private set; }
    private EnvironmentState night;
    private bool originalCloudActive;

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        if (mainLight == null || mainLight.type != LightType.Directional)
        {
            Debug.LogError("Assign Moon Light to Main Light on LightEnvironmentController.", this);
            enabled = false;
            return;
        }

        // Capture before changing anything; do not modify shared skybox materials.
        night = new EnvironmentState(mainLight);
        originalCloudActive = dayClouds != null && dayClouds.activeSelf;
        IsDay = false;
        if (dayClouds != null) dayClouds.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
            ToggleDayNight();
    }

    public void ToggleDayNight()
    {
        if (IsDay) SetNight();
        else SetDay();
    }

    public void SetDay()
    {
        if (night == null || mainLight == null || IsDay) return;
        if (daySkybox == null || daySkybox.shader == null ||
            !daySkybox.shader.name.StartsWith("Skybox/"))
        {
            Debug.LogWarning("Assign light_daysky with Shader Skybox/Procedural to Day Skybox first.", this);
            return;
        }

        mainLight.color = dayLightColor;
        mainLight.intensity = dayLightIntensity;
        mainLight.transform.rotation = Quaternion.Euler(dayLightRotation);
        RenderSettings.sun = mainLight;
        RenderSettings.skybox = daySkybox;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = dayAmbientColor;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.reflectionIntensity = dayReflectionIntensity;
        RenderSettings.fog = false;
        if (dayClouds != null) dayClouds.SetActive(true);
        IsDay = true;
        ResetFrameFeedback();
    }

    public void SetNight()
    {
        if (night == null || mainLight == null || !IsDay) return;
        night.Restore(mainLight);
        if (dayClouds != null) dayClouds.SetActive(false);
        IsDay = false;
        ResetFrameFeedback();
    }

    private void ResetFrameFeedback()
    {
        // SpeedDatamosh resumes blending after it captures the new environment.
        if (feedbackMaterial != null && feedbackMaterial.HasProperty("_HistoryBlend"))
            feedbackMaterial.SetFloat("_HistoryBlend", 0f);
    }

    private void OnGUI()
    {
        if (!showControls || night == null) return;
        GUILayout.BeginArea(new Rect(Mathf.Max(0f, Screen.width - 224f), 16f, 208f, 110f), GUI.skin.box);
        GUILayout.Label(IsDay ? "Environment: DAY" : "Environment: NIGHT");
        GUILayout.Label("N: switch day / night");
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (GUILayout.Button(IsDay ? "Switch to Night" : "Switch to Day"))
                ToggleDayNight();
        }
        else GUILayout.Label("Esc: release mouse");
        GUILayout.EndArea();
    }

    private void OnDisable()
    {
        if (night == null) return;
        night.Restore(mainLight);
        if (dayClouds != null) dayClouds.SetActive(originalCloudActive);
        IsDay = false;
        night = null;
        ResetFrameFeedback();
    }

    private sealed class EnvironmentState
    {
        private readonly Material skybox = RenderSettings.skybox;
        private readonly Light sun = RenderSettings.sun;
        private readonly AmbientMode ambientMode = RenderSettings.ambientMode;
        private readonly Color ambientSky = RenderSettings.ambientSkyColor;
        private readonly Color ambientEquator = RenderSettings.ambientEquatorColor;
        private readonly Color ambientGround = RenderSettings.ambientGroundColor;
        private readonly float ambientIntensity = RenderSettings.ambientIntensity;
        private readonly float reflectionIntensity = RenderSettings.reflectionIntensity;
        private readonly bool fog = RenderSettings.fog;
        private readonly Color lightColor;
        private readonly float lightIntensity;
        private readonly Quaternion lightRotation;

        public EnvironmentState(Light light)
        {
            lightColor = light.color;
            lightIntensity = light.intensity;
            lightRotation = light.transform.rotation;
        }

        public void Restore(Light light)
        {
            RenderSettings.skybox = skybox;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.reflectionIntensity = reflectionIntensity;
            // Day only toggles fog; the scene's fog color/mode/distances remain intact.
            RenderSettings.fog = fog;
            if (light == null) return;
            light.color = lightColor;
            light.intensity = lightIntensity;
            light.transform.rotation = lightRotation;
        }
    }
}
