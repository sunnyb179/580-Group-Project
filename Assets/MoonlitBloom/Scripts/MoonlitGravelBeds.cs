using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class MoonlitValley
{
    // Each shallow bar fits in one cullable mesh and uses the same river-stone material.
    private void MakeGravelBeds(Transform creek)
    {
        if (!gravelMaterial) return;
        var beds = new GameObject("Submerged gravel bars").transform;
        beds.SetParent(creek, false);
        var random = new System.Random(seed + 312);
        float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());
        float[] stations = { 31f, 43f, 52f, 66f, 77f, 99f, 128f, 154f, 192f, 218f };
        foreach (float station in stations)
        {
            var vertices = new List<Vector3>(900);
            var triangles = new List<int>(3300);
            var uvs = new List<Vector2>(900);
            float side = CreekX(station - 2) + CreekX(station + 2) >= 2 * CreekX(station) ? 1 : -1;
            float arcLength = Range(3f, 6.5f);
            for (int stone = 0; stone < 43; stone++)
            {
                float along = Range(-1f,1f);
                float z = station + along*arcLength;
                float x = CreekX(z) + side*(HalfWidth(z) + Range(-.48f,.95f)*(1-.65f*along*along));
                float floor = Height(x,z);
                float depth = WaterHeight(z)-floor;
                if (depth < .025f || depth > .73f) continue;
                float radius = .034f + .173f * Mathf.Pow(Range(0,1),1.8f);
                // Orient the longer axis along the local flow and settle the bottom in the bed.
                float yaw = Mathf.Atan2(CreekX(z+.5f)-CreekX(z-.5f),1) + Range(-.85f,.85f);
                float width = radius*Range(.65f,1f);
                float height = radius*Range(.38f,.73f);
                int first = vertices.Count;
                const int sides = 7;
                for (int ring=0; ring<3; ring++)
                {
                    float scale = ring==0 ? .84f : ring==1 ? 1f : .68f;
                    for (int j=0; j<sides; j++)
                    {
                        float a = j*2*Mathf.PI/sides + .07f*Mathf.Sin(j*3.1f+first) + ring*.10f;
                        float dx = Mathf.Cos(a)*width*scale, dz = Mathf.Sin(a)*radius*scale;
                        Vector3 v = new Vector3(x+dx*Mathf.Cos(yaw)+dz*Mathf.Sin(yaw),
                            floor+height*(ring*.53f-.22f)+Range(-.05f,.05f)*height,
                            z-dx*Mathf.Sin(yaw)+dz*Mathf.Cos(yaw));
                        vertices.Add(v);
                        uvs.Add(new Vector2(v.x,v.z)*2f);
                        if (ring==0) continue;
                        int a0=first+(ring-1)*sides+j, a1=first+(ring-1)*sides+(j+1)%sides;
                        triangles.Add(a0);triangles.Add(a0+sides);triangles.Add(a1);
                        triangles.Add(a1);triangles.Add(a0+sides);triangles.Add(a1+sides);
                    }
                }
                int top=vertices.Count;
                vertices.Add(new Vector3(x,floor+height,z));uvs.Add(new Vector2(x,z)*2f);
                for(int j=0;j<sides;j++){
                    triangles.Add(first+2*sides+j);triangles.Add(top);triangles.Add(first+2*sides+(j+1)%sides);
                }
            }
            if(vertices.Count==0)continue;
            var mesh=new Mesh {name="Waterworn pebbles"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uvs);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.UploadMeshData(true);
            var patch=CreateMesh("Gravel at "+station+" m",mesh,gravelMaterial,beds);
            var renderer=patch.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            var lod=patch.AddComponent<LODGroup>();
            lod.SetLODs(new[] {new LOD(.085f,new Renderer[]{renderer})});
            lod.RecalculateBounds();
        }
    }
}
