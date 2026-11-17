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
    /// Runs the runtime driver headlessly over a routine and records the world position of
    /// a few key joints, so playback can be proven without a display.
    /// </summary>
    public static class DriverSmoke
    {
        public static void Run()
        {
            RigFactory.LoadRestPose(Resources.Load<TextAsset>("dance/rest_pose"));

            var lib = JsonUtility.FromJson<Lib>(
                Resources.Load<TextAsset>("dance/library").text);
            var paths = lib.rig.paths;

            var routine = JsonUtility.FromJson<Routine>(
                Resources.Load<TextAsset>("dance/routine_0").text);

            var clipList = new List<AnimationClip>();
            foreach (var c in Resources.LoadAll<AnimationClip>("DanceAnim"))
            {
                clipList.Add(c);
            }

            var rootGo = new GameObject("Dancer");
            BoneProxyBuilder.Build(rootGo.transform, paths);

            var driver = rootGo.AddComponent<RoutineDriver>();
            driver.Configure(routine, clipList.ToArray(), rootGo.transform, paths);

            var watched = new[] { "Position/Hip", "Position/Hip/Thigh_L/Knee_L",
                "Position/UpBody_Ctrl/Waist/Spine/Chest/Neck/Head" };

            var sb = new StringBuilder();
            sb.AppendLine("t,routine_t,clip,bone,x,y,z");

            var step = 1.0 / 60.0;
            var moved = 0;
            var firstPose = new Dictionary<string, Vector3>();

            for (var t = 0.0; t <= 12.0; t += step)
            {
                driver.Seek(t);
                foreach (var path in watched)
                {
                    var tr = Find(rootGo.transform, path);
                    if (tr == null)
                    {
                        continue;
                    }
                    var p = tr.position;
                    sb.Append(t.ToString("F3")).Append(',')
                      .Append(driver.RoutineTime.ToString("F3")).Append(',')
                      .Append(driver.routine.segments[0].clip).Append(',')
                      .Append(path).Append(',')
                      .Append(p.x.ToString("F4")).Append(',')
                      .Append(p.y.ToString("F4")).Append(',')
                      .AppendLine(p.z.ToString("F4"));

                    if (!firstPose.ContainsKey(path))
                    {
                        firstPose[path] = p;
                    }
                    else if (Vector3.Distance(firstPose[path], p) > 0.001f)
                    {
                        moved++;
                    }
                }
            }

            var outPath = Path.Combine(ProjectDiag.Root, "driver_smoke.csv");
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[smoke] rows=" + (sb.Length == 0 ? 0 : sb.ToString().Split('\n').Length - 1)
                      + " movedSamples=" + moved);

            // print the first and last row for each watched bone
            var lines = sb.ToString().Split('\n');
            var first = new Dictionary<string, string>();
            var last = new Dictionary<string, string>();
            for (var i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0)
                {
                    continue;
                }
                var bone = lines[i].Split(',')[3];
                if (!first.ContainsKey(bone))
                {
                    first[bone] = lines[i];
                }
                last[bone] = lines[i];
            }
            foreach (var kv in first)
            {
                Debug.Log("[smoke] FIRST " + kv.Value);
                Debug.Log("[smoke] LAST  " + last[kv.Key]);
            }

            EditorApplication.Exit(0);
        }

        private static Transform Find(Transform root, string path)
        {
            var t = root.Find(path);
            return t;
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
