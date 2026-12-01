using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>Independent, bounded Play-mode Environment acceptance. Start(), poll Status(),
/// or Cancel(). Uses the actual product action APIs; never simulates physical input.</summary>
public static class VerifyForestEnvironment
{
    const string Key = "ForestFinal.EnvironmentAcceptance";
    static string Folder => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "output/forest-final/environment");
    static string ReportPath => Path.Combine(Folder, "environment-verification.json");
    public static string Start()
    {
        if (!Application.isPlaying || EditorApplication.isPaused) throw new InvalidOperationException("Use unpaused ForestFinal Play Mode.");
        foreach (string key in new[] { Key, "ForestFinal.IntegrationAcceptance", "MoonlitV4.NearMistCheck", "MoonlitV4.WindCapture" })
            if (AppDomain.CurrentDomain.GetData(key) != null) throw new InvalidOperationException("Another capture or acceptance run is active.");
        var session = new Session(); AppDomain.CurrentDomain.SetData(Key, session);
        try { return session.Begin(); } catch (Exception e) { session.Fail(e.ToString()); throw; }
    }
    public static string Status()
    {
        if (!File.Exists(ReportPath)) return "No Environment acceptance report yet.";
        var r = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(ReportPath));
        return JsonConvert.SerializeObject(new { state = r["state"], stage = r["stage"], passed = r["passed"], editorReleased = r["editorReleased"],
            elapsedSeconds = r["elapsedSeconds"], checks = r["checks"]?.Count(), failed = r["checks"]?.Count(c => !(bool)c["passed"]), error = r["error"], report = ReportPath }, Formatting.Indented);
    }
    public static string Report() => File.Exists(ReportPath) ? File.ReadAllText(ReportPath) : "No report.";
    public static string Cancel() { (AppDomain.CurrentDomain.GetData(Key) as IDisposable)?.Dispose(); return Status(); }

    public sealed class Check { public string id; public bool passed; public object evidence; }
    public sealed class State
    {
        public string effect; public bool available, selected, nativeVisible;
        public int rendererCount, enabledRendererCount, drawCalls, drawnInstances, cachedInstances;
        public string[] resources;
    }
    public sealed class Result
    {
        public string state = "preparing", stage = "initializing", error = "", startedUtc = DateTime.UtcNow.ToString("o"), finishedUtc;
        public bool passed, editorReleased, playModeRetained; public float elapsedSeconds; public int realCameraRenders;
        public string source = "Actual ForestFinal Play-mode actions, MeshRenderer state, instanced mist submissions, AudioSource playback/gain, and same-frame URP image comparisons. No product source or asset mutations.";
        public string limitations = "No physical keyboard/mouse events are synthesized: the M-path check calls the same public ToggleEnvironmentAudio method used by M. UI checks inspect actual visibility/rectangles, not pixel-perfect click hit-testing. Sound checks cover the actual AudioSources and their gain, not loudspeaker audibility. Wind/firefly/petal/moonshaft renderer-enabled counts are not claimed to be visible pixels in every camera. Core/Outer checks cover live short segments and ownership, not the full routes. Images exclude IMGUI and this is not a performance run. Feedback textures are reset on final restoration.";
        public State[] original, initial, restored; public List<Check> checks = new List<Check>(); public List<object> images = new List<object>();
    }
    sealed class Wait { public string name; public Func<bool> ready; public double deadline; }
    sealed class Image
    {
        public string path; public int frame, draws, instances; public float time; public float[] position, projection;
        public Color32[] pixels;
    }
    sealed class Session : IDisposable
    {
        readonly Result result = new Result();
        readonly string[] names = { "NearMist", "WindStrokes", "Fireflies", "Petals", "Moonshafts", "Audio" };
        MoonlitPresentation p; MoonlitValley valley; MoonlitAirDetails air; MoonlitAtmosphere atmosphere;
        MoonlitPetals petals; MoonlitAudio ambience; DatamoshTestBench lab; DatamoshTestMotion motion; RelativeDatamosh effect;
        Camera camera; CharacterController collision; Type effectEnum; MethodInfo setEnvironment;
        RenderTexture target, oldTarget; Texture2D texture; DatamoshSettingsSnapshot oldEffect;
        Vector3 oldPosition, oldViewPosition, oldCubePosition; Quaternion oldRotation, oldViewRotation, oldCubeRotation;
        float oldAspect, oldFov; bool oldWalker, oldCollision, oldHelp, oldLabPanel, oldEnvPanel, oldEnvOpen, oldBackground, oldCubeActive, oldSuspended;
        Vector2 oldEnvScroll;
        CursorLockMode oldCursor; bool oldCursorVisible, saved, done; double began, lastWrite; int rendered;
        readonly Dictionary<string, object> oldUi = new Dictionary<string, object>();
        Material originalSky, originalMist; float originalOpacity; bool originalNearMistEnabled;
        IEnumerator routine; Wait waiting;

        public string Begin()
        {
            began = EditorApplication.timeSinceStartup; Directory.CreateDirectory(Folder);
            if (SceneManager.GetActiveScene().name != "ForestFinal") throw new InvalidOperationException("Expected ForestFinal scene.");
            p = UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();
            if (!p || !p.valley || !p.viewCamera || !p.walker) throw new InvalidOperationException("Presentation is not ready.");
            valley = p.valley; camera = p.viewCamera; collision = p.walker.GetComponent<CharacterController>();
            air = valley.GetComponent<MoonlitAirDetails>(); atmosphere = valley.GetComponent<MoonlitAtmosphere>();
            petals = valley.GetComponent<MoonlitPetals>(); ambience = p.ambience;
            lab = UnityEngine.Object.FindFirstObjectByType<DatamoshTestBench>(); motion = UnityEngine.Object.FindFirstObjectByType<DatamoshTestMotion>();
            effect = camera.GetComponent<RelativeDatamosh>();
            if (!air || !atmosphere || !petals || !ambience || !lab || !motion || !effect || !collision)
                throw new InvalidOperationException("Required environment, Lab, or camera components are missing.");
            if (p.touring || motion.CurrentDemo != DatamoshDemo.Manual || Get<bool>(lab, "IsTextInputActive"))
                throw new InvalidOperationException("Begin from Manual with no active Help text input; original Manual state will be restored.");
            setEnvironment = p.GetType().GetMethod("SetEnvironmentEffect");
            if (setEnvironment == null) throw new MissingMethodException("Compile the new Environment APIs first.");
            effectEnum = setEnvironment.GetParameters()[0].ParameterType;
            foreach (string name in names) Enum.Parse(effectEnum, name);
            if (!Get<bool>(p, "InitialEnvironmentCaptured")) throw new InvalidOperationException("Wait until Presentation.Start captures initial environment settings.");
            result.original = Snapshot();
            oldEffect = effect.CaptureSettings(); oldSuspended = effect.FeedbackSuspended;
            oldPosition = p.walker.transform.position; oldRotation = p.walker.transform.rotation;
            oldViewPosition = camera.transform.localPosition; oldViewRotation = camera.transform.localRotation;
            oldAspect = camera.aspect; oldFov = camera.fieldOfView; oldTarget = camera.targetTexture;
            oldWalker = p.walker.enabled; oldCollision = collision.enabled; oldHelp = p.showHelp;
            oldLabPanel = lab.showControls; oldEnvPanel = Get<bool>(p, "EnvironmentPanelVisible"); oldBackground = Application.runInBackground;
            oldEnvOpen = Get<bool>(p, "environmentPanelOpen"); oldEnvScroll = Get<Vector2>(p, "environmentScroll");
            oldCursor = Cursor.lockState; oldCursorVisible = Cursor.visible;
            if (motion.movingObject) { oldCubePosition = motion.movingObject.position; oldCubeRotation = motion.movingObject.rotation; oldCubeActive = motion.movingObject.gameObject.activeSelf; }
            foreach (string name in new[] { "tab", "search", "appliedSearch", "searchFocused", "clearFocus", "scrollPositions" }) {
                object value = Read(lab, name); oldUi[name] = value is Array array ? array.Clone() : value;
            }
            originalSky = RenderSettings.skybox; originalMist = Get<Material>(air, "NearMistRuntimeMaterial");
            originalOpacity = originalMist.GetFloat("_Opacity"); originalNearMistEnabled = air.nearMistEnabled;
            saved = true; Application.runInBackground = true;
            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = "Forest Environment verification target", hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
            if (!target.Create()) throw new InvalidOperationException("Could not create the camera target.");
            texture = new Texture2D(1280, 720, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave };
            camera.targetTexture = target; camera.aspect = 16f / 9f;
            effect.SetMode(DatamoshMode.Off); effect.SetFeedbackSuspended(false);
            Call(p, "SetEnvironmentPanelVisible", false); Call(lab, "SetPanelVisible", false); p.showHelp = false;
            p.walker.enabled = false; collision.enabled = false;
            float z = 38, x = valley.PathX(z);
            p.walker.transform.SetPositionAndRotation(valley.transform.TransformPoint(new Vector3(x, valley.Height(x, z) + 1.04f, z)), Quaternion.identity);
            Vector3 look = valley.transform.TransformPoint(new Vector3(valley.PathX(z + 20) + 2.5f, 0, z + 20)); look.y = camera.transform.position.y - .25f;
            Quaternion rotation = Quaternion.LookRotation(look - camera.transform.position);
            p.walker.transform.rotation = Quaternion.Euler(0, rotation.eulerAngles.y, 0); camera.transform.rotation = rotation;
            Physics.SyncTransforms(); Call(air, "PrepareNearMist", camera);
            RenderPipelineManager.endCameraRendering += OnRendered;
            EditorApplication.update += Tick; AssemblyReloadEvents.beforeAssemblyReload += Dispose; EditorApplication.playModeStateChanged += PlayChanged;
            routine = Run(); result.state = "running"; Write();
            return "Environment acceptance started: normally 15-30s, hard timeout 50s. Poll VerifyForestEnvironment.Status(); wait editorReleased=true. " + ReportPath;
        }

        IEnumerator Run()
        {
            Stage("startup_defaults_and_resources");
            Call(p, "RestoreInitialEnvironment"); yield return Frames("initial state propagation", 3, .05);
            result.initial = Snapshot();
            Record("restore_matches_startup_snapshot", names.All(n => Selected(n) == (bool)Call(p, "GetInitialEnvironmentEffect", EnumValue(n))), result.initial);
            Record("all_six_effects_available", result.initial.All(s => s.available), result.initial.Select(s => new { s.effect, s.available, s.rendererCount }));
            foreach (string name in names.Where(n => n != "Audio")) {
                Stage("independent_" + name);
                State[] before = Snapshot(); bool previous = Selected(name);
                if (!Available(name)) { Record("missing_" + name, false, "This ForestFinal scene should supply the effect."); continue; }
                SetVisible(name, false); yield return Frames("off " + name, 2, .025); RenderOnly(); State[] off = Snapshot();
                Record(name + "_actual_output_off", OutputMatches(off.First(s => s.effect == name), false), off.First(s => s.effect == name));
                if (name == "NearMist") Record("hidden_near_mist_does_not_sample_heights", Get<int>(air, "NearMistHeightSamplesLastUpdate") == 0, new { samples = Get<int>(air, "NearMistHeightSamplesLastUpdate") });
                Record(name + "_does_not_change_other_effects", Independent(before, off, name), off);
                SetVisible(name, true); yield return Frames("on " + name, 2, .025); RenderOnly(); State[] on = Snapshot();
                Record(name + "_actual_output_on", OutputMatches(on.First(s => s.effect == name), true), on.First(s => s.effect == name));
                Record(name + "_resources_reused", SameResources(before, on), new { before = before.First(s => s.effect == name).resources, after = on.First(s => s.effect == name).resources });
                SetVisible(name, previous);
            }

            Stage("same_frame_near_mist_visual_AB");
            bool oldVisible = Selected("NearMist");
            try {
                Call(air, "PrepareNearMist", camera);
                SetVisible("NearMist", false); Image off = Capture("near-mist-off");
                SetVisible("NearMist", true); Image on = Capture("near-mist-on");
                SetVisible("NearMist", false); Image control = Capture("near-mist-off-control");
                var diff = Difference(off.pixels, on.pixels); var drift = Difference(off.pixels, control.pixels);
                bool same = off.frame == on.frame && off.frame == control.frame && off.time == on.time && Same(off.position, on.position) && Same(off.projection, on.projection);
                Record("near_mist_real_image_and_draw_switch", same && off.draws == 0 && off.instances == 0 && on.draws > 0 && on.instances > 0 && control.draws == 0
                    && diff.mean >= .03 && diff.changedPercent >= .10 && drift.mean <= Math.Max(.025, diff.mean * .08),
                    new { sameFrameTimePoseProjection = same, imageMeanAbsoluteRgb8 = diff.mean, pixelsOver2Percent = diff.changedPercent, offControlMean8 = drift.mean,
                        offDraws = off.draws, onDraws = on.draws, onInstances = on.instances, offPath = off.path, onPath = on.path, controlPath = control.path });
            } finally { SetVisible("NearMist", oldVisible); }
            Record("visibility_did_not_change_art_parameters", RenderSettings.skybox == originalSky && Get<Material>(air, "NearMistRuntimeMaterial") == originalMist
                && Mathf.Abs(originalMist.GetFloat("_Opacity") - originalOpacity) < .000001f && air.nearMistEnabled == originalNearMistEnabled,
                new { sameSky = RenderSettings.skybox == originalSky, opacity = originalMist.GetFloat("_Opacity"), nearMistEnabled = air.nearMistEnabled });

            Stage("audio_shared_M_action_and_real_gain");
            SetVisible("Audio", true);
            yield return Until("audio fade in", () => Voices().Any(a => a.clip && a.loop && a.isPlaying && a.volume > .0005f), 5);
            int[] voiceIds = Voices().Select(v => v.GetInstanceID()).OrderBy(i => i).ToArray();
            State[] audioBefore = Snapshot(); Call(p, "ToggleEnvironmentAudio");
            Record("M_action_uses_Environment_audio_state", !Selected("Audio") && ambience.muted && Independent(audioBefore, Snapshot(), "Audio"), AudioEvidence());
            yield return Until("actual audio fade to silence", () => Voices().Where(a => a.clip).All(a => a.mute || a.volume <= .0001f), 6);
            Record("audio_sources_really_silent", ambience.muted && Voices().Where(a => a.clip).All(a => a.mute || a.volume <= .0001f), AudioEvidence());
            Call(p, "ToggleEnvironmentAudio");
            yield return Until("audio M action restores gain", () => !ambience.muted && Voices().Any(a => a.clip && a.loop && a.isPlaying && !a.mute && a.volume > .0005f), 5);
            Record("audio_sources_resume_without_recreation", Selected("Audio") && voiceIds.SequenceEqual(Voices().Select(v => v.GetInstanceID()).OrderBy(i => i)), AudioEvidence());

            Stage("restore_initial_after_mixed_toggles");
            foreach (string name in names) SetVisible(name, !(bool)Call(p, "GetInitialEnvironmentEffect", EnumValue(name)));
            Call(p, "RestoreInitialEnvironment"); yield return Frames("restore initial propagation", 3, .05); RenderOnly();
            State[] restoredInitial = Snapshot();
            Record("restore_all_independent_startup_values", restoredInitial.All(s => s.selected == (bool)Call(p, "GetInitialEnvironmentEffect", EnumValue(s.effect)))
                && SameResources(result.initial, restoredInitial), restoredInitial);

            Stage("route_core_continues_during_environment_changes");
            effect.SetMode(DatamoshMode.RelativeMotion); p.BeginTour(); yield return Frames("core render warmup", 5, .65);
            var settings = effect.CaptureSettings(); int resetVersion = effect.ResetVersion; float progress = Get<float>(p, "RouteProgress");
            foreach (string name in names) SetVisible(name, !Selected(name));
            Call(p, "SetEnvironmentPanelVisible", true); Call(p, "RestoreInitialEnvironment");
            Record("core_not_interrupted_at_toggle", Get<string>(p, "CameraOwner") == "Core" && p.touring && Get<float>(p, "RouteProgress") == progress && effect.ResetVersion == resetVersion && Equal(effect.CaptureSettings(), settings), OwnerEvidence());
            yield return Frames("core still advancing", 4, .5);
            Record("core_continues_to_advance", Get<string>(p, "CameraOwner") == "Core" && Get<float>(p, "RouteProgress") > progress && effect.HistoryReady && effect.MoshUpdateCount > 0, OwnerEvidence());

            Stage("route_outer_continues_during_environment_changes");
            Call(p, "BeginOuterTour"); yield return Frames("outer render warmup", 5, .65);
            settings = effect.CaptureSettings(); resetVersion = effect.ResetVersion; float travel = Get<float>(p, "OuterTravelled");
            SetVisible("NearMist", !Selected("NearMist")); SetVisible("Petals", !Selected("Petals")); Call(p, "ToggleEnvironmentAudio");
            Call(p, "RestoreInitialEnvironment");
            Record("outer_not_interrupted_at_toggle", Get<string>(p, "CameraOwner") == "Outer" && Get<float>(p, "OuterTravelled") == travel && effect.ResetVersion == resetVersion && Equal(effect.CaptureSettings(), settings), OwnerEvidence());
            yield return Frames("outer still advancing", 4, .5);
            Record("outer_continues_to_advance", Get<string>(p, "CameraOwner") == "Outer" && Get<float>(p, "OuterTravelled") > travel && effect.HistoryReady, OwnerEvidence());

            Stage("Lab_and_environment_panels_and_motion");
            Call(p, "ResumeManual"); lab.Actions.ApplyPreset(DatamoshLabPreset.VideoTrails);
            yield return Frames("Lab is moving and rendering", 5, .8);
            settings = effect.CaptureSettings(); resetVersion = effect.ResetVersion; float elapsed = motion.Elapsed;
            Call(lab, "SetPanelVisible", true);
            Record("Lab_open_closes_environment_panel", Get<bool>(lab, "IsPanelVisible") && !Get<bool>(p, "EnvironmentPanelVisible"), PanelEvidence());
            Call(p, "SetEnvironmentPanelVisible", true);
            Rect env = Get<Rect>(p, "EnvironmentPanelRect"), hud = Get<Rect>(p, "HudRect");
            Record("Environment_open_closes_only_Lab_panel", Get<bool>(p, "EnvironmentPanelVisible") && !Get<bool>(lab, "IsPanelVisible") && Get<string>(p, "CameraOwner") == "Lab" && motion.Elapsed == elapsed,
                PanelEvidence());
            Record("Environment_panel_is_unobscured", !env.Overlaps(hud) && env.width > 0 && env.height > 0 && env.xMin >= 0 && env.yMin >= 0 && env.xMax <= Screen.width + 1 && env.yMax <= Screen.height + 1,
                new { environment = RectValues(env), hud = RectValues(hud), screen = new[] { Screen.width, Screen.height } });
            foreach (string name in names) SetVisible(name, !Selected(name)); Call(p, "RestoreInitialEnvironment");
            Record("Lab_parameters_history_and_clock_not_reset", Get<string>(p, "CameraOwner") == "Lab" && motion.Elapsed == elapsed && effect.ResetVersion == resetVersion && Equal(settings, effect.CaptureSettings()), OwnerEvidence());
            yield return Frames("Lab continues while Environment open", 5, .5);
            Record("Lab_motion_and_renderer_continue", motion.Elapsed > elapsed && effect.HistoryReady && effect.MoshUpdateCount > 0 && effect.LastRenderedFrame >= Time.frameCount - 2, OwnerEvidence());
            Call(lab, "SetPanelVisible", true);
            Record("reopen_Lab_closes_environment_without_stopping_demo", !Get<bool>(p, "EnvironmentPanelVisible") && Get<bool>(lab, "IsPanelVisible") && Get<string>(p, "CameraOwner") == "Lab", PanelEvidence());

            Stage("restore_original_runtime_state"); Call(p, "ResumeManual");
            foreach (State state in result.original) SetVisible(state.effect, state.selected);
            yield return Frames("original visibility propagation", 3, .04); RenderOnly();
            result.restored = Snapshot();
            Record("original_effect_selections_and_resources_restored", result.original.All(a => result.restored.Any(b => b.effect == a.effect && b.selected == a.selected && b.nativeVisible == a.nativeVisible)) && SameResources(result.original, result.restored), result.restored);
            result.state = result.checks.All(c => c.passed) ? "passed" : "completed_with_failed_checks";
        }

        object EnumValue(string name) => Enum.Parse(effectEnum, name);
        bool Selected(string name) => (bool)Call(p, "GetEnvironmentEffect", EnumValue(name));
        bool Available(string name) => (bool)Call(p, "IsEnvironmentEffectAvailable", EnumValue(name));
        void SetVisible(string name, bool value) => setEnvironment.Invoke(p, new[] { EnumValue(name), (object)value });
        State[] Snapshot() => names.Select(Observe).ToArray();
        State Observe(string name)
        {
            var state = new State { effect = name, available = Available(name), selected = Selected(name), resources = Array.Empty<string>() };
            if (name == "NearMist") {
                state.nativeVisible = Get<bool>(air, "NearMistVisible"); state.drawCalls = Get<int>(air, "NearMistDrawCallsLastCamera");
                state.drawnInstances = Get<int>(air, "NearMistLastDrawInstances"); state.cachedInstances = Get<int>(air, "NearMistInstanceCount");
                var mesh = Read(air, "nearMistMesh") as Mesh; var material = Get<Material>(air, "NearMistRuntimeMaterial");
                state.resources = new[] { "mesh:" + (mesh ? mesh.GetInstanceID() : 0), "material:" + (material ? material.GetInstanceID() : 0) }; return state;
            }
            if (name == "Audio") {
                state.nativeVisible = !ambience.muted;
                state.resources = Voices().Select(v => v.GetInstanceID() + ":" + (v.clip ? v.clip.GetInstanceID() : 0)).OrderBy(v => v).ToArray(); return state;
            }
            string shader = name == "WindStrokes" ? "Moonlit Bloom/Wind Handwriting" : name == "Fireflies" ? "Moonlit Bloom/Firefly Glow" : name == "Petals" ? "Moonlit Bloom/Drifting Petals" : "Moonlit Bloom/Local Moonshaft";
            var renderers = valley.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Any(m => m && m.shader && m.shader.name == shader)).ToArray();
            state.rendererCount = renderers.Length; state.enabledRendererCount = renderers.Count(r => r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff);
            state.nativeVisible = name == "WindStrokes" ? Get<bool>(air, "WindStrokesVisible") : name == "Moonshafts" ? Get<bool>(air, "MoonshaftsVisible") : name == "Fireflies" ? Get<bool>(atmosphere, "FirefliesVisible") : Get<bool>(petals, "PetalsVisible");
            state.resources = renderers.Select(r => { var f = r.GetComponent<MeshFilter>(); return r.GetInstanceID() + ":mesh:" + (f && f.sharedMesh ? f.sharedMesh.GetInstanceID() : 0) + ":materials:" + string.Join(",", r.sharedMaterials.Select(m => m ? m.GetInstanceID() : 0)); }).OrderBy(s => s).ToArray();
            return state;
        }
        static bool OutputMatches(State state, bool visible)
        {
            if (state.selected != visible || state.nativeVisible != visible) return false;
            if (state.effect == "NearMist") return visible ? state.drawCalls > 0 && state.drawnInstances > 0 : state.drawCalls == 0 && state.drawnInstances == 0;
            return state.rendererCount > 0 && state.enabledRendererCount == (visible ? state.rendererCount : 0);
        }
        static bool Independent(State[] before, State[] after, string changed) => before.Where(a => a.effect != changed).All(a => after.Any(b => b.effect == a.effect && b.selected == a.selected && b.nativeVisible == a.nativeVisible && b.enabledRendererCount == a.enabledRendererCount));
        static bool SameResources(State[] a, State[] b) => a.All(x => b.Any(y => y.effect == x.effect && x.resources.SequenceEqual(y.resources)));
        AudioSource[] Voices() => ambience.GetComponentsInChildren<AudioSource>(true);
        object AudioEvidence() => new { enabled = Selected("Audio"), ambience.muted, voices = Voices().Select(v => new { id = v.GetInstanceID(), v.name, clip = v.clip ? v.clip.name : "missing", v.isPlaying, v.loop, v.volume, v.mute }).ToArray() };
        object OwnerEvidence() => new { owner = Get<string>(p, "CameraOwner"), route = Get<string>(p, "ActiveRoute"), progress = Get<float>(p, "RouteProgress"), outerTravel = Get<float>(p, "OuterTravelled"), demo = motion.CurrentDemo.ToString(), motion.Elapsed, effect.ResetVersion, effect.MoshUpdateCount, effect.HistoryReady, effect.RendererStatus };
        object PanelEvidence() => new { environmentVisible = Get<bool>(p, "EnvironmentPanelVisible"), labVisible = Get<bool>(lab, "IsPanelVisible"), owner = Get<string>(p, "CameraOwner"), motion.Elapsed, cursor = Cursor.lockState.ToString() };
        void RenderOnly() => RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        Image Capture(string name)
        {
            RenderOnly(); RenderTexture previous = RenderTexture.active;
            try { RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false); }
            finally { RenderTexture.active = previous; }
            var image = new Image { path = Path.Combine(Folder, name + ".png"), pixels = texture.GetPixels32(), frame = Time.frameCount, time = Time.time,
                position = V(camera.transform.position), projection = Matrix(camera.projectionMatrix), draws = Get<int>(air, "NearMistDrawCallsLastCamera"), instances = Get<int>(air, "NearMistLastDrawInstances") };
            File.WriteAllBytes(image.path, texture.EncodeToPNG());
            result.images.Add(new { image.path, width = target.width, height = target.height, image.frame, image.time, image.draws, image.instances, image.position }); return image;
        }
        Wait Until(string name, Func<bool> condition, double seconds) => new Wait { name = name, ready = condition, deadline = EditorApplication.timeSinceStartup + seconds };
        Wait Frames(string name, int count, double seconds) { int first = rendered; double time = Time.unscaledTimeAsDouble; return Until(name, () => rendered - first >= count && Time.unscaledTimeAsDouble - time >= seconds, 6); }
        void OnRendered(ScriptableRenderContext context, Camera c) { if (c == camera && c.cameraType == CameraType.Game) rendered++; }
        void Tick()
        {
            if (done) return;
            try {
                if (!Application.isPlaying || !p || !camera) throw new InvalidOperationException("Play Mode or required scene objects ended.");
                if (EditorApplication.timeSinceStartup - began > 50) throw new TimeoutException("Environment acceptance exceeded its 50s wall-clock budget.");
                if (waiting != null) {
                    if (!waiting.ready()) { if (EditorApplication.timeSinceStartup > waiting.deadline) throw new TimeoutException("Timed out: " + waiting.name); WriteOccasionally(); return; }
                    waiting = null;
                }
                if (!routine.MoveNext()) { Finish(); return; }
                waiting = routine.Current as Wait; WriteOccasionally();
            } catch (Exception e) { Fail(e.ToString()); }
        }
        void Stage(string name) { result.stage = name; Write(); }
        void Record(string id, bool passed, object evidence) { result.checks.Add(new Check { id = id, passed = passed, evidence = evidence }); Write(); }
        public void Fail(string error) { if (!done) { result.error = error; result.state = "failed"; Finish(); } }
        public void Dispose() { if (!done) { result.state = "cancelled"; Finish(); } }
        void PlayChanged(PlayModeStateChange state) { if (state == PlayModeStateChange.ExitingPlayMode) Fail("Play Mode stopped during Environment acceptance."); }
        void Finish()
        {
            if (done) return; done = true; EditorApplication.update -= Tick; AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            EditorApplication.playModeStateChanged -= PlayChanged; RenderPipelineManager.endCameraRendering -= OnRendered;
            try {
                if (saved && p && camera && effect) {
                    Call(p, "ResumeManual");
                    foreach (State state in result.original) SetVisible(state.effect, state.selected);
                    effect.ApplySettings(oldEffect); effect.SetFeedbackSuspended(oldSuspended);
                    collision.enabled = false; p.walker.transform.SetPositionAndRotation(oldPosition, oldRotation);
                    p.walker.ResetMotion(Mathf.DeltaAngle(0, oldViewRotation.eulerAngles.x));
                    camera.transform.localPosition = oldViewPosition; camera.transform.localRotation = oldViewRotation;
                    camera.fieldOfView = oldFov; camera.aspect = oldAspect; camera.targetTexture = oldTarget;
                    if (motion.movingObject) { motion.movingObject.SetPositionAndRotation(oldCubePosition, oldCubeRotation); motion.movingObject.gameObject.SetActive(oldCubeActive); }
                    Call(p, "SetEnvironmentPanelVisible", false); Call(lab, "SetPanelVisible", oldLabPanel);
                    if (oldEnvPanel) Call(p, "SetEnvironmentPanelVisible", true);
                    SetField(p, "environmentPanelOpen", oldEnvOpen); SetField(p, "environmentScroll", oldEnvScroll);
                    foreach (var pair in oldUi) { if (pair.Value is Array a && Read(lab, pair.Key) is Array b) Array.Copy(a, b, a.Length); else SetField(lab, pair.Key, pair.Value); }
                    p.showHelp = oldHelp; p.walker.enabled = oldWalker; collision.enabled = oldCollision;
                    Application.runInBackground = oldBackground; Cursor.lockState = oldCursor; Cursor.visible = oldCursorVisible; Physics.SyncTransforms();
                    result.restored = Snapshot();
                    bool restored = result.original.All(a => result.restored.Any(b => a.effect == b.effect && a.selected == b.selected && a.nativeVisible == b.nativeVisible))
                        && SameResources(result.original, result.restored) && Equal(oldEffect, effect.CaptureSettings()) && Vector3.Distance(oldPosition, p.walker.transform.position) < .001f
                        && Quaternion.Angle(oldViewRotation, camera.transform.localRotation) < .1f && p.walker.enabled == oldWalker && collision.enabled == oldCollision
                        && lab.showControls == oldLabPanel && Get<bool>(p, "EnvironmentPanelVisible") == oldEnvPanel;
                    result.checks.Add(new Check { id = "restored_original_user_state", passed = restored, evidence = new { environment = result.restored, settings = effect.CaptureSettings(), position = V(p.walker.transform.position), labPanel = lab.showControls, environmentPanel = Get<bool>(p, "EnvironmentPanelVisible") } });
                }
            } catch (Exception e) { result.error += "\nRestoration: " + e; result.state = "failed"; }
            finally {
                if (camera && saved) camera.targetTexture = oldTarget;
                if (target) { target.Release(); UnityEngine.Object.Destroy(target); } if (texture) UnityEngine.Object.Destroy(texture);
                result.passed = result.state != "failed" && result.state != "cancelled" && result.checks.Count > 0 && result.checks.All(c => c.passed);
                if (result.state == "passed" && !result.passed) result.state = "completed_with_failed_checks";
                result.editorReleased = true; result.playModeRetained = Application.isPlaying; result.finishedUtc = DateTime.UtcNow.ToString("o");
                AppDomain.CurrentDomain.SetData(Key, null); Write();
            }
        }
        void WriteOccasionally() { if (EditorApplication.timeSinceStartup - lastWrite > 1) Write(); }
        void Write() { lastWrite = EditorApplication.timeSinceStartup; result.elapsedSeconds = (float)(lastWrite - began); result.realCameraRenders = rendered; Directory.CreateDirectory(Folder); File.WriteAllText(ReportPath, JsonConvert.SerializeObject(result, Formatting.Indented)); }
    }
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    static object Read(object target, string name) => target.GetType().GetProperty(name, Flags)?.GetValue(target) ?? target.GetType().GetField(name, Flags)?.GetValue(target);
    static T Get<T>(object target, string name) { object value = Read(target, name); if (value == null) throw new MissingMemberException(target.GetType().Name, name); return (T)value; }
    static void SetField(object target, string name, object value) { var f = target.GetType().GetField(name, Flags); if (f != null) f.SetValue(target, value); }
    static object Call(object target, string name, params object[] args)
    {
        var method = target.GetType().GetMethod(name, Flags); if (method == null) throw new MissingMethodException(target.GetType().Name, name);
        try { return method.Invoke(target, args); } catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }
    static bool Equal(DatamoshSettingsSnapshot a, DatamoshSettingsSnapshot b) => JsonConvert.SerializeObject(a) == JsonConvert.SerializeObject(b);
    static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
    static float[] RectValues(Rect r) => new[] { r.x, r.y, r.width, r.height };
    static float[] Matrix(Matrix4x4 m) { var v = new float[16]; for (int i = 0; i < 16; i++) v[i] = m[i]; return v; }
    static bool Same(float[] a, float[] b) { for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - b[i]) > .00001f) return false; return true; }
    static (double mean, double changedPercent) Difference(Color32[] a, Color32[] b)
    {
        long sum = 0; int changed = 0;
        for (int i = 0; i < a.Length; i++) { int r = Math.Abs(a[i].r - b[i].r), g = Math.Abs(a[i].g - b[i].g), blue = Math.Abs(a[i].b - b[i].b); sum += r + g + blue; if (Math.Max(r, Math.Max(g, blue)) > 2) changed++; }
        return (sum / (a.Length * 3.0), changed * 100.0 / a.Length);
    }
}
