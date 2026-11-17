using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using DanceLab.EditorTools;

namespace DanceLab.EditorTools
{
    /// Samples imported clips exactly at source key timestamps to verify lossless roundtrip.
    public static class KeySampler
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("clip,t,path,prop,value");
            var names = new[]
            {
                "anm_liv_son1001_1st_AC_B_c01",
                "anm_liv_son1001_1st_AC_B",
                "anm_liv_son1001_2nd_BR_B",
                "anm_liv_son1001_3rd",
            };

            foreach (var name in names)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/DanceAnim/" + name + ".anim");
                if (clip == null) { continue; }

                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    if (curve == null || curve.length == 0) continue;
                    for (var k = 0; k < curve.length; k++)
                    {
                        var t = curve.keys[k].time;
                        var v = curve.Evaluate(t);
                        sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                            "{0},{1:R},{2},{3},{4:R}\n", clip.name, t, b.path, b.propertyName, v);
                    }
                }
            }

            File.WriteAllText(Path.Combine(ProjectDiag.Root, "key_samples.csv"), sb.ToString());
            Debug.Log("[dancelab] key samples written");
            EditorApplication.Exit(0);
        }
    }
}
