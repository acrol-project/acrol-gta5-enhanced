using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Acrol.Gta5.Formats
{
    /// <summary>One short mono clip of a bank.</summary>
    public sealed class AwcClip
    {
        public AwcClip(string name, int sampleRate, short[] samples)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Samples = samples ?? throw new ArgumentNullException(nameof(samples));
            if (sampleRate <= 0 || sampleRate > ushort.MaxValue) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            if (samples.Length == 0) throw new ArgumentException("The clip is empty.", nameof(samples));
            SampleRate = sampleRate;
        }

        public string Name { get; }
        public int SampleRate { get; }
        public short[] Samples { get; }
        public uint Id => AwcStreamWriter.WaveId(Name);
    }

    /// <summary>Writes an AWC audio container holding many independent mono clips in IMA ADPCM, the shape used for DJ lines.</summary>
    public sealed class AwcBankWriter
    {
        private const uint Magic = 0x54414441;     // "ADAT"

        /// <summary>
        /// Version 1, with a first-chunk index. The next flag bit (0xFF03) marks the clips as encrypted in the game's own
        /// banks; ours are stored in the clear, so it must stay off or a reader decrypts them into noise.
        /// </summary>
        private const uint VersionAndFlags = 0xFF010001;
        private const int ChunksPerClip = 3;
        private const int FormatBytes = 24;
        private const int SamplesPerPeak = 4096;
        private const byte CodecAdpcm = 4;
        private const byte TagData = 0x55;
        private const byte TagFormat = 0xFA;
        private const byte TagPeaks = 0x36;

        private readonly List<AwcClip> _clips;

        public AwcBankWriter(IEnumerable<AwcClip> clips)
        {
            if (clips == null) throw new ArgumentNullException(nameof(clips));
            _clips = clips.OrderBy(c => c.Id).ToList();     // the game looks clips up by identifier
            if (_clips.Count == 0) throw new ArgumentException("At least one clip is needed.", nameof(clips));
            if (_clips.Count * ChunksPerClip > ushort.MaxValue) throw new ArgumentException("Too many clips.", nameof(clips));
            if (_clips.Select(c => c.Id).Distinct().Count() != _clips.Count) throw new ArgumentException("Two clips have the same identifier.", nameof(clips));
        }

        public byte[] ToArray()
        {
            int tableBytes = 16 + _clips.Count * (2 + 4 + 8 * ChunksPerClip);
            var infos = new List<ulong>();
            using (var body = new MemoryStream())
            using (var b = new BinaryWriter(body))
            {
                void Begin(byte tag, long size)
                {
                    long offset = tableBytes + body.Position;
                    if (offset + size >= 1L << 28) throw new InvalidOperationException("The bank is too large for one container.");
                    infos.Add((ulong)offset | ((ulong)size << 28) | ((ulong)tag << 56));
                }

                foreach (AwcClip clip in _clips)
                {
                    byte[] data = Encode(clip.Samples);
                    Begin(TagData, data.Length);
                    b.Write(data);

                    ushort[] peaks = Peaks(clip.Samples);
                    Begin(TagFormat, FormatBytes);
                    b.Write(clip.Samples.Length);
                    b.Write(-1);                            // no loop
                    b.Write((ushort)clip.SampleRate);
                    b.Write((short)0);                      // headroom
                    b.Write(new byte[7]);                   // loop and play ranges, unused
                    b.Write(CodecAdpcm);
                    b.Write(peaks[0]);
                    b.Write((ushort)0);

                    Begin(TagPeaks, 2 * (peaks.Length - 1));
                    foreach (ushort peak in peaks.Skip(1)) b.Write(peak);
                }
                b.Flush();

                using (var ms = new MemoryStream())
                using (var w = new BinaryWriter(ms))
                {
                    w.Write(Magic);
                    w.Write(VersionAndFlags);
                    w.Write(_clips.Count);
                    w.Write(tableBytes);
                    for (int i = 0; i < _clips.Count; i++) w.Write((ushort)(i * ChunksPerClip));
                    foreach (AwcClip clip in _clips) w.Write(clip.Id | (uint)ChunksPerClip << 29);
                    foreach (ulong info in infos) w.Write(info);
                    w.Flush();
                    body.WriteTo(ms);
                    return ms.ToArray();
                }
            }
        }

        /// <summary>Whole chunks, except that the last one stops where the sound stops.</summary>
        private static byte[] Encode(short[] samples)
        {
            int chunks = (samples.Length + ImaAdpcm.SamplesPerChunk - 1) / ImaAdpcm.SamplesPerChunk;
            var buffer = new byte[chunks * ImaAdpcm.ChunkBytes];
            var state = new ImaAdpcm.State();
            for (int c = 0; c < chunks; c++)
                ImaAdpcm.EncodeChunk(samples, (long)c * ImaAdpcm.SamplesPerChunk, ref state, buffer, c * ImaAdpcm.ChunkBytes);

            int lastSamples = samples.Length - (chunks - 1) * ImaAdpcm.SamplesPerChunk;
            Array.Resize(ref buffer, (chunks - 1) * ImaAdpcm.ChunkBytes + 4 + (lastSamples + 1) / 2);
            return buffer;
        }

        /// <summary>Loudest level of each stretch of 4096 samples; always at least two values so the peak chunk is not empty.</summary>
        private static ushort[] Peaks(short[] samples)
        {
            var peaks = new ushort[Math.Max(2, (samples.Length + SamplesPerPeak - 1) / SamplesPerPeak)];
            for (int i = 0; i < samples.Length; i++)
            {
                int level = Math.Min(65535, Math.Abs((int)samples[i]) * 2);
                if (level > peaks[i / SamplesPerPeak]) peaks[i / SamplesPerPeak] = (ushort)level;
            }
            return peaks;
        }
    }
}
