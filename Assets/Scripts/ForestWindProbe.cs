using UnityEngine;

public sealed class ForestWindProbe : MonoBehaviour
{
    public ForestWind tree;
    public MeshFilter mesh;
    [Min(0)] public int vertex;
    public bool Read(out Vector3 rest, out Vector3 posed) => tree.ReadProbe(mesh, vertex, out rest, out posed);
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, .3f);
        if (tree) Gizmos.DrawLine(tree.transform.position, transform.position);
    }
}
