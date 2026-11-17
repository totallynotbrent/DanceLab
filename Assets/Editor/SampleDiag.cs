using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using DanceLab.Runtime;

namespace DanceLab.EditorTools
{
    /// <summary>Diagnoses whether sampled legacy clips move the constructed rig at all.</summary>
    public static class SampleDiag
    {
        public static void Run()
        {
            var lib = JsonUtility.FromJson<Lib>(
                File.ReadAllText(Path.Combine(Application.dataPath,
                    "DanceLab/Resources/dance/library.json")));
            var paths = lib.rig.paths;
            Debug.Log("[diag] paths: " + paths.Length);
            for (var i = 0; i < Math.Min(6, paths.Length); i++)
            {
                Debug.Log("[diag] path[" + i + "] = " + paths[i]);
            }

            var clip = Resources.Load<AnimationClip>("DanceAnim/anm_liv_son1001_1st_AC_B_c01");
            Debug.Log("[diag] clip: " + (clip == null ? "NULL" : clip.name + " len=" + clip.length));

            var bindings = AnimationUtility.GetCurveBindings(clip);
            Debug.Log("[diag] bindings: " + bindings.Length);
            for (var i = 0; i < Math.Min(4, bindings.Length); i++)
            {
                Debug.Log("[diag] binding[" + i + "] path='" + bindings[i].path
                          + "' prop=" + bindings[i].propertyName
                          + " type=" + bindings[i].type);
            }

            var proxy = new GameObject("Proxy");
            for (var i = 0; i < paths.Length; i++)
            {
                RigFactory.CreateChain(proxy.transform, paths[i]);
            }

            var hip = proxy.transform.Find("Position/Hip");
            Debug.Log("[diag] hip found: " + (hip != null));
            if (hip == null)
            {
                foreach (Transform t in proxy.GetComponentsInChildren<Transform>(true))
                {
                    Debug.Log("[diag] child: " + t.name + " path=" + t.parent.name);
                    break;
                }
            }

            var before = hip != null ? hip.localRotation : Quaternion.identity;
            clip.SampleAnimation(proxy, 0.5f);
            var after = hip != null ? hip.localRotation : Quaternion.identity;
            Debug.Log("[diag] hip before=" + before + " after=" + after
                      + " angle=" + Quaternion.Angle(before, after));

            EditorApplication.Exit(0);
        }

        [System.Serializable]
        private class Lib
        {
            public RigBlob rig;
        }

        [System.Serializable]
        private class RigBlob
        {
            public string root;
            public string[] paths;
        }
    }
}
