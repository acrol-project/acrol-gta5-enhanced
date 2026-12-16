using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>
    /// Takes single files out of an RPF7 archive whose table of contents is not encrypted, such as the player's own
    /// copies in the "mods" folder. The game's original archives are encrypted and are refused.
    /// </summary>
    public sealed class Rpf7Reader
    {
        private const uint OpenMarker = 0x4E45504F;
        private readonly Stream _stream;

        public Rpf7Reader(Stream stream) => _stream = stream ?? throw new ArgumentNullException(nameof(stream));

        /// <summary>
        /// Returns a file, decompressed, or null when it does not exist. The path may go through archives inside the archive.
        /// A resource is returned as stored, with its header.
        /// </summary>
        public byte[]? Read(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            return Read(path.Split('/'), 0, 0);
        }

        private byte[]? Read(string[] path, int part, long start)
        {
            byte[] header = Bytes(start, 16);
            if (BitConverter.ToUInt32(header, 0) != 0x52504637) throw new InvalidDataException("Not an RPF7 archive.");
            if (BitConverter.ToUInt32(header, 12) != OpenMarker) throw new InvalidDataException("The archive is encrypted.");
            uint count = BitConverter.ToUInt32(header, 4), names = BitConverter.ToUInt32(header, 8);
            int shift = (int)(names >> 28 & 7);             // large tables store name positions divided by a power of two
            names &= 0x0FFFFFFF;
            if (count == 0 || count > 1 << 24) throw new InvalidDataException("The archive is damaged.");
            byte[] table = Bytes(start + 16, checked((int)(count * 16 + names)));

            uint entry = 0;
            for (; part < path.Length; part++)
            {
                uint first = U32(8), children = U32(12);
                bool found = false;
                for (uint i = first; i < first + (ulong)children && i < count && !found; i++)
                {
                    int at = checked((int)(count * 16 + ((long)BitConverter.ToUInt16(table, (int)i * 16) << shift)));
                    int end = at < table.Length ? Array.IndexOf(table, (byte)0, at) : -1;
                    if (end < 0) throw new InvalidDataException("The archive is damaged.");
                    if (!string.Equals(Encoding.ASCII.GetString(table, at, end - at), path[part], StringComparison.OrdinalIgnoreCase)) continue;
                    entry = i;
                    found = true;
                }
                if (!found) return null;
                if (U32(4) == 0x7FFFFF00) continue;

                int e = (int)entry * 16;
                long size = table[e + 2] | table[e + 3] << 8 | table[e + 4] << 16;
                int block = table[e + 5] | table[e + 6] << 8 | table[e + 7] << 16;
                bool resource = (block & 0x800000) != 0;
                long offset = start + (block & 0x7FFFFF) * 512L;
                if (part < path.Length - 1) return resource || size != 0 ? null : Read(path, part + 1, offset);
                if (resource)
                {
                    if (size == 0xFFFFFF) throw new InvalidDataException("The resource is too large.");
                    return Bytes(offset, (int)size);
                }
                if (U32(12) != 0) throw new InvalidDataException("The file is encrypted.");
                int full = checked((int)U32(8));
                return size == 0 ? Bytes(offset, full) : Inflate(Bytes(offset, (int)size), 0, full);
            }
            return null;        // the path is a folder

            uint U32(int at) => BitConverter.ToUInt32(table, checked((int)entry * 16 + at));
        }

        private byte[] Bytes(long offset, int count)
        {
            if (offset < 0 || offset + count > _stream.Length) throw new InvalidDataException("The archive is damaged.");
            _stream.Position = offset;
            var data = new byte[count];
            ReadFully(_stream, data);
            return data;
        }

        internal static byte[] Inflate(byte[] data, int start, int length)
        {
            var result = new byte[length];
            using (var deflate = new DeflateStream(new MemoryStream(data, start, data.Length - start), CompressionMode.Decompress)) ReadFully(deflate, result);
            return result;
        }

        private static void ReadFully(Stream s, byte[] data)
        {
            for (int at = 0, n; at < data.Length; at += n)
                if ((n = s.Read(data, at, data.Length - at)) <= 0) throw new InvalidDataException("The data ends too early.");
        }
    }
}
