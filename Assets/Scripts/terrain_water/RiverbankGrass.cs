using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RiverbankGrass : MonoBehaviour
{
    [SerializeField] private ForestWindField field;
    [SerializeField] private GameObject grassPrefab;
    [SerializeField] private Transform spawn;
    [SerializeField] private Transform patches;
    [SerializeField, Min(1)] private int clumpsPerPatch = 9;
    private readonly List<Transform> clumps = new();
    private readonly List<Quaternion> rest = new();

    private void OnEnable()
    {
        clumps.Clear();
        rest.Clear();
        if (!patches) return;
        foreach (Transform patch in patches)
        foreach (Transform clump in patch)
        {
            clumps.Add(clump);
            rest.Add(clump.localRotation);
        }
    }

    private void LateUpdate()
    {
        if (!field || !field.IsReady) return;
        for (int i = 0; i < clumps.Count; i++)
        {
            Transform clump = clumps[i];
            if (!clump) continue;
            Vector3 p = clump.position;
            Vector2 wind = field.SampleWind(new Vector2(p.x, p.z));
            float flex = 1.45f + .65f * Mathf.Sin(field.SimulationTime * 3f + p.x * .6f + p.z * .8f);
            Vector2 tilt = Vector2.ClampMagnitude(wind * flex, 26f);
            clump.rotation = Quaternion.Euler(tilt.y, 0f, -tilt.x) * clump.parent.rotation * rest[i];
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Replant riverbank patches")]
    public void Plant()
    {
        if (Application.isPlaying || !field || !grassPrefab || !spawn) return;
        if (patches) UnityEditor.Undo.DestroyObjectImmediate(patches.gameObject);
        patches = new GameObject("Riverbank Grass").transform;
        patches.SetParent(transform, false);
        var terrain = field.Terrain;
        var random = new System.Random(terrain.seed);
        var start = terrain.transform.InverseTransformPoint(spawn.position);
        float spawnSide = Mathf.Sign(start.x - terrain.CreekX(start.z));
        void Patch(string label, float startZ, float side, int count, float length)
        {
            var patch = new GameObject(label).transform;
            patch.SetParent(patches, false);
            for (int i = 0; i < count; i++)
            {
                float z = startZ + (float)random.NextDouble() * length;
                float x = terrain.CreekX(z) + side * (terrain.HalfWidth(z) + 1.45f + (float)random.NextDouble() * 2.1f);
                var pivot = new GameObject("Grass clump").transform;
                pivot.SetParent(patch, false);
                pivot.position = terrain.transform.TransformPoint(new Vector3(x, terrain.Height(x,z) - .035f, z));
                var plant = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(grassPrefab, pivot);
                plant.transform.localPosition = Vector3.zero;
                plant.transform.localRotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                var mesh = plant.GetComponentInChildren<Renderer>();
                if (mesh && mesh.bounds.size.y > .001f)
                {
                    plant.transform.localScale *= (.42f + (float)random.NextDouble() * .33f) / mesh.bounds.size.y;
                    plant.transform.position += Vector3.up * (pivot.position.y - mesh.bounds.min.y);
                }
            }
        }
        Patch("Spawn bank", start.z + 5f, spawnSide, 22, 6f);
        Patch("Opposite spawn bank", start.z + 7f, -spawnSide, clumpsPerPatch, 7f);
        for (int i = 1; i <= 7; i++)
        {
            float z = terrain.size * i / 8f;
            Patch("West bank " + i, z, -1, clumpsPerPatch, 8f);
            Patch("East bank " + i, z + 7f, 1, clumpsPerPatch, 7f);
        }
        UnityEditor.Undo.RegisterCreatedObjectUndo(patches.gameObject, "Plant riverbank patches");
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif
}
