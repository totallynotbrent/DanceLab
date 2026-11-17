using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// Publishes the global shader values the game's toon shaders read every
    /// frame. Without them the character vertex shader displaces the mesh off
    /// screen and the bodies vanish, which is what the game's own renderer
    /// supplies through its global shade pass.
    /// </summary>
    public static class GlobalShade
    {
        private static bool rigReady;

        private static readonly int IdLightmapColor = Shader.PropertyToID("_Global_LightmapColor");
        private static readonly int IdLightmapShadow = Shader.PropertyToID("_Global_LightmapShadowColor");
        private static readonly int IdLightmapAdd = Shader.PropertyToID("_Global_LightmapDensityAddColor");
        private static readonly int IdLightmapModulate = Shader.PropertyToID("_Global_LightmapModulateColor");
        private static readonly int IdRimColor = Shader.PropertyToID("_GlobalRimColor");
        private static readonly int IdToonColor = Shader.PropertyToID("_GlobalToonColor");
        private static readonly int IdOutlineWidth = Shader.PropertyToID("_GlobalOutlineWidth");
        private static readonly int IdOutlineOffset = Shader.PropertyToID("_GlobalOutlineOffset");
        private static readonly int IdCameraFov = Shader.PropertyToID("_GlobalCameraFov");
        private static readonly int IdVertexDepth = Shader.PropertyToID("_GlobalVertexDepthLinear");
        private static readonly int IdFarClipLog = Shader.PropertyToID("_GlobalFarClipLog");
        private static readonly int IdFogColor = Shader.PropertyToID("_Global_FogColor");
        private static readonly int IdFogMinDistance = Shader.PropertyToID("_Global_FogMinDistance");
        private static readonly int IdFogLength = Shader.PropertyToID("_Global_FogLength");
        private static readonly int IdFogMaxDensity = Shader.PropertyToID("_Global_MaxDensity");
        private static readonly int IdFogMaxHeight = Shader.PropertyToID("_Global_MaxHeight");
        private static readonly int IdFogWorldOrigin = Shader.PropertyToID("_Global_FogWorld_Origin");
        private static readonly int IdUseOriginalLight = Shader.PropertyToID("_UseOriginalDirectionalLight");
        private static readonly int IdOriginalLightDir = Shader.PropertyToID("_OriginalDirectionalLightDir");
        private static readonly int IdMainLightPos = Shader.PropertyToID("_MainLightPosition");
        private static readonly int IdMainLightColor = Shader.PropertyToID("_MainLightColor");

        /// <summary>
        /// Keeps the scene rig alive and republishes every global the game's
        /// materials sample.
        /// </summary>
        public static void Publish(Camera cam)
        {
            EnsureRig();

            Shader.SetGlobalColor(IdLightmapColor, Color.white);
            Shader.SetGlobalColor(IdLightmapShadow, new Color(0.25f, 0.25f, 0.25f, 1f));
            Shader.SetGlobalColor(IdLightmapAdd, new Color(0f, 0f, 0f, 1f));
            Shader.SetGlobalColor(IdLightmapModulate, new Color(1f, 1f, 1f, 1f));

            Shader.SetGlobalColor(IdRimColor, Color.white);
            Shader.SetGlobalVector(IdToonColor, new Vector4(1f, 1f, 1f, 1f));
            Shader.SetGlobalFloat(IdOutlineWidth, 1f);
            Shader.SetGlobalFloat(IdOutlineOffset, 1f);

            Shader.SetGlobalColor(Shader.PropertyToID("_GlobalDirtColor"), new Color(0.35f, 0.254f, 0.215f, 1f));
            Shader.SetGlobalColor(Shader.PropertyToID("_GlobalDirtRimSpecularColor"), new Color(0.6f, 0.451f, 0.384f, 1f));
            Shader.SetGlobalColor(Shader.PropertyToID("_GlobalDirtToonColor"), new Color(0.28f, 0.19f, 0.14f, 1f));
            Shader.SetGlobalColor(Shader.PropertyToID("_AmbientColor"), new Color(0.212f, 0.227f, 0.259f, 1f));
            Shader.SetGlobalFloat(Shader.PropertyToID("_CylinderBlend"), 0f);
            Shader.SetGlobalFloat(Shader.PropertyToID("_RimHorizonOffset"), 0f);
            Shader.SetGlobalFloat(Shader.PropertyToID("_UVEmissivePower"), 0f);
            Shader.SetGlobalColor(Shader.PropertyToID("_RimColor2"), Color.black);
            Shader.SetGlobalVectorArray(
                Shader.PropertyToID("_MainParam"),
                new[] { Vector4.zero, Vector4.zero });
            Shader.SetGlobalVectorArray(
                Shader.PropertyToID("_HighParam1"),
                new[]
                {
                    new Vector4(0f, 0f, 0f, 1f),
                    new Vector4(0f, 0f, 0f, 1f),
                    Vector4.zero,
                });
            Shader.SetGlobalVectorArray(
                Shader.PropertyToID("_HighParam2"),
                new[] { new Vector4(0f, 0f, 0f, 1f), new Vector4(0f, 0f, 0f, 1f) });

            var colorArray = new Vector4[10];
            for (var i = 0; i < colorArray.Length; i++)
            {
                colorArray[i] = Vector4.zero;
            }

            Shader.SetGlobalVectorArray(Shader.PropertyToID("_ColorArray"), colorArray);
            Shader.SetGlobalFloatArray(Shader.PropertyToID("_DirtRate"), new[] { 0f, 0f, 0f });

            Shader.SetGlobalColor(IdFogColor, new Color(0.76f, 1f, 1f, 1f));
            Shader.SetGlobalVector(IdFogMinDistance, Vector4.zero);
            Shader.SetGlobalVector(IdFogLength, new Vector4(1000f, 1000f, 1000f, 1000f));
            Shader.SetGlobalFloat(IdFogMaxDensity, 1f);
            Shader.SetGlobalFloat(IdFogMaxHeight, 100f);
            Shader.SetGlobalVector(IdFogWorldOrigin, Vector4.zero);

            if (cam != null)
            {
                Shader.SetGlobalFloat(IdCameraFov, Mathf.Min(cam.fieldOfView / 30f, 1f));
                Shader.SetGlobalFloat(IdVertexDepth, cam.farClipPlane - cam.nearClipPlane);
                Shader.SetGlobalFloat(IdFarClipLog, Mathf.Log(cam.farClipPlane));
            }

            var mainDir = -(Quaternion.identity * Vector3.forward).normalized;
            Shader.SetGlobalFloat(IdUseOriginalLight, 1f);
            Shader.SetGlobalVector(IdOriginalLightDir, mainDir);
            Shader.SetGlobalVector(IdMainLightPos, new Vector4(mainDir.x, mainDir.y, mainDir.z, 0f));
            Shader.SetGlobalColor(IdMainLightColor, Color.white);
        }

        /// <summary>
        /// Creates the dark directional sun the game's shaders expect to find,
        /// keeping the engine lighting out of the toon result.
        /// </summary>
        private static void EnsureRig()
        {
            if (rigReady)
            {
                return;
            }

            var hasDirectional = false;
            foreach (var light in Object.FindObjectsOfType<Light>())
            {
                if (light.type == LightType.Directional)
                {
                    hasDirectional = true;
                    break;
                }
            }

            if (!hasDirectional)
            {
                var host = new GameObject("Directional Light");
                var light = host.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = Color.white;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                host.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            rigReady = true;
        }
    }
}
