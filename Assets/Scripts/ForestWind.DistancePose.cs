using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class ForestWind
{
    private struct WindVertex
    {
        public float3 position, normal, tangent;
        public float tangentSign, weight, branchWeight;
        public int leaf, branch;
    }
    private struct LeafCard
    {
        public float3 pivot, axis, normal;
        public float frequency, phase;
    }
    private struct BranchPose
    {
        public float3 root, posedRoot;
        public quaternion rotation, inherited;
    }

    private NativeArray<BranchPose> distanceBranches;

    private void ApplyDistancePose(int lod)
    {
        if (!distanceBranches.IsCreated)
            distanceBranches = new NativeArray<BranchPose>(autoBranches.Count, Allocator.Persistent);
        for (int i = 0; i < autoBranches.Count; i++)
        {
            var b = autoBranches[i];
            distanceBranches[i] = new BranchPose { root=b.Root, posedRoot=b.PosedRoot, rotation=b.Rotation, inherited=b.InheritedRotation };
        }

        Quaternion bend = BendRotation(swayBend);
        foreach (var part in swayMeshes)
        {
            if (part.Lod >= 0 && part.Lod != lod || !part.Filter || !part.Renderer || !part.Renderer.enabled) continue;
            part.DistancePose ??= new DistanceMeshPose(part);
            var job = part.DistancePose.job;
            job.branches = distanceBranches;
            job.root = swayRoot;
            job.bend = bend;
            if (job.cards.Length > 0)
            {
                Vector3 wind = SampleLeafWind(part, true, bend);
                job.windDirection = wind.normalized;
                job.leafRadians = Mathf.Clamp01(wind.magnitude / 8f) * leafFlutterDegrees * Mathf.Deg2Rad;
                job.time = field == null ? 0 : field.Time * (2f * Mathf.PI);
            }
            job.Run();
            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds;
            part.Pose.SetVertices(job.positions, 0, job.positions.Length, flags);
            if (job.normals.Length > 0) part.Pose.SetNormals(job.normals,0,job.normals.Length,flags);
            if (job.tangents.Length > 0) part.Pose.SetTangents(job.tangents,0,job.tangents.Length,flags);
        }
    }

    private sealed class DistanceMeshPose : IDisposable
    {
        public DistancePoseJob job;

        public DistanceMeshPose(SwayMesh part)
        {
            int count = part.Rest.Length, cards = part.Leaves?.Length ?? 0;
            job = new DistancePoseJob
            {
                vertices = new NativeArray<WindVertex>(count, Allocator.Persistent),
                cards = new NativeArray<LeafCard>(cards, Allocator.Persistent),
                leafRotations = new NativeArray<quaternion>(cards, Allocator.Persistent),
                positions = new NativeArray<float3>(count, Allocator.Persistent),
                normals = new NativeArray<float3>(part.RestNormals.Length, Allocator.Persistent),
                tangents = new NativeArray<float4>(part.RestTangents.Length, Allocator.Persistent),
                toMesh = part.ToMesh, normalToMesh = (float3x3)(float4x4)part.ToTree.transpose
            };
            for (int i = 0; i < cards; i++)
            {
                var leaf = part.Leaves[i];
                job.cards[i] = new LeafCard { pivot=leaf.Pivot, axis=leaf.Axis, normal=leaf.Normal, frequency=leaf.Frequency, phase=leaf.Phase };
            }
            Matrix4x4 normalToTree = part.ToMesh.transpose;
            for (int i = 0; i < count; i++)
            {
                var v = new WindVertex
                {
                    position=part.Rest[i], weight=part.Weights[i], branch=part.BranchIds?[i] ?? -1,
                    branchWeight=part.BranchWeights?[i] ?? 0, leaf=part.LeafIds?[i] ?? -1
                };
                if (i < part.RestNormals.Length) v.normal = normalToTree.MultiplyVector(part.RestNormals[i]);
                if (i < part.RestTangents.Length)
                {
                    v.tangent = part.ToTree.MultiplyVector(part.RestTangents[i]);
                    v.tangentSign = part.RestTangents[i].w;
                }
                job.vertices[i] = v;
            }
        }

        public void Dispose()
        {
            job.vertices.Dispose(); job.cards.Dispose(); job.leafRotations.Dispose();
            job.positions.Dispose(); job.normals.Dispose(); job.tangents.Dispose();
        }
    }

    [BurstCompile]
    private struct DistancePoseJob : IJob
    {
        [ReadOnly] public NativeArray<WindVertex> vertices;
        [ReadOnly] public NativeArray<LeafCard> cards;
        [ReadOnly] public NativeArray<BranchPose> branches;
        public NativeArray<quaternion> leafRotations;
        [WriteOnly] public NativeArray<float3> positions, normals;
        [WriteOnly] public NativeArray<float4> tangents;
        public float4x4 toMesh;
        public float3x3 normalToMesh;
        public float3 root, windDirection;
        public quaternion bend;
        public float leafRadians, time;

        public void Execute()
        {
            for (int i=0; i<cards.Length; i++)
            {
                var card = cards[i];
                float exposure = math.abs(math.dot(card.normal, windDirection));
                float angle = leafRadians * (.35f + .65f*exposure) * math.sin(time*card.frequency + card.phase);
                leafRotations[i] = quaternion.AxisAngle(card.axis,angle);
            }
            for (int i=0; i<vertices.Length; i++)
            {
                var v = vertices[i];
                float3 point = v.position;
                quaternion rotation = quaternion.identity;
                if (v.leaf >= 0)
                {
                    float3 pivot = cards[v.leaf].pivot;
                    rotation = leafRotations[v.leaf];
                    point = pivot + math.rotate(rotation,point-pivot);
                }
                if (v.branch >= 0)
                {
                    var b = branches[v.branch];
                    var branchRotation = math.mul(b.inherited,math.slerp(quaternion.identity,b.rotation,v.branchWeight));
                    point = b.posedRoot + math.rotate(branchRotation,point-b.root);
                    rotation = math.mul(branchRotation,rotation);
                }
                var trunk = math.slerp(quaternion.identity,bend,v.weight);
                positions[i] = math.transform(toMesh,root + math.rotate(trunk,point-root));
                rotation = math.mul(trunk,rotation);
                if (i<normals.Length)
                    normals[i] = math.normalizesafe(math.mul(normalToMesh,math.rotate(rotation,v.normal)));
                if (i<tangents.Length)
                    tangents[i] = new float4(math.normalizesafe(math.mul((float3x3)toMesh,math.rotate(rotation,v.tangent))),v.tangentSign);
            }
        }
    }
}
