using System.IO;
using UnityEditor;
using UnityEngine;

public static class dance_lab_material
{
    const string DIR = "Assets/DanceLab/Resources";
    const string PATH = DIR + "/boneproxy.mat";

    public static void Run()
    {
        Directory.CreateDirectory(DIR);

        Shader shader = null;
        foreach (var name in new[] { "Standard", "Universal Render Pipeline/Lit",
                                     "Unlit/Color", "Sprites/Default" })
        {
            shader = Shader.Find(name);
            if (shader != null)
            {
                Debug.Log("SHADER_PICKED " + name);
                break;
            }
        }

        if (shader == null)
        {
            Debug.LogError("NO_SHADER");
            EditorApplication.Exit(1);
            return;
        }

        var mat = AssetDatabase.LoadAssetAtPath<Material>(PATH);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, PATH);
        }
        else
        {
            mat.shader = shader;
        }

        mat.color = new Color(0.95f, 0.78f, 0.72f);
        mat.SetFloat("_Glossiness", 0.15f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("MATERIAL_OK " + PATH + " shader=" + shader.name);
        EditorApplication.Exit(0);
    }
}
