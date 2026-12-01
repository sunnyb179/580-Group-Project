using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Scene-scoped presentation and mutually exclusive manual, Lab and scenic camera control.</summary>
[DefaultExecutionOrder(-300)]
public sealed class MoonlitPresentation : MonoBehaviour
{
    public UniversalRenderPipelineAsset scenePipeline;
    public MoonlitValley valley;
    public ForestWalk walker;
    public Camera viewCamera;
    public RelativeDatamosh datamosh;
    public MoonlitAudio ambience;
    public DatamoshTestBench lab;
    public DatamoshTestMotion labMotion;
    public MoonlitAirDetails airDetails;
    public MoonlitAtmosphere atmosphere;
    public MoonlitPetals petals;
    public Vector3 startPosition = new Vector3(115, 5, 33);
    public Vector3 startEuler = new Vector3(-4, 9, 0);
    public bool showHelp = true;
    public bool touring;
    public float tourDuration = 95;

    public string ActiveRoute => touring ? (outerTour ? "Outer" : "Core") : "Manual";
    public string CameraOwner => touring ? ActiveRoute : IsLabMotionActive ? "Lab" : "Manual";
    public float RouteProgress { get; private set; }
    public float OuterTravelled { get; private set; }
    public float OuterTotalDistance => MoonlitLayout.RiverRunLegLength * 2f;
    public string TourCompletionReason { get; private set; } = "Manual";
    public bool IsWaitingForGround { get; private set; }
    public bool LabOwnsKeyboard => lab && lab.BlocksSceneShortcuts;
    public bool IsLabMotionActive => labMotion && labMotion.CurrentDemo != DatamoshDemo.Manual;
    public bool PointerOverControls => PointerOverHud();
    public Rect HudRect => new Rect(14, 14, Mathf.Min(550, Screen.width - 28),
        touring || IsLabMotionActive ? 152 : 112);
    public float HudBottom => showHelp && Cursor.lockState != CursorLockMode.Locked ? HudRect.yMax : 0;

    public enum EnvironmentEffect { NearMist, WindStrokes, Fireflies, Petals, Moonshafts, Audio }
    public bool InitialEnvironmentCaptured { get; private set; }
    public bool EnvironmentPanelVisible => environmentPanelOpen && showHelp &&
        Cursor.lockState != CursorLockMode.Locked && !(lab && lab.IsPanelVisible);
    public Rect EnvironmentPanelRect
    {
        get
        {
            Rect hud = HudRect;
            float top = hud.yMax + 10;
            float desiredHeight = hud.width >= 400 ? 246 : 378;
            return new Rect(hud.x, top, hud.width, Mathf.Min(desiredHeight, Mathf.Max(0, Screen.height - top - 14)));
        }
    }

    RenderPipelineAsset previousPipeline;
    int previousVsync, previousTarget;
    CharacterController collision;
    MoonlitWorldStreamer streamer;
    float tourTime, tourStartHeightOffset, outerStartZ;
    Vector3 tourStartPosition;
    Quaternion tourStartViewRotation;
    bool captured, outerTour;
    bool environmentPanelOpen;
    Vector2 environmentScroll;
    readonly bool[] initialEnvironment = new bool[6];
    static readonly string[] EnvironmentLabels = {
        "Near mist", "Wind strokes", "Fireflies", "Falling petals", "Moonlight beams", "Environment audio"
    };
    static readonly GUIContent[] EnvironmentHelp = {
        new GUIContent("", "Nearby mist only; distant scenery and other effects keep their settings."),
        new GUIContent("", "Show or hide the painted wind strokes. Trees and plants continue to sway."),
        new GUIContent("", "Show or hide the fireflies."),
        new GUIContent("", "Show or hide the floating flower petals."),
        new GUIContent("", "Show or hide the local shafts of moonlight; moon and scene lighting stay unchanged."),
        new GUIContent("", "Environment sound. Uses the same mute state as M, with the existing gentle audio fade.")
    };
    Action pendingUiAction;
    GUIStyle titleStyle, bodyStyle, smallStyle, buttonStyle, environmentOnStyle, stateStyle;
    Texture2D buttonNormal, buttonHover, buttonActive;

    void BindControls()
    {
        if (!valley) valley = GetComponent<MoonlitValley>();
        if (walker) collision = walker.GetComponent<CharacterController>();
        if (viewCamera) {
            if (!lab) lab = viewCamera.GetComponent<DatamoshTestBench>();
            if (!labMotion) labMotion = viewCamera.GetComponent<DatamoshTestMotion>();
        }
        if (lab) { lab.presentation = this; if (!labMotion) labMotion = lab.motion; }
        if (labMotion) labMotion.presentation = this;
        if (valley) streamer = valley.GetComponent<MoonlitWorldStreamer>();
        BindEnvironment();
    }

    void BindEnvironment()
    {
        GameObject host = valley ? valley.gameObject : gameObject;
        if (!airDetails) airDetails = host.GetComponent<MoonlitAirDetails>();
        if (!atmosphere) atmosphere = host.GetComponent<MoonlitAtmosphere>();
        if (!petals) petals = host.GetComponent<MoonlitPetals>();
        if (!ambience) ambience = host.GetComponent<MoonlitAudio>();
    }

    void CaptureInitialEnvironment()
    {
        if (InitialEnvironmentCaptured) return;
        BindEnvironment();
        for (int i = 0; i < initialEnvironment.Length; i++) initialEnvironment[i] = GetEnvironmentEffect((EnvironmentEffect)i);
        InitialEnvironmentCaptured = true;
    }

    public bool IsEnvironmentEffectAvailable(EnvironmentEffect effect)
    {
        switch (effect) {
            case EnvironmentEffect.NearMist:
            case EnvironmentEffect.WindStrokes:
            case EnvironmentEffect.Moonshafts: return airDetails;
            case EnvironmentEffect.Fireflies: return atmosphere;
            case EnvironmentEffect.Petals: return petals;
            case EnvironmentEffect.Audio: return ambience;
            default: return false;
        }
    }

    public bool GetEnvironmentEffect(EnvironmentEffect effect)
    {
        switch (effect) {
            case EnvironmentEffect.NearMist: return airDetails && airDetails.NearMistVisible;
            case EnvironmentEffect.WindStrokes: return airDetails && airDetails.WindStrokesVisible;
            case EnvironmentEffect.Fireflies: return atmosphere && atmosphere.FirefliesVisible;
            case EnvironmentEffect.Petals: return petals && petals.PetalsVisible;
            case EnvironmentEffect.Moonshafts: return airDetails && airDetails.MoonshaftsVisible;
            case EnvironmentEffect.Audio: return ambience && !ambience.muted;
            default: return false;
        }
    }

    public bool GetInitialEnvironmentEffect(EnvironmentEffect effect)
    {
        CaptureInitialEnvironment();
        int index = (int)effect;
        return index >= 0 && index < initialEnvironment.Length && initialEnvironment[index];
    }

    public void SetEnvironmentEffect(EnvironmentEffect effect, bool visible)
    {
        CaptureInitialEnvironment();
        switch (effect) {
            case EnvironmentEffect.NearMist: if (airDetails) airDetails.NearMistVisible = visible; break;
            case EnvironmentEffect.WindStrokes: if (airDetails) airDetails.WindStrokesVisible = visible; break;
            case EnvironmentEffect.Fireflies: if (atmosphere) atmosphere.FirefliesVisible = visible; break;
            case EnvironmentEffect.Petals: if (petals) petals.PetalsVisible = visible; break;
            case EnvironmentEffect.Moonshafts: if (airDetails) airDetails.MoonshaftsVisible = visible; break;
            case EnvironmentEffect.Audio: if (ambience) ambience.muted = !visible; break;
        }
    }

    public void ToggleEnvironmentAudio() => SetEnvironmentEffect(EnvironmentEffect.Audio, !GetEnvironmentEffect(EnvironmentEffect.Audio));

    public void RestoreInitialEnvironment()
    {
        CaptureInitialEnvironment();
        for (int i = 0; i < initialEnvironment.Length; i++) SetEnvironmentEffect((EnvironmentEffect)i, initialEnvironment[i]);
    }

    public void SetEnvironmentPanelVisible(bool visible)
    {
        environmentPanelOpen = visible;
        if (!visible) return;
        showHelp = true;
        if (lab) lab.SetPanelVisible(false);
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    void OnEnable()
    {
        previousPipeline = QualitySettings.renderPipeline;
        previousVsync = QualitySettings.vSyncCount;
        previousTarget = Application.targetFrameRate;
        captured = true;
        if (scenePipeline) QualitySettings.renderPipeline = scenePipeline;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 120;
        BindControls();
    }

    void Start() { BindControls(); CaptureInitialEnvironment(); ReturnToStart(); }

    void Update()
    {
        if (ForestGraphicsSettings.InputCaptured) { pendingUiAction = null; return; }
        Action action = pendingUiAction; pendingUiAction = null; action?.Invoke();
        if (environmentPanelOpen && lab && lab.IsPanelVisible) environmentPanelOpen = false;
        var k = Keyboard.current;
        bool inputBlocked = LabOwnsKeyboard;
        if (k != null && !inputBlocked) {
            if (k.hKey.wasPressedThisFrame) showHelp = !showHelp;
            if (k.rKey.wasPressedThisFrame && !(lab && lab.ConsumesReturnShortcut)) ReturnToStart();
            if (k.tKey.wasPressedThisFrame) { if (touring) ResumeManual(); else BeginTour(); }
            if (k.mKey.wasPressedThisFrame) ToggleEnvironmentAudio();
            if (k.fKey.wasPressedThisFrame && datamosh)
                datamosh.SetMode(datamosh.mode == DatamoshMode.Off ? DatamoshMode.RelativeMotion : DatamoshMode.Off);
            if (k.escapeKey.wasPressedThisFrame) {
                if (touring || IsLabMotionActive) ResumeManual();
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
        }
        var mouse = Mouse.current;
        if (!inputBlocked && mouse != null && mouse.rightButton.wasPressedThisFrame &&
            !(lab && lab.PointerOverPanel) && !PointerOverHud()) {
            if (touring || IsLabMotionActive) ResumeManual();
            // ForestWalk receives this same input later in the frame and locks the cursor.
        }
        if (walker) {
            Vector3 local = valley ? valley.transform.InverseTransformPoint(walker.transform.position) : walker.transform.position;
            float ground = valley ? valley.Height(local.x, local.z) : 0;
            if (local.y < ground - 20 || Mathf.Abs(local.x) > 7900 || Mathf.Abs(local.z) > 7900) ReturnToStart();
        }
        if (!touring || !walker || !valley) return;
        if (outerTour) AdvanceOuterTour(); else AdvanceCoreTour();
    }

    void AdvanceCoreTour()
    {
        tourTime += Time.deltaTime;
        float t = Mathf.Clamp01(tourTime / Mathf.Max(.1f, tourDuration));
        RouteProgress = t;
        float travel = Mathf.SmoothStep(0, 1, t);
        float entry = Mathf.SmoothStep(0, 1, Mathf.Clamp01(tourTime / 3f));
        Vector2 route = MoonlitLayout.TourPoint(valley, travel);
        float z = Mathf.Lerp(tourStartPosition.z, route.y, entry);
        float x = Mathf.Lerp(tourStartPosition.x, route.x, entry);
        float ground = SampleGround(x, z, out _);
        float y = ground + Mathf.Lerp(tourStartHeightOffset, 1.04f, entry);
        walker.transform.position = valley.transform.TransformPoint(new Vector3(x, y, z));
        Vector2 ahead = MoonlitLayout.TourPoint(valley, Mathf.Min(1, travel + .035f));
        if (travel > .90f) ahead = Vector2.Lerp(ahead, MoonlitLayout.StumpCenter, Mathf.InverseLerp(.90f, 1, travel));
        Vector3 look = valley.transform.TransformPoint(new Vector3(ahead.x, valley.Height(ahead.x, ahead.y) + 1.9f, ahead.y));
        ApplyView(look, entry, true);
        if (t >= 1) FinishTour();
    }

    void AdvanceOuterTour()
    {
        float nextDistance = Mathf.Min(OuterTotalDistance, OuterTravelled + MoonlitLayout.RiverRunSpeed * Time.deltaTime);
        Vector3 route = MoonlitLayout.RiverRunLocalPoint(valley, outerStartZ, nextDistance,
            MoonlitLayout.RiverRunLegLength, out float heading);
        float ground = SampleGround(route.x, route.z, out bool available);
        IsWaitingForGround = !available;
        if (!available) return; // Keep the current safe pose until streamed collision is ready.
        OuterTravelled = nextDistance;
        RouteProgress = OuterTravelled / Mathf.Max(1, OuterTotalDistance);
        route.y = ground + 1.04f;
        walker.transform.position = valley.transform.TransformPoint(route);
        float aheadZ = route.z + heading * 22f;
        Vector3 look = valley.transform.TransformPoint(new Vector3(valley.PathX(aheadZ),
            valley.Height(valley.PathX(aheadZ), aheadZ) + 2.4f, aheadZ));
        ApplyView(look, 1 - Mathf.Exp(-3.8f * Time.deltaTime), false);
        if (OuterTravelled >= OuterTotalDistance) FinishTour();
    }

    float SampleGround(float x, float z, out bool available)
    {
        float ground = valley.Height(x, z);
        Vector3 origin = valley.transform.TransformPoint(new Vector3(x, ground + 8, z));
        available = Physics.Raycast(origin, Vector3.down, out RaycastHit floor, 12, ~(1 << 4), QueryTriggerInteraction.Ignore);
        return available ? valley.transform.InverseTransformPoint(floor.point).y : ground;
    }

    void ApplyView(Vector3 look, float blend, bool fromStart)
    {
        Vector3 eye = viewCamera ? viewCamera.transform.position : walker.transform.position + Vector3.up * .65f;
        Vector3 direction = look - eye;
        if (direction.sqrMagnitude < .0001f) return;
        Quaternion current = fromStart ? tourStartViewRotation : viewCamera ? viewCamera.transform.rotation : walker.transform.rotation;
        Quaternion rotation = Quaternion.Slerp(current, Quaternion.LookRotation(direction), blend);
        walker.transform.rotation = Quaternion.Euler(0, rotation.eulerAngles.y, 0);
        if (viewCamera) viewCamera.transform.localRotation = Quaternion.Euler(rotation.eulerAngles.x, 0, 0);
    }

    void StopLabMotion() { if (labMotion) labMotion.StopForExternalControl(); }

    public void ReturnToStart()
    {
        StopLabMotion(); EndTour();
        TourCompletionReason = "Home";
        if (!walker) return;
        if (collision) collision.enabled = false;
        walker.transform.SetPositionAndRotation(startPosition, Quaternion.Euler(0, startEuler.y, 0));
        walker.ResetMotion(startEuler.x);
        walker.enabled = true;
        if (collision) collision.enabled = true;
        if (datamosh) datamosh.RequestReset();
    }

    public void BeginTour()
    {
        ReturnToStart();
        if (!walker || !valley) return;
        CaptureTourStart();
        outerTour = false;
        touring = true; tourTime = 0; RouteProgress = 0;
        TourCompletionReason = "Running";
        AcquireTourControls();
    }

    public void BeginOuterTour()
    {
        ReturnToStart();
        if (!walker || !valley || !streamer || !streamer.streamingEnabled) {
            TourCompletionReason = "Outer route unavailable"; return;
        }
        CaptureTourStart();
        outerStartZ = tourStartPosition.z;
        outerTour = true; touring = true; OuterTravelled = 0; RouteProgress = 0;
        TourCompletionReason = "Running";
        AcquireTourControls();
    }

    void CaptureTourStart()
    {
        tourStartPosition = valley.transform.InverseTransformPoint(walker.transform.position);
        tourStartHeightOffset = tourStartPosition.y - valley.Height(tourStartPosition.x, tourStartPosition.z);
        tourStartViewRotation = viewCamera ? viewCamera.transform.rotation : walker.transform.rotation * Quaternion.Euler(startEuler.x, 0, 0);
    }

    void AcquireTourControls()
    {
        walker.enabled = false;
        if (collision) collision.enabled = false;
        IsWaitingForGround = false;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    public void EndTour()
    {
        bool wasTouring = touring;
        touring = false; IsWaitingForGround = false;
        if (!wasTouring) return; // Another camera owner may currently hold the controllers.
        TourCompletionReason = "Manual";
        if (walker) {
            float pitch = viewCamera ? Mathf.DeltaAngle(0, viewCamera.transform.localEulerAngles.x) : startEuler.x;
            walker.ResetMotion(pitch); walker.enabled = true;
        }
        if (collision) collision.enabled = true;
    }

    void FinishTour() { EndTour(); RouteProgress = 1; TourCompletionReason = "Finished"; }

    public void PrepareForLabMotion()
    {
        bool wasTouring = touring;
        EndTour();
        if (wasTouring) TourCompletionReason = "Switched";
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    public void ResumeManual()
    {
        StopLabMotion(); EndTour();
        TourCompletionReason = "Manual";
        if (walker) {
            walker.ResetMotion(viewCamera ? Mathf.DeltaAngle(0, viewCamera.transform.localEulerAngles.x) : 0);
            walker.enabled = true;
        }
        if (collision) collision.enabled = true;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }

    bool PointerOverHud()
    {
        if (ForestGraphicsSettings.InputCaptured || !showHelp || Cursor.lockState == CursorLockMode.Locked || Mouse.current == null) return false;
        Vector2 pointer = Mouse.current.position.ReadValue(); pointer.y = Screen.height - pointer.y;
        return HudRect.Contains(pointer) || (EnvironmentPanelVisible && EnvironmentPanelRect.Contains(pointer));
    }

    public void ToggleLab()
    {
        if (lab) {
            bool visible = !lab.IsPanelVisible;
            if (visible) environmentPanelOpen = false;
            lab.SetPanelVisible(visible);
        }
    }

    void OnGUI()
    {
        if (ForestGraphicsSettings.InputCaptured || !showHelp || Cursor.lockState == CursorLockMode.Locked || Screen.width < 260 || Screen.height < 220) return;
        EnsureStyles();
        Rect panel = HudRect;
        Color color = GUI.color;
        GUI.color = new Color(.035f, .044f, .080f, .94f); GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = new Color(.62f, .57f, .85f); GUI.DrawTexture(new Rect(panel.x, panel.y, 3, panel.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float x = panel.x + 14, width = panel.width - 28;
        GUI.Label(new Rect(x, panel.y + 8, width - 170, 25), "ForestFinal", titleStyle);
        if (GUI.Button(new Rect(panel.xMax - 173, panel.y + 8, 117, 24),
            EnvironmentPanelVisible ? "Environment −" : "Environment +", buttonStyle))
            pendingUiAction = () => SetEnvironmentPanelVisible(!EnvironmentPanelVisible);
        if (GUI.Button(new Rect(panel.xMax - 49, panel.y + 8, 35, 24), "H", buttonStyle)) pendingUiAction = () => showHelp = false;
        float gap = 7, buttonWidth = (width - gap * 2) / 3;
        if (GUI.Button(new Rect(x, panel.y + 39, buttonWidth, 39), $"Valley tour\n{tourDuration:0} seconds", buttonStyle)) pendingUiAction = BeginTour;
        bool enabled = GUI.enabled; GUI.enabled = enabled && streamer && streamer.streamingEnabled;
        if (GUI.Button(new Rect(x + buttonWidth + gap, panel.y + 39, buttonWidth, 39), "River run\n1.28 km", buttonStyle)) pendingUiAction = BeginOuterTour;
        GUI.enabled = enabled && lab;
        if (GUI.Button(new Rect(x + (buttonWidth + gap) * 2, panel.y + 39, buttonWidth, 39), lab && lab.IsPanelVisible ? "Close Lab\nF1" : "Datamosh Lab\nF1", buttonStyle)) pendingUiAction = ToggleLab;
        GUI.enabled = enabled;
        bool automatic = touring || IsLabMotionActive;
        if (automatic) {
            string label = IsLabMotionActive ? "Lab demo" : outerTour ? "River run" : "Valley tour";
            string progress = touring ? $"  {RouteProgress * 100:0}%" : "";
            GUI.Label(new Rect(x, panel.y + 82, width - 145, 24), IsWaitingForGround ? "Preparing the next river bank…" : label + progress, bodyStyle);
            if (GUI.Button(new Rect(panel.xMax - 151, panel.y + 83, 137, 26), "Stop · explore here", buttonStyle)) pendingUiAction = ResumeManual;
            GUI.color = new Color(.21f, .24f, .34f); GUI.DrawTexture(new Rect(x, panel.y + 115, width, 2), Texture2D.whiteTexture);
            GUI.color = new Color(.72f, .65f, .96f); GUI.DrawTexture(new Rect(x, panel.y + 115, width * (touring ? RouteProgress : 1), 2), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        string returnHint = lab && lab.ConsumesReturnShortcut ? "R: replay" : "R: home";
        GUI.Label(new Rect(x, panel.y + (automatic ? 123 : 84), width, 23),
            panel.width >= 480 ? $"Right-click: explore   ·   T: tour   {returnHint}   F: trails   M: sound" : $"Right-click: explore  ·  T tour  ·  {returnHint}", smallStyle);
        GUI.color = color;
        if (EnvironmentPanelVisible) DrawEnvironmentPanel();
    }

    void DrawEnvironmentPanel()
    {
        Rect panel = EnvironmentPanelRect;
        if (panel.height < 112) return;
        Color previousColor = GUI.color;
        bool previousEnabled = GUI.enabled;
        GUI.color = new Color(.035f, .044f, .080f, .96f); GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = new Color(.62f, .57f, .85f); GUI.DrawTexture(new Rect(panel.x, panel.y, 3, panel.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 14, panel.y + 10, panel.width - 28, 25), "Environment", titleStyle);
        int columns = panel.width >= 400 ? 2 : 1;
        int rows = 6 / columns;
        Rect viewport = new Rect(panel.x + 12, panel.y + 44, panel.width - 24, panel.height - 101);
        float contentHeight = rows * 44 - 6;
        bool scrolls = contentHeight > viewport.height;
        float contentWidth = viewport.width - (scrolls ? 19 : 0);
        environmentScroll = GUI.BeginScrollView(viewport, environmentScroll, new Rect(0, 0, contentWidth, contentHeight), false, scrolls);
        float cellWidth = (contentWidth - (columns - 1) * 8) / columns;
        for (int i = 0; i < 6; i++) {
            var effect = (EnvironmentEffect)i;
            bool available = IsEnvironmentEffectAvailable(effect);
            bool visible = GetEnvironmentEffect(effect);
            Rect cell = new Rect((i % columns) * (cellWidth + 8), (i / columns) * 44, cellWidth, 38);
            GUI.enabled = previousEnabled && available;
            if (GUI.Button(cell, EnvironmentHelp[i], visible ? environmentOnStyle : buttonStyle)) {
                EnvironmentEffect selected = effect;
                bool value = !visible;
                pendingUiAction = () => SetEnvironmentEffect(selected, value);
            }
            GUI.Label(new Rect(cell.x + 10, cell.y + 8, cell.width - 68, 24), EnvironmentLabels[i], bodyStyle);
            GUI.Label(new Rect(cell.xMax - 56, cell.y + 8, 46, 24), !available ? "N/A" : visible ? "ON" : "OFF", stateStyle);
        }
        GUI.EndScrollView();
        GUI.enabled = previousEnabled;
        if (GUI.Button(new Rect(panel.x + 14, panel.yMax - 48, panel.width - 28, 30), "Restore initial environment", buttonStyle))
            pendingUiAction = RestoreInitialEnvironment;
        GUI.color = previousColor;
    }

    void EnsureStyles()
    {
        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = new Color(.90f, .87f, 1);
        bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, clipping = TextClipping.Clip };
        bodyStyle.normal.textColor = new Color(.84f, .85f, .94f);
        smallStyle = new GUIStyle(bodyStyle) { fontSize = 11 };
        smallStyle.normal.textColor = new Color(.66f, .72f, .84f);
        buttonNormal = MakeTexture(new Color(.12f, .14f, .23f));
        buttonHover = MakeTexture(new Color(.24f, .24f, .38f));
        buttonActive = MakeTexture(new Color(.34f, .28f, .46f));
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, alignment = TextAnchor.MiddleCenter,
            wordWrap = true, padding = new RectOffset(5, 5, 3, 3) };
        buttonStyle.normal.background = buttonNormal; buttonStyle.hover.background = buttonHover;
        buttonStyle.active.background = buttonActive; buttonStyle.focused.background = buttonHover;
        buttonStyle.normal.textColor = buttonStyle.hover.textColor = buttonStyle.active.textColor = buttonStyle.focused.textColor = new Color(.92f, .91f, 1);
        environmentOnStyle = new GUIStyle(buttonStyle);
        environmentOnStyle.normal.background = buttonHover;
        stateStyle = new GUIStyle(bodyStyle) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
    }

    static Texture2D MakeTexture(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave, name = "Forest Final interface" };
        texture.SetPixel(0, 0, color); texture.Apply(); return texture;
    }

    void OnDisable()
    {
        pendingUiAction = null; EndTour();
        if (captured) {
            QualitySettings.renderPipeline = previousPipeline; QualitySettings.vSyncCount = previousVsync;
            Application.targetFrameRate = previousTarget; captured = false;
        }
    }

    void OnDestroy()
    {
        foreach (var texture in new[] { buttonNormal, buttonHover, buttonActive })
            if (texture) { if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture); }
    }
}
