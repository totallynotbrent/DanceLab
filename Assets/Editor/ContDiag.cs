
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using DanceLab.Runtime;

namespace DanceLab.EditorTools
{
    /// <summary>Checks the continuity loop bookkeeping directly with printed diagnostics.</summary>
    public static class ContDiag
    {
        public static void Run()
        {
            var lib = JsonUtility.FromJson<Lib>(
                File.ReadAllText(Path.Combine(Application.dataPath,
                    "DanceLab/Resources/dance/library.json")));
            var paths = lib.rig.paths;
            var routine = JsonUtility.FromJson<DanceLab.Runtime.Routine>(
                File.ReadAllText(Path.Combine(Application.dataPath,
                    "DanceLab/Resources/dance/routine_0.json")));

            Debug.Log("[cdiag] segments: " + routine.segments.Count);
            var seg = routine.segments[0];
            Debug.Log("[cdiag] seg0 clip=" + seg.clip + " start=" + seg.start
                      + " len=" + seg.length + " head=" + seg.head
                      + " speed=" + seg.speed);

            var clip = Resources.Load<AnimationClip>("DanceAnim/" + seg.clip);
            Debug.Log("[cdiag] clip: " + (clip == null ? "NULL" : clip.name + " len=" + clip.length));

            var proxy = new GameObject("Proxy");
            for (var i = 0; i < paths.Length; i++)
            {
                RigFactory.CreateChain(proxy.transform, paths[i]);
            }

            var hips = proxy.transform.Find("Position/Hip");
            Debug.Log("[cdiag] hip: " + (hips != null));

            var span = seg.length / routine.timelineHz;
            Debug.Log("[cdiag] span sec: " + span);
            var prev = Quaternion.identity;
            var maxDelta = 0f;
            var steps = 0;
            for (var t = 0.0; t <= span; t += 1.0 / 60.0)
            {
                var clipTime = seg.head / routine.timelineHz + t * seg.speed;
                clip.SampleAnimation(proxy, (float)clipTime);
                var cur = hips.localRotation;
                if (steps > 0)
                {
                    var d = Quaternion.Angle(prev, cur);
                    if (d > maxDelta) { maxDelta = d; }
                }
                prev = cur;
                steps++;
            }
            Debug.Log("[cdiag] steps=" + steps + " maxHipDelta=" + maxDelta);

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
