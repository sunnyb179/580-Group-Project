using UnityEngine;

[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
public sealed class ForestVolumetricClouds : MonoBehaviour
{
    [Tooltip("Day/night controller already present in this scene.")]
    public LightEnvironmentController environment;
    [Range(0,1)] public float editorDaylight = 1;
    [Tooltip("Optional horizontal volume anchor for streamed scenes; keeps world-space noise stable.")]
    public Transform followViewer;
    private MeshRenderer surface;
    private MaterialPropertyBlock properties;
    private void LateUpdate()
    {
        if (followViewer && Application.isPlaying)
        {
            Vector3 position = transform.position;
            position.x = followViewer.position.x; position.z = followViewer.position.z;
            transform.position = position;
        }
        if (!surface) surface=GetComponent<MeshRenderer>();
        properties ??= new MaterialPropertyBlock();
        surface.GetPropertyBlock(properties);
        properties.SetFloat("_DayFade",Application.isPlaying && environment ? environment.DayAmount : editorDaylight);
        surface.SetPropertyBlock(properties);
    }
}
