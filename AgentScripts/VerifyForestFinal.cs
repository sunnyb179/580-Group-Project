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

/// <summary>Play-mode integration acceptance. Start() runs the real full routes; StartQuick()
/// runs the same Lab/switching checks without the 95s/80s endpoint traversals. Poll Status().
/// No asset/scene writes, time acceleration, synthetic key input, or benchmark process.</summary>
public static class VerifyForestFinal
{
    const string Key = "ForestFinal.IntegrationAcceptance";
    static string Folder => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "output/forest-final");
    static string ReportPath => Path.Combine(Folder, "integration-verification.json");
    public static string Start() => Begin(true);
    public static string StartQuick() => Begin(false);
    static string Begin(bool full)
    {
        if (!Application.isPlaying || EditorApplication.isPaused) throw new InvalidOperationException("Run ForestFinal in unpaused Play Mode.");
        foreach (string key in new[] { Key, "MoonlitV4.NearMistCheck", "MoonlitV4.WindCapture" })
            if (AppDomain.CurrentDomain.GetData(key) != null) throw new InvalidOperationException("Another acceptance/capture session is active.");
        var session = new Session(full); AppDomain.CurrentDomain.SetData(Key, session);
        try { return session.Start(); } catch (Exception e) { session.Fail(e.ToString()); throw; }
    }
    public static string Status()
    {
        if (!File.Exists(ReportPath)) return "No ForestFinal acceptance report yet.";
        var r = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(ReportPath));
        return JsonConvert.SerializeObject(new { state = r["state"], stage = r["stage"], passed = r["passed"],
            editorReleased = r["editorReleased"], elapsedWallSeconds = r["elapsedWallSeconds"],
            checks = r["checks"]?.Count(), failed = r["checks"]?.Count(c => !(bool)c["passed"]),
            route = r["activeRoute"], routeProgress = r["routeProgress"], error = r["error"], report = ReportPath }, Formatting.Indented);
    }
    public static string Report() => File.Exists(ReportPath) ? File.ReadAllText(ReportPath) : "No report.";
    public static string Cancel() { (AppDomain.CurrentDomain.GetData(Key) as IDisposable)?.Dispose(); return Status(); }

    public sealed class Check { public string id; public bool passed; public object evidence; }
    public sealed class ImageEvidence
    {
        public string path, rendererStatus; public int frame, updates, lastRenderedFrame;
        public float time; public float[] position, projection; public Color32[] pixels;
    }
    public sealed class MotionEvidence
    {
        public string demo; public float elapsed, cameraTravel, cubeTravel, cameraTurn, fovChange, relativeCubeDrift;
        public bool holding; public int observedFrames; public float[] startPosition, endPosition;
    }
    public sealed class RouteEvidence
    {
        public string route, completionReason; public bool fullTraversal, endpointReached, controlsRestored;
        public float seconds, measuredWorldTravel, maximumZ, minimumZ, maxProgress, reportedTravel, expectedTravel;
        public int observedFrames, renderedFrames, groundProbes, missingGround, generated, released, activeChunksPeak, waitFrames;
        public float[] startPosition, endPosition; public List<object> samples = new List<object>();
    }
    public sealed class Result
    {
        public string state = "preparing", stage = "initializing", error = "", startedUtc = DateTime.UtcNow.ToString("o"), finishedUtc;
        public string scene, pipeline, rendererAsset, activeRoute;
        public bool fullRoutes, passed, editorReleased, playModeRetained;
        public int mainCameraRenderedFrames; public float elapsedWallSeconds, routeProgress;
        public string source = "Actual Play Mode components and URP camera renders. Full mode retains the configured core duration and 16m/s outer route; no timeScale/route progress manipulation.";
        public string limitations = "This exercises the public APIs used by the Lab UI and checks actual rendering/state/motion; it does not simulate physical keypresses, mouse hit-testing, or text entry. Camera PNGs exclude the IMGUI panel. Screenshots and checks make this a functional acceptance run, not a performance benchmark. Ground raycasts sample the traveled route, not all terrain. Original settings/A-B slots/view/control flags are restored; accumulated feedback textures are deliberately reset, not restored.";
        public List<Check> checks = new List<Check>(); public List<MotionEvidence> motions = new List<MotionEvidence>();
        public List<RouteEvidence> routes = new List<RouteEvidence>(); public List<object> images = new List<object>();
    }
    sealed class Wait
    {
        public string name; public Func<bool> ready; public Action observe; public double deadline;
    }
    sealed class Session : IDisposable
    {
        readonly Result result = new Result(); readonly bool full;
        MoonlitPresentation p; MoonlitValley valley; MoonlitWorldStreamer streamer;
        DatamoshTestBench bench; DatamoshTestMotion motion; RelativeDatamosh effect; DatamoshLabActions actions;
        Camera camera; CharacterController collision; RenderTexture target, oldTarget; Texture2D texture;
        DatamoshSettingsSnapshot oldSettings; object oldA, oldB;
        Vector3 oldPosition, oldViewPosition, oldCubePosition; Quaternion oldRotation, oldViewRotation, oldCubeRotation;
        float oldAspect, oldFov; bool oldWalker, oldCollision, oldHelp, oldPanel, oldCubeActive, oldBackground, oldSuspended;
        CursorLockMode oldCursor; bool oldCursorVisible, saved, done; double startWall, lastWrite;
        readonly Dictionary<string, object> oldMotionFields = new Dictionary<string, object>();
        readonly Dictionary<string, object> oldUiFields = new Dictionary<string, object>();
        IEnumerator routine; Wait waiting; int rendered, lastTickFrame = -1;
        public Session(bool fullRoutes) { full = fullRoutes; result.fullRoutes = fullRoutes; }

        public string Start()
        {
            startWall = EditorApplication.timeSinceStartup; Directory.CreateDirectory(Folder);
            result.scene = SceneManager.GetActiveScene().name;
            if (result.scene != "ForestFinal") throw new InvalidOperationException("Expected active scene ForestFinal, got " + result.scene);
            p = UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();
            if (!p || !p.valley || !p.viewCamera || !p.walker) throw new InvalidOperationException("ForestFinal presentation wiring is incomplete.");
            valley = p.valley; camera = p.viewCamera; collision = p.walker.GetComponent<CharacterController>();
            bench = UnityEngine.Object.FindFirstObjectByType<DatamoshTestBench>();
            motion = UnityEngine.Object.FindFirstObjectByType<DatamoshTestMotion>();
            effect = camera.GetComponent<RelativeDatamosh>(); streamer = valley.GetComponent<MoonlitWorldStreamer>();
            if (!bench || !motion || !effect || !collision || !motion.movingObject || bench.Actions == null)
                throw new InvalidOperationException("Actual Lab, effect, moving cube, or controller is missing.");
            if (p.touring || motion.CurrentDemo != DatamoshDemo.Manual || Get<bool>(bench, "IsTextInputActive"))
                throw new InvalidOperationException("Start from Manual with no focused Help text field; acceptance will preserve that starting state.");
            actions = bench.Actions;
            oldSettings = effect.CaptureSettings(); oldSuspended = effect.FeedbackSuspended;
            oldA = Private(actions, "savedA"); oldB = Private(actions, "savedB");
            oldPosition = p.walker.transform.position; oldRotation = p.walker.transform.rotation;
            oldViewPosition = camera.transform.localPosition; oldViewRotation = camera.transform.localRotation;
            oldFov = camera.fieldOfView; oldAspect = camera.aspect; oldTarget = camera.targetTexture;
            oldWalker = p.walker.enabled; oldCollision = collision.enabled; oldPanel = bench.showControls; oldHelp = p.showHelp;
            oldCubePosition = motion.movingObject.position; oldCubeRotation = motion.movingObject.rotation;
            oldCubeActive = motion.movingObject.gameObject.activeSelf;
            oldBackground = Application.runInBackground; oldCursor = Cursor.lockState; oldCursorVisible = Cursor.visible;
            foreach (string name in new[] { "warmupSeconds", "motionSeconds", "holdSeconds", "strafeDistance", "turnDegrees", "fovAmplitude" }) oldMotionFields[name] = Get<object>(motion, name);
            foreach (string name in new[] { "tab", "search", "appliedSearch", "searchFocused", "clearFocus", "scrollPositions" }) {
                object value = Private(bench, name); oldUiFields[name] = value is Array a ? a.Clone() : value;
            }
            saved = true; Application.runInBackground = true;
            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = "ForestFinal acceptance camera target", hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
            if (!target.Create()) throw new InvalidOperationException("Cannot create acceptance camera target.");
            texture = new Texture2D(1280, 720, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave };
            camera.aspect = 16f / 9f; camera.targetTexture = target; effect.RequestReset();
            RenderPipelineManager.endCameraRendering += Rendered;
            AssemblyReloadEvents.beforeAssemblyReload += Dispose; EditorApplication.playModeStateChanged += PlayChanged;
            routine = Run(); EditorApplication.update += Tick; result.state = "running"; Write();
            return "ForestFinal " + (full ? "FULL" : "QUICK") + " acceptance started. Full: normally 4-5 minutes, 600s timeout, no route acceleration. Poll VerifyForestFinal.Status(); wait editorReleased=true. " + ReportPath;
        }

        IEnumerator Run()
        {
            Stage("scene_and_actual_renderer");
            Record("scene_wiring", bench.isActiveAndEnabled && motion.isActiveAndEnabled && effect.isActiveAndEnabled &&
                bench.effect == effect && bench.motion == motion && motion.viewCamera == camera && motion.player == p.walker.transform,
                new { result.scene, bench = bench.name, motion = motion.name, camera = camera.name, initialMode = effect.mode.ToString(), initialPanel = oldPanel });
            InspectRenderer();
            Call(bench, "SetPanelVisible", true);
            Record("panel_open_releases_pointer", Get<bool>(bench, "IsPanelVisible") && Cursor.lockState != CursorLockMode.Locked, new { visible = Get<bool>(bench, "IsPanelVisible"), cursor = Cursor.lockState.ToString() });
            Rect hud = Get<Rect>(p, "HudRect"), panel = Get<Rect>(bench, "PanelRect");
            Record("Lab_and_route_controls_do_not_overlap", !hud.Overlaps(panel), new { hud = new[] { hud.x, hud.y, hud.width, hud.height }, panel = new[] { panel.x, panel.y, panel.width, panel.height } });
            Record("panel_R_is_Lab_owned", Get<bool>(bench, "ConsumesReturnShortcut"), new { panelVisible = Get<bool>(bench, "IsPanelVisible") });
            Call(bench, "SetPanelVisible", false);
            Record("closed_panel_R_is_scene_owned", !Get<bool>(bench, "ConsumesReturnShortcut"), new { panelVisible = Get<bool>(bench, "IsPanelVisible") });
            Call(bench, "SetPanelVisible", true);
            bench.ResetLab(); effect.SetFeedbackSuspended(false);
            yield return Frames("renderer warmup", 12, .4f);
            Record("lab_renderer_really_executes", effect.HistoryReady && effect.MoshUpdateCount > 1 && effect.LastRenderedFrame >= Time.frameCount - 2 && effect.HistoryWidth == 1280 && effect.HistoryHeight == 720,
                RendererEvidence());

            Stage("presets_and_AB");
            foreach (DatamoshLabPreset preset in Enum.GetValues(typeof(DatamoshLabPreset))) {
                actions.ApplyPreset(preset); var s = effect.CaptureSettings();
                bool expected = s.mode == (preset == DatamoshLabPreset.Classic ? DatamoshMode.ClassicFeedback : DatamoshMode.RelativeMotion)
                    && s.debugView == DatamoshDebugView.Composite && s.depthRejection && s.useObjectMotion;
                if (preset == DatamoshLabPreset.VideoTrails || preset == DatamoshLabPreset.Peripheral)
                    expected &= s.control == DatamoshControl.Slider && Close(s.historyWeight, .95f) && Close(s.manualStrength, .85f) && s.cadence == DatamoshCadence.FixedRate && Close(s.updatesPerSecond, 24);
                if (preset == DatamoshLabPreset.Peripheral) expected &= Close(s.datamoshFieldOfView, .45f) && motion.CurrentDemo == DatamoshDemo.MoveAndRotate;
                else expected &= motion.CurrentDemo == DatamoshDemo.Strafe;
                Record("preset_" + preset, expected && motion.Elapsed < .05f, new { settings = s, demo = motion.CurrentDemo.ToString(), motion.Elapsed });
                yield return Frames("preset renderer", 3, .04f);
                Record("preset_renders_" + preset, effect.HistoryReady && effect.LastRenderedFrame >= Time.frameCount - 2, RendererEvidence());
            }
            actions.ApplyPreset(DatamoshLabPreset.VideoTrails); var a = effect.CaptureSettings();
            int version = effect.ResetVersion; actions.StoreA();
            Record("store_A_does_not_reset", actions.HasA && effect.ResetVersion == version, new { effect.ResetVersion });
            actions.ApplyPreset(DatamoshLabPreset.Peripheral); var b = effect.CaptureSettings(); actions.StoreB();
            motion.SetDemo(DatamoshDemo.Rotate); yield return Seconds("A/B demo advance", .8f);
            bool recalledA = actions.RecallA();
            Record("recall_A_settings_and_current_demo", recalledA && Equal(effect.CaptureSettings(), a) && motion.CurrentDemo == DatamoshDemo.Rotate && motion.Elapsed < .05f, new { motion.Elapsed, settings = effect.CaptureSettings() });
            bool recalledB = actions.RecallB();
            Record("recall_B_settings_and_current_demo", recalledB && Equal(effect.CaptureSettings(), b) && motion.CurrentDemo == DatamoshDemo.Rotate && motion.Elapsed < .05f, new { motion.Elapsed, settings = effect.CaptureSettings() });
            bench.ResetLab();
            Record("reset_Lab_defaults_and_preserved_AB", Equal(effect.CaptureSettings(), DatamoshSettingsSnapshot.Defaults) && motion.CurrentDemo == DatamoshDemo.Manual && actions.HasA && actions.HasB && ControlsReady(),
                new { settings = effect.CaptureSettings(), motion.warmupSeconds, motion.motionSeconds, motion.strafeDistance, actions.HasA, actions.HasB });
            actions.RecallA(); Record("reset_did_not_erase_A", Equal(effect.CaptureSettings(), a), effect.CaptureSettings());
            actions.RecallB(); Record("reset_did_not_erase_B", Equal(effect.CaptureSettings(), b), effect.CaptureSettings());

            Stage("six_actual_motion_demos");
            actions.ApplyPreset(DatamoshLabPreset.VideoTrails);
            foreach (DatamoshDemo demo in new[] { DatamoshDemo.Strafe, DatamoshDemo.Rotate, DatamoshDemo.MoveAndRotate, DatamoshDemo.MovingObject, DatamoshDemo.Fov, DatamoshDemo.TrackObject }) {
                Stage("motion_" + demo); motion.SetDemo(demo);
                Vector3 startCamera = camera.transform.position, startCube = motion.movingObject.position, relative = startCube - startCamera;
                Quaternion startRotation = camera.transform.rotation; float startFov = camera.fieldOfView; int observed = -1;
                var evidence = new MotionEvidence { demo = demo.ToString(), startPosition = V(startCamera) };
                Action watch = () => {
                    if (observed == Time.frameCount) return; observed = Time.frameCount; evidence.observedFrames++;
                    evidence.cameraTravel = Mathf.Max(evidence.cameraTravel, Vector3.Distance(startCamera, camera.transform.position));
                    evidence.cubeTravel = Mathf.Max(evidence.cubeTravel, Vector3.Distance(startCube, motion.movingObject.position));
                    evidence.cameraTurn = Mathf.Max(evidence.cameraTurn, Quaternion.Angle(startRotation, camera.transform.rotation));
                    evidence.fovChange = Mathf.Max(evidence.fovChange, Mathf.Abs(startFov - camera.fieldOfView));
                    evidence.relativeCubeDrift = Mathf.Max(evidence.relativeCubeDrift, Vector3.Distance(relative, motion.movingObject.position - camera.transform.position));
                };
                yield return Until("motion midpoint " + demo, () => motion.Elapsed >= motion.warmupSeconds + motion.motionSeconds * .24f, 25, watch);
                Record("demo_owns_controls_" + demo, !p.walker.enabled && !collision.enabled && Get<string>(p, "ActiveRoute") == "Manual", new { walker = p.walker.enabled, collision = collision.enabled, route = Get<string>(p, "ActiveRoute") });
                if (demo == DatamoshDemo.MovingObject) {
                    Vector3 viewport = camera.WorldToViewportPoint(motion.movingObject.position);
                    Record("moving_cube_is_visible", motion.movingObject.gameObject.activeInHierarchy && viewport.z > camera.nearClipPlane && viewport.x > 0 && viewport.x < 1 && viewport.y > 0 && viewport.y < 1,
                        new { viewport = V(viewport), position = V(motion.movingObject.position) });
                    CaptureEffectComparison();
                }
                yield return Until("motion endpoint " + demo, () => motion.IsHolding, 35, watch);
                evidence.elapsed = motion.Elapsed; evidence.holding = motion.IsHolding; evidence.endPosition = V(camera.transform.position);
                bool moving = demo == DatamoshDemo.Strafe || demo == DatamoshDemo.MoveAndRotate || demo == DatamoshDemo.TrackObject;
                bool turning = demo == DatamoshDemo.Rotate || demo == DatamoshDemo.MoveAndRotate;
                bool cubeMoving = demo == DatamoshDemo.MovingObject || demo == DatamoshDemo.TrackObject;
                bool valid = evidence.observedFrames >= 4 && evidence.holding && evidence.elapsed >= motion.warmupSeconds + motion.motionSeconds
                    && (moving ? evidence.cameraTravel > .5f : evidence.cameraTravel < .08f)
                    && (turning ? evidence.cameraTurn > 5 : evidence.cameraTurn < .1f)
                    && (demo == DatamoshDemo.Fov ? evidence.fovChange > 3 : evidence.fovChange < .1f)
                    && (!cubeMoving || evidence.cubeTravel > .5f) && (demo != DatamoshDemo.TrackObject || evidence.relativeCubeDrift < .08f);
                result.motions.Add(evidence); Record("motion_real_transform_and_time_" + demo, valid, evidence);
                Vector3 holdPosition = camera.transform.position, holdCube = motion.movingObject.position;
                Quaternion holdRotation = camera.transform.rotation; float holdFov = camera.fieldOfView;
                yield return Seconds("motion holds without looping", .25f);
                Record("motion_holds_" + demo, Vector3.Distance(holdPosition, camera.transform.position) < .01f && Vector3.Distance(holdCube, motion.movingObject.position) < .01f && Quaternion.Angle(holdRotation, camera.transform.rotation) < .1f && Mathf.Abs(holdFov - camera.fieldOfView) < .01f,
                    new { motion.IsHolding, motion.Elapsed });
            }

            Stage("history_diagnostics_and_cadence");
            motion.SetDemo(DatamoshDemo.Strafe); yield return Seconds("history setup", 1);
            float beforeElapsed = motion.Elapsed; Vector3 beforePosition = camera.transform.position; var beforeSettings = effect.CaptureSettings();
            version = effect.ResetVersion; actions.ClearHistory();
            Record("clear_history_keeps_time_pose_settings", effect.ResetVersion > version && Equal(beforeSettings, effect.CaptureSettings()) && Close(motion.Elapsed, beforeElapsed) && Vector3.Distance(beforePosition, camera.transform.position) < .001f,
                new { beforeElapsed, afterElapsed = motion.Elapsed, effect.ResetVersion });
            actions.Replay(); Record("replay_restarts_time_preserves_settings", motion.Elapsed < .05f && Equal(beforeSettings, effect.CaptureSettings()), new { motion.Elapsed });
            actions.ReturnToStart();
            Record("return_to_start_restores_manual", motion.CurrentDemo == DatamoshDemo.Manual && Get<string>(p, "ActiveRoute") == "Manual" && ControlsReady() && !motion.movingObject.gameObject.activeSelf, new { pose = V(p.walker.transform.position), route = Get<string>(p, "ActiveRoute") });
            foreach (string flag in new[] { "compensateRotation", "applyMotionLag", "depthRejection", "useObjectMotion", "localMotion", "temporalPersistence" }) {
                bool original = Get<bool>(effect, flag); version = effect.ResetVersion;
                Set(effect, flag, !original); effect.RequestReset(); yield return Frames("feature " + flag, 3, .02f);
                Record("feature_toggle_renders_" + flag, Get<bool>(effect, flag) != original && effect.ResetVersion > version && effect.HistoryReady, RendererEvidence());
                Set(effect, flag, original); effect.RequestReset();
            }
            foreach (DatamoshCadence cadence in Enum.GetValues(typeof(DatamoshCadence))) {
                effect.SetCadence(cadence); effect.frameInterval = 3; effect.updatesPerSecond = 12; effect.RequestReset();
                int renderedBefore = rendered; yield return Seconds("feedback timing " + cadence, 1.1f);
                int renderDelta = rendered - renderedBefore, updates = effect.MoshUpdateCount;
                bool valid = updates > 0 && updates <= renderDelta + 1;
                if (cadence == DatamoshCadence.FrameInterval && renderDelta >= 6) valid &= updates < renderDelta * .65;
                if (cadence == DatamoshCadence.FixedRate) valid &= updates <= 18;
                Record("feedback_cadence_" + cadence, valid, new { renderDelta, updates, fps = effect.updatesPerSecond, interval = effect.frameInterval, effect.RendererStatus });
            }
            effect.SetCadence(DatamoshCadence.EveryFrame);
            foreach (DatamoshDebugView view in Enum.GetValues(typeof(DatamoshDebugView))) {
                effect.debugView = view; effect.datamoshFieldOfView = .55f; effect.fieldOfViewGradient = .2f;
                yield return Frames("diagnostic " + view, 3, .03f);
                Record("diagnostic_renders_" + view, effect.LastRenderedFrame >= Time.frameCount - 2 && effect.HistoryReady, RendererEvidence());
                if (view == DatamoshDebugView.Composite || view == DatamoshDebugView.Depth || view == DatamoshDebugView.FieldOfViewMask) {
                    var image = Capture("diagnostic-" + view);
                    if (view == DatamoshDebugView.FieldOfViewMask) {
                        int low = 255, high = 0; foreach (Color32 c in image.pixels) { low = Math.Min(low, c.r); high = Math.Max(high, c.r); }
                        Record("coverage_mask_is_real_image", low < 20 && high > 230, new { low, high, image.path });
                    }
                }
            }
            effect.debugView = DatamoshDebugView.Composite; effect.SetMode(DatamoshMode.Off);

            Stage("route_and_lab_switches");
            var routeSettings = effect.CaptureSettings();
            p.BeginTour(); yield return Seconds("core before switch", 1.2f);
            Record("core_entry", Get<string>(p, "ActiveRoute") == "Core" && p.touring && motion.CurrentDemo == DatamoshDemo.Manual, new { route = Get<string>(p, "ActiveRoute"), progress = Get<float>(p, "RouteProgress") });
            Call(p, "BeginOuterTour"); yield return Seconds("outer before Lab switch", 1.2f);
            Record("outer_entry_replaces_core", Get<string>(p, "ActiveRoute") == "Outer" && p.touring && !p.walker.enabled, new { route = Get<string>(p, "ActiveRoute"), travel = Get<float>(p, "OuterTravelled") });
            motion.SetDemo(DatamoshDemo.MovingObject); yield return Seconds("Lab takes route ownership", .9f);
            Record("Lab_stops_route", Get<string>(p, "ActiveRoute") == "Manual" && !p.touring && motion.CurrentDemo == DatamoshDemo.MovingObject, new { motion.Elapsed, route = Get<string>(p, "ActiveRoute") });
            Vector3 handoff = p.walker.transform.position;
            Call(p, "ResumeManual");
            Record("manual_handoff_keeps_position", motion.CurrentDemo == DatamoshDemo.Manual && !p.touring && ControlsReady() && Vector3.Distance(handoff, p.walker.transform.position) < .02f && !motion.movingObject.gameObject.activeSelf,
                new { before = V(handoff), after = V(p.walker.transform.position), route = Get<string>(p, "ActiveRoute") });
            Record("switches_preserve_effect_settings", Equal(routeSettings, effect.CaptureSettings()), effect.CaptureSettings());
            motion.SetDemo(DatamoshDemo.Fov);
            yield return Until("FOV demo before outer handoff", () => motion.Elapsed >= motion.warmupSeconds + motion.motionSeconds * .24f, 25);
            float changingFov = camera.fieldOfView;
            Call(p, "BeginOuterTour");
            Record("Lab_FOV_to_outer_handoff", Get<string>(p, "ActiveRoute") == "Outer" && motion.CurrentDemo == DatamoshDemo.Manual && Mathf.Abs(changingFov - camera.fieldOfView) > 2 && Close(camera.fieldOfView, oldFov) && !motion.movingObject.gameObject.activeSelf,
                new { beforeFov = changingFov, afterFov = camera.fieldOfView, route = Get<string>(p, "ActiveRoute") });
            float unchangedProgress = Get<float>(p, "RouteProgress");
            effect.SetMode(DatamoshMode.ClassicFeedback);
            Record("effect_mode_does_not_restart_route", Get<string>(p, "ActiveRoute") == "Outer" && Close(Get<float>(p, "RouteProgress"), unchangedProgress), new { route = Get<string>(p, "ActiveRoute"), progress = Get<float>(p, "RouteProgress") });
            effect.ApplySettings(routeSettings); Call(p, "ResumeManual");
            Call(bench, "SetPanelVisible", false); p.showHelp = false;

            if (full) {
                foreach (string route in new[] { "Core", "Outer" }) {
                    Stage("full_" + route + "_route");
                    var settings = effect.CaptureSettings();
                    int created = streamer ? streamer.GeneratedChunkCount : 0, released = streamer ? streamer.ReleasedChunkCount : 0;
                    if (route == "Core") p.BeginTour(); else Call(p, "BeginOuterTour");
                    ImageEvidence routeStartImage = Capture("route-" + route + "-start"); int renderedBefore = rendered;
                    Vector3 prior = p.walker.transform.position; float maximumZ = float.MinValue, minimumZ = float.MaxValue;
                    int observedFrame = -1; double begun = EditorApplication.timeSinceStartup, nextProbe = begun;
                    var evidence = new RouteEvidence { route = route, fullTraversal = true, startPosition = V(prior), expectedTravel = route == "Outer" ? Get<float>(p, "OuterTotalDistance") : 0 };
                    Action watch = () => {
                        if (observedFrame == Time.frameCount) return; observedFrame = Time.frameCount; evidence.observedFrames++;
                        Vector3 position = p.walker.transform.position, local = valley.transform.InverseTransformPoint(position);
                        evidence.measuredWorldTravel += Vector3.Distance(prior, position); prior = position;
                        maximumZ = Mathf.Max(maximumZ, local.z); minimumZ = Mathf.Min(minimumZ, local.z);
                        evidence.maxProgress = Mathf.Max(evidence.maxProgress, Get<float>(p, "RouteProgress"));
                        evidence.activeChunksPeak = Mathf.Max(evidence.activeChunksPeak, streamer ? streamer.ActiveChunkCount : 0);
                        if (Get<bool>(p, "IsWaitingForGround")) evidence.waitFrames++;
                        if (EditorApplication.timeSinceStartup < nextProbe) return; nextProbe = EditorApplication.timeSinceStartup + .35;
                        bool hit = Physics.Raycast(valley.transform.TransformPoint(new Vector3(local.x, valley.Height(local.x, local.z) + 4, local.z)), Vector3.down, 6, ~(1 << 4), QueryTriggerInteraction.Ignore);
                        evidence.groundProbes++; if (!hit) evidence.missingGround++;
                        evidence.samples.Add(new { frame = Time.frameCount, seconds = EditorApplication.timeSinceStartup - begun, position = V(local), progress = Get<float>(p, "RouteProgress"), hit, route = Get<string>(p, "ActiveRoute") });
                    };
                    yield return Until(route + " actual endpoint", () => !p.touring && Get<string>(p, "ActiveRoute") == "Manual", route == "Core" ? 180 : 240, watch);
                    watch();
                    evidence.seconds = (float)(EditorApplication.timeSinceStartup - begun); evidence.maximumZ = maximumZ; evidence.minimumZ = minimumZ;
                    evidence.renderedFrames = rendered - renderedBefore;
                    evidence.completionReason = Get<string>(p, "TourCompletionReason"); evidence.reportedTravel = route == "Outer" ? Get<float>(p, "OuterTravelled") : 0;
                    evidence.endPosition = V(p.walker.transform.position); evidence.controlsRestored = ControlsReady();
                    evidence.generated = streamer ? streamer.GeneratedChunkCount - created : 0; evidence.released = streamer ? streamer.ReleasedChunkCount - released : 0;
                    Vector3 end = valley.transform.InverseTransformPoint(p.walker.transform.position);
                    if (route == "Core") {
                        Vector2 goal = MoonlitLayout.TourPoint(valley, 1);
                        evidence.endpointReached = Vector2.Distance(new Vector2(end.x, end.z), goal) < 2;
                    } else {
                        float z0 = valley.transform.InverseTransformPoint(p.startPosition).z;
                        evidence.endpointReached = maximumZ >= z0 + 638 && Mathf.Abs(end.z - z0) < 2 && evidence.reportedTravel >= 1279;
                    }
                    result.routes.Add(evidence);
                    Record("full_route_" + route, evidence.endpointReached && evidence.completionReason == "Finished" && evidence.controlsRestored && evidence.missingGround == 0 && evidence.groundProbes > 30 && evidence.maxProgress >= .99f && evidence.renderedFrames > 30 && Equal(settings, effect.CaptureSettings()),
                        new { evidence.seconds, evidence.measuredWorldTravel, evidence.maximumZ, evidence.reportedTravel, evidence.completionReason, evidence.endpointReached, evidence.controlsRestored, evidence.groundProbes, evidence.missingGround, evidence.generated, evidence.released, evidence.renderedFrames });
                    ImageEvidence routeEndImage = Capture("route-" + route + "-end");
                    var routeDifference = Difference(routeStartImage.pixels, routeEndImage.pixels);
                    Record("route_real_images_change_" + route, routeDifference.mean > 1, new { meanAbsoluteRgb8 = routeDifference.mean, pixelsOver2Percent = routeDifference.percentOver2, start = routeStartImage.path, end = routeEndImage.path });
                }
            }
            Stage("final_return_and_restore"); p.ReturnToStart();
            Record("home_restores_start", Vector3.Distance(p.walker.transform.position, p.startPosition) < .03f && ControlsReady() && motion.CurrentDemo == DatamoshDemo.Manual && !p.touring,
                new { expected = V(p.startPosition), actual = V(p.walker.transform.position) });
            result.state = result.checks.All(c => c.passed) ? "passed" : "completed_with_failed_checks";
        }

        void InspectRenderer()
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            result.pipeline = pipeline ? AssetDatabase.GetAssetPath(pipeline) : "none";
            var data = camera.GetUniversalAdditionalCameraData(); var cameraSettings = new SerializedObject(data);
            int index = cameraSettings.FindProperty("m_RendererIndex")?.intValue ?? -1;
            ScriptableRendererData renderer = null;
            if (pipeline) {
                var settings = new SerializedObject(pipeline); var list = settings.FindProperty("m_RendererDataList");
                if (index < 0) index = settings.FindProperty("m_DefaultRendererIndex")?.intValue ?? 0;
                if (list != null && index >= 0 && index < list.arraySize) renderer = list.GetArrayElementAtIndex(index).objectReferenceValue as ScriptableRendererData;
            }
            result.rendererAsset = renderer ? AssetDatabase.GetAssetPath(renderer) : "none";
            var feature = renderer ? renderer.rendererFeatures.OfType<RelativeDatamoshFeature>().FirstOrDefault() : null;
            Record("real_URP_Lab_feature_active", feature && feature.isActive && feature.shader && feature.shader.isSupported && data.renderType == CameraRenderType.Base && data.antialiasing != AntialiasingMode.TemporalAntiAliasing,
                new { result.pipeline, result.rendererAsset, rendererIndex = index, feature = feature ? feature.name : "missing", active = feature && feature.isActive, shader = feature && feature.shader ? feature.shader.name : "missing", cameraType = camera.cameraType.ToString(), antialiasing = data.antialiasing.ToString() });
        }
        void CaptureEffectComparison()
        {
            var settings = effect.CaptureSettings();
            try {
                var on = Capture("moving-cube-Lab-on"); effect.SetMode(DatamoshMode.Off);
                var off = Capture("moving-cube-Lab-off"); var control = Capture("moving-cube-off-control");
                var difference = Difference(on.pixels, off.pixels); var drift = Difference(off.pixels, control.pixels);
                bool same = on.frame == off.frame && off.frame == control.frame && on.time == off.time && Same(on.position, off.position) && Same(on.projection, off.projection);
                Record("same_pose_actual_effect_changes_image", same && difference.mean > .03 && difference.percentOver2 > .10 && drift.mean <= Math.Max(.025, difference.mean * .08),
                    new { sameFrameTimeProjection = same, effectMeanAbsolute8 = difference.mean, effectPixelsOver2Percent = difference.percentOver2, offControlMeanAbsolute8 = drift.mean, on.path, offPath = off.path, on.updates, on.rendererStatus });
            } finally { effect.ApplySettings(settings); }
        }
        ImageEvidence Capture(string name)
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture previous = RenderTexture.active;
            try { RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false); }
            finally { RenderTexture.active = previous; }
            string path = Path.Combine(Folder, name + ".png"); File.WriteAllBytes(path, texture.EncodeToPNG());
            var image = new ImageEvidence { path = path, pixels = texture.GetPixels32(), frame = Time.frameCount, time = Time.time,
                position = V(camera.transform.position), projection = Matrix(camera.projectionMatrix), updates = effect.MoshUpdateCount,
                lastRenderedFrame = effect.LastRenderedFrame, rendererStatus = effect.RendererStatus };
            result.images.Add(new { image.path, width = target.width, height = target.height, image.frame, image.time, image.position, image.updates, image.rendererStatus });
            return image;
        }
        Wait Until(string name, Func<bool> predicate, double seconds, Action observe = null) => new Wait { name = name, ready = predicate, observe = observe, deadline = EditorApplication.timeSinceStartup + seconds };
        Wait Seconds(string name, float seconds) { double started = Time.timeAsDouble; return Until(name, () => Time.timeAsDouble - started >= seconds, Math.Max(15, seconds * 3)); }
        Wait Frames(string name, int count, float seconds) { int began = rendered; double started = Time.timeAsDouble; return Until(name, () => rendered - began >= count && Time.timeAsDouble - started >= seconds, 30); }
        void Tick()
        {
            if (done) return;
            try {
                if (!Application.isPlaying || !camera || !p) throw new InvalidOperationException("Play Mode or scene ended during acceptance.");
                if (EditorApplication.timeSinceStartup - startWall > 600) throw new TimeoutException("ForestFinal acceptance exceeded 600 wall-clock seconds.");
                if (waiting != null) {
                    if (lastTickFrame != Time.frameCount) { lastTickFrame = Time.frameCount; waiting.observe?.Invoke(); }
                    if (!waiting.ready()) { if (EditorApplication.timeSinceStartup > waiting.deadline) throw new TimeoutException("Timed out: " + waiting.name); WriteOccasionally(); return; }
                    waiting = null;
                }
                if (!routine.MoveNext()) { Finish(); return; }
                waiting = routine.Current as Wait; WriteOccasionally();
            } catch (Exception e) { Fail(e.ToString()); }
        }
        void Rendered(ScriptableRenderContext context, Camera current) { if (current == camera && current.cameraType == CameraType.Game) rendered++; }
        void PlayChanged(PlayModeStateChange state) { if (state == PlayModeStateChange.ExitingPlayMode) Fail("Play Mode stopped during acceptance."); }
        void Stage(string name) { result.stage = name; Write(); }
        void Record(string id, bool passed, object evidence) { result.checks.Add(new Check { id = id, passed = passed, evidence = evidence }); Write(); }
        bool ControlsReady() => p.walker.enabled && collision.enabled;
        object RendererEvidence() => new { effect.RendererStatus, effect.HistoryReady, effect.HistoryWidth, effect.HistoryHeight, effect.MoshUpdateCount, effect.LastRenderedFrame, unityFrame = Time.frameCount };
        public void Fail(string error) { if (done) return; result.error = error; result.state = "failed"; Finish(); }
        public void Dispose() { if (!done) { result.state = "cancelled"; Finish(); } }
        void Finish()
        {
            if (done) return; done = true; EditorApplication.update -= Tick;
            RenderPipelineManager.endCameraRendering -= Rendered; EditorApplication.playModeStateChanged -= PlayChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            try {
                if (saved && p && motion && effect) {
                    Call(p, "ResumeManual"); Call(motion, "StopForExternalControl");
                    foreach (var field in oldMotionFields) Set(motion, field.Key, field.Value);
                    SetPrivate(actions, "savedA", oldA); SetPrivate(actions, "savedB", oldB);
                    effect.ApplySettings(oldSettings); effect.SetFeedbackSuspended(oldSuspended);
                    collision.enabled = false;
                    p.walker.transform.SetPositionAndRotation(oldPosition, oldRotation);
                    p.walker.ResetMotion(Mathf.DeltaAngle(0, oldViewRotation.eulerAngles.x));
                    camera.transform.localPosition = oldViewPosition; camera.transform.localRotation = oldViewRotation;
                    camera.fieldOfView = oldFov; camera.aspect = oldAspect; camera.targetTexture = oldTarget;
                    motion.movingObject.SetPositionAndRotation(oldCubePosition, oldCubeRotation); motion.movingObject.gameObject.SetActive(oldCubeActive);
                    Call(bench, "SetPanelVisible", oldPanel);
                    foreach (var field in oldUiFields) {
                        if (field.Value is Array source && Private(bench, field.Key) is Array destination) Array.Copy(source, destination, source.Length);
                        else SetPrivate(bench, field.Key, field.Value);
                    }
                    p.showHelp = oldHelp; p.walker.enabled = oldWalker; collision.enabled = oldCollision;
                    Application.runInBackground = oldBackground; Cursor.lockState = oldCursor; Cursor.visible = oldCursorVisible; Physics.SyncTransforms();
                    bool restored = Equal(effect.CaptureSettings(), oldSettings) && Vector3.Distance(p.walker.transform.position, oldPosition) < .001f
                        && Quaternion.Angle(camera.transform.localRotation, oldViewRotation) < .1f && Close(camera.fieldOfView, oldFov)
                        && p.walker.enabled == oldWalker && collision.enabled == oldCollision && bench.showControls == oldPanel
                        && Equals(Private(actions, "savedA"), oldA) && Equals(Private(actions, "savedB"), oldB);
                    result.checks.Add(new Check { id = "acceptance_restored_initial_user_state", passed = restored, evidence = new { position = V(p.walker.transform.position), settings = effect.CaptureSettings(), panel = bench.showControls } });
                }
            } catch (Exception e) { result.error += "\nRestore: " + e; result.state = "failed"; }
            finally {
                if (camera && saved) camera.targetTexture = oldTarget;
                if (target) { target.Release(); UnityEngine.Object.Destroy(target); } if (texture) UnityEngine.Object.Destroy(texture);
                result.passed = result.state != "failed" && result.state != "cancelled" && result.checks.Count > 0 && result.checks.All(c => c.passed);
                if (result.state == "passed" && !result.passed) result.state = "completed_with_failed_checks";
                result.editorReleased = true; result.playModeRetained = Application.isPlaying; result.finishedUtc = DateTime.UtcNow.ToString("o");
                AppDomain.CurrentDomain.SetData(Key, null); Write();
            }
        }
        void WriteOccasionally() { if (EditorApplication.timeSinceStartup - lastWrite >= 1) Write(); }
        void Write()
        {
            lastWrite = EditorApplication.timeSinceStartup; result.elapsedWallSeconds = (float)(lastWrite - startWall);
            result.mainCameraRenderedFrames = rendered;
            if (p) { result.activeRoute = TryGet(p, "ActiveRoute")?.ToString(); result.routeProgress = (float)(TryGet(p, "RouteProgress") ?? 0f); }
            Directory.CreateDirectory(Folder); File.WriteAllText(ReportPath, JsonConvert.SerializeObject(result, Formatting.Indented));
        }
    }
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static object TryGet(object target, string name) => target.GetType().GetProperty(name, Flags)?.GetValue(target) ?? target.GetType().GetField(name, Flags)?.GetValue(target);
    static T Get<T>(object target, string name) { object value = TryGet(target, name); if (value == null) throw new MissingMemberException(target.GetType().Name, name); return (T)value; }
    static void Set(object target, string name, object value) { var f = target.GetType().GetField(name, Flags); if (f == null) throw new MissingFieldException(target.GetType().Name, name); f.SetValue(target, value); }
    static object Private(object target, string name) => target.GetType().GetField(name, Flags)?.GetValue(target);
    static void SetPrivate(object target, string name, object value) { var f = target.GetType().GetField(name, Flags); if (f == null) throw new MissingFieldException(target.GetType().Name, name); f.SetValue(target, value); }
    static object Call(object target, string name, params object[] args)
    {
        var m = target.GetType().GetMethod(name, Flags); if (m == null) throw new MissingMethodException(target.GetType().Name, name);
        try { return m.Invoke(target, args); } catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }
    static bool Equal(DatamoshSettingsSnapshot a, DatamoshSettingsSnapshot b) => JsonConvert.SerializeObject(a) == JsonConvert.SerializeObject(b);
    static bool Close(float a, float b) => Mathf.Abs(a - b) < .001f;
    static bool Same(float[] a, float[] b) { for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - b[i]) > .00001f) return false; return true; }
    static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
    static float[] Matrix(Matrix4x4 m) { var values = new float[16]; for (int i = 0; i < 16; i++) values[i] = m[i]; return values; }
    static (double mean, double percentOver2) Difference(Color32[] a, Color32[] b)
    {
        long sum = 0; int changed = 0;
        for (int i = 0; i < a.Length; i++) { int r = Math.Abs(a[i].r - b[i].r), g = Math.Abs(a[i].g - b[i].g), blue = Math.Abs(a[i].b - b[i].b); sum += r + g + blue; if (Math.Max(r, Math.Max(g, blue)) > 2) changed++; }
        return (sum / (3.0 * a.Length), changed * 100.0 / a.Length);
    }
}
