using System.Collections.Generic;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// Draws a simple limb proxy on every rig transform so the dancer is visible while
    /// the real character mesh is not wired up yet.
    /// </summary>
    public static class BoneProxyBuilder
    {
        private static readonly Dictionary<Transform, int> Built = new Dictionary<Transform, int>();

        /// <summary>Creates one capsule per bone, sized by the distance to its child.</summary>
        public static void Build(Transform root, string[] paths)
        {
            if (Built.ContainsKey(root))
            {
                return;
            }

            Built[root] = 1;
            var byPath = new Dictionary<string, Transform>();

            foreach (var path in paths)
            {
                var t = RigFactory.CreateChain(root, path);
                byPath[path] = t;
            }

            foreach (var kv in byPath)
            {
                var path = kv.Key;
                var t = kv.Value;

                // a leaf bone gets a joint ball, an inner bone gets a limb capsule
                var child = FirstChildPath(path, byPath);
                if (child == null)
                {
                    CreateJoint(t);
                    continue;
                }

                var ct = byPath[child];
                var delta = ct.localPosition;
                var len = delta.magnitude;
                if (len < 0.02f)
                {
                    CreateJoint(t);
                    continue;
                }

                var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                capsule.name = "bone_" + path.Replace('/', '_');
                var ct2 = capsule.GetComponent<Collider>();
                if (ct2 != null)
                {
                    Object.Destroy(ct2);
                }

                var rend = capsule.GetComponent<MeshRenderer>();
                rend.sharedMaterial = MakeMaterial(path);

                capsule.transform.SetParent(t, false);
                capsule.transform.localPosition = delta * 0.5f;
                capsule.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);

                var shape = capsule.GetComponent<CapsuleCollider>();
                var scale = capsule.transform.localScale;
                var radius = Mathf.Clamp(len * 0.22f, 0.018f, 0.075f);
                capsule.transform.localScale = new Vector3(radius * 2f, len * 0.5f + radius * 0.5f,
                    radius * 2f);
            }
        }

        private static string FirstChildPath(string path, Dictionary<string, Transform> byPath)
        {
            foreach (var key in byPath.Keys)
            {
                if (key.StartsWith(path + "/") && key.IndexOf('/', path.Length + 1) < 0)
                {
                    return key;
                }
            }
            return null;
        }

        private static void CreateJoint(Transform t)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "joint_" + t.name;
            var col = ball.GetComponent<Collider>();
            if (col != null)
            {
                Object.Destroy(col);
            }
            ball.GetComponent<MeshRenderer>().sharedMaterial = MakeMaterial(t.name);
            ball.transform.SetParent(t, false);
            var r = 0.035f;
            ball.transform.localScale = new Vector3(r * 2f, r * 2f, r * 2f);
        }

        private static readonly Dictionary<string, Material> Materials =
            new Dictionary<string, Material>();

        private static Material MakeMaterial(string key)
        {
            if (Materials.TryGetValue(key, out var m))
            {
                return m;
            }

            // the shared asset guarantees the shader ships inside the player build
            var shared = Resources.Load<Material>("boneproxy");
            if (shared != null)
            {
                m = new Material(shared);
            }
            else
            {
                var shader = FindShader();
                if (shader == null)
                {
                    Debug.LogError("[dancelab] no usable shader found for the bone proxy");
                    return null;
                }
                m = new Material(shader);
            }

            var h = key.GetHashCode();
            var tint = Color.HSVToRGB(((h % 1000) / 1000f) * 0.7f + 0.1f, 0.45f, 0.95f);
            m.color = tint;
            Materials[key] = m;
            return m;
        }

        private static readonly string[] ShaderNames =
        {
            "Standard",
            "Universal Render Pipeline/Lit",
            "Unlit/Color",
            "Sprites/Default",
        };

        private static Shader FindShader()
        {
            foreach (var name in ShaderNames)
            {
                var s = Shader.Find(name);
                if (s != null)
                {
                    return s;
                }
            }
            return null;
        }
    }
}
