// Builds the dance lab windows x64 player. the standalone scripting backend is
// pinned to il2cpp in ProjectSettings (see scriptingBackend.Standalone), so no
// backend flip is needed here.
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
        var backend = PlayerSettings.GetScriptingBackend(group);
        Debug.Log($"BUILD_BACKEND standalone={backend}");
        // local wine capture rig only: the kincsem editor has no windows il2cpp
        // module, so it may build mono on demand. CI never sets this and the
        // released player is always il2cpp.
        bool allowMono = System.Environment.GetEnvironmentVariable("DANCE_ALLOW_MONO_BUILD") == "1";
        bool monoFlip = false;
        var savedBackend = backend;
        if (backend == ScriptingImplementation.IL2CPP && allowMono)
        {
            PlayerSettings.SetScriptingBackend(group, ScriptingImplementation.Mono2x);
            monoFlip = true;
            Debug.Log("MONO_LOCAL_OVERRIDE for wine capture build");
        }
        else if (backend != ScriptingImplementation.IL2CPP)
        {
            Debug.LogError("standalone backend is not il2cpp; refusing to ship a mono build");
            EditorApplication.Exit(2);
            return;
        }

        var options = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/DanceLab.unity" },
            locationPathName = Dest + "/DanceLab.exe",
            target = BuildTarget.StandaloneWindows64,
            targetGroup = group,
            options = BuildOptions.None,
        };

        Debug.Log("BUILD_START target=windows64 backend=" + PlayerSettings.GetScriptingBackend(group) + " dest=" + Dest);
        BuildReport rep = BuildPipeline.BuildPlayer(options);
        long mb = (long)(rep.summary.totalSize / (1024.0 * 1024.0));
        Debug.Log($"BUILD_END result={rep.summary.result} warnings=" +
                  $"{rep.summary.totalWarnings} errors={rep.summary.totalErrors} sizeMB={mb}");

        if (monoFlip)
        {
            PlayerSettings.SetScriptingBackend(group, savedBackend);
            AssetDatabase.SaveAssets();
            Debug.Log("BACKEND_RESTORED " + PlayerSettings.GetScriptingBackend(group));
        }

        bool ok = rep.summary.result == BuildResult.Succeeded;
        Debug.Log(ok ? "BUILD_OK" : "BUILD_FAIL");
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // Forces a full script recompilation without producing a player. The editor
    // logs any compiler error as "error CS...." lines; the local CI gate greps
    // for them. Fast local sanity check that skips the il2cpp codegen cost.
    public static void SmokeCompile()
    {
        // deleting the stamp forces Assembly-CSharp (incl. this Editor asm) to
        // recompile on this domain reload-less pass; compilation errors are
        // printed to the editor log synchronously during import.
        string stamp = "Library/ScriptAssemblies/Editor stamp smoke";
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.DeleteAsset("Assets/__smoke__.cs");
        var tmp = "Assets/__smoke__.cs";
        System.IO.File.WriteAllText(System.IO.Path.Combine(ProjectDiag.ProjectRoot, tmp),
            "// touch file forcing script recompile\n");
        AssetDatabase.ImportAsset(tmp, ImportAssetOptions.ForceUpdate);
        AssetDatabase.DeleteAsset(tmp);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        // give the async pipeline a moment to emit errors into the log
        for (int i = 0; i < 20; i++) System.Threading.Thread.Sleep(250);
        Debug.Log("SMOKE_DONE");
        EditorApplication.Exit(0);
    }
}
