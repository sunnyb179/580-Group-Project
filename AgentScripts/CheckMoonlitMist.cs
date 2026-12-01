using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Play-mode visual QA, invoked by the editor's script runner. Start(), then poll Status().
/// Captures four ground poses, two elevated poses, and a distant negative control.
/// OFF / existing ON / OFF control are
/// synchronous SingleCameraRequests in one Unity frame, without changing art settings.
/// The only material mutation is temporary _Opacity=0, restored in finally.
/// This is a visual check, not a frame-rate measurement or a continuous-walk test.
/// </summary>
public static class CheckMoonlitMist
{
    const string Key = "MoonlitV4.NearMistCheck";
    const string ShaderName = "Moonlit Bloom/Close Wisps";
    static string Output => Path.Combine(Directory.GetParent(Application.dataPath).FullName,
        "output/moonlit-bloom/v4/near-mist");
    static string ReportPath => Path.Combine(Output, "check-near-mist.json");

    public static string Start() => StartSession(false);
    public static string StartWithHeightEdge() => StartSession(true);
    static string StartSession(bool includeHeightEdge)
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Keep the valley in Play Mode.");
        if (AppDomain.CurrentDomain.GetData(Key) != null || AppDomain.CurrentDomain.GetData("MoonlitV4.WindCapture") != null)
            throw new InvalidOperationException("Another mist check or wind/walk capture is active. Finish it first.");
        var session = new Session(includeHeightEdge); AppDomain.CurrentDomain.SetData(Key, session);
        try { return session.Begin(); }
        catch (Exception e) { session.Fail(e.ToString()); throw; }
    }
    public static string Status() => File.Exists(ReportPath) ? File.ReadAllText(ReportPath) : "No near-mist report yet.";
    public static string Cancel() { (AppDomain.CurrentDomain.GetData(Key) as IDisposable)?.Dispose(); return Status(); }

    [Serializable] public sealed class PixelDelta
    {
        public int pixels, p95MaxChannel8, p99MaxChannel8, maximumChannel8;
        public double meanAbsoluteRgb8, percentOver1, percentOver2;
    }
    [Serializable] public sealed class RenderSample
    {
        public string mode, image;
        public int unityFrame, mistDrawCalls, mistDrawInstances;
        public float unityTime, opacity;
        public float[] shaderTime, cameraPosition, cameraEuler, projection, worldToCamera;
    }
    [Serializable] public sealed class PoseResult
    {
        public string name, groundCollider, antialiasing, failure = "";
        public bool passed, exterior, groundRayHit, sameFrameTimeAndProjection, stableOffControl,
            foregroundVisible, upperRegionUnchanged, centerFollowsCamera, fogEnabled,
            elevated, transitionProbe, distanceControl, centerRegionVisible, negativeControlUnchanged, strictlyBeyondEveryVolume;
        public float[] cameraLocalPosition, mistCenterLocalXZ, volumeBoundsCenter, volumeBoundsSize;
        public float centerErrorMeters, farDistance, shaderFarDistance, opacity, postExposure,
            actualHeightAboveGround, minimumVolumeBoundsDistance, highestVolumeBoundsY, maximumMistHeight, topFadeStart;
        public int auditedVolumeBounds, boundCoveredInstances;
        public int instancesBeforePrepare, mistInstances, explicitPrewarmHeightSamples, activeChunks, pendingChunks;
        public float settleSeconds;
        public RenderSample[] renders;
        public PixelDelta whole, upper, lower, middle, controlWhole, controlUpper, controlLower, controlMiddle;
    }
    [Serializable] public sealed class Report
    {
        public string state = "preparing", error = "", startedUtc = DateTime.UtcNow.ToString("o"), completedUtc;
        public string source = "Actual main Game camera: synchronous URP SingleCameraRequest OFF / original ON / OFF control. No art settings enhanced.";
        public string limitations = "Image-space sky change is allowed: nearby mist can overlay distant scenery. The negative control measures camera distance to the published conservative world AABB covering all cached volume layers; >14 m to that enclosing box proves >14 m to all contained mist, then actual ON/OFF images test absence of contribution. It does not reconstruct the depth of arbitrary changed pixels in other views. Exterior poses test relocation after streaming settles; the separate uncut walk validates continuous motion.";
        public string thresholds = "8-bit RGB: ground lower ROI or elevated middle ROI mean >=0.05 and >2-level pixels >=0.3%; upper ROI is informational, never a pass requirement. OFF control mean <=max(0.02, effect*0.05), >2 <=max(0.05%, effect*0.05). Negative control: every cached world AABB >14 m, whole-image mean <=0.02 and >2-level pixels <=0.05%. Same Unity frame, time, projection and view required.";
        public string roi = "Full width: upper y=80..100%; foreground y=4..70%; elevated horizontal view y=20..80%, bottom-origin coordinates. All raw PNGs remain unmodified.";
        public string verticalAssessment = "Actual 5 m and 8.5 m camera heights use the same open glade x/z and horizontal heading. Both must show local mist; maximum height and fade-start settings are recorded. Optional StartWithHeightEdge() adds an 11.5 m horizontal view to inspect the transition above the volume; its visibility is informational. The default seven poses do not directly sample the 10 m edge. A distant high-sky control separately verifies no remote veil.";
        public string outputDirectory;
        public bool passed, editorReleased, playModeRetained, globalFogEnabled, noLegacyMistRenderers, moonshaftsLimitedToNearField = true;
        public int width = 1920, height = 1080, legacyMistRenderers, moonshaftRenderers, completedPoses, requestedPoses;
        public string[] legacyMistPaths, moonshaftPaths;
        public float elapsedWallSeconds, elevated85To5DifferenceRatio, elevated115To85DifferenceRatio = -1;
        public List<PoseResult> poses = new List<PoseResult>();
    }

    sealed class Session : IDisposable
    {
        readonly Report report = new Report();
        MoonlitValley valley; MoonlitPresentation presentation; MoonlitAirDetails air;
        MoonlitWorldStreamer streamer; Camera camera; CharacterController collision;
        Material mist; MethodInfo prepare; RenderTexture target, oldTarget; Texture2D pixels;
        Vector3 oldPosition, oldViewPosition; Quaternion oldRotation, oldViewRotation;
        float oldAspect, savedOpacity; bool oldWalker, oldCollision, oldHelp, oldCursorVisible, saved, done;
        CursorLockMode oldCursor; int poseIndex = -1, poseFrame;
        double began, poseBegan;
        readonly string[] names;
        bool DistancePose => poseIndex == names.Length - 1;
        public Session(bool includeHeightEdge)
        {
            var poses = new List<string> { "creek", "flower-glade", "exterior-350", "exterior-470", "height-5m", "height-8_5m" };
            if (includeHeightEdge) poses.Add("height-11_5m-transition");
            poses.Add("beyond-14m-negative"); names = poses.ToArray(); report.requestedPoses = names.Length;
        }

        public string Begin()
        {
            began = EditorApplication.timeSinceStartup;
            report.outputDirectory = Output; Directory.CreateDirectory(Output);
            valley = UnityEngine.Object.FindFirstObjectByType<MoonlitValley>();
            presentation = valley ? valley.GetComponent<MoonlitPresentation>() : null;
            if (!presentation || !presentation.walker || !presentation.viewCamera)
                throw new InvalidOperationException("The valley's main camera and walker are not ready.");
            if (presentation.touring) throw new InvalidOperationException("Stop the presentation tour before running fixed-pose QA.");
            camera = presentation.viewCamera;
            if (camera.cameraType != CameraType.Game) throw new InvalidOperationException("The presentation camera must be a Game camera.");
            air = valley.GetComponent<MoonlitAirDetails>();
            streamer = valley.GetComponent<MoonlitWorldStreamer>();
            if (!air || !air.isActiveAndEnabled) throw new InvalidOperationException("No active MoonlitAirDetails component.");
            mist = Read<Material>("NearMistRuntimeMaterial");
            prepare = air.GetType().GetMethod("PrepareNearMist", new[] { typeof(Camera) });
            if (!mist || !mist.shader || mist.shader.name != ShaderName || !mist.HasProperty("_Opacity") || prepare == null)
                throw new InvalidOperationException("The new instanced near-mist runtime API is not compiled/initialized yet.");
            savedOpacity = mist.GetFloat("_Opacity");
            if (savedOpacity <= 0) throw new InvalidOperationException("The scene's actual near-mist opacity is zero. QA will not raise it.");
            collision = presentation.walker.GetComponent<CharacterController>();
            oldPosition = presentation.walker.transform.position; oldRotation = presentation.walker.transform.rotation;
            oldViewRotation = camera.transform.localRotation; oldViewPosition = camera.transform.localPosition;
            oldAspect = camera.aspect; oldTarget = camera.targetTexture;
            oldWalker = presentation.walker.enabled; oldCollision = collision && collision.enabled;
            oldHelp = presentation.showHelp; oldCursor = Cursor.lockState; oldCursorVisible = Cursor.visible; saved = true;
            presentation.walker.enabled = false; if (collision) collision.enabled = false;
            presentation.showHelp = false; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            camera.aspect = (float)report.width / report.height;
            target = new RenderTexture(report.width, report.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            { name = "Temporary same-frame near-mist QA", hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
            if (!target.Create()) throw new InvalidOperationException("Could not create the 1920x1080 QA target.");
            pixels = new Texture2D(report.width, report.height, TextureFormat.RGBA32, false, false)
            { hideFlags = HideFlags.HideAndDontSave };
            InspectFarFog();
            AssemblyReloadEvents.beforeAssemblyReload += Dispose;
            EditorApplication.playModeStateChanged += PlayChanged;
            EditorApplication.update += Tick;
            NextPose();
            return "Near-mist QA started: " + names.Length + " poses, " + (names.Length * 3) + " raw 1920x1080 PNGs, same-frame OFF/ON/OFF control, including actual 5 m / 8.5 m eye heights and a rigorously separated >14 m negative control; 150s timeout. Poll CheckMoonlitMist.Status(); wait for editorReleased=true. " + ReportPath;
        }

        void InspectFarFog()
        {
            var legacy = new List<string>(); var shafts = new List<string>();
            // Scene-root traversal includes generated DontSave objects and avoids prefab assets.
            for (int s = 0; s < SceneManager.sceneCount; s++) {
                var scene = SceneManager.GetSceneAt(s); if (!scene.isLoaded) continue;
                foreach (var root in scene.GetRootGameObjects()) foreach (var r in root.GetComponentsInChildren<Renderer>(true)) {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    foreach (var m in r.sharedMaterials) if (m && m.shader) {
                        string path = Hierarchy(r.transform);
                        if (m.shader.name == "Moonlit Bloom/Valley Mist" && !legacy.Contains(path)) legacy.Add(path);
                        if (m.shader.name == "Moonlit Bloom/Local Moonshaft" && !shafts.Contains(path)) {
                            shafts.Add(path);
                            report.moonshaftsLimitedToNearField &= m.HasProperty("_Reach") && m.GetFloat("_Reach") > 0 && m.GetFloat("_Reach") <= 14f;
                        }
                    }
                }
            }
            report.globalFogEnabled = RenderSettings.fog;
            report.legacyMistPaths = legacy.ToArray(); report.legacyMistRenderers = legacy.Count; report.noLegacyMistRenderers = legacy.Count == 0;
            report.moonshaftPaths = shafts.ToArray(); report.moonshaftRenderers = shafts.Count;
        }

        void NextPose()
        {
            poseIndex++;
            if (poseIndex >= names.Length) {
                report.passed = !report.globalFogEnabled && report.noLegacyMistRenderers && report.moonshaftsLimitedToNearField;
                foreach (var pose in report.poses) report.passed &= pose.passed;
                report.elevated85To5DifferenceRatio = (float)(report.poses[5].middle.meanAbsoluteRgb8 / Math.Max(.000001, report.poses[4].middle.meanAbsoluteRgb8));
                if (names.Length == 8) report.elevated115To85DifferenceRatio = (float)(report.poses[6].middle.meanAbsoluteRgb8 / Math.Max(.000001, report.poses[5].middle.meanAbsoluteRgb8));
                report.state = report.passed ? "passed" : "completed_with_failed_checks"; Finish(); return;
            }
            bool elevated = poseIndex >= 4;
            float z = elevated ? 181 : poseIndex == 0 ? 38 : poseIndex == 1 ? 167 : poseIndex == 2 ? 350 : 470;
            float x = elevated ? 185 : poseIndex == 1 ? 181 : valley.PathX(z);
            presentation.walker.transform.SetPositionAndRotation(
                valley.transform.TransformPoint(new Vector3(x, valley.Height(x, z) + 1.04f, z)), Quaternion.identity);
            camera.transform.localPosition = oldViewPosition;
            Vector3 look = poseIndex == 1
                ? valley.transform.TransformPoint(new Vector3(183, valley.Height(183, 185) + 1.6f, 185))
                : valley.transform.TransformPoint(new Vector3(valley.PathX(z + 20) + 2.5f, valley.Height(x, z) + 1.9f, z + 20));
            // A level-ish view retains sky at the top and the real near ground below.
            if (poseIndex != 1) look.y = camera.transform.position.y - .25f;
            Quaternion aim = Quaternion.LookRotation(look - camera.transform.position);
            presentation.walker.transform.rotation = Quaternion.Euler(0, aim.eulerAngles.y, 0);
            camera.transform.rotation = aim;
            if (elevated) {
                presentation.walker.transform.rotation = Quaternion.identity;
                camera.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                Vector3 localEye = valley.transform.InverseTransformPoint(camera.transform.position);
                float requestedHeight = poseIndex == 4 ? 5 : poseIndex == 5 ? 8.5f : 11.5f;
                float wantedLocalY = valley.Height(localEye.x, localEye.z) + requestedHeight;
                presentation.walker.transform.position += valley.transform.TransformVector(new Vector3(0, wantedLocalY - localEye.y, 0));
                if (DistancePose) {
                    // Use actual runtime cache geometry, not a guessed maximum terrain/volume height.
                    prepare.Invoke(air, new object[] { camera });
                    Bounds bounds = VolumeBounds(); float maxY = bounds.max.y;
                    var position = presentation.walker.transform.position;
                    position.y += maxY + 14.5f - camera.transform.position.y;
                    presentation.walker.transform.position = position;
                    camera.transform.rotation = Quaternion.LookRotation(new Vector3(0, .8f, .6f));
                }
            }
            if (presentation.datamosh) presentation.datamosh.RequestReset();
            Physics.SyncTransforms(); poseFrame = Time.frameCount; poseBegan = EditorApplication.timeSinceStartup;
            report.state = "settling_" + names[poseIndex]; Write();
        }

        void Tick()
        {
            if (done) return;
            try {
                if (!Application.isPlaying || !camera || !valley || !mist) throw new InvalidOperationException("Required play-mode objects disappeared.");
                double now = EditorApplication.timeSinceStartup;
                if (now - began > 150 || now - poseBegan > 30) throw new TimeoutException("Near-mist QA exceeded its 150s overall / 30s pose budget waiting for a settled pose.");
                if (now - poseBegan < .65 || Time.frameCount - poseFrame < 6) return;
                if (streamer && streamer.PendingChunkCount > 0) return;
                Vector3 local = valley.transform.InverseTransformPoint(camera.transform.position);
                if (!Ground(local, out _)) return;
                CapturePose(); NextPose();
            }
            catch (Exception e) { Fail(e.ToString()); }
        }

        void CapturePose()
        {
            var p = new PoseResult { name = names[poseIndex], exterior = poseIndex == 2 || poseIndex == 3,
                elevated = poseIndex >= 4, distanceControl = DistancePose, transitionProbe = poseIndex == 6 && !DistancePose,
                settleSeconds = (float)(EditorApplication.timeSinceStartup - poseBegan), fogEnabled = RenderSettings.fog,
                opacity = mist.GetFloat("_Opacity"), instancesBeforePrepare = Read<int>("NearMistInstanceCount") };
            if (Mathf.Abs(p.opacity - savedOpacity) > 1e-6f) throw new InvalidOperationException("Mist opacity changed during QA; refuse a mixed-settings comparison.");
            prepare.Invoke(air, new object[] { camera });
            p.explicitPrewarmHeightSamples = Read<int>("NearMistHeightSamplesLastUpdate");
            p.mistInstances = Read<int>("NearMistInstanceCount"); p.farDistance = Read<float>("NearMistFarDistance");
            p.shaderFarDistance = mist.HasProperty("_FarEnd") ? mist.GetFloat("_FarEnd") : -1;
            Vector2 center = Read<Vector2>("NearMistCenter"); p.mistCenterLocalXZ = new[] { center.x, center.y };
            Vector3 local = valley.transform.InverseTransformPoint(camera.transform.position); p.cameraLocalPosition = V(local);
            p.actualHeightAboveGround = local.y - valley.Height(local.x, local.z);
            Bounds bounds = VolumeBounds(); p.volumeBoundsCenter = V(bounds.center); p.volumeBoundsSize = V(bounds.size);
            p.minimumVolumeBoundsDistance = Vector3.Distance(camera.transform.position, bounds.ClosestPoint(camera.transform.position));
            p.highestVolumeBoundsY = bounds.max.y; p.auditedVolumeBounds = 1; p.boundCoveredInstances = p.mistInstances;
            p.maximumMistHeight = Read<float>("NearMistMaximumHeight"); p.topFadeStart = Read<float>("NearMistTopFadeStart");
            p.strictlyBeyondEveryVolume = p.boundCoveredInstances > 0 && p.minimumVolumeBoundsDistance > 14.001f;
            p.centerErrorMeters = Vector2.Distance(center, new Vector2(local.x, local.z));
            p.centerFollowsCamera = p.centerErrorMeters <= 2.84f && p.mistInstances > 0;
            p.groundRayHit = Ground(local, out RaycastHit floor); p.groundCollider = p.groundRayHit ? Hierarchy(floor.collider.transform) : "";
            p.activeChunks = streamer ? streamer.ActiveChunkCount : 0; p.pendingChunks = streamer ? streamer.PendingChunkCount : 0;
            var data = camera.GetComponent<UniversalAdditionalCameraData>(); p.antialiasing = data ? data.antialiasing.ToString() : "none";
            var grading = VolumeManager.instance.stack.GetComponent<ColorAdjustments>(); p.postExposure = grading != null ? grading.postExposure.value : 0;
            p.renders = new RenderSample[3];
            Color32[] off, on, control;
            try {
                // Warm the same destination once. Never yield between the three measured renders.
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                mist.SetFloat("_Opacity", 0); off = Render(p, 0, "off");
                mist.SetFloat("_Opacity", savedOpacity); on = Render(p, 1, "on");
                mist.SetFloat("_Opacity", 0); control = Render(p, 2, "off-control");
            }
            finally { if (mist) mist.SetFloat("_Opacity", savedOpacity); if (camera) camera.targetTexture = oldTarget; }
            p.whole = Delta(off, on, report.width, report.height, 0, 1);
            p.upper = Delta(off, on, report.width, report.height, .80f, 1);
            p.lower = Delta(off, on, report.width, report.height, .04f, .70f);
            p.middle = Delta(off, on, report.width, report.height, .20f, .80f);
            p.controlWhole = Delta(off, control, report.width, report.height, 0, 1);
            p.controlUpper = Delta(off, control, report.width, report.height, .80f, 1);
            p.controlLower = Delta(off, control, report.width, report.height, .04f, .70f);
            p.controlMiddle = Delta(off, control, report.width, report.height, .20f, .80f);
            p.sameFrameTimeAndProjection = Same(p.renders[0], p.renders[1]) && Same(p.renders[0], p.renders[2]);
            p.stableOffControl = Stable(p.controlWhole, p.whole) && Stable(p.controlLower, p.lower) && Stable(p.controlMiddle, p.middle);
            p.foregroundVisible = p.lower.meanAbsoluteRgb8 >= .05 && p.lower.percentOver2 >= .3;
            p.centerRegionVisible = p.middle.meanAbsoluteRgb8 >= .05 && p.middle.percentOver2 >= .3;
            p.upperRegionUnchanged = p.upper.meanAbsoluteRgb8 <= Math.Max(.02, p.lower.meanAbsoluteRgb8 * .10) && p.upper.percentOver2 <= .05;
            p.negativeControlUnchanged = p.whole.meanAbsoluteRgb8 <= .02 && p.whole.percentOver2 <= .05;
            bool visualCheck = p.distanceControl ? p.strictlyBeyondEveryVolume && p.negativeControlUnchanged : p.transitionProbe ? true
                : (p.elevated ? p.centerRegionVisible : p.foregroundVisible) && p.renders[1].mistDrawCalls > 0;
            p.passed = p.sameFrameTimeAndProjection && p.stableOffControl && visualCheck
                && p.centerFollowsCamera && p.groundRayHit && !p.fogEnabled && p.farDistance <= 14.001f && p.farDistance > 0
                && p.shaderFarDistance > 0 && p.shaderFarDistance <= 14.001f;
            if (!p.passed) {
                var why = new List<string>();
                if (!p.sameFrameTimeAndProjection) why.Add("time/view/projection changed between renders");
                if (!p.stableOffControl) why.Add("OFF control drift too large for causal attribution");
                if (!p.distanceControl && !p.transitionProbe && !(p.elevated ? p.centerRegionVisible : p.foregroundVisible)) why.Add("local mist difference below stated visibility threshold at this camera height");
                if (p.distanceControl && !p.strictlyBeyondEveryVolume) why.Add("negative-control camera is not independently proven >14 m from every cached volume");
                if (p.distanceControl && !p.negativeControlUnchanged) why.Add("distant negative-control image changed when local mist was enabled");
                if (!p.centerFollowsCamera) why.Add("mist cache did not follow camera");
                if (p.fogEnabled) why.Add("global RenderSettings.fog enabled");
                if (!p.distanceControl && !p.transitionProbe && p.renders[1].mistDrawCalls <= 0) why.Add("no near-mist draw submitted for ON request");
                if (p.farDistance <= 0 || p.farDistance > 14.001f) why.Add("runtime far distance is not bounded to 14 m");
                if (p.shaderFarDistance <= 0 || p.shaderFarDistance > 14.001f) why.Add("shader _FarEnd is not bounded to 14 m");
                p.failure = string.Join("; ", why);
            }
            report.poses.Add(p); report.completedPoses = report.poses.Count; Write();
        }

        Color32[] Render(PoseResult pose, int index, string mode)
        {
            var sample = new RenderSample { mode = mode, opacity = mist.GetFloat("_Opacity") };
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            sample.unityFrame = Time.frameCount; sample.unityTime = Time.time;
            Vector4 shaderTime = Shader.GetGlobalVector("_Time"); sample.shaderTime = new[] { shaderTime.x, shaderTime.y, shaderTime.z, shaderTime.w };
            sample.cameraPosition = V(camera.transform.position); sample.cameraEuler = V(camera.transform.eulerAngles);
            sample.projection = M(camera.projectionMatrix); sample.worldToCamera = M(camera.worldToCameraMatrix);
            sample.mistDrawCalls = Read<int>("NearMistDrawCallsLastCamera");
            sample.mistDrawInstances = Read<int>("NearMistLastDrawInstances");
            RenderTexture prior = RenderTexture.active;
            try { RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, report.width, report.height), 0, 0, false); }
            finally { RenderTexture.active = prior; }
            Color32[] result = pixels.GetPixels32();
            sample.image = Path.Combine(Output, pose.name + "-" + mode + ".png");
            File.WriteAllBytes(sample.image, pixels.EncodeToPNG()); pose.renders[index] = sample;
            return result;
        }

        bool Ground(Vector3 local, out RaycastHit hit) => Physics.Raycast(
            valley.transform.TransformPoint(new Vector3(local.x, valley.Height(local.x, local.z) + 5, local.z)),
            valley.transform.TransformDirection(Vector3.down), out hit, 10, ~(1 << 4), QueryTriggerInteraction.Ignore);
        Bounds VolumeBounds()
        {
            // This bound covers all three layers, independently of per-camera draw culling.
            // Distance to an enclosing box is a conservative lower bound to any contained point.
            Bounds bounds = Read<Bounds>("NearMistWorldBounds");
            if (Read<int>("NearMistInstanceCount") <= 0 || bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
                throw new InvalidOperationException("No live volume bounds available; no guessed-distance fallback.");
            return bounds;
        }
        T Read<T>(string property)
        {
            var info = air.GetType().GetProperty(property, BindingFlags.Instance | BindingFlags.Public);
            if (info == null) throw new MissingMemberException(air.GetType().Name, property);
            return (T)info.GetValue(air);
        }
        void PlayChanged(PlayModeStateChange state) { if (state == PlayModeStateChange.ExitingPlayMode) Fail("Play Mode stopped during QA."); }
        public void Fail(string error) { if (done) return; report.error = error; report.state = "failed"; Finish(); }
        public void Dispose() { if (!done) { report.state = "cancelled"; Finish(); } }
        void Finish()
        {
            if (done) return; done = true;
            EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= PlayChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            try {
                if (mist && saved) mist.SetFloat("_Opacity", savedOpacity);
                if (saved) {
                    if (collision) collision.enabled = false;
                    if (presentation && presentation.walker) {
                        presentation.walker.transform.SetPositionAndRotation(oldPosition, oldRotation);
                        presentation.walker.ResetMotion(Mathf.DeltaAngle(0, oldViewRotation.eulerAngles.x));
                        presentation.walker.enabled = oldWalker; presentation.showHelp = oldHelp;
                        if (presentation.datamosh) presentation.datamosh.RequestReset();
                    }
                    if (camera) { camera.transform.localPosition = oldViewPosition; camera.transform.localRotation = oldViewRotation; camera.aspect = oldAspect; camera.targetTexture = oldTarget; }
                    if (collision) collision.enabled = oldCollision;
                    Physics.SyncTransforms(); Cursor.lockState = oldCursor; Cursor.visible = oldCursorVisible;
                }
            }
            finally {
                if (target) { target.Release(); UnityEngine.Object.Destroy(target); }
                if (pixels) UnityEngine.Object.Destroy(pixels);
                report.editorReleased = true; report.playModeRetained = Application.isPlaying;
                report.completedUtc = DateTime.UtcNow.ToString("o"); report.elapsedWallSeconds = (float)(EditorApplication.timeSinceStartup - began);
                AppDomain.CurrentDomain.SetData(Key, null); Write();
            }
        }
        void Write() { Directory.CreateDirectory(Output); File.WriteAllText(ReportPath, Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented)); }
    }

    static bool Stable(PixelDelta control, PixelDelta effect) =>
        control.meanAbsoluteRgb8 <= Math.Max(.02, effect.meanAbsoluteRgb8 * .05) && control.percentOver2 <= Math.Max(.05, effect.percentOver2 * .05);
    static bool Same(RenderSample a, RenderSample b) => a.unityFrame == b.unityFrame && a.unityTime == b.unityTime
        && Equal(a.shaderTime, b.shaderTime) && Equal(a.projection, b.projection) && Equal(a.worldToCamera, b.worldToCamera);
    static bool Equal(float[] a, float[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-6f) return false; return true; }
    static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
    static float[] M(Matrix4x4 m) { var a = new float[16]; for (int i = 0; i < 16; i++) a[i] = m[i]; return a; }
    static string Hierarchy(Transform t) { string path = t.name; while (t.parent) { t = t.parent; path = t.name + "/" + path; } return path; }
    static PixelDelta Delta(Color32[] a, Color32[] b, int width, int height, float yMin, float yMax)
    {
        var d = new PixelDelta(); var histogram = new int[256]; long sum = 0; int over1 = 0, over2 = 0;
        int first = Mathf.FloorToInt(height * yMin) * width, end = Mathf.FloorToInt(height * yMax) * width;
        for (int i = first; i < end; i++) {
            int r = Math.Abs(a[i].r - b[i].r), g = Math.Abs(a[i].g - b[i].g), blue = Math.Abs(a[i].b - b[i].b);
            int max = Math.Max(r, Math.Max(g, blue)); histogram[max]++; sum += r + g + blue;
            if (max > 1) over1++; if (max > 2) over2++; d.maximumChannel8 = Math.Max(d.maximumChannel8, max);
        }
        d.pixels = end - first; d.meanAbsoluteRgb8 = sum / (3.0 * d.pixels);
        d.percentOver1 = over1 * 100.0 / d.pixels; d.percentOver2 = over2 * 100.0 / d.pixels;
        int cumulative = 0; bool got95 = false;
        for (int i = 0; i < histogram.Length; i++) { cumulative += histogram[i];
            if (!got95 && cumulative >= d.pixels * .95) { d.p95MaxChannel8 = i; got95 = true; }
            if (cumulative >= d.pixels * .99) { d.p99MaxChannel8 = i; break; }
        }
        return d;
    }
}
