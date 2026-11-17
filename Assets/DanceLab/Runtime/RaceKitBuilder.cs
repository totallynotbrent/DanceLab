using System.Collections.Generic;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// Splits a character body mesh into wearable regions using the skinning weights
    /// the game already ships, so the costume colours can be drawn on the real mesh
    /// instead of on a flat proxy. Regions are the skin, the hair, the torso and the
    /// hips, which lets the hips wear a shorter garment than the torso.
    /// </summary>
    public static class RaceKitBuilder
    {
        /// <summary>Which region a triangle belongs to; the order is the material order.</summary>
        public enum Region
        {
            Skin = 0,
            Hair = 1,
            Torso = 2,
            Hips = 3
        }

        /// <summary>
        /// Rewrites the renderer's mesh into one submesh per region and installs the
        /// given materials in region order. The original mesh is left untouched.
        /// </summary>
        /// <returns>True when the mesh was rebuilt.</returns>
        public static bool Apply(Renderer renderer, Material[] regionMaterials)
        {
            var skinned = renderer as SkinnedMeshRenderer;
            if (skinned == null || skinned.sharedMesh == null || regionMaterials == null)
            {
                return false;
            }

            var source = skinned.sharedMesh;
            var vertices = source.vertices;
            var triangles = source.triangles;
            if (vertices.Length == 0 || triangles.Length == 0)
            {
                return false;
            }

            var jointNames = JointNames(skinned, source);
            var weights = BoneWeights(source);

            var buckets = new List<int>[4];
            for (var i = 0; i < buckets.Length; i++)
            {
                buckets[i] = new List<int>();
            }

            for (var t = 0; t < triangles.Length; t += 3)
            {
                var region = RegionOf(jointNames, weights,
                    triangles[t], triangles[t + 1], triangles[t + 2]);
                buckets[(int)region].Add(triangles[t]);
                buckets[(int)region].Add(triangles[t + 1]);
                buckets[(int)region].Add(triangles[t + 2]);
            }

            var output = new Mesh();
            output.indexFormat = source.indexFormat;
            output.SetVertices(vertices);
            output.normals = source.normals;
            output.tangents = source.tangents;
            output.colors = source.colors;
            if (source.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
            {
                output.SetUVs(0, source.uv);
            }

            output.boneWeights = source.boneWeights;
            output.bindposes = source.bindposes;

            var subCount = 0;
            for (var i = 0; i < buckets.Length; i++)
            {
                if (buckets[i].Count > 0)
                {
                    subCount++;
                }
            }

            output.subMeshCount = subCount;
            var slot = 0;
            for (var i = 0; i < buckets.Length; i++)
            {
                if (buckets[i].Count == 0)
                {
                    continue;
                }

                output.SetTriangles(buckets[i], slot);
                slot++;
            }

            skinned.sharedMesh = output;
            skinned.sharedMaterials = regionMaterials;
            return true;
        }

        private static string[] JointNames(SkinnedMeshRenderer skinned, Mesh mesh)
        {
            var count = mesh.bindposeCount;
            var names = new string[count];
            var bones = skinned.bones;
            for (var i = 0; i < count; i++)
            {
                names[i] = i < bones.Length && bones[i] != null ? bones[i].name : string.Empty;
            }
            return names;
        }

        private static BoneWeight[] BoneWeights(Mesh mesh)
        {
            return mesh.boneWeights;
        }

        private static Region DominantRegion(string jointName)
        {
            var name = (jointName ?? string.Empty).ToLowerInvariant();
            if (name.Contains("hair"))
            {
                return Region.Hair;
            }

            if (name.Contains("pelvis") || name.Contains("hip"))
            {
                return Region.Hips;
            }

            if (name.Contains("thigh") || name.Contains("knee") || name.Contains("shin") ||
                name.Contains("ankle") || name.Contains("foot") || name.Contains("toe") ||
                name.Contains("shoulder") || name.Contains("elbow") || name.Contains("fore") ||
                name.Contains("hand") || name.Contains("finger") || name.Contains("arm"))
            {
                return Region.Skin;
            }

            return Region.Torso;
        }

        private static Region RegionOf(string[] jointNames, BoneWeight[] weights,
            int a, int b, int c)
        {
            var votes = new Region[3];
            var indices = new[] { a, b, c };
            for (var i = 0; i < 3; i++)
            {
                var vertex = indices[i];
                votes[i] = vertex < weights.Length
                    ? DominantRegion(JointOf(weights[vertex], jointNames))
                    : Region.Torso;
            }

            // the winner is the region two of the three corners agree on, and ties
            // fall back to the middle corner so the boundaries stay stable
            if (votes[0] == votes[1] || votes[0] == votes[2])
            {
                return votes[0];
            }

            if (votes[1] == votes[2])
            {
                return votes[1];
            }

            return votes[1];
        }

        private static string JointOf(BoneWeight weight, string[] jointNames)
        {
            var best = weight.weight0;
            var index = weight.boneIndex0;
            if (weight.weight1 > best)
            {
                best = weight.weight1;
                index = weight.boneIndex1;
            }

            if (best <= 0f)
            {
                return string.Empty;
            }

            return index >= 0 && index < jointNames.Length ? jointNames[index] : string.Empty;
        }
    }
}
