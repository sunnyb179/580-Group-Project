using UnityEngine;

[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
public sealed class ForestSunShafts : MonoBehaviour
{
    public LightEnvironmentController environment;
    [Tooltip("Daylight preview in Edit Mode. Play Mode follows the day/night controller.")]
    [Range(0f, 1f)] public float editorDaylight = 1f;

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
        if (!surface) surface = GetComponent<MeshRenderer>();
        properties ??= new MaterialPropertyBlock();
        surface.GetPropertyBlock(properties);
        properties.SetFloat("_DayFade", Application.isPlaying && environment
            ? environment.DayAmount : editorDaylight);
        surface.SetPropertyBlock(properties);
    }

    private void OnDrawGizmosSelected()
    {
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.85f, 0.45f, 0.65f);
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        Gizmos.matrix = previous;
    }
}
