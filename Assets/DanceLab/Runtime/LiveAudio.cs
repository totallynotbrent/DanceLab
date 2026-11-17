using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DanceLab.Runtime
{
    /// <summary>One wave entry spliced out of an awb container.</summary>
    public sealed class AwbWave
    {
        public int wave_id;
        public long offset;
        public long length;
    }

    /// <summary>
    /// Decoded PCM for one wave: interleaved 32 bit floats, channel count and rate.
    /// </summary>
    public struct PcmBuffer
    {
        public float[] samples;
        public int channels;
        public int rate;

        /// <summary>Total sample frames, ignoring channel interleaving.</summary>
        public int frames => samples == null || channels <= 0 ? 0 : samples.Length / channels;

        /// <summary>Duration of the buffer in seconds.</summary>
        public float seconds => rate <= 0 ? 0f : (float)frames / rate;
    }

    /// <summary>
    /// Reads afs2 (.awb) wave banks and decodes the crc-hca stream inside them into
    /// plain PCM. The container parsing and the hca decode use the techniques from
    /// ClHcaSharp and the game's own client key mixing, neither of which touches the
    /// unity api, so the whole path is safe to run on a worker thread.
    /// </summary>
    public static class LiveAudio
    {
        /// <summary>Hca key constant from the game client, mixed per bank with the awb subkey.</summary>
        private const ulong BaseKey = 75923756697503UL;

        /// <summary>
        /// Parses the afs2 header of an awb bank and returns its wave entries.
        /// Empty when the bytes are not an afs2 container.
        /// </summary>
        public static List<AwbWave> ParseAfs2(byte[] bank)
        {
            var waves = new List<AwbWave>();
            if (bank == null || bank.Length < 0x14 ||
                bank[0] != 'A' || bank[1] != 'F' || bank[2] != 'S' || bank[3] != '2')
            {
                return waves;
            }

            var offset_size = bank[5];
            var waveid_align = BitConverter.ToUInt16(bank, 6);
            var total = BitConverter.ToInt32(bank, 8);
            var offset_align = BitConverter.ToUInt16(bank, 0x0c);

            var pos = 0x10;
            for (var i = 0; i < total; i++)
            {
                var wave_id = waveid_align == 2
                    ? BitConverter.ToUInt16(bank, pos + i * waveid_align)
                    : BitConverter.ToInt32(bank, pos + i * waveid_align);
                waves.Add(new AwbWave { wave_id = wave_id });
            }
            pos += total * waveid_align;

            for (var i = 0; i < total; i++)
            {
                var start = ReadOffset(bank, pos, i, offset_size);
                var end = ReadOffset(bank, pos, i + 1, offset_size);
                if (start % offset_align > 0)
                {
                    start += offset_align - start % offset_align;
                }
                if (end % offset_align > 0 && end < bank.Length)
                {
                    end += offset_align - end % offset_align;
                }
                waves[i].offset = start;
                waves[i].length = end - start;
            }
            return waves;
        }

        private static long ReadOffset(byte[] bank, int base_pos, int index, int size)
        {
            var p = base_pos + index * size;
            return size == 4 ? BitConverter.ToUInt32(bank, p) : BitConverter.ToUInt16(bank, p);
        }

        /// <summary>Mixes the wave bank's subkey into the client base key.</summary>
        public static ulong DeriveKey(ushort subkey)
        {
            var mix = ((ulong)subkey << 16) | (ulong)((ushort)~subkey + 2u);
            unchecked
            {
                return BaseKey * mix;
            }
        }

        /// <summary>
        /// Decodes one hca wave out of an awb bank into interleaved pcm floats.
        /// Pure computation with no unity api, so it runs on a worker thread.
        /// Throws when the wave payload cannot be decoded.
        /// </summary>
        public static PcmBuffer DecodeWavePcm(byte[] bank, AwbWave wave)
        {
            var subkey = BitConverter.ToUInt16(bank, 0x0e);
            var key = DeriveKey(subkey);

            var hca = new byte[wave.length];
            Array.Copy(bank, wave.offset, hca, 0, (int)wave.length);

            using var ms = new MemoryStream(hca);
            var dec = new ClHcaSharp.HcaDecoder(ms, key);
            var info = dec.HcaInfo;
            var channels = info.ChannelCount;
            var spb = info.SamplesPerBlock;

            // the encoder delay shifts the start of the real audio, so drop it first.
            var delay_blocks = info.EncoderDelay / spb;
            for (var b = 0; b < delay_blocks; b++)
            {
                var skip = new byte[info.BlockSize];
                var got = 0;
                while (got < info.BlockSize)
                {
                    var n = ms.Read(skip, got, info.BlockSize - got);
                    if (n <= 0)
                    {
                        break;
                    }
                    got += n;
                }
            }

            var total_samples = (info.BlockCount - delay_blocks) * spb - info.EncoderDelay % spb;
            if (total_samples < 0)
            {
                total_samples = 0;
            }
            var pcm = new float[total_samples * channels];
            var block = new byte[info.BlockSize];
            var chans = new short[channels][];
            for (var c = 0; c < channels; c++)
            {
                chans[c] = new short[spb];
            }

            var written = 0;
            for (var b = delay_blocks; b < info.BlockCount; b++)
            {
                var got = 0;
                while (got < info.BlockSize)
                {
                    var n = ms.Read(block, got, info.BlockSize - got);
                    if (n <= 0)
                    {
                        break;
                    }
                    got += n;
                }
                if (got < info.BlockSize)
                {
                    break;
                }
                dec.DecodeBlock(block);
                dec.ReadSamples16(chans);
                for (var s = 0; s < spb; s++)
                {
                    for (var c = 0; c < channels; c++)
                    {
                        if (written < pcm.Length)
                        {
                            pcm[written++] = chans[c][s] / 32768f;
                        }
                    }
                }
            }

            return new PcmBuffer { samples = pcm, channels = channels, rate = info.SamplingRate };
        }

        /// <summary>
        /// Builds a unity clip from a decoded buffer. Main thread only.
        /// Null when the buffer carries no samples.
        /// </summary>
        public static AudioClip ToClip(PcmBuffer pcm, string clip_name)
        {
            if (pcm.samples == null || pcm.samples.Length == 0 || pcm.channels <= 0 || pcm.rate <= 0)
            {
                return null;
            }

            var clip = AudioClip.Create(clip_name, pcm.frames, pcm.channels, pcm.rate, false);
            clip.SetData(pcm.samples, 0);
            return clip;
        }
    }
}
