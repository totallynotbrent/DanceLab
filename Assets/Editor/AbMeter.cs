using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using DanceLab.EditorTools;
using DanceLab.Runtime;

namespace DanceLab.EditorTools
{
    /// <summary>
    /// Measures the official and the humanized playback of every routine with the same
    /// driver the player uses, on the same fixed step, and reports the per frame joint
    /// motion for both. The seam rows are the rows that cross a segment boundary.
    /// </summary>
    public static class AbMeter
    {
        static readonly string Root = ProjectDiag.Root;
        const string DanceRes = "Assets/DanceLab/Resources/dance";
        const string ClipRes = "Assets/DanceLab/Resources/DanceAnim";

        [MenuItem("DanceLab/AB Meter")]
        public static void Run()
        {
            var outDir = Path.Combine(Root, "ab");
            Directory.CreateDirectory(outDir);

            var restAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(DanceRes + "/rest_pose.json");
            RigFactory.LoadRestPose(restAsset);

            var routines = new List<Routine>();
            var files = Directory.GetFiles(DanceRes, "routine_*.json");
            Array.Sort(files);
            foreach (var f in files)
            {
                var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(
                    "Assets/DanceLab/Resources/dance/" + Path.GetFileName(f));
                if (ta != null)
                {
                    routines.Add(JsonUtility.FromJson<Routine>(ta.text));
                }
            }

            var clipGuids = AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipRes });
            var clips = new AnimationClip[clipGuids.Length];
            for (var i = 0; i < clipGuids.Length; i++)
            {
                var p = AssetDatabase.GUIDToAssetPath(clipGuids[i]);
                clips[i] = AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
            }

            var paths = LoadRigPaths();
            var csv = new StringBuilder();
            csv.Append("mode,routine,seg,frame,routine_t,bone,delta_deg,seam\n");
            var summary = new StringBuilder();
            summary.Append("mode,routine,samples,mean_deg,p95_deg,p99_deg,max_deg,seam_max_deg\n");

            var host = new GameObject("ab_host");

            foreach (var routine in routines)
            {
                foreach (var mode in new[] { "official", "humanized" })
                {
                    var stats = Measure(host, routine, clips, paths, mode, csv);
                    summary.Append($"{mode},{routine.id},{stats.samples}," +
                        $"{stats.mean.ToString("F4", CultureInfo.InvariantCulture)}," +
                        $"{stats.p95.ToString("F4", CultureInfo.InvariantCulture)}," +
                        $"{stats.p99.ToString("F4", CultureInfo.InvariantCulture)}," +
                        $"{stats.max.ToString("F4", CultureInfo.InvariantCulture)}," +
                        $"{stats.seamMax.ToString("F4", CultureInfo.InvariantCulture)}\n");
                }
            }

            UnityEngine.Object.DestroyImmediate(host);

            File.WriteAllText(Path.Combine(outDir, "ab_samples.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(outDir, "ab_summary.csv"), summary.ToString());
            Debug.Log("AB_SUMMARY_BEGIN");
            Debug.Log(summary.ToString().TrimEnd());
            Debug.Log("AB_SUMMARY_END");
            EditorApplication.Exit(0);
        }

        private static float EnvFloat(string name, float fallback)
        {
            var raw = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(raw))
            {
                return fallback;
            }
            return float.Parse(raw, CultureInfo.InvariantCulture);
        }

        private class Stats
        {
            public int samples;
            public double sum;
            public double max;
            public double seamMax;
            public double mean;
            public double p95;
            public double p99;
            public List<double> all = new List<double>();
        }

        private static Stats Measure(GameObject host, Routine routine, AnimationClip[] clips,
            string[] paths, string mode, StringBuilder csv)
        {
            RigFactory.Clear(host.transform);

            var dancer = new GameObject("dancer_" + mode);
            dancer.transform.SetParent(host.transform);

            var driver = dancer.AddComponent<RoutineDriver>();
            driver.style = mode == "humanized"
                ? RoutineDriver.PlayStyle.Humanized
                : RoutineDriver.PlayStyle.Official;

            var jerk = EnvFloat("DANCE_JERK_LIMIT", 0f);
            if (jerk > 0f)
            {
                driver.jerkLimit = jerk;
            }
            var omega = EnvFloat("DANCE_FOLLOW_OMEGA", 0f);
            if (omega > 0f)
            {
                driver.followOmega = omega;
            }

            driver.Configure(routine, clips, dancer.transform, paths);
            var rig = driver.Rig;

            var stats = new Stats();
            var prev = new Quaternion[rig.Length];
            var havePrev = false;

            var duration = driver.Duration;
            var step = RoutineDriver.FixedStep;
            var frames = (int)Math.Round(duration / step);
            var boneNames = new string[rig.Length];
            for (var i = 0; i < rig.Length; i++)
            {
                boneNames[i] = rig[i] == null ? "?" : rig[i].name;
            }

            for (var f = 0; f <= frames; f++)
            {
                var t = f * step;
                driver.StepTo(t);

                var segIdx = SegmentIndex(routine, t);
                var segStart = routine.segments[segIdx].start / routine.timelineHz;
                var nextStart = segIdx + 1 < routine.segments.Count
                    ? routine.segments[segIdx + 1].start / routine.timelineHz
                    : double.MaxValue;
                var isSeam = t >= nextStart - step * 1.5;

                for (var i = 0; i < rig.Length; i++)
                {
                    if (rig[i] == null)
                    {
                        continue;
                    }
                    var cur = rig[i].localRotation;
                    if (!havePrev)
                    {
                        prev[i] = cur;
                        continue;
                    }

                    var delta = Quaternion.Angle(prev[i], cur);
                    prev[i] = cur;
                    if (delta < 1e-6)
                    {
                        continue;
                    }

                    stats.samples++;
                    stats.sum += delta;
                    if (delta > stats.max)
                    {
                        stats.max = delta;
                    }
                    if (isSeam && delta > stats.seamMax)
                    {
                        stats.seamMax = delta;
                    }
                    stats.all.Add(delta);

                    csv.Append($"{mode},{routine.id},{segIdx},{f}," +
                        $"{t.ToString("F4", CultureInfo.InvariantCulture)}," +
                        $"{boneNames[i]}," +
                        $"{delta.ToString("F4", CultureInfo.InvariantCulture)}," +
                        $"{(isSeam ? 1 : 0)}\n");
                }
                havePrev = true;
            }

            stats.all.Sort();
            stats.mean = stats.samples > 0 ? stats.sum / stats.samples : 0.0;
            stats.p95 = Percentile(stats.all, 0.95);
            stats.p99 = Percentile(stats.all, 0.99);
            return stats;
        }

        private static double Percentile(List<double> sorted, double q)
        {
            if (sorted.Count == 0)
            {
                return 0.0;
            }
            var idx = (int)Math.Round((sorted.Count - 1) * q);
            return sorted[Math.Max(0, Math.Min(sorted.Count - 1, idx))];
        }

        private static int SegmentIndex(Routine routine, double t)
        {
            var idx = 0;
            for (var i = 0; i < routine.segments.Count; i++)
            {
                var start = routine.segments[i].start / routine.timelineHz;
                if (t >= start)
                {
                    idx = i;
                }
            }
            return idx;
        }

        private static Transform[] BuildRig(Transform owner, string[] paths)
        {
            var rig = new Transform[paths.Length];
            for (var i = 0; i < paths.Length; i++)
            {
                rig[i] = RigFactory.CreateChain(owner, paths[i]);
            }
            return rig;
        }

        private static string[] LoadRigPaths()
        {
            var library = AssetDatabase.LoadAssetAtPath<TextAsset>(DanceRes + "/library.json");
            var obj = JsonUtility.FromJson<Library>(library.text);
            return obj.rig.paths;
        }

        [Serializable]
        public class Library
        {
            public RigInfo rig;
            public ClipInfo[] clips;
        }

        [Serializable]
        public class RigInfo
        {
            public string[] paths;
        }

        [Serializable]
        public class ClipInfo
        {
            public string name;
            public string file;
        }
    }
}
