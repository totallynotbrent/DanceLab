using UnityEditor;
using UnityEngine;

namespace DanceLab.EditorTools
{
    /// <summary>Creates legacy clips so their serialized yaml shape can be inspected.</summary>
    public static class ClipBuilder
    {
        public static void Run()
        {
            var folder = "Assets/Resources/generated";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets/Resources", "generated");
            }

            var euler = new AnimationClip { legacy = true, frameRate = 30f };
            var ec = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.5f, 90f));
            euler.SetCurve("Position/Hip", typeof(Transform), "localEulerAnglesRaw.x", ec);
            AssetDatabase.CreateAsset(euler, folder + "/probe_euler.anim");

            var pos = new AnimationClip { legacy = true, frameRate = 30f };
            var pc = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(1f, 2f));
            pos.SetCurve("Position/Hip", typeof(Transform), "localPosition.x", pc);
            AssetDatabase.CreateAsset(pos, folder + "/probe_pos.anim");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[dancelab] probe clips written");
            EditorApplication.Exit(0);
        }
    }
}
