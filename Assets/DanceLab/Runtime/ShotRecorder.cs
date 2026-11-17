using System;
using System.IO;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>
    /// Captures screenshots on a fixed schedule so a headless wine run leaves a reviewable
    /// frame set behind. Writes to the path given by DANCE_SHOT_DIR when set.
    ///
    /// The capture is the slowest thing in the loop, so the frame is scaled down and
    /// encoded as jpeg: a full-size png encode costs more than the frame budget and
    /// drags the whole recording down to a handful of frames per second.
    /// </summary>
    public sealed class ShotRecorder : MonoBehaviour
    {
        public float startDelay = 1.0f;
        public float interval = 1.0f;
        public int count = 12;
        public int width = 1280;
        public int height = 720;

        private int taken;
        private float next;
        private RenderTexture target;
        private Texture2D readout;

        private void Start()
        {
            interval = EnvFloat("DANCE_SHOT_INTERVAL", interval);
            count = EnvInt("DANCE_SHOT_COUNT", count);
            width = EnvInt("DANCE_SHOT_WIDTH", width);
            height = EnvInt("DANCE_SHOT_HEIGHT", height);

            var dir = Environment.GetEnvironmentVariable("DANCE_SHOT_DIR");
            if (string.IsNullOrEmpty(dir))
            {
                var root = Directory.GetParent(Application.dataPath);
                dir = root != null ? Path.Combine(root.FullName, "shots") : "shots";
            }
            Directory.CreateDirectory(dir);
            shotDir = dir;

            var label = Environment.GetEnvironmentVariable("DANCE_SHOT_TAG");
            if (string.IsNullOrEmpty(label))
            {
                label = "shot";
            }
            tag = label;

            next = startDelay;
        }

        private static float EnvFloat(string name, float fallback)
        {
            var raw = Environment.GetEnvironmentVariable(name);
            return float.TryParse(raw, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
        }

        private static int EnvInt(string name, int fallback)
        {
            var raw = Environment.GetEnvironmentVariable(name);
            return int.TryParse(raw, out var v) ? v : fallback;
        }

        private string shotDir;
        private string tag;

        private void Update()
        {
            if (taken >= count)
            {
                return;
            }

            if (Time.time < next)
            {
                return;
            }

            next = Time.time + interval;
            Capture();
        }

        private void Capture()
        {
            var started = Time.realtimeSinceStartup;
            var bytes = GrabJpeg();
            if (bytes == null)
            {
                return;
            }

            var path = Path.Combine(shotDir, $"{tag}_{taken:000}_{Time.time:F2}.jpg");
            File.WriteAllBytes(path, bytes);
            Debug.Log($"[shot] wrote {path} ({bytes.Length} bytes, {(Time.realtimeSinceStartup - started) * 1000f:F1} ms)");
            taken++;
        }

        /// <summary>
        /// Writes the current frame to the given path, so a capture that drives its
        /// own clock picks the name of every frame it takes.
        /// </summary>
        public bool WriteFrame(string path)
        {
            var bytes = GrabJpeg();
            if (bytes == null)
            {
                return false;
            }

            File.WriteAllBytes(path, bytes);
            return true;
        }

        // encodes the screen at the configured size
        private byte[] GrabJpeg()
        {
            var source = ScreenCapture.CaptureScreenshotAsTexture();
            if (source == null)
            {
                return null;
            }

            var scaled = Scale(source, width, height);
            var bytes = scaled.EncodeToJPG(90);
            if (scaled != readout)
            {
                UnityEngine.Object.Destroy(scaled);
            }
            if (scaled != source)
            {
                UnityEngine.Object.Destroy(source);
            }
            return bytes;
        }

        // scales the grabbed frame into a smaller texture so the encode stays cheap
        private Texture2D Scale(Texture2D source, int dstWidth, int dstHeight)
        {
            if (source.width == dstWidth && source.height == dstHeight)
            {
                return source;
            }

            if (target == null || target.width != dstWidth || target.height != dstHeight)
            {
                if (target != null)
                {
                    UnityEngine.Object.Destroy(target);
                }
                target = new RenderTexture(dstWidth, dstHeight, 0, RenderTextureFormat.ARGB32);
                target.filterMode = FilterMode.Bilinear;
            }

            Graphics.Blit(source, target);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            if (readout == null || readout.width != dstWidth || readout.height != dstHeight)
            {
                if (readout != null)
                {
                    UnityEngine.Object.Destroy(readout);
                }
                readout = new Texture2D(dstWidth, dstHeight, TextureFormat.RGB24, false);
            }
            readout.ReadPixels(new Rect(0, 0, dstWidth, dstHeight), 0, 0);
            readout.Apply(false);
            RenderTexture.active = previous;
            return readout;
        }

        private void OnDestroy()
        {
            if (target != null)
            {
                UnityEngine.Object.Destroy(target);
            }
            if (readout != null)
            {
                UnityEngine.Object.Destroy(readout);
            }
        }
    }
}
