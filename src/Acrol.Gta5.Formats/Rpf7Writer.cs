using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>
    /// Writes an unencrypted, uncompressed RPF7 archive.
    /// </summary>
    public sealed class Rpf7Writer
    {
        private const int BlockSize = 512;
        private const uint Magic = 0x52504637;          // "RPF7"
        private const uint OpenMarker = 0x4E45504F;     // "OPEN": table of contents is not encrypted
        private const uint DirectoryMarker = 0x7FFFFF00;

        private readonly Node _root = new Node("", null);

        /// <summary>Adds a file from memory. Path uses '/' separators, for example "x64/audio/a.rel".</summary>
        public void AddFile(string path, byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            AddFile(path, data.LongLength, s => s.Write(data, 0, data.Length));
        }

        /// <summary>Adds a resource, such as a texture dictionary, from its file with header. It is stored as it is.</summary>
        public void AddResource(string path, byte[] data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Length < 16 || Encoding.ASCII.GetString(data, 0, 4) != "RSC7") throw new ArgumentException("Not a resource.", nameof(data));
            if (data.Length >= 0xFFFFFF) throw new ArgumentException("The resource is too large.", nameof(data));
            Add(path, new Source(data.Length, s => s.Write(data, 0, data.Length)) { Pages = (BitConverter.ToUInt32(data, 8), BitConverter.ToUInt32(data, 12)) });
        }

        /// <summary>Adds a file whose content is produced when the archive is written.</summary>
        public void AddFile(string path, long length, Action<Stream> write)
        {
            if (write == null) throw new ArgumentNullException(nameof(write));
            if (length < 0 || length > uint.MaxValue) throw new ArgumentOutOfRangeException(nameof(length), "A file in an RPF7 archive must be smaller than 4 GB.");
            Add(path, new Source(length, write));
        }

        private void Add(string path, Source source)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            string[] parts = path.Replace('\\', '/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) throw new ArgumentException("Path is empty.", nameof(path));

            Node dir = _root;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                Node? next = dir.Children.FirstOrDefault(c => SameName(c.Name, parts[i]));
                if (next == null)
                {
                    next = new Node(parts[i], null);
                    dir.Children.Add(next);
                }
                else if (!next.IsDirectory)
                {
                    throw new ArgumentException($"'{parts[i]}' is already a file.", nameof(path));
                }
                dir = next;
            }

            string name = parts[parts.Length - 1];
            if (dir.Children.Any(c => SameName(c.Name, name))) throw new ArgumentException($"'{path}' was already added.", nameof(path));
            dir.Children.Add(new Node(name, source));
        }

        /// <summary>Total size in bytes of the archive that <see cref="Write"/> will produce.</summary>
        public long ComputeLength() => Layout(out _, out _);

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
            long total = Layout(out List<Node> entries, out byte[] names);
            long written = 0;

            using (var header = new MemoryStream())
            using (var w = new BinaryWriter(header, Encoding.ASCII, leaveOpen: true))
            {
                w.Write(Magic);
                w.Write((uint)entries.Count);
                w.Write((uint)names.Length);
                w.Write(OpenMarker);
                foreach (Node e in entries)
                {
                    if (e.IsDirectory)
                    {
                        w.Write((uint)e.NameOffset);
                        w.Write(DirectoryMarker);
                        w.Write((uint)e.FirstChildIndex);
                        w.Write((uint)e.Children.Count);
                    }
                    else if (e.Source!.Pages is (uint system, uint graphics))
                    {
                        w.Write((ushort)e.NameOffset);
                        WriteUInt24(w, (uint)e.Source.Length);
                        WriteUInt24(w, (uint)e.BlockOffset | 0x800000);     // marks a resource
                        w.Write(system);
                        w.Write(graphics);
                    }
                    else
                    {
                        w.Write((ushort)e.NameOffset);
                        WriteUInt24(w, 0);                       // stored size 0 means "not compressed"
                        WriteUInt24(w, (uint)e.BlockOffset);
                        w.Write((uint)e.Source!.Length);
                        w.Write(0u);                             // not encrypted
                    }
                }
                w.Write(names);
                w.Flush();
                header.WriteTo(output);
                written = header.Length;
            }

            foreach (Node e in entries.Where(n => !n.IsDirectory))
            {
                Pad(output, ref written, (long)e.BlockOffset * BlockSize);
                long before = output.CanSeek ? output.Position : -1;
                e.Source!.Write(output);
                if (before >= 0 && output.Position - before != e.Source.Length)
                    throw new InvalidOperationException($"'{e.Name}' wrote {output.Position - before} bytes but declared {e.Source.Length}.");
                written += e.Source.Length;
            }
            Pad(output, ref written, total);
        }

        private long Layout(out List<Node> entries, out byte[] names)
        {
            // Entries are listed directory by directory; a directory's children are contiguous and sorted by name.
            entries = new List<Node> { _root };
            for (int i = 0; i < entries.Count; i++)
            {
                Node dir = entries[i];
                if (!dir.IsDirectory) continue;
                dir.Children.Sort((a, b) => string.CompareOrdinal(a.Name.ToLowerInvariant(), b.Name.ToLowerInvariant()));
                dir.FirstChildIndex = entries.Count;
                entries.AddRange(dir.Children);
            }

            using (var ms = new MemoryStream())
            {
                foreach (Node e in entries)
                {
                    e.NameOffset = (int)ms.Position;
                    byte[] bytes = Encoding.ASCII.GetBytes(e.Name);
                    ms.Write(bytes, 0, bytes.Length);
                    ms.WriteByte(0);
                }
                while (ms.Length % 16 != 0) ms.WriteByte(0);
                names = ms.ToArray();
            }
            if (names.Length > ushort.MaxValue) throw new InvalidOperationException("Too many file names for one archive.");

            long position = RoundUp(16 + 16L * entries.Count + names.Length);
            foreach (Node e in entries.Where(n => !n.IsDirectory))
            {
                long block = position / BlockSize;
                if (block > 0x7FFFFF) throw new InvalidOperationException("Archive is too large.");
                e.BlockOffset = (int)block;
                position = RoundUp(position + e.Source!.Length);
            }
            return position;
        }

        private static long RoundUp(long value) => (value + BlockSize - 1) / BlockSize * BlockSize;

        private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static void WriteUInt24(BinaryWriter w, uint value)
        {
            w.Write((byte)value);
            w.Write((byte)(value >> 8));
            w.Write((byte)(value >> 16));
        }

        private static void Pad(Stream output, ref long written, long target)
        {
            if (target < written) throw new InvalidOperationException("Archive layout is inconsistent.");
            var zeros = new byte[4096];
            while (written < target)
            {
                int n = (int)Math.Min(zeros.Length, target - written);
                output.Write(zeros, 0, n);
                written += n;
            }
        }

        private sealed class Source
        {
            public Source(long length, Action<Stream> write) { Length = length; Write = write; }
            public long Length { get; }
            public Action<Stream> Write { get; }

            /// <summary>Sizes of a resource's two parts in memory, as its header states them. Null for other files.</summary>
            public (uint System, uint Graphics)? Pages { get; set; }
        }

        private sealed class Node
        {
            public Node(string name, Source? source) { Name = name; Source = source; }
            public string Name { get; }
            public Source? Source { get; }
            public bool IsDirectory => Source == null;
            public List<Node> Children { get; } = new List<Node>();
            public int NameOffset;
            public int FirstChildIndex;
            public int BlockOffset;
        }
    }
}
