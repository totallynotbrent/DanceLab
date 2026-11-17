using System;
using System.Collections.Generic;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>Rest-pose data for one transform, taken from the shipped body prefab.</summary>
    [Serializable]
    public struct RestPose
    {
        public float[] pos;
        public float[] rot;
        public float[] scale;
    }

    /// <summary>
    /// Builds the transform hierarchy the motion clips bind to by path, using the body
    /// prefab's rest pose so limbs carry their real proportions.
    /// </summary>
    public static class RigFactory
    {
        private static readonly Dictionary<Transform, Dictionary<string, Transform>> Roots =
            new Dictionary<Transform, Dictionary<string, Transform>>();

        private static readonly Dictionary<Transform, Dictionary<string, RestPose>> Rest =
            new Dictionary<Transform, Dictionary<string, RestPose>>();

        private static RestEntry[] restTable;

        /// <summary>Loads the rest pose table shipped as a json resource.</summary>
        public static void LoadRestPose(TextAsset asset)
        {
            if (asset == null)
            {
                return;
            }

            var wrapper = JsonUtility.FromJson<RestWrapper>(asset.text);
            restTable = wrapper.entries;
        }

        /// <summary>Returns the transform for a slash separated path, creating ancestors as needed.</summary>
        public static Transform CreateChain(Transform owner, string path)
        {
            if (!Roots.TryGetValue(owner, out var map))
            {
                map = new Dictionary<string, Transform>();
                Roots[owner] = map;
            }

            if (map.TryGetValue(path, out var found))
            {
                return found;
            }

            var parts = path.Split('/');
            Transform parent = owner;
            var acc = string.Empty;

            foreach (var part in parts)
            {
                acc = acc.Length == 0 ? part : acc + "/" + part;
                if (map.TryGetValue(acc, out var cached))
                {
                    parent = cached;
                    continue;
                }

                var go = new GameObject(part);
                var t = go.transform;
                t.SetParent(parent, false);
                ApplyRest(t, acc);
                map[acc] = t;
                parent = t;
            }

            return parent;
        }

        private static void ApplyRest(Transform t, string path)
        {
            if (restTable == null)
            {
                return;
            }

            foreach (var entry in restTable)
            {
                if (entry.path != path)
                {
                    continue;
                }

                var p = entry.pose;
                if (p.pos != null && p.pos.Length == 3)
                {
                    t.localPosition = new Vector3(p.pos[0], p.pos[1], p.pos[2]);
                }
                if (p.rot != null && p.rot.Length == 4)
                {
                    t.localRotation = new Quaternion(p.rot[0], p.rot[1], p.rot[2], p.rot[3]);
                }
                if (p.scale != null && p.scale.Length == 3)
                {
                    t.localScale = new Vector3(p.scale[0], p.scale[1], p.scale[2]);
                }
                return;
            }
        }

        public static void Clear(Transform owner)
        {
            Roots.Remove(owner);
        }

        [Serializable]
        public class RestWrapper
        {
            public RestEntry[] entries;
        }

        [Serializable]
        public class RestEntry
        {
            public string path;
            public RestPose pose;
        }
    }
}
