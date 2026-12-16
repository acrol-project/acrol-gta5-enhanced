using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Acrol.Gta5.Formats
{
    /// <summary>
    /// Adds station icons to hud.gfx, the Flash movie that draws the radio wheel. The wheel looks up an exported clip
    /// named like the station. We add such clips, each showing a white vector shape on a black disc, and leave everything
    /// else alone.
    /// </summary>
    public static class HudMovie
    {
        private const int ShapeTag = 2, PlaceTag = 26, ClipTag = 39, ExportTag = 56;

        /// <summary>Tags that define something under a number of its own.</summary>
        private static readonly HashSet<int> Definitions = new HashSet<int>
        {
            2, 6, 7, 10, 11, 14, 20, 21, 22, 32, 33, 34, 35, 36, 37, 39, 46, 48, 60, 75, 83, 84, 87, 90, 91, 1001, 1002, 1005, 1006, 1007, 1008, 1009
        };

        /// <summary>The name of a station on the wheel. It follows the pattern of the game's own, with numbers the game does not use.</summary>
        public static string StationName(int place) => $"RADIO_{99 + place}_ACROL";

        /// <summary>
        /// Replaces all icons this method added earlier by the given ones. Without any, the result is the movie as it was before.
        /// </summary>
        /// <param name="icons">Names made by <see cref="StationName"/>, and the outline of each icon.</param>
        public static byte[] SetIcons(byte[] movie, IEnumerable<KeyValuePair<string, IReadOnlyList<LogoOutline.Point[]>>> icons)
        {
            if (movie == null) throw new ArgumentNullException(nameof(movie));
            if (icons == null) throw new ArgumentNullException(nameof(icons));
            if (movie.Length < 21 || movie[0] != 'G' || movie[1] != 'F' || movie[2] != 'X') throw new InvalidDataException("Not a HUD movie.");
            int body = 8 + (5 + 4 * (movie[8] >> 3) + 7) / 8 + 4;

            List<Tag> tags = Tags(movie, body, movie.Length);
            List<Tag> ours = tags.Where(t => t.Type == ExportTag && Exports(movie, t).All(e => IsOurs(e.Name)) && Exports(movie, t).Count > 0).ToList();
            var clips = new HashSet<int>(ours.SelectMany(t => Exports(movie, t)).Select(e => e.Id));
            ours.AddRange(tags.Where(t => t.Type == ClipTag && clips.Contains(U16(movie, t.At))));
            var shapes = new HashSet<int>(ours.Where(t => t.Type == ClipTag).SelectMany(t => Tags(movie, t.At + 4, t.End)).Where(t => t.Type == PlaceTag).Select(t => U16(movie, t.At + 3)));
            ours.AddRange(tags.Where(t => t.Type == ShapeTag && shapes.Contains(U16(movie, t.At))));

            var removed = new HashSet<int>(ours.Select(t => t.Start));
            List<Tag> kept = tags.Where(t => !removed.Contains(t.Start)).ToList();
            int id = kept.Where(t => Definitions.Contains(t.Type) && t.End - t.At >= 2).Select(t => U16(movie, t.At)).DefaultIfEmpty(0).Max() + 1;
            int after = kept.FindIndex(t => t.Type == ExportTag && Exports(movie, t).Any(e => e.Name.StartsWith("RADIO_", StringComparison.Ordinal)));
            if (after < 0) throw new InvalidDataException("The HUD movie has no station icons.");

            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(movie, 0, body);
                for (int i = 0; i < kept.Count; i++)
                {
                    w.Write(movie, kept[i].Start, kept[i].End - kept[i].Start);
                    if (i != after) continue;
                    foreach (KeyValuePair<string, IReadOnlyList<LogoOutline.Point[]>> icon in icons)
                    {
                        if (!IsOurs(icon.Key)) throw new ArgumentException($"'{icon.Key}' is not a name of ours.", nameof(icons));
                        if (id + 1 > ushort.MaxValue) throw new InvalidDataException("The HUD movie has no room for more icons.");
                        WriteTag(w, ShapeTag, Shape(id, icon.Value));
                        WriteTag(w, ClipTag, Clip(id + 1, id));
                        WriteTag(w, ExportTag, Export(id + 1, icon.Key));
                        id += 2;
                    }
                }
                byte[] result = ms.ToArray();
                BitConverter.GetBytes(result.Length).CopyTo(result, 4);
                return result;
            }
        }

        /// <summary>Names of all station icons in the movie.</summary>
        public static List<string> StationIcons(byte[] movie)
        {
            if (movie == null) throw new ArgumentNullException(nameof(movie));
            return Tags(movie, 8 + (5 + 4 * (movie[8] >> 3) + 7) / 8 + 4, movie.Length).Where(t => t.Type == ExportTag)
                .SelectMany(t => Exports(movie, t)).Select(e => e.Name).Where(n => n.StartsWith("RADIO_", StringComparison.Ordinal)).ToList();
        }

        private static bool IsOurs(string name) =>
            name.StartsWith("RADIO_", StringComparison.Ordinal) && name.EndsWith("_ACROL", StringComparison.Ordinal) && name.Length > 14
            && name.Skip(6).Take(name.Length - 12).All(c => c >= '0' && c <= '9');

        private static void WriteTag(BinaryWriter w, int type, byte[] data)
        {
            w.Write((ushort)(type << 6 | 63));
            w.Write(data.Length);
            w.Write(data);
        }

        private static byte[] Export(int id, string name) =>
            new byte[] { 1, 0, (byte)id, (byte)(id >> 8) }.Concat(Encoding.ASCII.GetBytes(name)).Concat(new byte[] { 0 }).ToArray();

        private static byte[] Clip(int id, int shape) => new byte[]
        {
            (byte)id, (byte)(id >> 8), 1, 0,                                                    // one frame
            PlaceTag << 6 & 0xFF | 6, PlaceTag >> 2, 6, 1, 0, (byte)shape, (byte)(shape >> 8), 0,   // show the shape, not moved
            1 << 6, 0,                                                                          // end of frame
            0, 0
        };

        /// <summary>A full circle, clockwise: in turn the point a curve bends towards and the point where it ends.</summary>
        private static readonly LogoOutline.Point[] Disc = new[]
        {
            (640, -265), (640, 0), (640, 265), (453, 453), (265, 640), (0, 640), (-265, 640), (-453, 453),
            (-640, 265), (-640, 0), (-640, -265), (-453, -453), (-265, -640), (0, -640), (265, -640), (453, -453)
        }.Select(p => new LogoOutline.Point(p.Item1, p.Item2)).ToArray();

        private static byte[] Shape(int id, IReadOnlyList<LogoOutline.Point[]> outlines)
        {
            var b = new BitWriter();
            b.Byte(id);
            b.Byte(id >> 8);
            const int half = LogoOutline.Units / 2;
            b.Bits(12, 5);
            foreach (int side in new[] { -half, half, -half, half }) b.Bits(side, 12);
            b.Align();
            foreach (int v in new[] { 2, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0 }) b.Byte(v);   // fills: 1 black, 2 white; no lines
            b.Bits(2, 4);                                                           // bits per fill number
            b.Bits(0, 4);

            // The disc, with the same eight curves as the game's own icons.
            b.Bits(0b000101, 6);                                                    // move, then fill on the right-hand side
            b.Bits(14, 5);
            b.Bits(Disc[Disc.Length - 1].X, 14);
            b.Bits(Disc[Disc.Length - 1].Y, 14);
            b.Bits(1, 2);
            for (int i = 0; i < Disc.Length; i += 2)
            {
                LogoOutline.Point from = Disc[(i + Disc.Length - 1) % Disc.Length], bend = Disc[i], to = Disc[i + 1];
                b.Bits(0b10, 2);                                                    // curve
                b.Bits(12 - 2, 4);
                foreach (int v in new[] { bend.X - from.X, bend.Y - from.Y, to.X - bend.X, to.Y - bend.Y }) b.Bits(v, 12);
            }

            foreach (LogoOutline.Point[] outline in outlines)
            {
                LogoOutline.Point from = outline[outline.Length - 1];
                b.Bits(0b000111, 6);                                                // move, then fill on both sides
                b.Bits(14, 5);
                b.Bits(from.X, 14);
                b.Bits(from.Y, 14);
                b.Bits(1, 2);
                b.Bits(2, 2);
                foreach (LogoOutline.Point to in outline)
                {
                    int dx = to.X - from.X, dy = to.Y - from.Y;
                    from = to;
                    if (dx == 0 && dy == 0) continue;
                    b.Bits(0b11, 2);                                                // straight line
                    b.Bits(12 - 2, 4);
                    if (dx != 0 && dy != 0)
                    {
                        b.Bits(1, 1);
                        b.Bits(dx, 12);
                        b.Bits(dy, 12);
                    }
                    else
                    {
                        b.Bits(dx == 0 ? 0b01 : 0b00, 2);
                        b.Bits(dx == 0 ? dy : dx, 12);
                    }
                }
            }
            b.Bits(0, 6);
            b.Align();
            return b.ToArray();
        }

        private static List<(int Id, string Name)> Exports(byte[] b, Tag t)
        {
            var result = new List<(int, string)>();
            int p = t.At + 2;
            for (int i = U16(b, t.At); i > 0; i--)
            {
                int end = p + 2 < t.End ? Array.IndexOf(b, (byte)0, p + 2, t.End - p - 2) : -1;
                if (end < 0) throw new InvalidDataException("The HUD movie is damaged.");
                result.Add((U16(b, p), Encoding.ASCII.GetString(b, p + 2, end - p - 2)));
                p = end + 1;
            }
            return result;
        }

        /// <summary>Lists tags up to and including the end tag. What follows it is not part of the movie.</summary>
        private static List<Tag> Tags(byte[] b, int at, int end)
        {
            var result = new List<Tag>();
            while (true)
            {
                int start = at, head = U16(b, at), length = head & 63;
                at += 2;
                if (length == 63)
                {
                    length = U16(b, at) | U16(b, at + 2) << 16;
                    at += 4;
                }
                if (length < 0 || at > end || length > end - at) throw new InvalidDataException("The HUD movie is damaged.");
                result.Add(new Tag(head >> 6, start, at, at + length));
                if (head >> 6 == 0) return result;
                at += length;
            }
        }

        private static int U16(byte[] b, int at) => at + 2 <= b.Length ? b[at] | b[at + 1] << 8 : throw new InvalidDataException("The HUD movie is damaged.");

        private readonly struct Tag
        {
            public Tag(int type, int start, int at, int end) { Type = type; Start = start; At = at; End = end; }
            public int Type { get; }
            public int Start { get; }
            public int At { get; }
            public int End { get; }
        }

        private sealed class BitWriter
        {
            private readonly List<byte> _bytes = new List<byte>();
            private int _free;      // unused bits in the last byte

            public void Bits(int value, int count)
            {
                while (count-- > 0)
                {
                    if (_free == 0) { _bytes.Add(0); _free = 8; }
                    _free--;
                    _bytes[_bytes.Count - 1] |= (byte)((value >> count & 1) << _free);
                }
            }

            public void Align() => _free = 0;
            public void Byte(int value) => Bits(value & 0xFF, 8);
            public byte[] ToArray() => _bytes.ToArray();
        }
    }
}
