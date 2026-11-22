using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ForestWindField))]
public sealed class ForestWindFieldEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var field = (ForestWindField)target;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.Vector2Field("World Origin XZ", field.Origin);
            EditorGUILayout.FloatField("Domain Size", field.Size);
            EditorGUILayout.FloatField("Cell Width", field.CellWidth);
            if (Application.isPlaying)
            {
                EditorGUILayout.IntField("Connected Trees", field.TreeCount);
                EditorGUILayout.FloatField("Simulation Time", field.SimulationTime);
            }
        }
        using (new EditorGUI.DisabledScope(!Application.isPlaying || !field.IsReady))
            if (GUILayout.Button("Replay Gust")) field.ReplayGust();
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
