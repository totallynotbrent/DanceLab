using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using DanceLab.EditorTools;
using DanceLab.Runtime;

namespace DanceLab.EditorTools
{
    /// <summary>
    /// Measures pose continuity across each routine. The proxy itself is the rig because
    /// legacy clips bind by transform path and SampleAnimation only writes paths beneath it.
    /// </summary>
    public static class ContinuityMeter
    {
        public static void Run()
        {
            var resourceDir = Application.dataPath + "/DanceLab/Resources/dance";
            var rout = Directory.GetFiles(resourceDir, "routine_*.json");
            Array.Sort(rout);

            var clipTable = new List<AnimationClip>();
            var clipNames = new List<string>();
            foreach (var clip in Resources.LoadAll<AnimationClip>("DanceAnim"))
            {
                clipTable.Add(clip);
                clipNames.Add(clip.name);
            }

            var paths = PathsFromLibrary();

            var sb = new StringBuilder();
            sb.AppendLine("mode,routine,seg,clip,routine_t,delta_deg,bone");

            foreach (var path in rout)
            {
                var routine = JsonUtility.FromJson<Routine>(File.ReadAllText(path));
                Measure(routine, clipTable, clipNames, paths, sb);
            }

            File.WriteAllText(Path.Combine(ProjectDiag.Root, "continuity.csv"), sb.ToString());
            Summarize(Path.Combine(ProjectDiag.Root, "continuity.csv"));
            Debug.Log("[dancelab] continuity complete");
            EditorApplication.Exit(0);
        }

        private static void Measure(Routine routine, List<AnimationClip> clipTable,
            List<string> clipNames, string[] paths, StringBuilder sb)
        {
            var proxy = new GameObject("Proxy");
            var bones = new Transform[paths.Length];
            for (var i = 0; i < paths.Length; i++)
            {
                bones[i] = RigFactory.CreateChain(proxy.transform, paths[i]);
            }

            for (var s = 0; s < routine.segments.Count; s++)
            {
                var seg = routine.segments[s];
                var ci = clipNames.IndexOf(seg.clip);
                if (ci < 0)
                {
                    continue;
                }

                var clip = clipTable[ci];
                var segStart = seg.start / routine.timelineHz;
                var span = seg.length / routine.timelineHz;
                var step = 1.0 / 60.0;

                var prev = new Quaternion[paths.Length];
                var seeded = false;

                for (var t = 0.0; t <= span; t += step)
                {
                    var routineTime = segStart + t;
                    var clipTime = seg.head / routine.timelineHz + t * seg.speed;

                    clip.SampleAnimation(proxy, (float)clipTime);

                    for (var i = 0; i < bones.Length; i++)
                    {
                        var b = bones[i];
                        if (b == null)
                        {
                            continue;
                        }
                        var cur = b.localRotation;
                        if (seeded)
                        {
                            var d = Quaternion.Angle(prev[i], cur);
                            if (d > 0.05f)
                            {
                                AppendRow(sb, routine, s, seg.clip, routineTime, d, Leaf(paths[i]));
                            }
                        }
                        prev[i] = cur;
                    }

                    seeded = true;
                }
            }

            UnityEngine.Object.DestroyImmediate(proxy);
        }

        private static void AppendRow(StringBuilder sb, Routine r, int s, string clip,
            double t, float deg, string bone)
        {
            sb.Append("row,").Append(r.id).Append(',').Append(s).Append(',').Append(clip)
              .Append(',').Append(t.ToString("F4")).Append(',').Append(deg.ToString("F4"))
              .Append(',').AppendLine(bone);
        }

        private static void Summarize(string csvPath)
        {
            var lines = File.ReadAllLines(csvPath);
            var bySeg = new Dictionary<string, List<float>>();
            for (var i = 1; i < lines.Length; i++)
            {
                var p = lines[i].Split(',');
                if (p.Length < 6)
                {
                    continue;
                }
                var key = p[1] + "|seg" + p[2];
                if (!bySeg.TryGetValue(key, out var arr))
                {
                    arr = new List<float>();
                    bySeg[key] = arr;
                }
                arr.Add(float.Parse(p[5]));
            }

            var keys = new List<string>(bySeg.Keys);
            keys.Sort();

            var sb = new StringBuilder();
            sb.AppendLine("routine|segment|n|max_deg|mean_deg|p95_deg");
            foreach (var k in keys)
            {
                var arr = bySeg[k];
                arr.Sort();
                var mean = 0f;
                foreach (var v in arr)
                {
                    mean += v;
                }
                mean /= arr.Count;
                var p95 = arr[Math.Min(arr.Count - 1, (int)(arr.Count * 0.95))];
                sb.Append(k.Replace('|', ',')).Append(',').Append(arr.Count).Append(',')
                  .Append(arr[arr.Count - 1].ToString("F3")).Append(',')
                  .Append(mean.ToString("F3")).Append(',')
                  .AppendLine(p95.ToString("F3"));
            }

            File.WriteAllText(Path.Combine(ProjectDiag.Root, "continuity_summary.csv"),
                sb.ToString());
        }

        private static string[] PathsFromLibrary()
        {
            var lib = JsonUtility.FromJson<Library>(
                File.ReadAllText(Path.Combine(Application.dataPath,
                    "DanceLab/Resources/dance/library.json")));
            return lib.rig.paths;
        }

        private static string Leaf(string path)
        {
            var i = path.LastIndexOf('/');
            return i < 0 ? path : path.Substring(i + 1);
        }

        [System.Serializable]
        private class Library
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
