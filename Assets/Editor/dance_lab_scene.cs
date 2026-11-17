using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using DanceLab.Runtime;

public static class dance_lab_scene
{
    const string SCENE_DIR = "Assets/Scenes";
    const string SCENE_PATH = SCENE_DIR + "/DanceLab.unity";

    public static void Run()
    {
        Directory.CreateDirectory(SCENE_DIR);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
            NewSceneMode.Single);

        var camGo = new GameObject("LabCamera");
        var cam = camGo.AddComponent<Camera>();
        camGo.tag = "MainCamera";
        cam.transform.position = new Vector3(0f, 1.5f, -3.4f);
        cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.13f, 0.16f);

        var lightGo = new GameObject("KeyLight");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(35f, -140f, 0f);

        var fillGo = new GameObject("FillLight");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.45f;
        fillGo.transform.rotation = Quaternion.Euler(15f, 40f, 0f);

        var bootstrapGo = new GameObject("LabBootstrap");
        var bootstrap = bootstrapGo.AddComponent<LabBootstrap>();
        bootstrap.labCamera = cam;

        var shotGo = new GameObject("ShotRecorder");
        var recorder = shotGo.AddComponent<ShotRecorder>();
        recorder.count = 14;
        recorder.interval = 1.0f;
        recorder.startDelay = 1.5f;

        EditorSceneManager.SaveScene(scene, SCENE_PATH);
        Debug.Log("SCENE_OK " + SCENE_PATH);
        EditorApplication.Exit(0);
    }
}
