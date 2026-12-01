using System.Collections.Generic;
using UnityEngine;

public static class DatamoshLabHelp
{
    public sealed class Entry
    {
        public readonly string Id;
        public readonly string Group;
        public readonly string Label;
        public readonly string Description;
        public readonly GUIContent Content;

        public Entry(string id, string group, string label, string description)
        {
            Id = id;
            Group = group;
            Label = label;
            Description = description;
            Content = new GUIContent(label, description);
        }
    }

    public static readonly Entry[] Entries =
    {
        new("resetLab", "Lab actions", "Reset Lab",
            "Restore all effect and motion defaults, Relative Motion, Composite, and Manual at the starting viewpoint. Reset the cube, wind, history and counters; unlock the cursor and return the panel to its first tab. Stored A/B settings are preserved."),
        new("replay", "Lab actions", "Replay",
            "Keep the current effect settings and selected demo. Return to its starting viewpoint, restart the camera/object path and wind phase, and clear history and counters. In Manual, this simply returns to the start."),
        new("clearHistory", "Lab actions", "Clear history",
            "Clear accumulated feedback and restart its update counter. Keep effect settings, demo time, camera position and wind unchanged. The next rendered frame seeds fresh history."),
        new("returnStart", "Lab actions", "Return to start",
            "Switch to Manual at the original viewpoint, restore the starting camera FOV and cube state, restart the wind, and clear history. Keep all effect settings."),
        new("storeA", "A/B comparison", "Store A",
            "Replace slot A with the current effect settings. This does not change the image or clear history. It does not save history textures, a demo or a viewpoint. The slot exists only for this Play session."),
        new("recallA", "A/B comparison", "Recall A",
            "Apply the effect settings stored in A, then replay the CURRENT demo from its starting viewpoint and wind phase with fresh history. Disabled until A has been stored. Reset Lab does not erase this slot."),
        new("storeB", "A/B comparison", "Store B",
            "Replace slot B with the current effect settings. This does not change the image or clear history. It does not save history textures, a demo or a viewpoint. The slot exists only for this Play session."),
        new("recallB", "A/B comparison", "Recall B",
            "Apply the effect settings stored in B, then replay the CURRENT demo from its starting viewpoint and wind phase with fresh history. Disabled until B has been stored. Reset Lab does not erase this slot."),
        new("presetSpeed", "Presets", "Speed Motion",
            "Load all effect defaults: Relative Motion, Speed control, history weight 0.9 and Every frame. Select Strafe and replay with fresh wind and history."),
        new("presetVideo", "Presets", "Video Trails",
            "Start from all defaults, then use Relative Motion, Slider strength 0.85, history weight 0.95 and Fixed FPS 24. Select Strafe and replay with fresh wind and history."),
        new("presetPeripheral", "Presets", "Peripheral",
            "Use Video Trails settings with coverage 0.45, gradient 0.3 and outside-in growth. Select Move + turn and replay with fresh wind and history. The center stays clearer than the screen edges."),
        new("presetClassic", "Presets", "Classic",
            "Start from all effect defaults, change the mode to Classic Feedback, select Strafe and replay with fresh wind and history. This preset uses history weight 0.9."),
        new("tabEffect", "Navigation", "Effect",
            "Adjust modes, live strength, history retention, circular coverage and feedback timing. Opening a tab does not reset history or restart a demo."),
        new("tabDemos", "Navigation", "Demos",
            "Choose a repeatable camera/object test or return to Manual. Opening the tab alone does not reset history; selecting a demo does."),
        new("tabInspect", "Navigation", "Inspect",
            "Compare independent features, tune Relative Motion and view diagnostics. Opening the tab does not reset history. Disabled controls do not apply to the current settings."),
        new("tabHelp", "Navigation", "Help",
            "Search this English control reference. Opening Help does not change settings, history or the running demo."),
        new("helpSearch", "Navigation", "Search help",
            "Filter by a control name, keyword or group; empty text shows all entries. While this field has focus, movement, look, mode keys and ForestFinal T/R/F/H/M shortcuts are blocked. Esc clears focus; F1 closes the panel and clears focus. Searching does not reset history."),
        new("modeOff", "Modes", "Off",
            "Bypass datamoshing and show the scene without feedback. Diagnostic controls are unavailable. Switching modes clears history but does not interrupt the current demo. Shortcut: 1."),
        new("modeClassic", "Modes", "Classic Feedback",
            "Compare the earlier feedback style, using total screen motion and either camera translation speed or the strength slider. Relative-only switches are unavailable. Switching modes clears history, not the demo. Shortcut: 2."),
        new("modeRelative", "Modes", "Relative Motion",
            "Default mode. Separate camera rotation/FOV changes from relative screen motion, then apply controlled lag and optional afterglow. Switching modes clears history, not the demo. Shortcut: 3."),
        new("controlSpeed", "Strength", "Control by Speed",
            "Default control. Relative Motion uses local screen speed when Local motion activation is on; otherwise it uses horizontal camera speed. Classic uses horizontal camera speed. Changing control source clears history."),
        new("controlSlider", "Strength", "Control by Slider",
            "Use Mosh strength directly instead of speed, including with a stationary camera. Speed-only local activation and afterglow are ignored. Changing control source clears history."),
        new("strength", "Strength", "Mosh strength",
            "Range 0-1; default 0.75. Available in Slider control. Adjust activation and the visible effect live without clearing history. Zero immediately shows the current image; one gives full configured strength. It is not a direct history-percentage control."),
        new("historyWeight", "Strength", "History weight",
            "Range 0-1; default 0.9. At full activation in valid regions, retain this fraction of history at each feedback update. Zero immediately shows current color; one retains valid history while activation remains nonzero. Adjusts live. Lower update rates make the same weight persist longer in seconds."),
        new("coverage", "Coverage", "Datamosh Field of View",
            "Range 0-1; default 1. Circular effect coverage, not the camera lens or a percentage of screen area. Zero gives no effect; one covers the screen. Default growth is outside inward. Adjusts live without resetting history; excluded pixels receive current color."),
        new("gradient", "Coverage", "Field of View Gradient",
            "Range 0-1; default 0.1. Soften the visible circular boundary: zero is sharp, one is the widest fade. The halfway boundary and history weight stay unchanged. At coverage zero or one there is no edge to soften. Adjusts live without resetting history."),
        new("invert", "Coverage", "Invert (center outward)",
            "Default off: coverage grows outside inward. Turn on to grow from the center outward. Coverage zero still means no effect and one still means full screen. Changes live without resetting the whole history."),
        new("cadenceEvery", "Feedback timing", "Every frame",
            "Default timing. Inject current scene color into feedback on every rendered camera frame. Selecting a different timing mode clears history and restarts the update counter."),
        new("cadenceRate", "Feedback timing", "Fixed FPS",
            "Schedule feedback color updates at 1-60 updates per second. This does not set game FPS: motion transport and safety checks still run each rendered frame. The actual update rate cannot exceed rendering. Switching timing clears history."),
        new("cadenceInterval", "Feedback timing", "Every N frames",
            "Inject current color once per 1-12 rendered camera frames. Motion transport still runs every frame. The rate in seconds depends on render FPS. Switching timing clears history."),
        new("rate", "Feedback timing", "Feedback FPS",
            "Range 1-60; default 24. Available with Fixed FPS. Sets feedback injections per second, not camera rendering FPS. Changing the value clears history and restarts timing. Missed updates after a stall are dropped, not replayed in a burst."),
        new("interval", "Feedback timing", "Frame interval",
            "Range 1-12; default 3. Available with Every N frames. One updates every rendered camera frame; three updates once per three frames. Changing the value clears history and restarts timing."),
        new("rate12", "Feedback timing", "12",
            "Set the Fixed FPS rate to 12 feedback updates per second. Available in Fixed FPS mode. A changed rate clears history and restarts timing."),
        new("rate24", "Feedback timing", "24",
            "Set the Fixed FPS rate to its default, 24 feedback updates per second. Available in Fixed FPS mode. A changed rate clears history and restarts timing."),
        new("rate30", "Feedback timing", "30",
            "Set the Fixed FPS rate to 30 feedback updates per second. Available in Fixed FPS mode. A changed rate clears history and restarts timing."),
        new("rate60", "Feedback timing", "60",
            "Set the Fixed FPS rate to 60 feedback updates per second, limited by actual camera rendering. Available in Fixed FPS mode. A changed rate clears history and restarts timing."),
        new("demoManual", "Demos", "Manual",
            "Default demo. Return to the initial viewpoint and use WASD, Left Shift and mouse look. Selecting it restores manual controls, resets the cube and wind, and clears history; effect settings are preserved."),
        new("demoStrafe", "Demos", "Strafe",
            "Move the camera sideways along a smooth, repeatable path to compare near/far parallax. Selecting the demo returns to the start, resets wind and history, and keeps effect settings. It runs once, then holds still."),
        new("demoRotate", "Demos", "Rotate",
            "Rotate the camera in place. Relative Motion with compensation and Speed control should produce little new activation. Selecting the demo resets viewpoint, wind and history, not effect settings. It runs once, then holds."),
        new("demoMoveTurn", "Demos", "Move + turn",
            "Combine camera translation and turning to check that rotation compensation preserves translation trails. Selecting the demo resets viewpoint, wind and history, not effect settings. It runs once, then holds."),
        new("demoObject", "Demos", "Moving object",
            "Keep the camera still while a rigid cube moves across the view. Use Relative Motion with Rigid object motion on to test object vectors. Selecting it resets viewpoint, wind and history. It runs once, then holds."),
        new("demoFov", "Demos", "Camera FOV",
            "Change the camera lens FOV without translating it. This is different from Datamosh Field of View coverage. Check compensation using Relative Motion and Speed control. Selecting it resets viewpoint, wind and history; it runs once, then holds."),
        new("demoTrack", "Demos", "Track object",
            "Translate the camera and rigid cube together at matching speed. The cube should have little relative motion while the background moves. This is a matched-motion test, not automatic target tracking. Selecting it resets viewpoint, wind and history."),
        new("compensate", "Independent features", "Rotation / FOV compensation",
            "Default on; Relative Motion only. Remove camera rotation and lens changes from relative motion while aligning existing history. Off includes these motions in the response. Changing it clears history."),
        new("lagToggle", "Independent features", "Motion lag",
            "Default on; Relative Motion only. Let history follow relative movement slightly too slowly to produce trails. Off uses zero intentional lag while feedback can still persist. Changing it clears history."),
        new("depthToggle", "Independent features", "Depth rejection",
            "Default on; Relative Motion only. Reduce or reject history that disagrees with scene depth. Off still keeps basic invalid-history and out-of-bounds protection. Changing it clears history."),
        new("objectToggle", "Independent features", "Rigid object motion",
            "Default on; Relative Motion only. Include supported object motion vectors, such as the moving cube. Off uses camera-derived motion. CPU wind-deformed leaves do not yet provide accurate deformation vectors. Changing it clears history."),
        new("localToggle", "Independent features", "Local motion activation",
            "Default on; Relative Motion with Speed control only. Activate each pixel from its relative screen speed. Off uses horizontal camera speed across the image, so Onset and Full effect speed no longer control activation. Changing it clears history."),
        new("afterglowToggle", "Independent features", "Afterglow on stop",
            "Default on; Relative Motion with Speed control only. Remember recent activation and let it decay after movement stops. Off removes this activation memory, not all feedback during motion. Changing it clears history."),
        new("viewComposite", "Diagnostics", "Composite",
            "Default view. Show the final visible effect, including coverage, edge gradient and Slider strength. Changing diagnostic views neither clears history nor feeds the diagnostic image back into it. Unavailable in Off mode."),
        new("viewTotal", "Diagnostics", "Total motion",
            "Show total screen motion before rotation/FOV compensation. Color indicates direction and brightness indicates speed; black may mean still, sky or invalid motion. Changing views does not clear history. Unavailable in Off mode."),
        new("viewRelative", "Diagnostics", "Relative motion",
            "Show motion after the selected compensation and object-motion settings. Color indicates direction and brightness indicates speed. This is not a leaf-velocity measurement. Changing views does not clear history. Unavailable in Off mode."),
        new("viewActivation", "Diagnostics", "Activation",
            "Show stored activation: white is strong, black is zero, gray is intermediate. In Speed control it can include decaying afterglow. Changing views does not clear history. Unavailable in Off mode."),
        new("viewHistory", "Diagnostics", "History",
            "Show the color just written to the feedback buffer, before the final visible coverage/Slider-strength blend. It can look stronger than Composite. It is not an untouched screenshot of the previous frame. Changing views does not clear history."),
        new("viewValidity", "Diagnostics", "Validity",
            "Show the history confidence stored for the produced frame: white is accepted, black is rejected and gray is reduced confidence. Classic shows basic sampling validity. Changing views does not clear history. Unavailable in Off mode."),
        new("viewDepth", "Diagnostics", "Depth",
            "Show camera depth on a logarithmic display scale: near is white, far and sky are black. Distances around 100 metres and beyond also become black; black does not always mean missing depth. Changing views does not clear history."),
        new("viewMask", "Diagnostics", "FOV mask",
            "Show circular effect coverage: white receives full effect, black stays clear and gray is the gradient. This is the Datamosh coverage mask, not the camera lens FOV. Changing views does not clear history. Unavailable in Off mode."),
        new("onset", "Relative tuning", "Onset speed",
            "UI range 0-0.15 screen heights per second; default 0.025. Relative Motion + Speed + Local motion activation only. Speeds at or below this threshold do not create new local activation. Changing it clears history."),
        new("fullSpeed", "Relative tuning", "Full effect speed",
            "UI range 0.05-1 screen heights per second, with the lower limit kept above Onset; default 0.25. Relative Motion + Speed + Local motion activation only. Activation reaches one at this speed. It also scales motion-view brightness. Changing it clears history."),
        new("halfLife", "Relative tuning", "Release half-life",
            "UI range 0.02-0.8 seconds; default 0.18. Relative Motion + Speed + Afterglow only. Time for remembered activation to halve after new motion stops. It does not replace History weight. Changing it clears history."),
        new("lagAmount", "Relative tuning", "Motion lag amount",
            "Range 0-0.9; default 0.3. Relative Motion with Motion lag on. Increase intentional under-transport of history to lengthen trailing; zero removes that extra lag. Changing it clears history."),
        new("maxOffset", "Relative tuning", "Max offset",
            "UI range 0.001-0.15 screen heights; default 0.06. Relative Motion only. Cap extra stylized displacement beyond ordinary motion reprojection. It does not cap camera speed. Changing it clears history."),
        new("depthTolerance", "Relative tuning", "Depth tolerance",
            "Range 0.001-0.2; default 0.025. Relative Motion with Depth rejection on. Larger values allow more relative depth mismatch before rejecting history, which can increase unwanted trails at occlusions. Changing it clears history."),
        new("keysMove", "Keyboard and mouse", "WASD - move",
            "Manual demo only. Move relative to the player's facing direction; acceleration and braking are gradual. Keys also work with the cursor unlocked, except while typing in Help search. Automatic demos disable manual movement. Movement itself does not request a history reset."),
        new("keysSprint", "Keyboard and mouse", "Left Shift - sprint",
            "Hold with movement keys in Manual to sprint. Default target speeds are 5 m/s walking and 16 m/s sprinting. It does not change camera FOV. It does not explicitly reset history."),
        new("keysLook", "Keyboard and mouse", "Right click - look",
            "In Manual, right-click the scene once to lock the cursor and look; holding the button is unnecessary. Panels hide while locked. ForestFinal additionally stops a running route or Lab demo at the current viewpoint when right-clicking outside its controls. The original Lab keeps automatic demos running. Look is blocked while typing in Help."),
        new("keysEscape", "Keyboard and mouse", "Esc - release cursor",
            "Clear Help search focus, or release the cursor in Manual. ForestFinal additionally stops automatic routes and Lab demos at the current position, keeping effect settings and restoring the normal lens after an FOV demo. The original Lab does not stop its selected experiment. If F1 hid the panel separately, press F1 to show it."),
        new("keysPanel", "Keyboard and mouse", "F1 - show/hide panel",
            "Toggle the panel without changing effect settings, history or demo time. Hiding clears Help search focus and its input block. In ForestFinal, F1 also releases a locked cursor to open the Lab. In the original Lab it only toggles panel visibility; a locked cursor still hides the panel until Esc releases it."),
        new("keysMode", "Keyboard and mouse", "1 / 2 / 3 - modes",
            "Use the number-row keys for Off / Classic Feedback / Relative Motion, including while the panel is hidden. These shortcuts are blocked while typing in Help search. A changed mode clears history but does not restart the selected demo."),
        new("keysReplay", "Keyboard and mouse", "R - replay while Lab is visible",
            "ForestFinal only: with the Lab panel visible, replay the selected demo from its saved start and clear history. A route is stopped before the Lab takes the camera. While typing in Help this shortcut is blocked. With Lab closed or the cursor locked, R returns to the forest opening. The original standalone Lab does not consume R."),
        new("forestRoutes", "ForestFinal scene", "One-click scenic routes",
            "The ForestFinal control strip has Valley tour (about 95 seconds) and River run (1.28 km outbound and return). Both follow scene paths. They are ordinary guided tours: they do not launch a benchmark, change the frame-rate cap, save a report or quit the application. Stop / explore here returns manual control at the current point."),
        new("forestTourKey", "ForestFinal scene", "T - valley tour / stop",
            "In ForestFinal, start the valley tour from the opening; when either scenic route is running, T stops it at the current viewpoint. Starting a route stops any Lab movement first and keeps effect settings. This key is blocked while typing in Help."),
        new("forestSceneKeys", "ForestFinal scene", "R / F / M / H - scene controls",
            "With Lab closed, R returns to the forest opening. F toggles Relative Motion trails, M toggles environment sound and H hides or shows the forest control strip. F1 remains available to open the Lab. Scene shortcuts do not fire while typing in Help. These scene controls are absent in the original standalone Datamosh Lab.")
    };

    private static readonly Dictionary<string, GUIContent> Cache = CreateCache();

    public static GUIContent For(string id)
    {
        if (string.IsNullOrEmpty(id)) return GUIContent.none;
        if (!Cache.TryGetValue(id, out GUIContent content))
        {
            content = new GUIContent(id, "No help is available for this control.");
            Cache.Add(id, content);
        }
        return content;
    }

    private static Dictionary<string, GUIContent> CreateCache()
    {
        var cache = new Dictionary<string, GUIContent>(System.StringComparer.Ordinal);
        foreach (Entry entry in Entries) cache.Add(entry.Id, entry.Content);
        return cache;
    }
}
