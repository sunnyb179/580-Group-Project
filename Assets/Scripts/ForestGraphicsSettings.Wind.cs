using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class ForestGraphicsSettings
{
    [SerializeField] private WindVisualization windVisualization;
    private struct WindOptions
    {
        public float speed, direction, width, force, duration, height, lines, density;
        public ForestWindField.WindPattern pattern;
        public WindVisualization.View views;
    }
    private WindOptions windOptions, initialWind;
    private bool initialVisualizationActive;
    private bool windPreview;
    private VisualElement graphicsPage, windPage;
    private Button graphicsTab, windTab;
    private Slider speedSlider, directionSlider, widthSlider, forceSlider, durationSlider, heightSlider, linesSlider, densitySlider;
    private DropdownField shape;
    private Toggle preview;
    private Toggle[] viewSwitches;
    private Label windValue, actualWindValue;
    private float nextWindReadout, displayedWindSpeed=-1, displayedWindDirection=-1;

    private void CaptureWind()
    {
        windOptions = new WindOptions { speed = wind.Speed, direction = wind.Direction, width = wind.GustWidth,
            force = wind.GustAcceleration, duration = wind.GustDuration, pattern = wind.Pattern,
            height = windVisualization ? windVisualization.DisplayHeight : 2.5f,
            lines = windVisualization ? windVisualization.LineScale : 1f,
            density = windVisualization ? windVisualization.Density : 1f };
        if (windVisualization)
        {
            initialVisualizationActive = windVisualization.gameObject.activeSelf;
            if (initialVisualizationActive)
                foreach (var view in WindVisualization.Views)
                    if (windVisualization.IsVisible(view)) windOptions.views |= view;
        }
        initialWind = windOptions;
    }
    private void BindWindPanel(VisualElement root)
    {
        graphicsPage = root.Q("graphics-page"); windPage = root.Q("wind-page");
        graphicsTab = root.Q<Button>("graphics-tab");
        graphicsTab.clicked += () => SetPage(false);
        windTab = root.Q<Button>("wind-tab");
        windTab.SetEnabled(windVisualization);
        windTab.clicked += () => SetPage(true);
        speedSlider = root.Q<Slider>("wind-speed"); directionSlider = root.Q<Slider>("wind-direction");
        widthSlider = root.Q<Slider>("gust-width"); forceSlider = root.Q<Slider>("gust-force");
        durationSlider = root.Q<Slider>("gust-duration"); heightSlider = root.Q<Slider>("wind-height");
        linesSlider = root.Q<Slider>("wind-lines"); densitySlider = root.Q<Slider>("wind-density");
        shape = root.Q<DropdownField>("wind-shape");
        shape.choices = new() { "Gust field", "Steady wind", "Perlin noise" };
        shape.SetValueWithoutNotify(shape.choices[(int)windOptions.pattern]);
        shape.RegisterValueChangedCallback(e => { windOptions.pattern = (ForestWindField.WindPattern)shape.choices.IndexOf(e.newValue); ApplyWind(); });
        Bind(speedSlider, windOptions.speed, v => windOptions.speed = v);
        Bind(directionSlider, windOptions.direction, v => windOptions.direction = v);
        Bind(widthSlider, windOptions.width, v => windOptions.width = v);
        Bind(forceSlider, windOptions.force, v => windOptions.force = v);
        Bind(durationSlider, windOptions.duration, v => windOptions.duration = v);
        Bind(heightSlider, windOptions.height, v => windOptions.height = v);
        Bind(linesSlider, windOptions.lines, v => windOptions.lines = v, 2);
        Bind(densitySlider, windOptions.density, v => windOptions.density = v, 2);
        windValue = root.Q<Label>("wind-value");
        actualWindValue = root.Q<Label>("wind-current");
        nextWindReadout=0;displayedWindSpeed=displayedWindDirection=-1;
        viewSwitches = new Toggle[WindVisualization.Views.Length];
        for (int i = 0; i < viewSwitches.Length; i++)
        {
            var flag = WindVisualization.Views[i];
            var toggle = viewSwitches[i] = root.Q<Toggle>("wind-view-" + i);
            toggle.SetValueWithoutNotify((windOptions.views & flag) != 0);
            toggle.RegisterValueChangedCallback(e => { windOptions.views = e.newValue ? windOptions.views | flag : windOptions.views & ~flag; ApplyWind(); });
        }
        preview = root.Q<Toggle>("wind-preview");
        windPreview = false;
        preview.SetValueWithoutNotify(false);
        preview.RegisterValueChangedCallback(e => { windPreview = e.newValue; Time.timeScale = windPreview ? (previousTimeScale > 0 ? previousTimeScale : 1f) : 0f; });
        root.Q<Button>("gust-replay").clicked += () => { wind.ReplayGust(); preview.value = true; };
        root.Q<Button>("wind-reset").clicked += () => { windOptions = initialWind; SyncWind(); ApplyWind(); };
        SetPage(false); UpdateWindLabel();
    }
    private void Bind(Slider slider, float value, System.Action<float> assign, int decimals = 1)
    {
        // A saved Inspector value may be outside the usual UI range; display it truthfully on first open.
        slider.lowValue=Mathf.Min(slider.lowValue,value);slider.highValue=Mathf.Max(slider.highValue,value);
        slider.SetValueWithoutNotify(value);
        var input=slider.Q<TextField>("unity-text-field");
        if(input!=null)input.isDelayed=true;
        FormatWindNumber(slider,decimals);
        float scale=Mathf.Pow(10,decimals);
        slider.RegisterValueChangedCallback(e =>
        {
            if(float.IsNaN(e.newValue)||float.IsInfinity(e.newValue)){SyncWind();return;}
            assign(Mathf.Round(e.newValue*scale)/scale);
            ApplyWind();SyncWind();
        });
    }
    private void SetPage(bool showWind)
    {
        graphicsTab.EnableInClassList("selected-tab", !showWind);
        windTab.EnableInClassList("selected-tab", showWind);
        graphicsPage.style.display = showWind ? DisplayStyle.None : DisplayStyle.Flex;
        windPage.style.display = showWind ? DisplayStyle.Flex : DisplayStyle.None;
    }
    private void SyncWind()
    {
        speedSlider.SetValueWithoutNotify(windOptions.speed); directionSlider.SetValueWithoutNotify(windOptions.direction);
        widthSlider.SetValueWithoutNotify(windOptions.width); forceSlider.SetValueWithoutNotify(windOptions.force);
        durationSlider.SetValueWithoutNotify(windOptions.duration); heightSlider.SetValueWithoutNotify(windOptions.height);
        linesSlider.SetValueWithoutNotify(windOptions.lines); densitySlider.SetValueWithoutNotify(windOptions.density);
        shape.SetValueWithoutNotify(shape.choices[(int)windOptions.pattern]);
        for (int i = 0; i < viewSwitches.Length; i++) viewSwitches[i].SetValueWithoutNotify((windOptions.views & WindVisualization.Views[i]) != 0);
        FormatWindNumber(speedSlider);FormatWindNumber(directionSlider);FormatWindNumber(widthSlider);FormatWindNumber(forceSlider);
        FormatWindNumber(durationSlider);FormatWindNumber(heightSlider);FormatWindNumber(linesSlider,2);FormatWindNumber(densitySlider,2);
    }
    private static void FormatWindNumber(Slider slider,int decimals=1)
    {
        slider.Q<TextField>("unity-text-field")?.SetValueWithoutNotify(slider.value.ToString(decimals==2?"0.00":"0.0",System.Globalization.CultureInfo.CurrentCulture));
    }
    private void ApplyWind()
    {
        wind.SetWind(windOptions.speed, windOptions.direction, windOptions.pattern, windOptions.width, windOptions.force, windOptions.duration);
        windOptions.speed=wind.Speed;windOptions.direction=wind.Direction;
        windOptions.width=wind.GustWidth;windOptions.force=wind.GustAcceleration;windOptions.duration=wind.GustDuration;
        nextWindReadout=0;
        if (windVisualization)
        {
            windVisualization.gameObject.SetActive(windOptions.views != 0);
            windVisualization.ConfigureDisplay(windOptions.height, windOptions.lines, windOptions.density);
            foreach (var flag in WindVisualization.Views) windVisualization.SetVisible(flag, (windOptions.views & flag) != 0);
        }
        UpdateWindLabel();
    }
    private void UpdateWindLabel()
    {
        if (windValue == null) return;
        windValue.text = $"Base: {windOptions.speed:0.0} m/s  ·  {windOptions.direction:0}°\nGust: {windOptions.width:0.0} m / {windOptions.force:0.0} m/s² / {windOptions.duration:0.0} s\nDisplay: {windOptions.height:0.0} m high / {windOptions.lines:0.00}× width / {windOptions.density:0.00}× density";
    }
    private void UpdateWindReadout()
    {
        if(!open||actualWindValue==null||windPage==null||windPage.resolvedStyle.display==DisplayStyle.None||Time.unscaledTime<nextWindReadout)return;
        nextWindReadout=Time.unscaledTime+.1f;
        Vector2 actual=finalGraphics&&finalGraphics.valley?finalGraphics.valley.RenderedWind:
            wind.SampleWind(new Vector2(view.transform.position.x,view.transform.position.z));
        float speed=Mathf.Round(actual.magnitude*100)/100;
        float direction=actual.sqrMagnitude>.000001f?Mathf.Repeat(Mathf.Round(Mathf.Atan2(actual.y,actual.x)*Mathf.Rad2Deg*10)/10,360):0;
        if(speed==displayedWindSpeed&&direction==displayedWindDirection)return;
        displayedWindSpeed=speed;displayedWindDirection=direction;
        actualWindValue.text=$"Actual near camera: {speed:0.00} m/s · {direction:0.0}°";
    }
    private void RestoreWind()
    {
        if (!wind) return;
        windOptions = initialWind; ApplyWind();
        if (windVisualization) windVisualization.gameObject.SetActive(initialVisualizationActive);
    }
}
