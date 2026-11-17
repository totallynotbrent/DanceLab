// Installs a universal render pipeline asset into the project.
// The game's character materials use urp passes, so without a urp pipeline the
// meshes bind the material but rasterize nothing.
//
// A hand-rolled CreateInstance asset serializes with null resource blocks and
// the player null-refs inside the pipeline every frame, so the asset is made
// through unity's own creation wizard instead.
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class dance_lab_pipeline
{
    public static void Run()
    {
        Directory.CreateDirectory("Assets/Settings");

        var existing = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
            "Assets/New Universal Render Pipeline Asset.asset");
        var guids = existing == null
            ? System.Array.Empty<string>()
            : AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");

        if (guids.Length == 0)
        {
            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Assets/Create/Rendering/URP Asset (with Universal Renderer)");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            guids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
        }

        if (guids.Length == 0)
        {
            Debug.LogError("PIPELINE_FAIL no urp asset could be created");
            EditorApplication.Exit(1);
            return;
        }

        var pipe = existing != null
            ? existing
            : AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        pipe.supportsHDR = false;

        var pso = new SerializedObject(pipe);
        var lodCrossFade = pso.FindProperty("m_EnableLODCrossFade");
        if (lodCrossFade != null)
        {
            lodCrossFade.intValue = 0;
        }

        var lodDither = pso.FindProperty("m_LODCrossFadeDitheringType");
        if (lodDither != null)
        {
            lodDither.intValue = 0;
        }

        pso.ApplyModifiedPropertiesWithoutUndo();
        pipe.msaaSampleCount = 1;
        pipe.shadowDistance = 15f;
        pipe.shadowCascadeCount = 1;

        // the global settings asset carries the shader resources the pipeline
        // dereferences every frame.
        var settingsType = typeof(UniversalRenderPipelineAsset).Assembly.GetType(
            "UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings");
        var ensure = settingsType?.GetMethod("Ensure",
            System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.Static);
        ensure?.Invoke(null, new object[] { "Assets/Settings/", true });

        GraphicsSettings.defaultRenderPipeline = pipe;
        QualitySettings.renderPipeline = pipe;

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("PIPELINE_SET " + pipe.name);
        EditorApplication.Exit(0);
    }
}
