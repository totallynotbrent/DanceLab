using System;
using System.Collections.Generic;
using System.IO;

namespace DanceLab.Runtime
{
    /// <summary>
    /// The bridge UmaLauncher speaks: the sibling selection.json it writes on
    /// launch and the Config.json holding the game install path. DanceLab is
    /// the viewer here, so the launcher's pick decides routine, cast dresses
    /// and stage; the player itself only learns to read these files.
    /// </summary>
    [Serializable]
    public sealed class LauncherSelection
    {
        public int music_id;
        public string title = "";
        public int member_count;
        public int stage_id;
        public List<LauncherSlot> slots = new List<LauncherSlot>();
    }

    [Serializable]
    public sealed class LauncherSlot
    {
        public int position;
        public int chara_id;
        public int dress_id;
    }

    public static class LauncherBridge
    {
        /// <summary>Looks for selection.json beside the running exe.</summary>
        public static LauncherSelection LoadSelection()
        {
            var path = System.Environment.GetEnvironmentVariable("DANCE_SELECTION_JSON");
            if (string.IsNullOrEmpty(path))
            {
                path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selection.json");
            }

            if (!File.Exists(path))
            {
                UnityEngine.Debug.Log($"[dancelab] no selection file at {path}");
                return null;
            }

            try
            {
                var sel = UnityEngine.JsonUtility.FromJson<LauncherSelection>(File.ReadAllText(path));
                File.Delete(path);
                UnityEngine.Debug.Log($"[dancelab] consumed selection.json music_id={sel?.music_id} slots={sel?.slots?.Count}");
                return sel;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[dancelab] could not read selection.json: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Reads main_path from the sibling Config.json. Empty when the file or
        /// the field is absent, leaving the default resolution in charge.
        /// </summary>
        public static string LoadMainPath()
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config.json");
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                var body = File.ReadAllText(path);
                const string marker = "\"main_path\"";
                var at = body.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (at < 0)
                {
                    return null;
                }

                var colon = body.IndexOf(':', at);
                var quote = body.IndexOf('"', colon + 1);
                var close = quote < 0 ? -1 : body.IndexOf('"', quote + 1);
                if (quote < 0 || close <= quote)
                {
                    return null;
                }

                return body.Substring(quote + 1, close - quote - 1);
            }
            catch
            {
                return null;
            }
        }
    }
}
