using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>Where the picture of a wheel icon is: a texture and the position of its tile in pixels.</summary>
    public readonly struct HudIcon
    {
        public HudIcon(string texture, int x, int y) { Texture = texture; X = x; Y = y; }
        public string Texture { get; }
        public int X { get; }
        public int Y { get; }
    }

    /// <summary>
    /// Finds the wheel icons of hud.gfx, a Flash movie. Every station icon is an exported clip named like the
    /// station's slot. It shows one shape, filled with a part of a texture.
    /// </summary>
    public static class HudMovie
    {
        public const int IconSize = 128;

        public static Dictionary<string, HudIcon> FindIcons(byte[] movie)
        {
            if (movie == null) throw new ArgumentNullException(nameof(movie));
            if (movie.Length < 21 || movie[1] != 'F' && movie[1] != 'W') throw new InvalidDataException("Not a HUD movie.");
            if (movie[0] == 'C')        // compressed after the first 8 bytes; two more belong to the zlib header
            {
                byte[] body = Rpf7Reader.Inflate(movie, 10, checked((int)BitConverter.ToUInt32(movie, 4) - 8));
                var whole = new byte[body.Length + 8];
                Array.Copy(movie, whole, 8);
                body.CopyTo(whole, 8);
                movie = whole;
            }

            var names = new Dictionary<int, string>();
            var textures = new Dictionary<int, (string Name, int Width, int Height)>();
            var shownBy = new Dictionary<int, int>();       // clip: the first thing it shows
            var fills = new Dictionary<int, (int Texture, double X, double Y)>();
            try
            {
                var start = new Bits(movie, 8);
                start.Rectangle();
                foreach ((int type, int at, int length) in Tags(movie, start.Byte + 4, movie.Length))
                {
                    if (type == 56)                         // exported names
                    {
                        int p = at + 2;
                        for (int i = U16(at); i > 0; i--)
                        {
                            int id = U16(p), end = Array.IndexOf(movie, (byte)0, p + 2);
                            if (end < 0) throw new InvalidDataException("The HUD movie is damaged.");
                            names[id] = Encoding.ASCII.GetString(movie, p + 2, end - p - 2);
                            p = end + 1;
                        }
                    }
                    else if (type == 1009)                  // external picture
                    {
                        textures[U16(at)] = (Encoding.ASCII.GetString(movie, at + 11, movie[at + 10]), U16(at + 6), U16(at + 8));
                    }
                    else if (type == 39)                    // clip
                    {
                        foreach ((int inner, int p, int _) in Tags(movie, at + 4, at + length))
                            if (inner == 26 && (movie[p] & 2) != 0 && !shownBy.ContainsKey(U16(at))) shownBy[U16(at)] = U16(p + 3);
                    }
                    else if (type == 2)                     // shape
                    {
                        var bits = new Bits(movie, at + 2);
                        (int left, int top) = bits.Rectangle();
                        int p = bits.Byte;
                        if (movie[p] == 0 || (movie[p + 1] & 0xF0) != 0x40) continue;      // not filled with a picture
                        (double scaleX, double scaleY, int moveX, int moveY) = new Bits(movie, p + 4).Matrix();
                        if (scaleX > 0 && scaleY > 0) fills[U16(at)] = (U16(p + 2), (left - moveX) / scaleX, (top - moveY) / scaleY);
                    }
                }
            }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException)
            {
                throw new InvalidDataException("The HUD movie is damaged.");
            }

            var icons = new Dictionary<string, HudIcon>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<int, string> name in names)
            {
                if (!name.Value.StartsWith("RADIO_", StringComparison.OrdinalIgnoreCase)) continue;
                if (!shownBy.TryGetValue(name.Key, out int shape) || !fills.TryGetValue(shape, out var fill) || !textures.TryGetValue(fill.Texture, out var texture)) continue;
                // Shapes are placed by hand, a few pixels off; the tiles themselves are on a grid.
                int x = (int)Math.Round(fill.X / IconSize) * IconSize, y = (int)Math.Round(fill.Y / IconSize) * IconSize;
                if (x >= 0 && y >= 0 && x + IconSize <= texture.Width && y + IconSize <= texture.Height) icons[name.Value] = new HudIcon(texture.Name, x, y);
            }
            return icons;

            int U16(int at) => movie[at] | movie[at + 1] << 8;
        }

        private static IEnumerable<(int Type, int At, int Length)> Tags(byte[] b, int at, int end)
        {
            while (at + 2 <= end)
            {
                int head = b[at] | b[at + 1] << 8, length = head & 63;
                at += 2;
                if (length == 63)
                {
                    length = b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24;
                    at += 4;
                }
                if (length < 0 || length > end - at) throw new InvalidDataException("The HUD movie is damaged.");
                yield return (head >> 6, at, length);
                if (head >> 6 == 0) yield break;
                at += length;
            }
        }

        /// <summary>Reads the format's bit-packed fields.</summary>
        private sealed class Bits
        {
            private readonly byte[] _b;
            private int _bit;

            public Bits(byte[] b, int at) { _b = b; _bit = at * 8; }

            /// <summary>The next whole byte.</summary>
            public int Byte => (_bit + 7) / 8;

            private int Next(int count)
            {
                int v = 0;
                for (; count > 0; count--, _bit++) v = v << 1 | _b[_bit >> 3] >> (7 - (_bit & 7)) & 1;
                return v;
            }

            private int Signed(int count)
            {
                int v = Next(count);
                return count > 0 && v >> (count - 1) != 0 ? v - (1 << count) : v;
            }

            public (int Left, int Top) Rectangle()
            {
                int n = Next(5), left = Signed(n);
                Signed(n);
                int top = Signed(n);
                Signed(n);
                return (left, top);
            }

            public (double ScaleX, double ScaleY, int MoveX, int MoveY) Matrix()
            {
                double x = 1, y = 1;
                if (Next(1) != 0)
                {
                    int n = Next(5);
                    x = Signed(n) / 65536.0;
                    y = Signed(n) / 65536.0;
                }
                if (Next(1) != 0)
                {
                    int n = Next(5);
                    Signed(n);
                    Signed(n);
                }
                int m = Next(5), moveX = Signed(m);
                return (x, y, moveX, Signed(m));
            }
        }
    }
}
