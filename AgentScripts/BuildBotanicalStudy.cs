using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>Explicit Editor builder. Writes only the dedicated study scene/assets and its inspection report.</summary>
public static class BuildBotanicalStudy
{
    public const string ScenePath = "Assets/MoonlitBloom/Studies/BotanicalStudy.unity";
    const string Folder = "Assets/MoonlitBloom/Studies";
    const string RootName = "Botanical Study";
    const string CameraName = "Study Camera";
    static readonly string[] Names = { "Moon lily", "Velvet cup", "Double daisy", "Bell spire" };
    static readonly string[] ModelNames = { "Lily", "VelvetCup", "DoubleDaisy", "BellSpire" };
    static readonly float[] TargetHeights = { 1.50f, 1.10f, .85f, 1.80f };
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    [Serializable] public sealed class Measurement
    {
        public string species, sourceMesh, sourceAssetPath, studyAssetPath, crownDefinition, visualReview;
        public int speciesIndex, vertices, triangles, subMeshes, invalidPositions, invalidNormals, nonUnitNormals;
        public int degenerateTriangles, oppositeWindingTriangles, petalVertices;
        public bool normalCountMatches, normalsValid, hasUV0, hasSemanticUV1, hasVertexColors, heightWithinTwoPercent;
        public float targetHeightM, rawHeightM, widthXM, depthZM, petalWidthXM, petalDepthZM, petalHeightM;
        public float petalWidthToPlantHeight, heightErrorPercent, originalBoundsHeightM, rootYOffsetM;
    }

    public static string Build()
    {
        RequireStopped();
        RejectUnsavedOtherScenes();
        EnsureFolder(Folder); EnsureFolder(Folder + "/StudyMeshes"); EnsureFolder(Folder + "/Materials");
        // Read persistent references before switching scenes; the original scene is never saved or edited here.
        var existing = UnityEngine.Object.FindFirstObjectByType<MoonlitFlowerLibrary>();
        Material sourceMaterial = existing && existing.botanicalMaterial && AssetDatabase.Contains(existing.botanicalMaterial)
            ? existing.botanicalMaterial : AssetDatabase.LoadAssetAtPath<Material>("Assets/MoonlitBloom/Materials/Silken Botanical Flowers.mat");
        Mesh[] overrides = ReadOverrides(existing);
        for (int species = 0; species < 4; species++) for (int lod = 0; lod < 3; lod++)
        {
            string path = "Assets/MoonlitBloom/Art/Models/BotanicalV3/" + ModelNames[species] + "_LOD" + lod + ".fbx";
            if (File.Exists(path))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null && (!importer.isReadable || importer.importNormals != ModelImporterNormals.Import
                    || importer.importTangents != ModelImporterTangents.CalculateMikk))
                {
                    importer.isReadable = true;
                    importer.importNormals = ModelImporterNormals.Import;
                    importer.importTangents = ModelImporterTangents.CalculateMikk;
                    importer.SaveAndReimport();
                }
                Mesh[] imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Where(m => m.vertexCount > 0).ToArray();
                if (imported.Length != 1) throw new InvalidOperationException("Expected one complete mesh in " + path + ", found " + imported.Length + ".");
                overrides[species * 3 + lod] = imported[0];
            }
        }
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var root = new GameObject(RootName);
        var plants = new GameObject("Specimens — native scale, ground y=0"); plants.transform.SetParent(root.transform, false);
        Material botanical = StudyMaterial(sourceMaterial, "Botanical Neutral", "Moonlit Bloom/Botanical");
        botanical.SetColor("_BaseColor", Color.white);
        if (botanical.HasProperty("_SwayAmount")) botanical.SetFloat("_SwayAmount", 0);
        if (botanical.HasProperty("_AmbientLift")) botanical.SetFloat("_AmbientLift", 0);
        EditorUtility.SetDirty(botanical);

        var temporary = new GameObject("Temporary library snapshot") { hideFlags = HideFlags.HideAndDontSave };
        temporary.SetActive(false);
        var library = temporary.AddComponent<MoonlitFlowerLibrary>(); library.botanicalMaterial = botanical;
        var librarySettings = new SerializedObject(library);
        SerializedProperty authored = librarySettings.FindProperty("authoredMeshes");
        if (authored != null)
        {
            authored.arraySize = 12;
            for (int i = 0; i < 12; i++) authored.GetArrayElementAtIndex(i).objectReferenceValue = overrides[i];
            librarySettings.ApplyModifiedPropertiesWithoutUndo();
        }
        var measurements = new List<Measurement>(4);
        var actors = new List<GameObject>(4);
        try
        {
            library.EnsureBuilt();
            float nextX = 0;
            for (int species = 0; species < 4; species++)
            {
                Mesh source = library.GetMesh(species, 0);
                if (!source) throw new InvalidOperationException("Library LOD0 is missing: " + Names[species]);
                string meshPath = Folder + "/StudyMeshes/" + ModelNames[species] + "_StudyMesh_LOD0.asset";
                Measurement row = Measure(source, species, meshPath);
                // Inspect the actual imported mesh that the meadow renders. CopySerialized on an
                // already-rendered Mesh can leave a stale native GPU buffer during repeated studies.
                Mesh saved = AssetDatabase.Contains(source) ? source : SaveMeshSnapshot(source, meshPath);
                row.studyAssetPath=AssetDatabase.GetAssetPath(saved);
                var actor = new GameObject("Specimen " + species + " — " + Names[species]);
                actor.transform.SetParent(plants.transform, false);
                actor.transform.localPosition = new Vector3(nextX - saved.bounds.min.x, 0, 0);
                var model = new GameObject("LOD0 — scale 1,1,1"); model.transform.SetParent(actor.transform, false);
                model.transform.localPosition = new Vector3(0, row.rootYOffsetM, 0);
                model.AddComponent<MeshFilter>().sharedMesh = saved;
                var renderer = model.AddComponent<MeshRenderer>(); renderer.sharedMaterial = botanical;
                renderer.shadowCastingMode = ShadowCastingMode.TwoSided; renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                nextX += row.widthXM + .48f;
                measurements.Add(row); actors.Add(actor);
            }
            float center = (nextX - .48f) * .5f;
            // Front is Unity +Z for the Blender -Y authored view; positive world X appears screen-left.
            foreach (var actor in actors)
            {
                Vector3 position = actor.transform.localPosition;
                var body = actor.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                position.x = -(position.x + body.center.x - center) - body.center.x;
                actor.transform.localPosition = position;
            }
        }
        finally
        {
            // Snapshot assets are independent clones, never stored in the library's runtime ownership array.
            library.Clear(); UnityEngine.Object.DestroyImmediate(temporary);
        }
        Material floor = StudyMaterial(null, "Neutral Ground", "Universal Render Pipeline/Lit");
        floor.SetColor("_BaseColor", new Color(.27f, .31f, .31f)); floor.SetFloat("_Smoothness", .15f);
        EditorUtility.SetDirty(floor);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Neutral ground — y=0";
        ground.transform.SetParent(root.transform, false); ground.transform.localPosition = new Vector3(0, -.006f, 0);
        ground.transform.localScale = new Vector3(12, 1, 12);
        UnityEngine.Object.DestroyImmediate(ground.GetComponent<Collider>());
        var groundRenderer = ground.GetComponent<MeshRenderer>(); groundRenderer.sharedMaterial = floor;
        groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
        AddLighting(root.transform); AddGrade(root.transform); AddScale(root.transform, actors);
        var cameraObject = new GameObject(CameraName); cameraObject.transform.SetParent(root.transform, false);
        var camera = cameraObject.AddComponent<Camera>(); cameraObject.tag = "MainCamera";
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.25f, .31f, .32f);
        camera.allowHDR = true; camera.allowMSAA = true; camera.nearClipPlane = .03f; camera.farClipPlane = 50;
        camera.aspect = 16f / 9f;
        var cameraData = camera.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = true; cameraData.renderShadows = true;
        cameraData.antialiasing = AntialiasingMode.None; cameraData.stopNaN = false; cameraData.dithering = false;
        cameraData.volumeLayerMask = 1; cameraData.volumeTrigger = camera.transform;
        string rendererSelection = SelectForwardRenderer(cameraData);
        FrameView(camera, BoundsOf(actors), Vector3.forward, true);
        foreach (string guid in AssetDatabase.FindAssets("", new[] { Folder }))
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            if (asset) AssetDatabase.SaveAssetIfDirty(asset);
        }
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save the study scene.");
        WriteReport(measurements);
        return "Saved " + ScenePath + ". " + rendererSelection + ". " + string.Join(" | ", measurements.Select(ShortMeasurement));
    }

    public static string AllFamily() => SelectView(-1, "front");
    public static string LilyFront() => SelectView(0, "front");
    public static string LilySide() => SelectView(0, "side");
    public static string LilyThreeQuarter() => SelectView(0, "three-quarter");
    public static string CupThreeQuarter() => SelectView(1, "three-quarter");
    public static string DaisyThreeQuarter() => SelectView(2, "three-quarter");
    public static string BellThreeQuarter() => SelectView(3, "three-quarter");
    public static string LilyCrown() => SelectCrown(0);
    public static string CupCrown() => SelectCrown(1);
    public static string DaisyCrown() => SelectCrown(2);

    public static string InspectPipeline()
    {
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (!pipeline) return "Active pipeline is not URP.";
        var data = new SerializedObject(pipeline); var list = data.FindProperty("m_RendererDataList");
        var result = new StringBuilder(pipeline.name + "; additionalLights=" + data.FindProperty("m_AdditionalLightsRenderingMode").intValue);
        for (int i = 0; i < list.arraySize; i++)
        {
            var renderer = list.GetArrayElementAtIndex(i).objectReferenceValue;
            if (!renderer) continue;
            var mode = new SerializedObject(renderer).FindProperty("m_RenderingMode");
            result.Append(" | ").Append(i).Append(": ").Append(renderer.name).Append(" mode=").Append(mode != null ? mode.intValue : -1);
        }
        return result.ToString();
    }

    static string SelectForwardRenderer(UniversalAdditionalCameraData cameraData)
    {
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (!pipeline) throw new InvalidOperationException("The botanical study requires the existing URP pipeline.");
        var settings = new SerializedObject(pipeline); var list = settings.FindProperty("m_RendererDataList");
        int selected = -1, bestScore = int.MaxValue, selectedMode = -1;
        string selectedName = "";
        for (int i = 0; i < list.arraySize; i++)
        {
            var renderer = list.GetArrayElementAtIndex(i).objectReferenceValue;
            if (!renderer) continue;
            var mode = new SerializedObject(renderer).FindProperty("m_RenderingMode");
            if (mode == null || (mode.intValue != 0 && mode.intValue != 2)) continue;
            int score = (mode.intValue == 0 ? 0 : 100) + i;
            if (renderer.name.IndexOf("Datamosh", StringComparison.OrdinalIgnoreCase) >= 0) score += 1000;
            if (score >= bestScore) continue;
            selected = i; selectedName = renderer.name; selectedMode = mode.intValue; bestScore = score;
        }
        if (selected < 0) throw new InvalidOperationException("No existing Forward/Forward+ renderer is registered; the builder will not alter the global pipeline.");
        cameraData.SetRenderer(selected);
        return "Study camera renderer=" + selectedName + " index=" + selected + " mode=" + (selectedMode == 0 ? "Forward" : "Forward+");
    }

    public static string Inspect()
    {
        Scene scene = RequireStudy();
        var rows = new List<Measurement>(4);
        for (int species = 0; species < 4; species++)
        {
            var actor = FindSpecimen(scene, species);
            var filter = actor.GetComponentInChildren<MeshFilter>(true);
            if (!filter || !filter.sharedMesh) throw new InvalidOperationException("Missing specimen mesh " + species);
            rows.Add(Measure(filter.sharedMesh, species, AssetDatabase.GetAssetPath(filter.sharedMesh)));
        }
        return WriteReport(rows);
    }

    static string SelectView(int species, string view)
    {
        Scene scene = RequireStudy(); var shown = new List<GameObject>(4);
        for (int i = 0; i < 4; i++) { var actor = FindSpecimen(scene, i); actor.SetActive(species < 0 || species == i); if (actor.activeSelf) shown.Add(actor); }
        GameObject scale = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
            .First(t => t.name == "Metric reference").gameObject;
        scale.SetActive(species < 0);
        Camera camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).First(c => c.name == CameraName);
        camera.aspect=species<0?16f/9f:5f/7f;
        Vector3 direction = view == "side" ? Vector3.right : view == "three-quarter" ? new Vector3(.65f, .28f, 1) : Vector3.forward;
        SelectForwardRenderer(camera.GetUniversalAdditionalCameraData());
        FrameView(camera, BoundsOf(shown), direction, view != "three-quarter");
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return (species < 0 ? "All four native-scale LOD0 plants" : Names[species]) + " / " + view + "; saved camera in " + ScenePath;
    }

    static string SelectCrown(int species)
    {
        SelectView(species,"three-quarter");
        Scene scene=RequireStudy();var actor=FindSpecimen(scene,species);
        var filter=actor.GetComponentInChildren<MeshFilter>();var m=filter.sharedMesh;var p=m.vertices;var uv=m.uv2;
        Bounds b=default;bool first=true;
        for(int i=0;i<p.Length;i++)if(uv[i].x>.5f&&uv[i].x<1.5f&&p[i].y>TargetHeights[species]*.72f){
            Vector3 v=filter.transform.TransformPoint(p[i]);if(first){b=new Bounds(v,Vector3.zero);first=false;}else b.Encapsulate(v);
        }
        Camera camera=UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c=>c.name==CameraName);
        camera.aspect=1;FrameView(camera,b,new Vector3(.35f,.5f,1),false);
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        return Names[species]+" crown, square camera aspect 1; capture at equal width and height.";
    }

    static void FrameView(Camera camera, Bounds bounds, Vector3 direction, bool orthographic)
    {
        Vector3 target = bounds.center + Vector3.up * .035f;
        camera.transform.position = target + direction.normalized * 6;
        camera.transform.LookAt(target); camera.orthographic = orthographic; camera.fieldOfView = 30;
        float right = 0, up = 0, depth = 0;
        for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
        {
            Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)) - target;
            right = Mathf.Max(right, Mathf.Abs(Vector3.Dot(corner, camera.transform.right)));
            up = Mathf.Max(up, Mathf.Abs(Vector3.Dot(corner, camera.transform.up)));
            depth = Mathf.Max(depth, Mathf.Abs(Vector3.Dot(corner, camera.transform.forward)));
        }
        float halfHeight = Mathf.Max(up + .12f, (right + .12f) / camera.aspect) * 1.10f;
        if (orthographic) camera.orthographicSize = halfHeight;
        else camera.transform.position = target + direction.normalized * (halfHeight / Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) + depth);
    }

    static void AddLighting(Transform root)
    {
        RenderSettings.fog = false; RenderSettings.skybox = null; RenderSettings.reflectionIntensity = 0;
        // Flat ambient color is serialized with this scene and remains reproducible after reopening it.
        RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.40f, .40f, .40f);
        var sh = new SphericalHarmonicsL2(); sh.AddAmbientLight(new Color(.40f, .40f, .40f).linear); RenderSettings.ambientProbe = sh;
        var keyObject = new GameObject("Neutral soft key"); keyObject.transform.SetParent(root, false);
        keyObject.transform.rotation = Quaternion.Euler(38, 145, 0);
        var key = keyObject.AddComponent<Light>(); key.type = LightType.Directional; key.color = Color.white; key.intensity = 1.25f;
        key.shadows = LightShadows.Soft; key.shadowStrength = .72f; key.shadowBias = .025f; key.shadowNormalBias = .04f;
        RenderSettings.sun = key;
        var fillObject = new GameObject("Neutral soft fill"); fillObject.transform.SetParent(root, false);
        fillObject.transform.position = new Vector3(2.5f, 2.2f, 3);
        var fill = fillObject.AddComponent<Light>(); fill.type = LightType.Point; fill.color = Color.white;
        fill.intensity = 7.5f; fill.range = 16; fill.shadows = LightShadows.None;
    }

    static void AddGrade(Transform root)
    {
        string path = Folder + "/Materials/StudyGrade.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
        foreach (var component in profile.components) component.active = false;
        T Override<T>() where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var component)) { component = profile.Add<T>(true); AssetDatabase.AddObjectToAsset(component, profile); }
            component.active = true; return component;
        }
        Override<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var color = Override<ColorAdjustments>(); color.postExposure.Override(0); color.contrast.Override(0);
        color.saturation.Override(0); color.hueShift.Override(0); color.colorFilter.Override(Color.white);
        var white = Override<WhiteBalance>(); white.temperature.Override(0); white.tint.Override(0);
        Override<Bloom>().intensity.Override(0); Override<Vignette>().intensity.Override(0);
        Override<ChromaticAberration>().intensity.Override(0); Override<FilmGrain>().intensity.Override(0);
        Override<DepthOfField>().mode.Override(DepthOfFieldMode.Off); Override<MotionBlur>().intensity.Override(0);
        var volumeObject = new GameObject("Study ACES — exposure 0, no beauty effects"); volumeObject.transform.SetParent(root, false);
        var volume = volumeObject.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 10000; volume.sharedProfile = profile;
        EditorUtility.SetDirty(profile);
    }

    static void AddScale(Transform root, List<GameObject> actors)
    {
        Bounds bounds = BoundsOf(actors); var scale = new GameObject("Metric reference"); scale.transform.SetParent(root, false);
        Material material = StudyMaterial(null, "Metric Lines", "Universal Render Pipeline/Unlit");
        material.SetColor("_BaseColor", new Color(.31f, .39f, .39f)); EditorUtility.SetDirty(material);
        float x = bounds.min.x - .17f;
        void Bar(string label, Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = label; go.transform.SetParent(scale.transform, false);
            go.transform.localPosition = position; go.transform.localScale = size; UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var renderer = go.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
        }
        Bar("0–2 metre height ruler", new Vector3(x, 1, 0), new Vector3(.006f, 2, .006f));
        for (int i = 0; i <= 8; i++) Bar((i * .25f).ToString("0.00", Invariant) + " m", new Vector3(x + .035f, i * .25f, 0), new Vector3(.07f, .005f, .006f));
    }

    static Measurement Measure(Mesh mesh, int species, string studyPath)
    {
        Vector3[] points = mesh.vertices, normals = mesh.normals;
        var semantics = new List<Vector2>(); mesh.GetUVs(1, semantics);
        if (points.Length == 0) throw new InvalidOperationException("Empty botanical mesh.");
        var raw = new Bounds(points[0], Vector3.zero); var petal = new Bounds(); bool hasPetal = false;
        var m = new Measurement { species = Names[species], speciesIndex = species, sourceMesh = mesh.name,
            sourceAssetPath = AssetDatabase.GetAssetPath(mesh), studyAssetPath = studyPath, targetHeightM = TargetHeights[species],
            vertices = points.Length, subMeshes = mesh.subMeshCount, normalCountMatches = normals.Length == points.Length,
            hasUV0 = mesh.uv.Length == points.Length, hasSemanticUV1 = semantics.Count == points.Length,
            hasVertexColors = mesh.colors.Length == points.Length, originalBoundsHeightM = mesh.bounds.size.y,
            crownDefinition = "Union of actual petal vertices marked UV1.x=1; Bell spire includes every bell. No padding or transform scaling.",
            visualReview = "Concept gives total height, not numeric crown width. Compare silhouette, petal recurve/overlap/thickness, stem bend, leaves and buds in front/side/three-quarter; numeric validity is not visual approval." };
        for (int i = 0; i < points.Length; i++)
        {
            if (!Finite(points[i])) { m.invalidPositions++; continue; }
            raw.Encapsulate(points[i]);
            if (i >= normals.Length || !Finite(normals[i]) || normals[i].sqrMagnitude < 1e-10f) m.invalidNormals++;
            else if (Mathf.Abs(normals[i].magnitude - 1) > .02f) m.nonUnitNormals++;
            if (semantics.Count == points.Length && Mathf.Abs(semantics[i].x - 1) < .15f)
            {
                if (!hasPetal) { petal = new Bounds(points[i], Vector3.zero); hasPetal = true; } else petal.Encapsulate(points[i]);
                m.petalVertices++;
            }
        }
        int[] triangles = mesh.triangles; m.triangles = triangles.Length / 3;
        for (int i = 0; i + 2 < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
            Vector3 cross = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
            if (cross.sqrMagnitude < 1e-14f) { m.degenerateTriangles++; continue; }
            if (m.normalCountMatches && Vector3.Dot(cross, normals[a] + normals[b] + normals[c]) < -1e-10f) m.oppositeWindingTriangles++;
        }
        m.rawHeightM = raw.size.y; m.widthXM = raw.size.x; m.depthZM = raw.size.z; m.rootYOffsetM = -raw.min.y;
        m.petalWidthXM = hasPetal ? petal.size.x : -1; m.petalDepthZM = hasPetal ? petal.size.z : -1;
        m.petalHeightM = hasPetal ? petal.size.y : -1; m.petalWidthToPlantHeight = hasPetal ? petal.size.x / Mathf.Max(.001f, raw.size.y) : -1;
        m.heightErrorPercent = (raw.size.y / TargetHeights[species] - 1) * 100;
        m.heightWithinTwoPercent = Mathf.Abs(m.heightErrorPercent) <= 2;
        m.normalsValid = m.normalCountMatches && m.invalidNormals == 0 && m.nonUnitNormals == 0;
        return m;
    }

    static string WriteReport(List<Measurement> rows)
    {
        string json = "{\n  \"scene\": \"" + ScenePath + "\",\n  \"exposureEV\": 0,\n  \"tonemapping\": \"ACES\",\n  \"plants\": [\n"
            + string.Join(",\n", rows.Select(row => JsonUtility.ToJson(row, true))) + "\n  ]\n}\n";
        string path = Folder + "/BotanicalMeasurements.json"; File.WriteAllText(path, json, new UTF8Encoding(false));
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        string output = "output/moonlit-bloom/botanical-study"; Directory.CreateDirectory(output);
        File.WriteAllText(output + "/measurements.json", json, new UTF8Encoding(false));
        var text = new StringBuilder("# Botanical Study 实测\n\n同一地面 y=0，模型不缩放，固定 ACES / EV 0，中性白光，无风、夜间抬亮、Bloom 或景深。\n\n");
        text.AppendLine("| 单株 | 实高 / 设定高 m | 全株宽×深 m | 花瓣区域宽×深 m | 冠宽/株高 | 法线 | 三角形 |");
        text.AppendLine("|---|---:|---:|---:|---:|---|---:|");
        foreach (var r in rows) text.AppendLine(string.Format(Invariant, "| {0} | {1:F3} / {2:F2} | {3:F3} × {4:F3} | {5:F3} × {6:F3} | {7:F3} | {8} | {9} |",
            r.species, r.rawHeightM, r.targetHeightM, r.widthXM, r.depthZM, r.petalWidthXM, r.petalDepthZM, r.petalWidthToPlantHeight, r.normalsValid ? "有效" : "需修复", r.triangles));
        text.AppendLine("\n尺寸从真实顶点计算，忽略用于风动画裁剪的 bounds 扩张。冠幅是 UV1.x=1 的花瓣顶点合集；铃穗包括所有花铃，缺少语义 UV 时显示 -1。设定图仅给总高，冠幅没有数值标准，因此不凭尺寸或法线有效宣称美术通过。");
        text.AppendLine("验收分别观察正视、侧视和三分之四视图：六瓣百合的反卷和重叠、杯花圆润花瓣、雏菊双层轮廓、铃穗弯茎与下垂方向，以及叶片、侧芽、花苞。场景主相机保存于独立研究 scene。");
        File.WriteAllText(output + "/measurements.md", text.ToString(), new UTF8Encoding(false));
        return json;
    }

    static Mesh[] ReadOverrides(MoonlitFlowerLibrary library)
    {
        var result = new Mesh[12]; if (!library) return result;
        var property = new SerializedObject(library).FindProperty("authoredMeshes");
        if (property != null) for (int i = 0; i < Mathf.Min(12, property.arraySize); i++) result[i] = property.GetArrayElementAtIndex(i).objectReferenceValue as Mesh;
        return result;
    }
    static Mesh SaveMeshSnapshot(Mesh source, string path)
    {
        Mesh copy = UnityEngine.Object.Instantiate(source); copy.name = Path.GetFileNameWithoutExtension(path); copy.hideFlags = HideFlags.None;
        copy.RecalculateBounds(); // Remove wind-culling padding, retain every vertex and authored normal.
        Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!saved) { AssetDatabase.CreateAsset(copy, path); saved = copy; }
        else { saved.Clear(); EditorUtility.CopySerialized(copy, saved); saved.UploadMeshData(false); UnityEngine.Object.DestroyImmediate(copy); EditorUtility.SetDirty(saved); }
        return saved;
    }
    static Material StudyMaterial(Material source, string name, string shaderName)
    {
        Shader shader = source ? source.shader : Shader.Find(shaderName); if (!shader) throw new InvalidOperationException("Missing shader " + shaderName);
        string path = Folder + "/Materials/" + name + ".mat"; var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) { material = source ? new Material(source) : new Material(shader); material.name = name; AssetDatabase.CreateAsset(material, path); }
        else if (source) { material.CopyPropertiesFromMaterial(source); material.shader = shader; }
        material.enableInstancing = true; EditorUtility.SetDirty(material); return material;
    }
    static Bounds BoundsOf(IEnumerable<GameObject> actors)
    {
        Bounds bounds = default; bool first = true;
        foreach (var actor in actors) foreach (var renderer in actor.GetComponentsInChildren<MeshRenderer>(true))
        { if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds); }
        return bounds;
    }
    static GameObject FindSpecimen(Scene scene, int species) => scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<Transform>(true)).First(t => t.name.StartsWith("Specimen " + species + " — ", StringComparison.Ordinal)).gameObject;
    static bool Finite(Vector3 v) => !float.IsNaN(v.x) && !float.IsInfinity(v.x) && !float.IsNaN(v.y) && !float.IsInfinity(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    static string ShortMeasurement(Measurement row) => string.Format(Invariant, "{0}: H {1:F3} m, petals {2:F3}×{3:F3} m, normals {4}", row.species, row.rawHeightM, row.petalWidthXM, row.petalDepthZM, row.normalsValid);
    static void RequireStopped() { if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode before authoring the study."); }
    static Scene RequireStudy() { RequireStopped(); Scene scene = SceneManager.GetActiveScene(); if (scene.path != ScenePath) throw new InvalidOperationException("Run BuildBotanicalStudy.Build or open " + ScenePath + " first."); return scene; }
    static void RejectUnsavedOtherScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++) { Scene scene = SceneManager.GetSceneAt(i); if (scene.isDirty && scene.path != ScenePath) throw new InvalidOperationException("Save your existing scene before switching to the study: " + scene.path); }
    }
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
