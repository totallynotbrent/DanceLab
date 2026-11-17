using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using DanceLab.EditorTools;

namespace DanceLab.EditorTools
{
    /// <summary>Samples a subset of imported clips at fixed times so we can diff against source data.</summary>
    public static class Sampler
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("clip,t,path,prop,value");
            var names = new HashSet<string>(new[]
            {
                "anm_liv_son1001_1st_AC_B_c01",
                "anm_liv_son1001_1st_AC_B",
                "anm_liv_son1001_1st",
                "anm_liv_son1001_2nd_BR_B",
                "anm_liv_son1001_3rd",
            });

            var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/DanceAnim" });
            var rng = new System.Random(7);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null || !names.Contains(clip.name))
                {
                    continue;
                }

                var bindings = AnimationUtility.GetCurveBindings(clip);
                foreach (var b in bindings)
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    if (curve == null || curve.length == 0)
                    {
                        continue;
                    }

                    for (var k = 0; k < 12; k++)
                    {
                        var frac = rng.NextDouble();
                        var t = (float)(frac * Math.Max(clip.length, 0.001f));
                        var v = curve.Evaluate(t);
                        sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                            "{0},{1:R},{2},{3},{4:R}\n", clip.name, t, b.path, b.propertyName, v);
                    }
                }
            }

            File.WriteAllText(Path.Combine(ProjectDiag.Root, "unity_samples.csv"), sb.ToString());
            Debug.Log("[dancelab] samples: " + sb.Length);
            EditorApplication.Exit(0);
        }
    }
}
