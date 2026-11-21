// Editor entry that decodes a song's karaoke bank with the same LiveAudio path
// the runtime player uses and writes it as a wav, so exported videos carry the
// original synchronized music. Usage:
//   Unity -batchmode -nographics -quit -projectPath . \
//     -executeMethod dance_lab_audio.ExportWav -logFile build.log
// Env: DANCE_SONG_ID=1004 DANCE_WAV_OUT=/path/song_1004.wav [DANCE_DATA_ROOT=...]
using System;
using System.IO;
using UnityEngine;
using DanceLab.Runtime;
using DanceLab.EditorTools;

public static class dance_lab_audio
{
    public static void ExportWav()
    {
        int songId = 1004;
        var songEnv = Environment.GetEnvironmentVariable("DANCE_SONG_ID");
        if (!string.IsNullOrEmpty(songEnv)) int.TryParse(songEnv, out songId);

        string outPath = Environment.GetEnvironmentVariable("DANCE_WAV_OUT");
        if (string.IsNullOrEmpty(outPath))
        {
            outPath = Path.Combine(ProjectDiag.ProjectRoot, "audio_out",
                                   $"song_{songId}.wav");
        }

        string dataRoot = Environment.GetEnvironmentVariable("DANCE_DATA_ROOT");
        if (string.IsNullOrEmpty(dataRoot))
        {
            dataRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Umamusume/umamusume_Data/Persistent");
        }

        var candidates = new[]
        {
            $"sound/l/{songId}/snd_bgm_live_{songId}_oke_02.awb",
            $"sound/l/{songId}/snd_bgm_live_{songId}_oke_01.awb",
        };

        GameMetaReader.AssetRow row = null;
        using (var meta = GameMetaReader.MetaDb.Open(Path.Combine(dataRoot, "meta")))
        {
            if (meta == null)
            {
                Debug.Log($"WAV_FAIL cannot open meta db under {dataRoot}");
                UnityEditor.EditorApplication.Exit(1);
                return;
            }
            foreach (var candidate in candidates)
            {
                row = meta.Lookup(candidate);
                if (row != null) break;
            }
        }
        if (row == null)
        {
            Debug.Log($"WAV_FAIL no karaoke bank in meta db for song {songId}");
            UnityEditor.EditorApplication.Exit(1);
            return;
        }
        Debug.Log($"WAV_BANK {row.name}");

        var bankPath = Path.Combine(dataRoot, "dat", row.hash.Substring(0, 2), row.hash);
        if (!File.Exists(bankPath))
        {
            Debug.Log($"WAV_FAIL missing bank file {bankPath}");
            UnityEditor.EditorApplication.Exit(1);
            return;
        }

        var bank = InstrumentalPlayer.ReadBank(bankPath, row.key);
        var waves = LiveAudio.ParseAfs2(bank);
        if (waves.Count == 0)
        {
            Debug.Log("WAV_FAIL bank is not afs2");
            UnityEditor.EditorApplication.Exit(1);
            return;
        }
        var pcm = LiveAudio.DecodeWavePcm(bank, waves[0]);
        if (pcm.samples == null || pcm.samples.Length == 0)
        {
            Debug.Log("WAV_FAIL decode produced no samples");
            UnityEditor.EditorApplication.Exit(1);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
        WriteWav(outPath, pcm);
        float seconds = pcm.frames / (float)pcm.rate;
        Debug.Log($"WAV_OK path={outPath} rate={pcm.rate} ch={pcm.channels} " +
                  $"frames={pcm.frames} seconds={seconds:F3}");
        UnityEditor.EditorApplication.Exit(0);
    }

    // Minimal RIFF writer: 16-bit little-endian pcm.
    static void WriteWav(string path, PcmBuffer pcm)
    {
        int channels = pcm.channels;
        int frames = pcm.frames;
        int dataBytes = frames * channels * 2;
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);                 // pcm
            bw.Write((short)channels);
            bw.Write(pcm.rate);
            bw.Write(pcm.rate * channels * 2);  // byte rate
            bw.Write((short)(channels * 2));    // block align
            bw.Write((short)16);                // bits
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            for (int i = 0; i < pcm.samples.Length; i++)
            {
                float f = Math.Max(-1f, Math.Min(1f, pcm.samples[i]));
                bw.Write((short)(f * 32767f));
            }
        }
    }
}
