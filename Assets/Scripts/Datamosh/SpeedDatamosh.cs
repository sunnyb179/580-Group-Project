using UnityEngine;
using System.Collections;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class SpeedDatamosh : MonoBehaviour
{
    [SerializeField] private Material warpMaterial;
    [SerializeField, Min(0.1f)] private float fullEffectSpeed = 16f;
    [SerializeField, Range(0f, 0.99f)] private float maxHistoryBlend = 0.95f;
    [SerializeField, Range(0f, 8f)] private float maxWarpStrength = 2f;

    private CharacterController controller;
    private RenderTexture historyFrame;
    private float historyBlend;

    private void OnEnable()
    {
        controller = GetComponent<CharacterController>();
        historyBlend = 0f;

        if (warpMaterial == null)
        {
            Debug.LogError("SpeedDatamosh needs a Warp Material.", this);
            enabled = false;
            return;
        }

        historyFrame = warpMaterial.GetTexture("_HistoryTex") as RenderTexture;

        if (historyFrame == null)
        {
            Debug.LogError("Please check if the Warp Material has a valid HistoryTex assigned.", this);
            enabled = false;
            return;
        }

        warpMaterial.SetFloat("_WarpStrength", 0f);
        StartCoroutine(CaptureHistory());
    }

    private void LateUpdate()
    {
        Vector3 velocity = controller.velocity;
        velocity.y = 0f;

        float speed01 = Mathf.Clamp01(
            velocity.magnitude / Mathf.Max(0.1f, fullEffectSpeed)
        );

        historyBlend = maxHistoryBlend * speed01;

        warpMaterial.SetFloat(
            "_WarpStrength",
            maxWarpStrength * speed01
        );
    }

    private IEnumerator CaptureHistory()
    {
        var endOfFrame = new WaitForEndOfFrame();
        warpMaterial.SetFloat("_HistoryBlend", 0f);

        while (true)
        {
            int width = Screen.width;
            int height = Screen.height;

            if (width <= 0 || height <= 0)
            {
                warpMaterial.SetFloat("_HistoryBlend", 0f);
                yield return null;
                continue;
            }
            if (!historyFrame.IsCreated() ||
                historyFrame.width != width ||
                historyFrame.height != height)
            {
                warpMaterial.SetFloat("_HistoryBlend", 0f);

                historyFrame.Release();
                historyFrame.width = width;
                historyFrame.height = height;

                if (!historyFrame.Create())
                {
                    Debug.LogError("无法创建 HistoryFrame。", this);
                    yield break;
                }
            }

            yield return endOfFrame;
            if (Screen.width == width && Screen.height == height)
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(historyFrame);
                warpMaterial.SetFloat("_HistoryBlend", historyBlend);
            }
            else
            {
                warpMaterial.SetFloat("_HistoryBlend", 0f);
            }
            yield return null;
        }
    }

    private void OnDisable()
    {
        StopAllCoroutines();

        if (warpMaterial != null)
        {
            warpMaterial.SetFloat("_HistoryBlend", 0f);
            warpMaterial.SetFloat("_WarpStrength", 0f);
        }
    }
}