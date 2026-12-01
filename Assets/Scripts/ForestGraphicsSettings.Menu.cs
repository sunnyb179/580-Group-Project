using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class ForestGraphicsSettings
{
    [SerializeField] private UIDocument menuDocument;
    private SliderInt distanceSlider, brightnessSlider, fovSlider;
    private Toggle reflectionSwitch, motionSwitch, fpsSwitch;
    private Label distanceValue, brightnessValue, fovValue;

    private void ShowPanel()
    {
        menuDocument.enabled = true;
        var root = menuDocument.rootVisualElement;
        distanceSlider = root.Q<SliderInt>("distance");
        brightnessSlider = root.Q<SliderInt>("brightness");
        fovSlider = root.Q<SliderInt>("fov");
        reflectionSwitch = root.Q<Toggle>("reflection");
        motionSwitch = root.Q<Toggle>("motion");
        fpsSwitch = root.Q<Toggle>("fps");
        distanceValue = root.Q<Label>("distance-value");
        brightnessValue = root.Q<Label>("brightness-value");
        fovValue = root.Q<Label>("fov-value");
        root.Q<Label>("distance-hint").text = finalGraphics
            ? "Final uses GPU wind. Distance limits trees, flowers and grass."
            : "Trees inside this radius animate every frame.";
        BindWindPanel(root);
        SyncPanel();
        distanceSlider.RegisterValueChangedCallback(e => { options.treeDistance = e.newValue * 16; Changed(); });
        brightnessSlider.RegisterValueChangedCallback(e => { options.brightness = e.newValue * 5; Changed(); });
        fovSlider.RegisterValueChangedCallback(e => { options.fieldOfView = e.newValue; Changed(); });
        reflectionSwitch.RegisterValueChangedCallback(e => { options.reflections = e.newValue; Changed(); });
        motionSwitch.RegisterValueChangedCallback(e => { options.speedFilter = e.newValue; Changed(); });
        fpsSwitch.RegisterValueChangedCallback(e => { options.frameCounter = e.newValue; Changed(); });
        root.Q<Button>("defaults").clicked += () => { options = defaults; Changed(); };
        root.Q<Button>("resume").clicked += CloseMenu;
    }

    private void Changed()
    {
        dirty = true;
        Apply();
        SyncPanel();
    }

    private void SyncPanel()
    {
        distanceSlider.SetValueWithoutNotify(options.treeDistance / 16);
        brightnessSlider.SetValueWithoutNotify(options.brightness / 5);
        fovSlider.SetValueWithoutNotify(options.fieldOfView);
        reflectionSwitch.SetValueWithoutNotify(options.reflections);
        motionSwitch.SetValueWithoutNotify(options.speedFilter);
        fpsSwitch.SetValueWithoutNotify(options.frameCounter);
        distanceValue.text = options.treeDistance + " m";
        brightnessValue.text = options.brightness + "%";
        fovValue.text = options.fieldOfView + "°";
    }

}
