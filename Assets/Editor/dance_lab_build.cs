// Builds the dance lab windows x64 mono player.
// The project pins il2cpp globally, so the script flips the standalone backend to
// mono for the build and restores the backend afterwards.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using DanceLab.EditorTools;
using UnityEditor.Build.Reporting;

public static class dance_lab_build
{
    static readonly string DEFAULT_DEST =
        System.IO.Path.Combine(ProjectDiag.ProjectRoot, "win_build", "DanceLab-Windows-x64");

    static string Dest
    {
        get
        {
            string env = System.Environment.GetEnvironmentVariable("DANCE_WIN_BUILD_DEST");
            return string.IsNullOrEmpty(env) ? DEFAULT_DEST : env;
        }
    }

    public static void Run()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Dest));

        var group = BuildTargetGroup.Standalone;
        var savedBackend = PlayerSettings.GetScriptingBackend(group);
        var savedDefs = PlayerSettings.GetScriptingDefineSymbolsForGroup(group);
        if (savedBackend != ScriptingImplementation.Mono2x)
        {
            PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.Mono2x);
            Debug.Log($"BACKEND_OVERRIDE saved={savedBackend} -> Mono2x");
        }

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/DanceLab.unity" },
            locationPathName = Dest + "/DanceLab.exe",
            target = BuildTarget.StandaloneWindows64,
            targetGroup = group,
            options = BuildOptions.None,
        };

        Debug.Log("BUILD_START target=windows64 mono dest=" + Dest);
        BuildReport rep = BuildPipeline.BuildPlayer(options);
        long mb = (long)(rep.summary.totalSize / (1024.0 * 1024.0));
        Debug.Log($"BUILD_END result={rep.summary.result} warnings=" +
                  $"{rep.summary.totalWarnings} errors={rep.summary.totalErrors} sizeMB={mb}");

        if (savedBackend != ScriptingImplementation.Mono2x)
        {
            PlayerSettings.SetScriptingBackend(group, savedBackend);
            PlayerSettings.SetScriptingDefineSymbolsForGroup(group, savedDefs);
            AssetDatabase.SaveAssets();
            Debug.Log("BACKEND_RESTORED " + PlayerSettings.GetScriptingBackend(group));
        }

        bool ok = rep.summary.result == BuildResult.Succeeded;
        Debug.Log(ok ? "BUILD_OK" : "BUILD_FAIL");
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
