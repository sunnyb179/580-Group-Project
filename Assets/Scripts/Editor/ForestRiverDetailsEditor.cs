using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ForestRiverDetailsEditor
{
    const string ScenePath = "Assets/Scenes/ForestDemo.unity";
    const string PrefabPath = "Assets/ForestRiverDetails/River Details.prefab";

    [MenuItem("Tools/ForestDemo/Place river plants and stones")]
    static void Place()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
            throw new InvalidOperationException("Open ForestDemo in Edit Mode.");
        var terrain = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<ForestTerrainWater>(true))
            .SingleOrDefault(candidate => candidate.CreekSurface &&
                candidate.CreekSurface.gameObject.scene == scene && candidate.GetComponent<ForestWindField>());
        if (!terrain) throw new InvalidOperationException("The open ForestDemo has no terrain with a saved creek and its shared wind field.");
        var field = terrain.GetComponent<ForestWindField>();
        var previous = terrain.transform.Find("River Details");
        if (previous)
        {
            SelectAndCheck(previous.gameObject, field);
            return;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab || prefab.GetComponentsInChildren<MeshRenderer>(true).Length != 384)
            throw new InvalidOperationException("Import the complete River Details prefab and mesh assets first.");
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Place ForestDemo river details");
        try
        {
            var details = (GameObject)PrefabUtility.InstantiatePrefab(prefab, terrain.transform);
            Undo.RegisterCreatedObjectUndo(details, "Place ForestDemo river details");
            PrefabUtility.UnpackPrefabInstance(details, PrefabUnpackMode.Completely, InteractionMode.UserAction);
            var grass = details.GetComponentInChildren<RiverbankGrass>(true);
            var serialized = new SerializedObject(grass);
            serialized.FindProperty("field").objectReferenceValue = field;
            serialized.ApplyModifiedProperties();
            SelectAndCheck(details, field);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("ForestDemo could not be saved.");
            Undo.CollapseUndoOperations(undo);
            Debug.Log("Saved 384 individually editable objects under Forest Terrain and Creek/River Details in ForestDemo.");
        }
        catch
        {
            Undo.RevertAllDownToGroup(undo);
            throw;
        }
    }

    static void SelectAndCheck(GameObject details, ForestWindField field)
    {
        var plants = details.GetComponentsInChildren<MeshFilter>(true);
        var renderers = details.GetComponentsInChildren<MeshRenderer>(true);
        var grass = details.GetComponentInChildren<RiverbankGrass>(true);
        if (plants.Length != 384 || renderers.Length != 384 ||
            plants.Any(p => !p.sharedMesh || !EditorUtility.IsPersistent(p.sharedMesh)) ||
            renderers.Any(r => !r.sharedMaterial) || !grass ||
            new SerializedObject(grass).FindProperty("field").objectReferenceValue != field)
            throw new InvalidOperationException("River Details has missing geometry, materials or its wind reference.");
        Selection.activeGameObject = details;
    }
}
