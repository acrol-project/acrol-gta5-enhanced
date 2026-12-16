using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>The archive, or an archive in it, is encrypted. The game's original archives are; we do not decrypt them.</summary>
    public sealed class EncryptedArchiveException : IOException
    {
        public EncryptedArchiveException() : base("The archive is encrypted.") { }
    }

    /// <summary>
    /// Reads and replaces single files in an existing RPF7 archive whose table of contents is not encrypted, such as
    /// the player's own copies in the "mods" folder. Paths may lead through archives inside the archive.
    /// </summary>
    public sealed class Rpf7Archive
    {
        private const uint OpenMarker = 0x4E45504F;
        private const int BlockSize = 512;
        private readonly Stream _stream;

        public Rpf7Archive(Stream stream) => _stream = stream ?? throw new ArgumentNullException(nameof(stream));

        /// <summary>Returns a file, decompressed, or null when it does not exist.</summary>
        public byte[]? Read(string path)
        {
            if (!(Find(path) is Entry e)) return null;
            if (e.Encrypted) throw new EncryptedArchiveException();
            return e.Stored == 0 ? Bytes(e.Data, checked((int)e.Full)) : Inflate(Bytes(e.Data, e.Stored), checked((int)e.Full));
        }

        /// <summary>
        /// Replaces a file where it is. Returns false, having changed nothing, when the file does not exist or the new
        /// content does not fit into the space before the next file.
        /// </summary>
        /// <param name="onlyCheck">Only tell whether it would work.</param>
        public bool TryReplace(string path, byte[] content, bool onlyCheck = false)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (!(Find(path) is Entry e)) return false;
            byte[] packed = Deflate(content);
            if (packed.Length > e.Room || packed.Length >= 0xFFFFFF) return false;
            if (onlyCheck) return true;

            byte[] entry = Bytes(e.Position, 16);
            entry[2] = (byte)packed.Length;
            entry[3] = (byte)(packed.Length >> 8);
            entry[4] = (byte)(packed.Length >> 16);
            BitConverter.GetBytes(content.Length).CopyTo(entry, 8);
            BitConverter.GetBytes(0).CopyTo(entry, 12);          // not encrypted
            _stream.Position = e.Data;
            _stream.Write(packed, 0, packed.Length);
            _stream.Position = e.Position;
            _stream.Write(entry, 0, entry.Length);
            _stream.Flush();
            return true;
        }

        private Entry? Find(string path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            return Find(path.Split('/'), 0, 0, _stream.Length);
        }

        private Entry? Find(string[] path, int part, long start, long end)
        {
            byte[] header = Bytes(start, 16);
            if (BitConverter.ToUInt32(header, 0) != 0x52504637) throw new InvalidDataException("Not an RPF7 archive.");
            if (BitConverter.ToUInt32(header, 12) != OpenMarker) throw new EncryptedArchiveException();
            uint count = BitConverter.ToUInt32(header, 4), names = BitConverter.ToUInt32(header, 8);
            int shift = (int)(names >> 28 & 7);             // large tables store name positions divided by a power of two
            names &= 0x0FFFFFFF;
            if (count == 0 || count > 1 << 24) throw new InvalidDataException("The archive is damaged.");
            byte[] table = Bytes(start + 16, checked((int)(count * 16 + names)));

            int entry = 0;
            for (; part < path.Length; part++)
            {
                uint first = U32(entry, 8), children = U32(entry, 12);
                int found = -1;
                for (uint i = first; i < first + (ulong)children && i < count && found < 0; i++)
                {
                    int at = checked((int)(count * 16 + ((long)BitConverter.ToUInt16(table, (int)i * 16) << shift)));
                    int stop = at < table.Length ? Array.IndexOf(table, (byte)0, at) : -1;
                    if (stop < 0) throw new InvalidDataException("The archive is damaged.");
                    if (string.Equals(Encoding.ASCII.GetString(table, at, stop - at), path[part], StringComparison.OrdinalIgnoreCase)) found = (int)i;
                }
                if (found < 0) return null;
                entry = found;
                if (IsFolder(entry)) continue;

                int block = Block(entry);
                if (block < 0) return null;                 // a resource: never what we look for
                long data = start + block * (long)BlockSize;
                int stored = table[entry * 16 + 2] | table[entry * 16 + 3] << 8 | table[entry * 16 + 4] << 16;
                if (part < path.Length - 1) return stored != 0 ? null : Find(path, part + 1, data, data + U32(entry, 8));

                long limit = end;
                for (int i = 0; i < count; i++)
                {
                    if (i == entry || IsFolder(i)) continue;
                    long other = start + (Block(i) & 0x7FFFFF) * (long)BlockSize;
                    if (other >= data && other < limit) limit = other;
                }
                return new Entry { Position = start + 16 + entry * 16L, Data = data, Stored = stored, Full = U32(entry, 8), Encrypted = U32(entry, 12) != 0, Room = limit - data };
            }
            return null;        // the path is a folder

            uint U32(int i, int at) => BitConverter.ToUInt32(table, i * 16 + at);
            bool IsFolder(int i) => U32(i, 4) == 0x7FFFFF00;
            int Block(int i)
            {
                int b = table[i * 16 + 5] | table[i * 16 + 6] << 8 | table[i * 16 + 7] << 16;
                return (b & 0x800000) != 0 ? b | unchecked((int)0xFF000000) : b;     // resources turn negative
            }
        }

        private byte[] Bytes(long offset, int count)
        {
            if (offset < 0 || count < 0 || offset + count > _stream.Length) throw new InvalidDataException("The archive is damaged.");
            _stream.Position = offset;
            var data = new byte[count];
            ReadFully(_stream, data);
            return data;
        }

        private static byte[] Deflate(byte[] data)
        {
            using (var ms = new MemoryStream())
            {
                using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(data, 0, data.Length);
                return ms.ToArray();
            }
        }

        private static byte[] Inflate(byte[] data, int length)
        {
            var result = new byte[length];
            using (var deflate = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress)) ReadFully(deflate, result);
            return result;
        }

        private static void ReadFully(Stream s, byte[] data)
        {
            for (int at = 0, n; at < data.Length; at += n)
                if ((n = s.Read(data, at, data.Length - at)) <= 0) throw new InvalidDataException("The data ends too early.");
        }

        private sealed class Entry
        {
            public long Position, Data, Full, Room;
            public int Stored;
            public bool Encrypted;
        }
    }
}
