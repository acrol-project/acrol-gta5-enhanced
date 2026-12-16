using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Acrol.Gta5.Formats
{
    /// <summary>One channel of a multi-channel stream. All channels must have the same length.</summary>
    public sealed class AwcChannel
    {
        public AwcChannel(string name, short[] samples)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Samples = samples ?? throw new ArgumentNullException(nameof(samples));
        }

        public string Name { get; }
        public short[] Samples { get; }

        /// <summary>Identifier the game uses to find the channel: the low 29 bits of the name's hash.</summary>
        public uint Id => AwcStreamWriter.WaveId(Name);
    }

    /// <summary>A named value attached to a position in the stream, for example the track ID to display.</summary>
    public sealed class AwcMarker
    {
        public AwcMarker(string name, float value, uint sampleOffset)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Value = value;
            Bits = BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);
            SampleOffset = sampleOffset;
        }

        public string Name { get; }
        public float Value { get; }

        /// <summary>The four bytes stored as the marker's value: a float, or the hash of a word such as "intro_start".</summary>
        public uint Bits { get; private set; }

        /// <summary>A marker whose value is a word, stored as its hash.</summary>
        public static AwcMarker Word(string name, string word, uint sampleOffset)
        {
            return new AwcMarker(name, 0f, sampleOffset) { Bits = Joaat.Hash(word) };
        }
        public uint SampleOffset { get; }
    }

    /// <summary>
    /// Writes an AWC audio container holding one multi-channel stream in IMA ADPCM, the shape used for radio.
    /// </summary>
    public sealed class AwcStreamWriter
    {
        private const uint Magic = 0x54414441;     // "ADAT"
        private const ushort Version = 1;
        private const ushort Flags = 0xFF05;       // chunk index table present, multi-channel stream
        private const int BlockSize = 0x80000;
        private const int BlockHeaderArea = 2048;  // per-channel headers and seek entries, padded
        private const int ChannelHeaderBytes = 24;
        private const byte CodecAdpcm = 4;

        private const byte TagStreamFormat = 0x48;
        private const byte TagData = 0x55;
        private const byte TagSeekTable = 0xA3;
        private const byte TagMarkers = 0xBD;

        /// <summary>The data chunk size is stored in 28 bits.</summary>
        private const long MaxDataBytes = (1L << 28) - 1;

        private readonly List<AwcChannel> _channels;
        private readonly List<AwcMarker> _markers;
        private readonly int _sampleRate;
        private readonly int _entriesPerBlock;
        private readonly long _samples;
        private readonly int _blockCount;

        public AwcStreamWriter(IEnumerable<AwcChannel> channels, int sampleRate, IEnumerable<AwcMarker>? markers = null)
        {
            if (channels == null) throw new ArgumentNullException(nameof(channels));
            // The game looks channels up by identifier, so they are stored in identifier order.
            _channels = channels.OrderBy(c => c.Id).ToList();
            _markers = (markers ?? Enumerable.Empty<AwcMarker>()).OrderBy(m => m.SampleOffset).ToList();
            _sampleRate = sampleRate;

            if (_channels.Count == 0) throw new ArgumentException("At least one channel is needed.", nameof(channels));
            if (_channels.Select(c => c.Id).Distinct().Count() != _channels.Count) throw new ArgumentException("Two channels have the same identifier.", nameof(channels));
            if (sampleRate <= 0 || sampleRate > ushort.MaxValue) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            _samples = _channels[0].Samples.LongLength;
            if (_samples == 0) throw new ArgumentException("The stream is empty.", nameof(channels));
            if (_channels.Any(c => c.Samples.LongLength != _samples)) throw new ArgumentException("All channels must have the same length.", nameof(channels));
            if (_samples > uint.MaxValue) throw new ArgumentException("The stream is too long.", nameof(channels));

            int n = _channels.Count;
            _entriesPerBlock = EntriesPerBlock(n);
            if (_entriesPerBlock < 1) throw new ArgumentException("Too many channels.", nameof(channels));

            if (!Fits(n, _samples)) throw new ArgumentException("The stream is too long for one container.", nameof(channels));
            _blockCount = (int)Blocks(n, _samples);
        }

        /// <summary>Whether a stream of this many samples per channel can be stored in one container.</summary>
        public static bool Fits(int channels, long samples) => Blocks(channels, samples) * BlockSize <= MaxDataBytes;

        /// <summary>Size of the container for a stream, known before its sound is.</summary>
        public static long ComputeLength(int channels, long samples, int markers)
        {
            long blocks = Blocks(channels, samples);
            return HeaderBytes(channels, (int)blocks, markers) + blocks * BlockSize;
        }

        private static int EntriesPerBlock(int channels) =>
            Math.Min((BlockSize - BlockHeaderArea) / (ImaAdpcm.ChunkBytes * channels), (BlockHeaderArea - ChannelHeaderBytes * channels) / (4 * channels));

        private static long Blocks(int channels, long samples)
        {
            long chunks = (samples + ImaAdpcm.SamplesPerChunk - 1) / ImaAdpcm.SamplesPerChunk;
            int perBlock = EntriesPerBlock(channels);
            return (chunks + perBlock - 1) / perBlock;
        }

        private static int TableSize(int channels, int markers) => 16 + 6 * (channels + 1) + 8 * (markers > 0 ? 4 : 3);

        private static int HeaderBytes(int channels, int blocks, int markers) =>
            (TableSize(channels, markers) + 12 + 16 * channels + 16 * markers + 4 * blocks + 15) / 16 * 16;

        public static uint WaveId(string name) => Joaat.Hash(name) & 0x1FFFFFFF;

        private int SamplesPerBlock => _entriesPerBlock * ImaAdpcm.SamplesPerChunk;
        private int StreamCount => _channels.Count + 1;
        private int ChunkCount => _markers.Count > 0 ? 4 : 3;
        private int TableBytes => TableSize(_channels.Count, _markers.Count);
        private int FormatBytes => 12 + 16 * _channels.Count;
        private int MarkerBytes => 16 * _markers.Count;
        private int SeekBytes => 4 * _blockCount;
        private int DataOffset => HeaderBytes(_channels.Count, _blockCount, _markers.Count);

        public long ComputeLength() => DataOffset + (long)_blockCount * BlockSize;

        public byte[] ToArray()
        {
            using (var ms = new MemoryStream())
            {
                Write(ms);
                return ms.ToArray();
            }
        }

        public void Write(Stream output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));

            int formatOffset = TableBytes;
            int markerOffset = formatOffset + FormatBytes;
            int seekOffset = markerOffset + MarkerBytes;
            bool hasMarkers = _markers.Count > 0;

            using (var head = new MemoryStream())
            using (var w = new BinaryWriter(head))
            {
                w.Write(Magic);
                w.Write(Version);
                w.Write(Flags);
                w.Write(StreamCount);
                w.Write(TableBytes);

                // Index of each stream's first chunk. Stream 0 describes the whole stream; the others are the channels.
                w.Write((ushort)0);
                w.Write((ushort)3);
                for (int c = 1; c < _channels.Count; c++) w.Write((ushort)ChunkCount);

                w.Write(3u << 29);
                for (int c = 0; c < _channels.Count; c++)
                    w.Write(_channels[c].Id | (c == 0 && hasMarkers ? 1u << 29 : 0u));

                WriteChunkInfo(w, TagStreamFormat, formatOffset, FormatBytes);
                WriteChunkInfo(w, TagData, DataOffset, (long)_blockCount * BlockSize);
                WriteChunkInfo(w, TagSeekTable, seekOffset, SeekBytes);
                if (hasMarkers) WriteChunkInfo(w, TagMarkers, markerOffset, MarkerBytes);

                w.Write(_blockCount);
                w.Write(BlockSize);
                w.Write(_channels.Count);
                foreach (AwcChannel c in _channels)
                {
                    w.Write(c.Id);
                    w.Write((uint)_samples);
                    w.Write((short)0);              // headroom
                    w.Write((ushort)_sampleRate);
                    w.Write(CodecAdpcm);
                    w.Write((byte)0);
                    w.Write((ushort)0);
                }

                foreach (AwcMarker m in _markers)
                {
                    w.Write(Joaat.Hash(m.Name));
                    w.Write(m.Bits);
                    w.Write(m.SampleOffset);
                    w.Write(0u);
                }

                for (int b = 0; b < _blockCount; b++) w.Write((uint)((long)b * SamplesPerBlock));

                while (head.Position < DataOffset) w.Write((byte)0);
                w.Flush();
                head.WriteTo(output);
            }

            var states = new ImaAdpcm.State[_channels.Count];
            var block = new byte[BlockSize];
            for (int b = 0; b < _blockCount; b++)
            {
                Array.Clear(block, 0, block.Length);
                long blockStart = (long)b * SamplesPerBlock;
                long remaining = _samples - blockStart;
                int samplesHere = (int)Math.Min(remaining, SamplesPerBlock);
                int entries = (samplesHere + ImaAdpcm.SamplesPerChunk - 1) / ImaAdpcm.SamplesPerChunk;
                int seekBase = ChannelHeaderBytes * _channels.Count;

                for (int c = 0; c < _channels.Count; c++)
                {
                    int h = ChannelHeaderBytes * c;
                    PutInt32(block, h, c * entries);        // index of this channel's first chunk in the block
                    PutInt32(block, h + 4, entries);
                    PutInt32(block, h + 8, 0);              // samples to skip
                    PutInt32(block, h + 12, samplesHere);

                    for (int e = 0; e < entries; e++)
                    {
                        int index = c * entries + e;
                        long chunkStart = blockStart + (long)e * ImaAdpcm.SamplesPerChunk;
                        PutInt32(block, seekBase + 4 * index, (int)chunkStart);
                        ImaAdpcm.EncodeChunk(_channels[c].Samples, chunkStart, ref states[c], block, BlockHeaderArea + index * ImaAdpcm.ChunkBytes);
                    }
                }
                output.Write(block, 0, block.Length);
            }
        }

        private static void WriteChunkInfo(BinaryWriter w, byte tag, long offset, long size)
        {
            w.Write((ulong)offset | ((ulong)size << 28) | ((ulong)tag << 56));
        }

        private static void PutInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }
    }
}
