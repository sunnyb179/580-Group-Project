using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class DatamoshTestSceneBuilder
{
    private const string SourceScene = "Assets/Scenes/ForestDemo.unity";
    private const string LabScene = "Assets/Scenes/Datamosh/DatamoshLab.unity";
    private const string SourceRenderer = "Assets/Settings/DatamoshRenderer.asset";
    private const string LabRenderer = "Assets/Settings/DatamoshLabRenderer.asset";
    private const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
    private const string CubeMaterialPath = "Assets/Datamoshing/DatamoshLabCube.mat";

    [MenuItem("Tools/Datamoshing/Create or Open Test Lab")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play mode before creating the test lab.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("Save the open scene edits before creating the test lab.");

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Datamoshing/RelativeMotion.shader");
        Shader surfaceShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Datamoshing/ForestSurfaceDatamosh.shader");
        UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (shader == null || surfaceShader == null || pipeline == null)
            throw new InvalidOperationException("The relative-motion shader, lab terrain shader and PC pipeline asset must be available first.");

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LabScene) == null && !AssetDatabase.CopyAsset(SourceScene, LabScene))
            throw new InvalidOperationException("Could not copy ForestDemo into the Datamosh test lab.");
        ScriptableRendererData renderer = PrepareRenderer(shader);
        int rendererIndex = AppendRenderer(pipeline, renderer);
        Scene scene = EditorSceneManager.OpenScene(LabScene, OpenSceneMode.Single);
        Camera camera = FindInScene<Camera>(scene);
        ForestWalk walk = FindInScene<ForestWalk>(scene);
        ForestTerrainWater terrain = FindInScene<ForestTerrainWater>(scene);
        if (camera == null || walk == null || terrain == null)
            throw new InvalidOperationException("The copied forest scene needs a camera, ForestWalk player and terrain.");
        terrain.surfaceShader = surfaceShader;
        terrain.Rebuild();

        UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
        cameraData.SetRenderer(rendererIndex);
        cameraData.renderType = CameraRenderType.Base;
        cameraData.antialiasing = AntialiasingMode.None;
        cameraData.requiresDepthTexture = true;
        camera.allowDynamicResolution = false;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (SpeedDatamosh legacy in root.GetComponentsInChildren<SpeedDatamosh>(true)) legacy.enabled = false;
            foreach (WindVisualization visualizer in root.GetComponentsInChildren<WindVisualization>(true))
                visualizer.gameObject.SetActive(false);
        }

        RelativeDatamosh effect = camera.GetComponent<RelativeDatamosh>();
        if (effect == null) effect = camera.gameObject.AddComponent<RelativeDatamosh>();
        GameObject host = FindRoot(scene, "Datamosh Test Bench");
        if (host == null) host = new GameObject("Datamosh Test Bench");
        DatamoshTestMotion motion = host.GetComponent<DatamoshTestMotion>();
        if (motion == null) motion = host.AddComponent<DatamoshTestMotion>();
        DatamoshTestBench bench = host.GetComponent<DatamoshTestBench>();
        if (bench == null) bench = host.AddComponent<DatamoshTestBench>();
        GameObject cube = PrepareCube(scene, camera);
        motion.effect = effect;
        motion.viewCamera = camera;
        motion.player = walk.transform;
        motion.manualController = walk;
        motion.collisionController = walk.GetComponent<CharacterController>();
        motion.movingObject = cube.transform;
        motion.windField = FindInScene<ForestWindField>(scene);
        bench.effect = effect;
        bench.motion = motion;

        EditorUtility.SetDirty(effect);
        EditorUtility.SetDirty(terrain);
        EditorUtility.SetDirty(motion);
        EditorUtility.SetDirty(bench);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, LabScene))
            throw new InvalidOperationException("Could not save DatamoshLab.");
        Selection.activeGameObject = host;
        Debug.Log($"DatamoshLab is ready. Renderer index {rendererIndex}; original scene and renderer are preserved.");
    }

    private static ScriptableRendererData PrepareRenderer(Shader shader)
    {
        ScriptableRendererData renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(LabRenderer);
        if (renderer == null)
        {
            if (!AssetDatabase.CopyAsset(SourceRenderer, LabRenderer))
                throw new InvalidOperationException("Could not copy the Datamosh renderer.");
            renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(LabRenderer);
        }
        for (int i = renderer.rendererFeatures.Count - 1; i >= 0; i--)
        {
            ScriptableRendererFeature feature = renderer.rendererFeatures[i];
            if (!(feature is FullScreenPassRendererFeature)) continue;
            renderer.rendererFeatures.RemoveAt(i);
            if (AssetDatabase.GetAssetPath(feature) == LabRenderer) UnityEngine.Object.DestroyImmediate(feature, true);
        }
        RelativeDatamoshFeature relative = null;
        foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
            if (feature is RelativeDatamoshFeature value) relative = value;
        if (relative == null)
        {
            relative = ScriptableObject.CreateInstance<RelativeDatamoshFeature>();
            relative.name = "Relative Datamosh";
            AssetDatabase.AddObjectToAsset(relative, renderer);
            renderer.rendererFeatures.Add(relative);
        }
        relative.shader = shader;
        relative.SetActive(true);
        renderer.SetDirty();
        EditorUtility.SetDirty(relative);
        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssetIfDirty(renderer);

        SerializedObject serialized = new SerializedObject(renderer);
        SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");
        map.arraySize = renderer.rendererFeatures.Count;
        for (int i = 0; i < map.arraySize; i++)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out string _, out long fileId);
            map.GetArrayElementAtIndex(i).longValue = fileId;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(renderer);
        return renderer;
    }

    private static int AppendRenderer(UniversalRenderPipelineAsset pipeline, ScriptableRendererData renderer)
    {
        SerializedObject serialized = new SerializedObject(pipeline);
        SerializedProperty list = serialized.FindProperty("m_RendererDataList");
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == renderer) return i;
        int index = list.arraySize;
        list.InsertArrayElementAtIndex(index);
        list.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(pipeline);
        return index;
    }

    private static GameObject PrepareCube(Scene scene, Camera camera)
    {
        GameObject cube = FindRoot(scene, "Motion Vector Test Cube");
        if (cube == null)
        {
            cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Motion Vector Test Cube";
            cube.transform.position = camera.transform.position + camera.transform.forward * 10f;
            cube.transform.localScale = Vector3.one * 1.4f;
        }
        Collider collider = cube.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(CubeMaterialPath);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("The URP Lit shader is unavailable.");
            material = new Material(shader) { name = "Datamosh Lab Cube" };
            material.SetColor("_BaseColor", new Color(1f, 0.46f, 0.12f));
            material.SetColor("_EmissionColor", new Color(0.24f, 0.07f, 0.015f));
            material.SetFloat("_Smoothness", 0.25f);
            material.EnableKeyword("_EMISSION");
            material.SetShaderPassEnabled("MotionVectors", true);
            AssetDatabase.CreateAsset(material, CubeMaterialPath);
        }
        MeshRenderer renderer = cube.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
        cube.SetActive(false);
        return cube;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null) return component;
        }
        return null;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
