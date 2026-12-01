using UnityEngine;

public sealed class ForestFrameRate : MonoBehaviour
{
    private float elapsed;
    private int frames;
    private string label = "FPS …";
    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        frames++;
        if (elapsed < .4f) return;
        label = $"{frames / elapsed:F0} FPS";
        frames = 0;
        elapsed = 0f;
    }

    private void OnGUI()
    {
        GUI.Box(new Rect(Screen.width - 92f, Screen.height - 34f, 80f, 24f), label);
    }
}
