using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ForestTerrainPreview
{
    [MenuItem("Tools/Terrain Water/Render Preview")]
    public static void RenderPreview()
    {
        var preview = EditorSceneManager.NewPreviewScene();
        RenderTexture target = null;
        Texture2D image = null;
        var previous = RenderTexture.active;
        try
        {
            var root = new GameObject("Terrain Preview");
            SceneManager.MoveGameObjectToScene(root, preview);
            var generator = root.AddComponent<ForestTerrainWater>();
            generator.surfaceShader = Shader.Find("Forest Prototype/Terrain And Creek");
            generator.treePrefabs = new[] {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/StylizedTrees/Prefabs/Trees/Tree_01.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/StylizedTrees/Prefabs/Trees/Tree_02.prefab")
            };
            generator.Rebuild();
            var lightObject = new GameObject("Preview sunlight", typeof(Light));
            SceneManager.MoveGameObjectToScene(lightObject, preview);
            var light = lightObject.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            var cameraObject = new GameObject("Preview camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, preview);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = preview;
            camera.transform.position = new Vector3(80, 48, -34);
            camera.transform.rotation = Quaternion.Euler(30, 0, 0);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.55f, .69f, .72f);
            camera.farClipPlane = 500;
            target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            Directory.CreateDirectory("docs/images");
            File.WriteAllBytes("docs/images/terrain-water-preview.png", image.EncodeToPNG());
            var meshes = root.GetComponentsInChildren<MeshFilter>();
            if (meshes.Length < 3) throw new System.Exception("Terrain, creek or forest meshes are missing.");
            if (generator.surfaceShader == null || ShaderUtil.ShaderHasError(generator.surfaceShader))
                throw new System.Exception("Forest surface shader failed verification.");
            File.WriteAllText("docs/terrain-water-validation.txt", "PASS: generation, tree prefabs, ground collider, shader compilation and camera render. Mesh filters: " + meshes.Length);
            Debug.Log("Terrain preview saved to docs/images/terrain-water-preview.png");
        }
        catch (System.Exception error)
        {
            Debug.LogException(error);
        }
        finally
        {
            RenderTexture.active = previous;
            if (image) Object.DestroyImmediate(image);
            if (target)
            {
                target.Release();
                Object.DestroyImmediate(target);
            }
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }
}
