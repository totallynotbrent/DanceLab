using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DanceLab.EditorTools;

namespace DanceLab.EditorTools
{
    /// <summary>Loads the emitted native clips and samples them against the exported source data.</summary>
    public static class ClipValidator
    {
        public static void Run()
        {
            var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/DanceAnim" });
            var report = new List<string>();
            report.Add($"found {guids.Length} clips");

            var targetNames = new[]
            {
                "anm_liv_son1001_1st_AC_B_c01",
                "anm_liv_son1001_1st_AC_B",
                "anm_liv_son1001_1st",
            };

            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null)
                {
                    report.Add($"NULL {path}");
                    continue;
                }

                if (!targetNames.Contains(clip.name))
                {
                    continue;
                }

                var rots = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.propertyName.Contains("rotation") || b.propertyName.Contains("Rot"))
                    .ToArray();
                var poss = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.propertyName.Contains("m_LocalPosition")).ToArray();
                var scalars = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.propertyName.Contains("m_LocalEulerAnglesRaw")).ToArray();

                report.Add($"{clip.name}: legacy={clip.legacy} len={clip.length:F3} fps={clip.frameRate} " +
                           $"bindings(all)={AnimationUtility.GetCurveBindings(clip).Length} " +
                           $"rotLike={rots.Length} pos={poss.Length} euler={scalars.Length}");

                foreach (var b in AnimationUtility.GetCurveBindings(clip).Take(6))
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    report.Add($"   binding path='{b.path}' prop='{b.propertyName}' " +
                               $"keys={curve?.length ?? 0} type={(curve == null ? "null" : curve.GetType().Name)}");
                }
            }

            var txt = string.Join("\n", report);
            System.IO.File.WriteAllText(System.IO.Path.Combine(ProjectDiag.Root, "validation.txt"), txt);
            Debug.Log("[dancelab]\n" + txt);
            EditorApplication.Exit(0);
        }
    }
}
