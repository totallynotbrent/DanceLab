using System.Collections.Generic;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// Builds the practice room itself: a glossy tiled floor, a pale backdrop wall,
    /// and evenly spaced spots for the cast. Everything is primitive geometry with
    /// Standard-material analogues so it renders identically in the stripped player.
    /// </summary>
    public static class DanceRoom
    {
        public static void Build(Transform parent, float halfWidth, float depth, float wallHeight)
        {
            AddLights(parent);

            var floorMat = MakeStd(ColorTile(0xdddddd), 0.1f, 0.85f);
            var wallMat = MakeStd(new Color(0.82f, 0.89f, 0.98f, 1f), 0f, 0.05f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(parent, false);
            floor.transform.position = new Vector3(0f, 0f, 0f);
            floor.transform.localScale = new Vector3(halfWidth * 2f / 10f, 1f, depth / 10f);
            PaintGrid(floor, floorMat);

            // the wall backs the stage, so the camera can sit on the audience side
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Backdrop";
            wall.transform.SetParent(parent, false);
            wall.transform.position = new Vector3(0f, wallHeight / 2f, -depth / 2f);
            wall.transform.localScale = new Vector3(halfWidth * 2f, wallHeight, 0.4f);
            foreach (var r in wall.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = wallMat;
            }
        }

        // flat studio wash so the scene is not crushed into the corner darkness
        private static void AddLights(Transform parent)
        {
            RenderSettings.ambientLight = new Color(0.75f, 0.8f, 0.9f, 1f);
            RenderSettings.ambientIntensity = 1.0f;

            var sunGo = new GameObject("StudioSun");
            sunGo.transform.SetParent(parent, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.4f;
            sun.color = new Color(1f, 0.98f, 0.94f, 1f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        // overlays a checker tile texture generated at runtime onto the floor
        private static void PaintGrid(GameObject floor, Material mat)
        {
            const int cells = 16;
            var tex = new Texture2D(cells * 8, cells * 8, TextureFormat.RGB24, false);
            for (var y = 0; y < tex.height; y++)
            {
                for (var x = 0; x < tex.width; x++)
                {
                    var cx = x / 8 % 2;
                    var cy = y / 8 % 2;
                    var shade = (cx + cy) % 2 == 0 ? 235 : 214;
                    tex.SetPixel(x, y, new Color(shade / 255f, shade / 255f, shade / 255f));
                }
            }
            tex.Apply();
            mat.mainTexture = tex;
            mat.mainTextureScale = new Vector2(1f, 1f);
            foreach (var r in floor.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat;
            }
        }

        private static Material MakeStd(Color color, float metallic, float smoothness)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        private static Color ColorTile(uint rgb)
        {
            return new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, 1f);
        }
    }
}
