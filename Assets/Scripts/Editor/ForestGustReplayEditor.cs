using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ForestGustReplay))]
public sealed class ForestGustReplayEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var replay=(ForestGustReplay)target;
        EditorGUILayout.HelpBox("Enter Play Mode, then replay either camera. Select and move the four camera path objects in Edit Mode to change the route.", MessageType.Info);
        using(new EditorGUI.DisabledScope(!Application.isPlaying || replay.Running))
        {
            if(GUILayout.Button("Replay fixed camera"))replay.PlayFixed();
            if(GUILayout.Button("Replay moving camera"))replay.PlayMoving();
        }
    }
}
