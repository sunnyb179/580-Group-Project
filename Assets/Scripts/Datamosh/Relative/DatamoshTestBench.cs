using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-400)]
public sealed class DatamoshTestBench : MonoBehaviour
{
    public RelativeDatamosh effect;
    public DatamoshTestMotion motion;
    public MoonlitPresentation presentation;
    public bool showControls = true;
    public bool IsPanelVisible => isActiveAndEnabled && showControls && Cursor.lockState != CursorLockMode.Locked;
    public bool IsTextInputActive => IsPanelVisible && tab == 3 && searchFocused;
    public bool BlocksSceneShortcuts => IsTextInputActive || keyboardCapturedThisFrame;
    public bool ConsumesReturnShortcut => presentation && IsPanelVisible;
    public Rect PanelRect
    {
        get
        {
            float top = presentation && presentation.isActiveAndEnabled ? Mathf.Max(14, presentation.HudBottom + 12) : 14;
            return new Rect(14, top, Mathf.Min(420, Screen.width - 28), Mathf.Min(860, Screen.height - top - 14));
        }
    }
    public bool PointerOverPanel
    {
        get
        {
            if (!IsPanelVisible || Mouse.current == null) return false;
            Vector2 point = Mouse.current.position.ReadValue(); point.y = Screen.height - point.y;
            return PanelRect.Contains(point);
        }
    }

    private static GUIContent[] Contents(params string[] ids) => Array.ConvertAll(ids, DatamoshLabHelp.For);
    private static readonly GUIContent[] Tabs = Contents("tabEffect", "tabDemos", "tabInspect", "tabHelp");
    private static readonly GUIContent[] Modes = Contents("modeOff", "modeClassic", "modeRelative");
    private static readonly GUIContent[] Controls = Contents("controlSpeed", "controlSlider");
    private static readonly GUIContent[] Cadences = Contents("cadenceEvery", "cadenceRate", "cadenceInterval");
    private static readonly GUIContent[] Demos = Contents("demoManual", "demoStrafe", "demoRotate", "demoMoveTurn", "demoObject", "demoFov", "demoTrack");
    private static readonly GUIContent[] Views = Contents("viewComposite", "viewTotal", "viewRelative", "viewActivation", "viewHistory", "viewValidity", "viewDepth", "viewMask");
    private static readonly int[] Rates = { 12, 24, 30, 60 };
    private static readonly GUIContent[] RateLabels = Contents("rate12", "rate24", "rate30", "rate60");
    private readonly GUIContent valueLabel = new GUIContent();
    private readonly GUIContent sliderTooltip = new GUIContent();
    private readonly List<DatamoshLabHelp.Entry> filteredHelp = new List<DatamoshLabHelp.Entry>();
    private readonly Vector2[] scrollPositions = new Vector2[4];
    private DatamoshLabActions actions;
    private RelativeDatamosh boundEffect;
    private DatamoshTestMotion boundMotion;
    private ForestWalk blockedController;
    private Action pendingAction;
    private int tab;
    private string search = "";
    private string appliedSearch;
    private bool searchFocused;
    private bool clearFocus;
    private bool keyboardCapturedThisFrame;
    private GUIStyle panelStyle;
    private GUIStyle titleStyle;
    private GUIStyle headingStyle;
    private GUIStyle labelStyle;
    private GUIStyle buttonStyle;
    private GUIStyle toggleStyle;
    private GUIStyle fieldStyle;
    private Texture2D panelBackground;

    public DatamoshLabActions Actions
    {
        get
        {
            if (effect == null || motion == null) return null;
            if (actions == null || boundEffect != effect || boundMotion != motion)
            {
                actions = new DatamoshLabActions(effect, motion);
                boundEffect = effect;
                boundMotion = motion;
            }
            return actions;
        }
    }

    private void Update()
    {
        if (ForestGraphicsSettings.InputCaptured) { SetInputBlocked(true); return; }
        keyboardCapturedThisFrame = IsTextInputActive;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.f1Key.wasPressedThisFrame)
                SetPanelVisible(presentation ? !IsPanelVisible : !showControls);
            if (IsTextInputActive && keyboard.escapeKey.wasPressedThisFrame)
            {
                searchFocused = false;
                clearFocus = true;
            }
            if (!BlocksSceneShortcuts && effect != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) effect.SetMode(DatamoshMode.Off);
                if (keyboard.digit2Key.wasPressedThisFrame) effect.SetMode(DatamoshMode.ClassicFeedback);
                if (keyboard.digit3Key.wasPressedThisFrame) effect.SetMode(DatamoshMode.RelativeMotion);
                if (ConsumesReturnShortcut && keyboard.rKey.wasPressedThisFrame) Actions?.Replay();
            }
        }
        SetInputBlocked(IsTextInputActive || (presentation && (PointerOverPanel || presentation.PointerOverControls)));
    }

    public void SetPanelVisible(bool visible)
    {
        showControls = visible;
        searchFocused = false;
        clearFocus = true;
        if (!visible) pendingAction = null;
        if (visible && presentation)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (presentation) presentation.showHelp = true;
        }
        SetInputBlocked(false);
    }

    public void ResetLab()
    {
        Actions?.ResetLab();
        SetPanelVisible(true);
        tab = 0;
        Array.Clear(scrollPositions, 0, scrollPositions.Length);
        search = "";
        searchFocused = false;
        clearFocus = true;
        SetInputBlocked(false);
    }

    private void SetInputBlocked(bool blocked)
    {
        ForestWalk controller = blocked && motion != null ? motion.manualController : null;
        if (blockedController != null && blockedController != controller) blockedController.UiInputBlocked = false;
        blockedController = controller;
        if (blockedController != null) blockedController.UiInputBlocked = true;
    }

    private void OnDisable()
    {
        SetInputBlocked(false);
        searchFocused = false;
        clearFocus = true;
        pendingAction = null;
    }

    private void OnDestroy()
    {
        if (panelBackground != null) Destroy(panelBackground);
    }

    private void OnGUI()
    {
        if (ForestGraphicsSettings.InputCaptured || !IsPanelVisible || Screen.height < 360 || Screen.width < 260) return;
        if (Event.current.type == EventType.Layout)
        {
            Action next = pendingAction;
            pendingAction = null;
            next?.Invoke();
            if (!IsPanelVisible) return;
            if (clearFocus || next != null)
            {
                GUI.FocusControl(null);
                searchFocused = false;
                SetInputBlocked(false);
                clearFocus = false;
            }
            RefreshHelp();
        }
        EnsureStyles();
        Rect area = PanelRect;
        float width = area.width, height = area.height;
        GUILayout.BeginArea(area, panelStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label("DATAMOSH LAB", titleStyle);
        if (GUILayout.Button(new GUIContent("×", "Close Lab (F1)"), buttonStyle, GUILayout.Width(30), GUILayout.Height(27)))
            pendingAction = () => SetPanelVisible(false);
        GUILayout.EndHorizontal();
        if (Actions == null)
        {
            Note("Assign the camera effect and test motion references.");
            GUILayout.EndArea();
            return;
        }
        GUILayout.BeginHorizontal();
        if (Button("resetLab")) pendingAction = ResetLab;
        if (Button("replay")) pendingAction = Actions.Replay;
        if (Button("clearHistory")) pendingAction = Actions.ClearHistory;
        GUILayout.EndHorizontal();
        GUILayout.Space(6f);
        int nextTab = GUILayout.SelectionGrid(tab, Tabs, 4, buttonStyle, GUILayout.Height(32f));
        if (nextTab != tab)
            pendingAction = () => { tab = nextTab; searchFocused = false; GUI.FocusControl(null); SetInputBlocked(false); };
        GUILayout.Space(8f);
        scrollPositions[tab] = GUILayout.BeginScrollView(scrollPositions[tab], false, true,
            GUIStyle.none, GUI.skin.verticalScrollbar);
        GUILayout.BeginVertical(GUILayout.Width(width - 50f));
        switch (tab)
        {
            case 0: DrawEffect(); break;
            case 1: DrawDemos(); break;
            case 2: DrawInspect(); break;
            case 3: DrawHelp(); break;
        }
        GUILayout.EndVertical();
        GUILayout.EndScrollView();
        GUILayout.Space(8f);
        string hint = string.IsNullOrEmpty(GUI.tooltip) ? Actions.Status : GUI.tooltip;
        GUILayout.Label(hint, labelStyle, GUILayout.Height(Mathf.Clamp(height * .16f, 38, 104)));
        if (height > 370) Note(presentation ? "F1: panel  ·  R: replay  ·  1 / 2 / 3: modes" : "F1: panel  |  Right click: look  |  Esc: release");
        GUILayout.EndArea();
    }

    private void DrawEffect()
    {
        Heading("Effect mode");
        int selectedMode = GUILayout.SelectionGrid((int)effect.mode, Modes, 3, buttonStyle, GUILayout.Height(40f));
        if (selectedMode != (int)effect.mode) pendingAction = () => effect.SetMode((DatamoshMode)selectedMode);
        GUILayout.Space(8f);
        int selectedControl = GUILayout.SelectionGrid((int)effect.control, Controls, 2, buttonStyle, GUILayout.Height(32f));
        if (selectedControl != (int)effect.control) pendingAction = () => effect.SetControl((DatamoshControl)selectedControl);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && effect.mode != DatamoshMode.Off && effect.control == DatamoshControl.Slider;
        effect.manualStrength = Slider("strength", effect.manualStrength, 0f, 1f);
        GUI.enabled = enabled && effect.mode != DatamoshMode.Off;
        effect.historyWeight = Slider("historyWeight", effect.historyWeight, 0f, 1f);
        Heading("Radial coverage");
        effect.datamoshFieldOfView = Slider("coverage", effect.datamoshFieldOfView, 0f, 1f);
        effect.fieldOfViewGradient = Slider("gradient", effect.fieldOfViewGradient, 0f, 1f);
        effect.invertFieldOfView = GUILayout.Toggle(effect.invertFieldOfView, DatamoshLabHelp.For("invert"), toggleStyle);
        GUI.enabled = enabled;
        Heading("Feedback timing");
        int selectedCadence = GUILayout.SelectionGrid((int)effect.cadence, Cadences, 3, buttonStyle, GUILayout.Height(40f));
        if (selectedCadence != (int)effect.cadence) pendingAction = () => effect.SetCadence((DatamoshCadence)selectedCadence);
        if (effect.cadence == DatamoshCadence.FixedRate)
        {
            float rate = Mathf.Round(Slider("rate", effect.updatesPerSecond, 1f, 60f, "0"));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Rates.Length; i++)
                if (GUILayout.Button(RateLabels[i], buttonStyle)) rate = Rates[i];
            GUILayout.EndHorizontal();
            if (!Mathf.Approximately(rate, effect.updatesPerSecond))
            {
                effect.updatesPerSecond = rate;
                effect.RequestReset();
            }
        }
        else if (effect.cadence == DatamoshCadence.FrameInterval)
        {
            int interval = Mathf.RoundToInt(Slider("interval", effect.frameInterval, 1f, 12f, "0"));
            if (interval != effect.frameInterval)
            {
                effect.frameInterval = interval;
                effect.RequestReset();
            }
        }
        GUILayout.Space(8f);
        Note("Feedback timing does not limit rendering FPS.");
        Note($"Updates since reset: {effect.MoshUpdateCount}");
    }

    private void DrawDemos()
    {
        Heading("Repeatable movement");
        int selectedDemo = GUILayout.SelectionGrid((int)motion.CurrentDemo, Demos, 3, buttonStyle, GUILayout.Height(108f));
        if (selectedDemo != (int)motion.CurrentDemo) pendingAction = () => motion.SetDemo((DatamoshDemo)selectedDemo);
        Note(motion.Status);
        if (Button("returnStart")) pendingAction = Actions.ReturnToStart;
        Heading("One-click experiments");
        GUILayout.BeginHorizontal();
        PresetButton("presetSpeed", DatamoshLabPreset.SpeedMotion);
        PresetButton("presetVideo", DatamoshLabPreset.VideoTrails);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        PresetButton("presetPeripheral", DatamoshLabPreset.Peripheral);
        PresetButton("presetClassic", DatamoshLabPreset.Classic);
        GUILayout.EndHorizontal();
        Note("Presets replace effect settings and start a matching demo.");
        Heading("Compare settings A / B");
        GUILayout.BeginHorizontal();
        if (Button("storeA")) pendingAction = Actions.StoreA;
        if (Button("storeB")) pendingAction = Actions.StoreB;
        GUILayout.EndHorizontal();
        bool enabled = GUI.enabled;
        GUILayout.BeginHorizontal();
        GUI.enabled = enabled && Actions.HasA;
        if (Button("recallA")) pendingAction = () => Actions.RecallA();
        GUI.enabled = enabled && Actions.HasB;
        if (Button("recallB")) pendingAction = () => Actions.RecallB();
        GUI.enabled = enabled;
        GUILayout.EndHorizontal();
        Note($"A: {(Actions.HasA ? "stored" : "empty")}  |  B: {(Actions.HasB ? "stored" : "empty")}");
        Note("Settings only; kept for this Play session. Recall replays the current demo from its start.");
    }

    private void DrawInspect()
    {
        bool enabled = GUI.enabled;
        bool relative = effect.mode == DatamoshMode.RelativeMotion;
        bool speed = relative && effect.control == DatamoshControl.Speed;
        bool changed = false;
        Heading("Diagnostic view");
        GUI.enabled = enabled && effect.mode != DatamoshMode.Off;
        effect.debugView = (DatamoshDebugView)GUILayout.SelectionGrid((int)effect.debugView, Views, 3, buttonStyle, GUILayout.Height(108f));
        GUI.enabled = enabled;
        Note(DatamoshLabHelp.For(ViewId(effect.debugView)).tooltip);
        Heading("Independent experiments");
        GUI.enabled = enabled && relative;
        effect.compensateRotation = Toggle("compensate", effect.compensateRotation, ref changed);
        effect.applyMotionLag = Toggle("lagToggle", effect.applyMotionLag, ref changed);
        effect.depthRejection = Toggle("depthToggle", effect.depthRejection, ref changed);
        effect.useObjectMotion = Toggle("objectToggle", effect.useObjectMotion, ref changed);
        GUI.enabled = enabled && speed;
        effect.localMotion = Toggle("localToggle", effect.localMotion, ref changed);
        effect.temporalPersistence = Toggle("afterglowToggle", effect.temporalPersistence, ref changed);
        GUI.enabled = enabled;
        Heading("Fine tuning");
        GUI.enabled = enabled && speed && effect.localMotion;
        effect.onsetSpeed = ResetSlider("onset", effect.onsetSpeed, 0f, 0.15f, ref changed);
        effect.fullEffectSpeed = ResetSlider("fullSpeed", effect.fullEffectSpeed, Mathf.Max(0.05f, effect.onsetSpeed + 0.001f), 1f, ref changed);
        GUI.enabled = enabled && speed && effect.temporalPersistence;
        effect.releaseHalfLife = ResetSlider("halfLife", effect.releaseHalfLife, 0.02f, 0.8f, ref changed);
        GUI.enabled = enabled && relative && effect.applyMotionLag;
        effect.lagAmount = ResetSlider("lagAmount", effect.lagAmount, 0f, 0.9f, ref changed);
        GUI.enabled = enabled && relative;
        effect.maxDisplacement = ResetSlider("maxOffset", effect.maxDisplacement, 0.001f, 0.15f, ref changed);
        GUI.enabled = enabled && relative && effect.depthRejection;
        effect.depthTolerance = ResetSlider("depthTolerance", effect.depthTolerance, 0.001f, 0.2f, ref changed);
        GUI.enabled = enabled;
        if (changed) effect.RequestReset();
        Heading("Renderer status");
        Note(effect.RendererStatus);
        Note($"History: {effect.HistoryWidth} x {effect.HistoryHeight} | {(effect.HistoryReady ? "ready" : "seeding")}");
        Note($"Last update frame: {effect.LastMoshFrame}");
        Note($"Last reset: {effect.LastResetReason}");
    }

    private static string ViewId(DatamoshDebugView view) => view switch
    {
        DatamoshDebugView.TotalMotion => "viewTotal",
        DatamoshDebugView.RelativeMotion => "viewRelative",
        DatamoshDebugView.Activation => "viewActivation",
        DatamoshDebugView.History => "viewHistory",
        DatamoshDebugView.Validity => "viewValidity",
        DatamoshDebugView.Depth => "viewDepth",
        DatamoshDebugView.FieldOfViewMask => "viewMask",
        _ => "viewComposite"
    };

    private void DrawHelp()
    {
        Heading("Control manual");
        Note("Search any control, demo or shortcut. Hover controls on other pages for the same explanations.");
        GUILayout.Label(DatamoshLabHelp.For("helpSearch"), labelStyle);
        GUI.SetNextControlName("DatamoshHelpSearch");
        search = GUILayout.TextField(search, fieldStyle);
        searchFocused = GUI.GetNameOfFocusedControl() == "DatamoshHelpSearch";
        SetInputBlocked(searchFocused || (presentation && (PointerOverPanel || presentation.PointerOverControls)));
        Note($"{filteredHelp.Count} controls");
        string group = null;
        foreach (DatamoshLabHelp.Entry entry in filteredHelp)
        {
            if (entry.Group != group)
            {
                Heading(entry.Group);
                group = entry.Group;
            }
            GUILayout.Label(entry.Label, headingStyle);
            Note(entry.Description);
            GUILayout.Space(8f);
        }
    }

    private void RefreshHelp()
    {
        if (appliedSearch == search) return;
        appliedSearch = search;
        filteredHelp.Clear();
        string query = search.Trim();
        foreach (DatamoshLabHelp.Entry entry in DatamoshLabHelp.Entries)
            if (query.Length == 0 || entry.Label.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Description.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Group.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                filteredHelp.Add(entry);
    }

    private void PresetButton(string id, DatamoshLabPreset preset)
    {
        if (Button(id)) pendingAction = () => Actions.ApplyPreset(preset);
    }

    private bool Button(string id) => GUILayout.Button(DatamoshLabHelp.For(id), buttonStyle, GUILayout.MinHeight(30f));
    private void Note(string text) => GUILayout.Label(text, labelStyle);
    private void Heading(string text)
    {
        GUILayout.Space(8f);
        GUILayout.Label(text, headingStyle);
    }

    private bool Toggle(string id, bool current, ref bool changed)
    {
        bool value = GUILayout.Toggle(current, DatamoshLabHelp.For(id), toggleStyle);
        changed |= value != current;
        return value;
    }

    private float ResetSlider(string id, float current, float minimum, float maximum, ref bool changed)
    {
        float value = Slider(id, current, minimum, maximum, "0.000");
        changed |= !Mathf.Approximately(value, current);
        return value;
    }

    private float Slider(string id, float current, float minimum, float maximum, string format = "0.00")
    {
        GUIContent help = DatamoshLabHelp.For(id);
        valueLabel.text = $"{help.text}: {current.ToString(format)}";
        valueLabel.tooltip = help.tooltip;
        GUILayout.Label(valueLabel, labelStyle);
        float value = GUILayout.HorizontalSlider(current, minimum, maximum);
        sliderTooltip.tooltip = help.tooltip;
        GUI.Label(GUILayoutUtility.GetLastRect(), sliderTooltip, GUIStyle.none);
        return value;
    }

    private void EnsureStyles()
    {
        if (panelStyle != null) return;
        panelBackground = new Texture2D(1, 1) { name = "Datamosh lab panel", hideFlags = HideFlags.HideAndDontSave };
        panelBackground.SetPixel(0, 0, new Color(0.055f, 0.065f, 0.08f, 0.98f));
        panelBackground.Apply();
        panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(14, 14, 12, 12) };
        panelStyle.normal.background = panelBackground;
        labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
        labelStyle.normal.textColor = new Color(0.85f, 0.88f, 0.92f);
        headingStyle = new GUIStyle(labelStyle) { fontStyle = FontStyle.Bold };
        titleStyle = new GUIStyle(headingStyle) { fontSize = 20, margin = new RectOffset(0, 0, 0, 8) };
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, wordWrap = true, padding = new RectOffset(6, 6, 6, 6) };
        toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 14, wordWrap = true };
        fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = 14, padding = new RectOffset(6, 6, 6, 6) };
    }
}
