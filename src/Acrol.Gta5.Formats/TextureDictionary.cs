using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>
    /// Draws into the textures of an existing GTA V Enhanced texture dictionary (.ytd). Everything else in the file,
    /// its layout included, stays as it is.
    /// </summary>
    public sealed class TextureDictionary
    {
        private const int HeaderSize = 16;
        private const byte Bc1 = 71;
        private readonly byte[] _header = new byte[HeaderSize];
        private readonly byte[] _data;
        private readonly int _systemSize;

        /// <param name="resource">The file as stored in an archive, with its resource header.</param>
        public TextureDictionary(byte[] resource)
        {
            if (resource == null) throw new ArgumentNullException(nameof(resource));
            if (resource.Length < HeaderSize || Encoding.ASCII.GetString(resource, 0, 4) != "RSC7") throw new InvalidDataException("Not a resource.");
            if (BitConverter.ToUInt32(resource, 4) != 5) throw new InvalidDataException("Not a texture dictionary of GTA V Enhanced.");
            Array.Copy(resource, _header, HeaderSize);
            _systemSize = PagesSize(BitConverter.ToUInt32(resource, 8));
            _data = Rpf7Reader.Inflate(resource, HeaderSize, checked(_systemSize + PagesSize(BitConverter.ToUInt32(resource, 12))));
        }

        public byte[] ToArray()
        {
            using (var ms = new MemoryStream())
            {
                ms.Write(_header, 0, HeaderSize);
                using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(_data, 0, _data.Length);
                return ms.ToArray();
            }
        }

        /// <summary>Replaces a square of a texture. Returns false when there is no such texture, or it cannot be drawn on.</summary>
        /// <param name="rgb">Three bytes per pixel, row by row.</param>
        public bool Draw(string texture, int x, int y, int size, byte[] rgb)
        {
            if (rgb == null) throw new ArgumentNullException(nameof(rgb));
            if (rgb.Length != size * size * 3 || (x | y | size) % 4 != 0) throw new ArgumentException("A square of whole 4x4 blocks is needed.", nameof(rgb));
            int t = Find(texture);
            if (t < 0 || _data[t + 0x1F] != Bc1) return false;
            int width = BitConverter.ToUInt16(_data, t + 0x18), height = BitConverter.ToUInt16(_data, t + 0x1A);
            long pixels = _systemSize + (BitConverter.ToInt64(_data, t + 0x38) & 0x0FFFFFFF);
            if (x < 0 || y < 0 || x + size > width || y + size > height || pixels + width * height / 2 > _data.Length) return false;

            for (int by = 0; by < size; by += 4)
            for (int bx = 0; bx < size; bx += 4)
                Block(rgb, (by * size + bx) * 3, size * 3, _data, (int)pixels + ((y + by) / 4 * (width / 4) + (x + bx) / 4) * 8);
            return true;
        }

        private int Find(string texture)
        {
            int count = BitConverter.ToUInt16(_data, 0x38), list = Pointer(0x30);
            for (int i = 0; i < count; i++)
            {
                int t = Pointer(list + 8 * i), name = Pointer(t + 0x28), end = Array.IndexOf(_data, (byte)0, name);
                if (string.Equals(Encoding.ASCII.GetString(_data, name, end - name), texture, StringComparison.OrdinalIgnoreCase)) return t;
            }
            return -1;
        }

        private int Pointer(int at)
        {
            int target = at >= 0 && at + 8 <= _systemSize ? (int)(BitConverter.ToInt64(_data, at) & 0x0FFFFFFF) : -1;
            if (target < 0 || target + 0x40 > _systemSize) throw new InvalidDataException("The texture dictionary is damaged.");
            return target;
        }

        /// <summary>A block is two colours and, per pixel, which mix of them to use. Meant for flat shapes and simple pictures.</summary>
        private static void Block(byte[] rgb, int at, int stride, byte[] target, int to)
        {
            int light = at, dark = at, most = -1, least = int.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                int p = at + i / 4 * stride + i % 4 * 3, l = Light(rgb, p);
                if (l > most) (most, light) = (l, p);
                if (l < least) (least, dark) = (l, p);
            }
            int a = To565(rgb, light), b = To565(rgb, dark);
            if (a < b) (a, b, light, dark) = (b, a, dark, light);     // the larger first means four opaque colours
            uint choice = 0;
            int range = Light(rgb, light) - Light(rgb, dark);
            for (int i = 0; i < 16 && a != b && range != 0; i++)
            {
                int l = Light(rgb, at + i / 4 * stride + i % 4 * 3);
                int third = (int)Math.Round(3.0 * (Light(rgb, light) - l) / range);
                choice |= (third == 0 ? 0u : third == 1 ? 2u : third == 2 ? 3u : 1u) << 2 * i;
            }
            BitConverter.GetBytes((ushort)a).CopyTo(target, to);
            BitConverter.GetBytes((ushort)b).CopyTo(target, to + 2);
            BitConverter.GetBytes(choice).CopyTo(target, to + 4);
        }

        private static int Light(byte[] rgb, int p) => 2 * rgb[p] + 5 * rgb[p + 1] + rgb[p + 2];

        private static int To565(byte[] rgb, int p) => (rgb[p] * 31 + 127) / 255 << 11 | (rgb[p + 1] * 63 + 127) / 255 << 5 | (rgb[p + 2] * 31 + 127) / 255;

        /// <summary>Resources are stored in pages of several sizes; the header counts how many of each.</summary>
        private static int PagesSize(uint flags)
        {
            long units = (flags >> 27 & 1) + ((flags >> 26 & 1) << 1) + ((flags >> 25 & 1) << 2) + ((flags >> 24 & 1) << 3) + ((flags >> 17 & 0x7F) << 4)
                + ((flags >> 11 & 0x3F) << 5) + ((flags >> 7 & 0xF) << 6) + ((flags >> 5 & 3) << 7) + ((flags >> 4 & 1) << 8);
            long size = (0x200L << (int)(flags & 0xF)) * units;
            return size <= 256 << 20 ? (int)size : throw new InvalidDataException("The resource is too large.");
        }
    }
}
