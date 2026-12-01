using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(-350)]
[DisallowMultipleComponent]
public sealed partial class ForestGraphicsSettings : MonoBehaviour
{
    [Serializable]
    private struct Options
    {
        [Range(32,128)] public int treeDistance;
        [Range(50,150)] public int brightness;
        [Range(50,100)] public int fieldOfView;
        public bool reflections, speedFilter, frameCounter;
    }

    [SerializeField] private Camera view;
    [SerializeField] private ForestWindField wind;
    [SerializeField] private CreekReflection reflection;
    [SerializeField] private ForestFinalGraphics finalGraphics;
    [SerializeField] private Volume brightnessVolume;
    [SerializeField] private Options defaults = new Options
    {
        treeDistance = 64, brightness = 100, fieldOfView = 60,
        reflections = true, speedFilter = true, frameCounter = true
    };

    private string Preference => finalGraphics ? "ForestFinal.Graphics.v1" : "ForestDemo.Graphics.v1";
    private Options options;
    private ForestWalk walk;
    private SpeedDatamosh filter;
    private ForestFrameRate counter;
    private UniversalAdditionalCameraData cameraData;
    private VolumeProfile profile;
    private ColorAdjustments exposure;
    private bool open, dirty, wasWalking, wasCursorVisible, originalPost, wasReflection, wasFilter, wasCounter;
    private float previousTimeScale, originalFov, originalVolumeWeight;
    private CursorLockMode cursorBefore, lastCursor;
    public static bool MenuOpen { get; private set; }
    private static int lastMenuInputFrame = -1;
    public static bool InputCaptured => MenuOpen || Time.frameCount == lastMenuInputFrame;

    private void OnEnable()
    {
        if (!Application.isPlaying || !view || !wind || (!reflection && !finalGraphics) || !brightnessVolume) return;
        walk = GetComponent<ForestWalk>();
        filter = GetComponent<SpeedDatamosh>();
        counter = GetComponent<ForestFrameRate>();
        cameraData = view.GetUniversalAdditionalCameraData();
        originalPost = cameraData.renderPostProcessing;
        originalFov = view.fieldOfView;
        originalVolumeWeight = brightnessVolume.weight;
        wasReflection = reflection && reflection.enabled;
        wasFilter = filter && filter.enabled;
        wasCounter = counter && counter.enabled;
        if (finalGraphics) finalGraphics.Capture();
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        exposure = profile.Add<ColorAdjustments>();
        brightnessVolume.profile = profile;
        options = defaults;
        if (PlayerPrefs.HasKey(Preference))
        {
            try { options = JsonUtility.FromJson<Options>(PlayerPrefs.GetString(Preference)); }
            catch (ArgumentException) { options = defaults; }
        }
        lastCursor = Cursor.lockState;
        CaptureWind();
        Apply();
    }

    private void Apply()
    {
        options.treeDistance = Mathf.Clamp(Mathf.RoundToInt(options.treeDistance / 16f) * 16, 32, 128);
        options.fieldOfView = Mathf.Clamp(options.fieldOfView, 50, 100);
        options.brightness = Mathf.Clamp(options.brightness, 50, 150);
        if (finalGraphics) finalGraphics.Apply(options.treeDistance, options.reflections, options.speedFilter);
        else wind.SetTreeDistance(options.treeDistance);
        view.fieldOfView = options.fieldOfView;
        bool adjust = options.brightness != 100;
        exposure.postExposure.Override(Mathf.Log(options.brightness / 100f, 2f));
        brightnessVolume.weight = adjust ? 1f : 0f;
        cameraData.renderPostProcessing = originalPost || adjust;
        if (reflection) reflection.enabled = options.reflections;
        if (filter && !finalGraphics) filter.enabled = options.speedFilter && !open;
        if (counter) counter.enabled = options.frameCounter;
    }

    private void Update()
    {
        if (!profile || !menuDocument) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (open) CloseMenu();
            else if (!finalGraphics || !finalGraphics.KeyboardBlocked) OpenMenu();
        }
        UpdateWindReadout();
        lastCursor = Cursor.lockState;
    }

    private void OpenMenu()
    {
        lastMenuInputFrame = Time.frameCount;
        if (finalGraphics)
        {
            // F/Lab controls can change these between menu visits.
            options.speedFilter = finalGraphics.MotionEnabled;
            options.reflections = finalGraphics.ReflectionsEnabled;
        }
        cursorBefore = lastCursor;
        wasCursorVisible = Cursor.visible;
        if (finalGraphics) finalGraphics.PrepareMenu();
        previousTimeScale = Time.timeScale;
        wasWalking = walk && walk.enabled;
        open = MenuOpen = true;
        if (walk) walk.enabled = false;
        if (filter && !finalGraphics) filter.enabled = false;
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ShowPanel();
    }

    private void CloseMenu()
    {
        lastMenuInputFrame = Time.frameCount;
        if (menuDocument) menuDocument.enabled = false;
        open = MenuOpen = false;
        Time.timeScale = previousTimeScale;
        if (walk) walk.enabled = wasWalking;
        if (filter && !finalGraphics) filter.enabled = options.speedFilter;
        Cursor.lockState = cursorBefore;
        Cursor.visible = cursorBefore != CursorLockMode.Locked && wasCursorVisible;
        Save();
    }

    private void Save()
    {
        if (!dirty) return;
        PlayerPrefs.SetString(Preference, JsonUtility.ToJson(options));
        PlayerPrefs.Save();
        dirty = false;
    }

    private void OnDisable()
    {
        if (!profile) return;
        if (open) CloseMenu();
        Save();
        if (finalGraphics) finalGraphics.Restore();
        else if (wind) wind.SetTreeDistance(0);
        RestoreWind();
        if (view) view.fieldOfView = originalFov;
        if (cameraData) cameraData.renderPostProcessing = originalPost;
        if (reflection) reflection.enabled = wasReflection;
        if (filter) filter.enabled = wasFilter;
        if (counter) counter.enabled = wasCounter;
        if (brightnessVolume)
        {
            brightnessVolume.profile = null;
            brightnessVolume.weight = originalVolumeWeight;
        }
        if (exposure) Destroy(exposure);
        Destroy(profile);
        profile = null;
    }
}
