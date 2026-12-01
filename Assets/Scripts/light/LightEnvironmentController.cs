using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>Runtime day/night preview. The scene's starting environment is the night preset.</summary>
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public sealed class LightEnvironmentController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Light mainLight;
    [SerializeField] private Material daySkybox;
    [Tooltip("Disable when a scene-specific sky shader blends its own day/night sky.")]
    [SerializeField] private bool manageSkybox = true;
    [System.NonSerialized] public bool InputBlocked;
    [Tooltip("Optional: the scene's cloud object, not a prefab asset.")]
    [SerializeField] private GameObject dayClouds;
    [Tooltip("Optional: the same Warp Material used by SpeedDatamosh. Clears old frame blending on a switch.")]
    [SerializeField] private Material feedbackMaterial;

    [Header("Day preset")]
    [SerializeField] private Color dayLightColor = new Color(1f, 0.95f, 0.84f);
    [SerializeField, Min(0f)] private float dayLightIntensity = 1.2f;
    [SerializeField] private Vector3 dayLightRotation = new Vector3(50f, -30f, 0f);
    [SerializeField] private Color dayAmbientColor = new Color(0.55f, 0.60f, 0.68f);
    [Tooltip("Fill from the horizon and ground, separate from the blue sky above.")]
    [SerializeField] private Color dayHorizonColor = new Color(0.27f, 0.30f, 0.32f);
    [SerializeField] private Color dayGroundColor = new Color(0.13f, 0.115f, 0.09f);
    [SerializeField, Range(0f, 1f)] private float dayShadowStrength = 0.88f;
    [Tooltip("Saved global volume for daylight tone mapping. Fades out at night.")]
    [SerializeField] private Volume daylightGrading;
    [SerializeField, Range(0f, 1f)] private float dayReflectionIntensity = 0.7f;
    [SerializeField] private bool showControls = true;

    [Header("Transition")]
    [SerializeField, Min(0f)] private float transitionSeconds = 3f;

    [Header("Night fog comparison")]
    [SerializeField] private bool nightFogEnabled = true;
    [Tooltip("1 preserves the saved night fog; 0 removes it; 2 makes it stronger.")]
    [SerializeField, Range(0f, 2f)] private float nightFogStrength = 1f;
    private bool lastFogEnabled;
    private float lastFogStrength;

    private float dayAmount;
    private int feedbackResetFrames;
    private Material blendedSky;
    private CloudFade[] cloudFades;
    public bool IsTransitioning => night != null && dayAmount != (IsDay ? 1f : 0f);

    public bool IsDay { get; private set; }
    public float DayAmount => Mathf.SmoothStep(0f, 1f, dayAmount);
    private EnvironmentState night;
    private bool originalCloudActive;
    private float originalGradingWeight;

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
        originalGradingWeight = daylightGrading != null ? daylightGrading.weight : 0f;
        if (daylightGrading != null) daylightGrading.weight = 0f;
        originalCloudActive = dayClouds != null && dayClouds.activeSelf;
        IsDay = false;
        dayAmount = 0f;
        feedbackResetFrames = 0;
        if (daySkybox != null && night.skybox != null &&
            daySkybox.shader == night.skybox.shader)
        {
            blendedSky = new Material(daySkybox) { hideFlags = HideFlags.HideAndDontSave };
        }
        var renderers = dayClouds != null
            ? dayClouds.GetComponentsInChildren<ParticleSystemRenderer>(true)
            : new ParticleSystemRenderer[0];
        cloudFades = new CloudFade[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) cloudFades[i] = new CloudFade(renderers[i]);
        if (dayClouds != null) dayClouds.SetActive(false);
        ApplyFog(0f);
    }

    private void Update()
    {
        if (ForestGraphicsSettings.MenuOpen || InputBlocked) return;
        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
            ToggleDayNight();
        if (!IsTransitioning)
        {
            if (night != null && (lastFogEnabled != nightFogEnabled || lastFogStrength != nightFogStrength))
            {
                ApplyFog(Mathf.SmoothStep(0f, 1f, dayAmount));
                feedbackResetFrames = 2;
            }
            return;
        }
        dayAmount = transitionSeconds <= 0f ? (IsDay ? 1f : 0f) :
            Mathf.MoveTowards(dayAmount, IsDay ? 1f : 0f, Time.unscaledDeltaTime / transitionSeconds);
        ApplyBlend(Mathf.SmoothStep(0f, 1f, dayAmount));
        feedbackResetFrames = 2;
    }

    private void LateUpdate()
    {
        // Run after movement updates, before rendering. The capture coroutine
        // can then refill history with the current lighting at the end of frame.
        if (feedbackResetFrames <= 0) return;
        ResetFrameFeedback();
        feedbackResetFrames--;
    }

    public void ToggleDayNight()
    {
        if (IsDay) SetNight();
        else SetDay();
    }

    public void SetDay()
    {
        if (night == null || mainLight == null || IsDay) return;
        if (manageSkybox && (daySkybox == null || daySkybox.shader == null ||
            !daySkybox.shader.name.StartsWith("Skybox/")))
        {
            Debug.LogWarning("Assign light_daysky with Shader Skybox/Procedural to Day Skybox first.", this);
            return;
        }

        IsDay = true;
        // Fade before activation so prewarmed particles never flash at full opacity.
        SetCloudOpacity(Mathf.SmoothStep(0f, 1f, dayAmount));
        if (dayClouds != null) dayClouds.SetActive(true);
        feedbackResetFrames = 2;
    }

    public void SetNight()
    {
        if (night == null || mainLight == null || !IsDay) return;
        IsDay = false;
        feedbackResetFrames = 2;
    }

    private void ApplyBlend(float t)
    {
        if (mainLight == null) return;
        if (t <= 0f)
        {
            if (daylightGrading != null) daylightGrading.weight = 0f;
            night.Restore(mainLight, manageSkybox);
            ApplyFog(0f);
            SetCloudOpacity(0f);
            if (dayClouds != null) dayClouds.SetActive(false);
            return;
        }
        mainLight.color = Color.Lerp(night.lightColor, dayLightColor, t);
        mainLight.intensity = Mathf.Lerp(night.lightIntensity, dayLightIntensity, t);
        mainLight.shadowStrength = Mathf.Lerp(night.shadowStrength, dayShadowStrength, t);
        mainLight.transform.rotation = Quaternion.Slerp(night.lightRotation, Quaternion.Euler(dayLightRotation), t);
        RenderSettings.sun = mainLight;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Color.Lerp(night.ambientSky, dayAmbientColor, t);
        RenderSettings.ambientEquatorColor = Color.Lerp(night.ambientFill, dayHorizonColor, t);
        RenderSettings.ambientGroundColor = Color.Lerp(night.ambientBounce, dayGroundColor, t);
        if (night.ambientMode == AmbientMode.Custom)
        {
            // Final's night fill is authored SH, not the tri-light colors stored in RenderSettings.
            var daylight = new SphericalHarmonicsL2();
            daylight.AddAmbientLight(dayHorizonColor * .65f);
            daylight.AddDirectionalLight(Vector3.up, dayAmbientColor, .65f);
            daylight.AddDirectionalLight(Vector3.down, dayGroundColor, .3f);
            var blended = new SphericalHarmonicsL2();
            for (int rgb = 0; rgb < 3; rgb++)
            for (int coefficient = 0; coefficient < 9; coefficient++)
                blended[rgb, coefficient] = Mathf.Lerp(night.ambientProbe[rgb, coefficient], daylight[rgb, coefficient], t);
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = blended;
        }
        RenderSettings.ambientIntensity = Mathf.Lerp(night.ambientIntensity, 1f, t);
        RenderSettings.reflectionIntensity = Mathf.Lerp(night.reflectionIntensity, dayReflectionIntensity, t);
        if (daylightGrading != null) daylightGrading.weight = t;

        if (!manageSkybox) { }
        else if (t >= 1f) RenderSettings.skybox = daySkybox;
        else if (blendedSky != null)
        {
            blendedSky.Lerp(night.skybox, daySkybox, t);
            // Lerp does not blend shader keywords. Fade the procedural sun's size
            // from zero when the night preset has its sun disk disabled.
            if (blendedSky.HasProperty("_SunSize") && night.skybox.HasProperty("_SunDisk"))
            {
                float nightSize = night.skybox.GetFloat("_SunDisk") < 0.5f ? 0f : night.skybox.GetFloat("_SunSize");
                blendedSky.SetFloat("_SunSize", Mathf.Lerp(nightSize, daySkybox.GetFloat("_SunSize"), t));
            }
            RenderSettings.skybox = blendedSky;
        }
        else RenderSettings.skybox = t < 0.5f ? night.skybox : daySkybox;

        ApplyFog(t);
        SetCloudOpacity(t);
    }

    private void ApplyFog(float dayBlend)
    {
        if (night == null) return;
        float strength = nightFogEnabled ? Mathf.Clamp(nightFogStrength, 0f, 2f) * (1f - dayBlend) : 0f;
        RenderSettings.fog = night.fog && strength > 0f;
        RenderSettings.fogMode = night.fogMode;
        RenderSettings.fogColor = night.fogColor;
        RenderSettings.fogStartDistance = night.fogStart;
        // At strength 1, all original settings are preserved. Linear fog reaches
        // full coverage sooner at higher strengths; exponential fog uses density.
        RenderSettings.fogEndDistance = night.fogStart +
            (night.fogEnd - night.fogStart) / Mathf.Max(0.00001f, strength);
        RenderSettings.fogDensity = night.fogDensity * strength;
        lastFogEnabled = nightFogEnabled;
        lastFogStrength = nightFogStrength;
    }

    private void SetCloudOpacity(float alpha)
    {
        if (cloudFades == null) return;
        foreach (var fade in cloudFades) fade.Apply(alpha);
    }

    private void ResetFrameFeedback()
    {
        // SpeedDatamosh resumes blending after it captures the new environment.
        if (feedbackMaterial != null && feedbackMaterial.HasProperty("_HistoryBlend"))
            feedbackMaterial.SetFloat("_HistoryBlend", 0f);
    }

    private void OnGUI()
    {
        if (!showControls || night == null || ForestGraphicsSettings.MenuOpen) return;
        GUILayout.BeginArea(new Rect(Mathf.Max(0f, Screen.width - 224f), 16f, 208f, 205f), GUI.skin.box);
        GUILayout.Label(IsTransitioning ? (IsDay ? "Transition: TO DAY" : "Transition: TO NIGHT") : (IsDay ? "Environment: DAY" : "Environment: NIGHT"));
        GUILayout.Label("N: switch day / night");
        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (GUILayout.Button(IsDay ? "Switch to Night" : "Switch to Day"))
                ToggleDayNight();
            GUILayout.Space(6f);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && dayAmount < 1f && night.fog;
            nightFogEnabled = GUILayout.Toggle(nightFogEnabled, "Night fog");
            GUILayout.Label($"Fog strength: {nightFogStrength:0.00}x");
            GUI.enabled = GUI.enabled && nightFogEnabled;
            nightFogStrength = GUILayout.HorizontalSlider(nightFogStrength, 0f, 2f);
            GUI.enabled = previousEnabled;
            if (GUILayout.Button("Reset fog to 1x"))
            {
                nightFogEnabled = true;
                nightFogStrength = 1f;
            }
            if (!night.fog) GUILayout.Label("Enable fog in the saved scene first.");
            else if (dayAmount >= 1f) GUILayout.Label("Switch to night to compare fog.");
        }
        else GUILayout.Label("Esc: release mouse");
        GUILayout.EndArea();
    }

    private void OnDisable()
    {
        if (night == null) return;
        night.Restore(mainLight, manageSkybox);
        if (daylightGrading != null) daylightGrading.weight = originalGradingWeight;
        if (cloudFades != null)
            foreach (var fade in cloudFades) fade.Restore();
        cloudFades = null;
        if (dayClouds != null) dayClouds.SetActive(originalCloudActive);
        if (blendedSky != null) Destroy(blendedSky);
        blendedSky = null;
        IsDay = false;
        night = null;
        ResetFrameFeedback();
    }

    // Per-renderer tint avoids editing the shared cloud material asset.
    private sealed class CloudFade
    {
        private readonly ParticleSystemRenderer renderer;
        private readonly MaterialPropertyBlock original = new MaterialPropertyBlock();
        private readonly MaterialPropertyBlock working = new MaterialPropertyBlock();
        private readonly int colorId;
        private readonly Color color;
        private readonly bool supported;

        public CloudFade(ParticleSystemRenderer target)
        {
            renderer = target;
            renderer.GetPropertyBlock(original);
            renderer.GetPropertyBlock(working);
            Material material = renderer.sharedMaterial;
            if (material == null) return;
            string property = material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
            supported = material.HasProperty(property);
            if (!supported) return;
            colorId = Shader.PropertyToID(property);
            color = original.HasColor(colorId) ? original.GetColor(colorId) : material.GetColor(colorId);
        }

        public void Apply(float alpha)
        {
            if (renderer == null || !supported) return;
            Color tint = color;
            tint.a *= alpha;
            working.SetColor(colorId, tint);
            renderer.SetPropertyBlock(working);
        }

        public void Restore()
        {
            if (renderer != null) renderer.SetPropertyBlock(original.isEmpty ? null : original);
        }
    }

    private sealed class EnvironmentState
    {
        public readonly Material skybox = RenderSettings.skybox;
        private readonly Light sun = RenderSettings.sun;
        public readonly SphericalHarmonicsL2 ambientProbe = RenderSettings.ambientProbe;
        public readonly AmbientMode ambientMode = RenderSettings.ambientMode;
        public readonly Color ambientSky = RenderSettings.ambientSkyColor;
        private readonly Color ambientEquator = RenderSettings.ambientEquatorColor;
        private readonly Color ambientGround = RenderSettings.ambientGroundColor;
        public Color ambientFill => ambientMode == AmbientMode.Flat ? ambientSky : ambientEquator;
        public Color ambientBounce => ambientMode == AmbientMode.Flat ? ambientSky : ambientGround;
        public readonly float ambientIntensity = RenderSettings.ambientIntensity;
        public readonly float reflectionIntensity = RenderSettings.reflectionIntensity;
        public readonly bool fog = RenderSettings.fog;
        public readonly FogMode fogMode = RenderSettings.fogMode;
        public readonly Color fogColor = RenderSettings.fogColor;
        public readonly float fogStart = RenderSettings.fogStartDistance;
        public readonly float fogEnd = RenderSettings.fogEndDistance;
        public readonly float fogDensity = RenderSettings.fogDensity;
        public readonly Color lightColor;
        public readonly float lightIntensity;
        public readonly float shadowStrength;
        public readonly Quaternion lightRotation;

        public EnvironmentState(Light light)
        {
            lightColor = light.color;
            lightIntensity = light.intensity;
            shadowStrength = light.shadowStrength;
            lightRotation = light.transform.rotation;
        }

        public void Restore(Light light, bool restoreSky)
        {
            if (restoreSky) RenderSettings.skybox = skybox;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = ambientMode;
            if (ambientMode == AmbientMode.Custom) RenderSettings.ambientProbe = ambientProbe;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.reflectionIntensity = reflectionIntensity;
            RenderSettings.fog = fog;
            RenderSettings.fogMode = fogMode;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogDensity = fogDensity;
            if (light == null) return;
            light.color = lightColor;
            light.intensity = lightIntensity;
            light.shadowStrength = shadowStrength;
            light.transform.rotation = lightRotation;
        }
    }
}
