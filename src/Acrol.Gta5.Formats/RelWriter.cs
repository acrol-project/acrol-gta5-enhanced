using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>One named entry of an audio data file.</summary>
    public sealed class RelItem
    {
        public RelItem(string name, byte[] data)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Data = data ?? throw new ArgumentNullException(nameof(data));
        }

        public string Name { get; }
        public uint Hash => Joaat.Hash(Name);
        public byte[] Data { get; }

        /// <summary>Offsets inside <see cref="Data"/> of hashes that refer to other entries of the same file.</summary>
        public List<int> HashOffsets { get; } = new List<int>();

        /// <summary>Offsets inside <see cref="Data"/> of hashes that refer to a wave pack.</summary>
        public List<int> PackOffsets { get; } = new List<int>();
    }

    /// <summary>
    /// Writes the container shared by audio data files (.rel): a data block, a wave pack name table,
    /// an index of entries, and two tables locating the hashes inside the data block.
    /// </summary>
    public sealed class RelWriter
    {
        public const uint SpeechVersion = 4;
        public const uint SoundsVersion = 54;
        public const uint GameVersion = 151;

        /// <summary>First four bytes of the data block. They grow with each official release, so probably a build number.</summary>
        private const uint DataPrefix = 0x0072B12C;

        /// <summary>The same for speech data: the value of an official pack whose table holds radio DJ lines.</summary>
        private const uint SpeechDataPrefix = 0x01FC72F5;

        private const int HeaderBytes = 8;

        private readonly uint _version;
        private readonly List<RelItem> _items = new List<RelItem>();
        private readonly List<string> _packNames = new List<string>();

        public RelWriter(uint version) { _version = version; }

        public void Add(RelItem item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            if (_items.Any(i => i.Hash == item.Hash)) throw new ArgumentException($"An entry named '{item.Name}' (or with the same hash) already exists.", nameof(item));
            _items.Add(item);
        }

        public void AddPackName(string name)
        {
            if (!_packNames.Contains(name)) _packNames.Add(name);
        }

        public byte[] ToArray()
        {
            var offsets = new Dictionary<RelItem, int>();
            int dataLength = 4;
            foreach (RelItem item in _items)
            {
                offsets[item] = dataLength;
                dataLength += item.Data.Length;
            }

            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(_version);
                w.Write(dataLength);
                w.Write(_version == SpeechVersion ? SpeechDataPrefix : DataPrefix);
                foreach (RelItem item in _items) w.Write(item.Data);

                byte[][] names = _packNames.Select(n => Encoding.ASCII.GetBytes(n + "\0")).ToArray();
                w.Write(4 + 4 * names.Length + names.Sum(n => n.Length));
                w.Write(names.Length);
                int nameOffset = 0;
                foreach (byte[] n in names)
                {
                    w.Write(nameOffset);
                    nameOffset += n.Length;
                }
                foreach (byte[] n in names) w.Write(n);

                // Index order as found in working files: by the low byte of the hash, then by the hash.
                // Speech data is the exception: by the hash alone.
                w.Write(_items.Count);
                foreach (RelItem item in _items.OrderBy(i => _version == SpeechVersion ? 0 : i.Hash & 0xFF).ThenBy(i => i.Hash))
                {
                    w.Write(item.Hash);
                    w.Write(offsets[item]);
                    w.Write(item.Data.Length);
                }

                // These two tables hold positions counted from the start of the file.
                WriteOffsetTable(w, _items.SelectMany(i => i.HashOffsets.Select(o => offsets[i] + o + HeaderBytes)));
                WriteOffsetTable(w, _items.SelectMany(i => i.PackOffsets.Select(o => offsets[i] + o + HeaderBytes)));

                w.Flush();
                return ms.ToArray();
            }
        }

        private static void WriteOffsetTable(BinaryWriter w, IEnumerable<int> offsets)
        {
            List<int> list = offsets.ToList();
            w.Write(list.Count);
            foreach (int o in list) w.Write(o);
        }
    }
}
