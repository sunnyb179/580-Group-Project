#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed partial class ForestTerrainWater
{
    [ContextMenu("Bake ground and creek in scene")]
    public void BakeLandscape()
    {
        if (Application.isPlaying || !surfaceShader || string.IsNullOrEmpty(gameObject.scene.path)) return;
        string directory = Path.GetDirectoryName(gameObject.scene.path).Replace('\\', '/');
        string name = gameObject.scene.name + " Landscape";
        string folder = directory + "/" + name;
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(directory, name);
        Clear();
        fittedBanks = true;
        BuildPreview(false);
        bool first = !authoredLandscape;
        if (first)
        {
            authoredLandscape = new GameObject("Forest Landscape").transform;
            authoredLandscape.SetParent(transform, false);
        }
        foreach (string label in new[] { "Ground", "Creek" })
        {
            Transform preview = generated.transform.Find(label);
            var mesh = preview.GetComponent<MeshFilter>().sharedMesh;
            string path = folder + "/" + label + ".asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!saved)
            {
                saved = Instantiate(mesh);
                saved.name = label;
                saved.hideFlags = HideFlags.None;
                AssetDatabase.CreateAsset(saved, path);
            }
            else
            {
                EditorUtility.CopySerialized(mesh, saved);
                saved.hideFlags = HideFlags.None;
                EditorUtility.SetDirty(saved);
            }
            var part = authoredLandscape.Find(label);
            if (!part)
            {
                part = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                part.SetParent(authoredLandscape, false);
            }
            var filter = part.GetComponent<MeshFilter>();
            filter.sharedMesh = saved;
            var renderer = part.GetComponent<MeshRenderer>();
            if (!renderer.sharedMaterial)
            {
                string materialPath = folder + "/" + label + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (!mat)
                {
                    mat = new Material(preview.GetComponent<MeshRenderer>().sharedMaterial) { name = label };
                    AssetDatabase.CreateAsset(mat, materialPath);
                }
                renderer.sharedMaterial = mat;
            }
            if (label == "Ground")
            {
                if (!part.TryGetComponent<MeshCollider>(out var collider)) collider = part.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = saved;
            }
            else
            {
                authoredCreek = filter;
                part.gameObject.layer = LayerMask.NameToLayer("Water");
            }
        }
        Clear();
        if (first) PlantForest(authoredLandscape, true);
        EditorUtility.SetDirty(this);
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
        AssetDatabase.SaveAssets();
    }

    [ContextMenu("Replace planted trees from seed")]
    private void ReplaceTrees()
    {
        if (Application.isPlaying || !authoredLandscape) return;
        var trees = authoredLandscape.Find("Trees");
        if (trees) Undo.DestroyObjectImmediate(trees.gameObject);
        PlantForest(authoredLandscape, true);
        Undo.RegisterCreatedObjectUndo(authoredLandscape.Find("Trees").gameObject, "Replant forest");
        EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
}
#endif
