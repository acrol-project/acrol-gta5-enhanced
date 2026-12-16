using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Acrol.Gta5.Cli;
using Point = Acrol.Gta5.Formats.LogoOutline.Point;

namespace Acrol.Gta5.Formats.Tests;

public sealed class WheelIconTests
{
    private const int Size = 128;

    /// <summary>A ring with smooth edges, a box in it with a hole, and two boxes that touch at a corner.</summary>
    private static byte[] Picture()
    {
        var light = new byte[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                double far = Far(y * Size + x);
                bool box = x is >= 40 and < 70 && y is >= 45 and < 80 && !(x is >= 50 and < 60 && y is >= 55 and < 65);
                bool corners = x is >= 75 and < 85 && y is >= 50 and < 60 || x is >= 85 and < 95 && y is >= 60 and < 70;
                light[y * Size + x] = (byte)(box || corners ? 255 : 255 * Math.Clamp(5 - Math.Abs(far - 56), 0, 1));
            }
        return light;
    }

    private static KeyValuePair<string, IReadOnlyList<Point[]>> Icon(int place, byte[] light) => new(HudMovie.StationName(place), LogoOutline.Trace(light, Size));

    [Fact]
    public void The_icon_in_the_movie_looks_like_the_logo()
    {
        byte[] light = Picture(), movie = HudMovie.SetIcons(FakeGame.Movie(), [Icon(1, light)]);
        int[] drawn = Draw(Shape(movie, 41));
        int wrong = Enumerable.Range(0, light.Length).Count(i => light[i] is 0 or 255 && Far(i) is < 63.5 or > 64.5 && drawn[i] != (light[i] == 255 ? 2 : Far(i) < 64 ? 1 : 0));
        Assert.InRange(wrong, 0, 25);
        Assert.Contains(2, drawn);
    }

    [Fact]
    public void The_icon_is_round_and_black_like_the_games_own()
    {
        int[] dark = Draw(Shape(HudMovie.SetIcons(FakeGame.Movie(), [Icon(1, new byte[Size * Size])]), 41));
        int[] bright = Draw(Shape(HudMovie.SetIcons(FakeGame.Movie(), [Icon(1, Enumerable.Repeat((byte)255, Size * Size).ToArray())]), 41));
        Assert.All(Enumerable.Range(0, Size * Size).Where(i => Far(i) is < 62 or > 65), i =>
        {
            Assert.Equal(Far(i) < 64 ? 1 : 0, dark[i]);
            Assert.Equal(Far(i) < 64 ? 2 : 0, bright[i]);
        });
    }

    /// <summary>How far a pixel is from the middle.</summary>
    private static double Far(int i) => Math.Sqrt(Math.Pow(i % Size - 63.5, 2) + Math.Pow(i / Size - 63.5, 2));

    [Fact]
    public void Icons_are_added_replaced_and_removed_without_a_trace()
    {
        byte[] before = FakeGame.Movie();
        byte[] two = HudMovie.SetIcons(before, [Icon(1, Picture()), Icon(2, Picture())]);
        Assert.Equal(["RADIO_01_CLASS_ROCK", "RADIO_100_ACROL", "RADIO_101_ACROL"], HudMovie.StationIcons(two));
        Assert.Equal(two.Length, BitConverter.ToInt32(two, 4));

        byte[] one = HudMovie.SetIcons(before, [Icon(1, Picture())]);
        Assert.Equal(one, HudMovie.SetIcons(two, [Icon(1, Picture())]));
        Assert.Equal(before, HudMovie.SetIcons(two, []));
        // What follows the movie, such as our spare room, is dropped.
        Assert.Equal(two, HudMovie.SetIcons([.. two, 1, 2, 3, 4, 5], [Icon(1, Picture()), Icon(2, Picture())]));
    }

    [Fact]
    public void Damaged_movies_are_refused_cleanly()
    {
        byte[] movie = HudMovie.SetIcons(FakeGame.Movie(), [Icon(1, Picture())]);
        for (int cut = 0; cut < movie.Length; cut += 3)
            Assert.Throws<InvalidDataException>(() => HudMovie.SetIcons(movie[..cut], []));
    }

    [Fact]
    public void Busy_and_empty_pictures_are_no_problem()
    {
        var random = new Random(1);
        byte[] noise = Enumerable.Range(0, Size * Size).Select(_ => (byte)(random.Next(2) * 255)).ToArray();
        IReadOnlyList<Point[]> outline = LogoOutline.Trace(noise, Size);
        Assert.InRange(outline.Sum(o => o.Length), 1, 400);
        Assert.All(outline.SelectMany(o => o), p => Assert.True(Math.Abs(p.X) <= 640 && Math.Abs(p.Y) <= 640));
        Assert.Empty(LogoOutline.Trace(new byte[Size * Size], Size));
        Assert.Single(LogoOutline.Trace(Enumerable.Repeat((byte)255, Size * Size).ToArray(), Size));
    }

    /// <summary>Reads the lines of a shape: from, to, and what is on the left and on the right.</summary>
    private static List<(int X0, int Y0, int X1, int Y1, int Left, int Right)> Shape(byte[] movie, int id)
    {
        byte[] start = [.. BitConverter.GetBytes((ushort)(2 << 6 | 63))];
        int at = 0;
        do at = at + 1 + movie.AsSpan(at + 1).IndexOf(start); while (BitConverter.ToUInt16(movie, at + 6) != id);
        int bit = (at + 8) * 8;
        int U(int n)
        {
            int v = 0;
            for (; n > 0; n--, bit++) v = v << 1 | movie[bit / 8] >> 7 - bit % 8 & 1;
            return v;
        }
        int S(int n) => U(n) << 32 - n >> 32 - n;

        int boundsBits = U(5);
        bit += 4 * boundsBits;
        bit = (bit + 7) / 8 * 8;
        Assert.Equal([2, 0, 0, 0, 0, 0, 255, 255, 255, 0], Enumerable.Range(0, 10).Select(_ => U(8)));
        int fillBits = U(4), lineBits = U(4), x = 0, y = 0, left = 0, right = 0;
        var lines = new List<(int, int, int, int, int, int)>();
        while (true)
        {
            if (U(1) == 1)
            {
                bool straight = U(1) == 1;
                int n = U(4) + 2, dx = 0, dy = 0;
                if (!straight)
                {
                    int bx = x + S(n), by = y + S(n), ex = bx + S(n), ey = by + S(n), fx = x, fy = y;
                    for (int i = 1; i <= 8; i++)        // a few short lines instead of the curve
                    {
                        double b = i / 8.0, a = 1 - b;
                        int tx = (int)Math.Round(a * a * fx + 2 * a * b * bx + b * b * ex), ty = (int)Math.Round(a * a * fy + 2 * a * b * by + b * b * ey);
                        lines.Add((x, y, tx, ty, left, right));
                        (x, y) = (tx, ty);
                    }
                    continue;
                }
                if (U(1) == 1) (dx, dy) = (S(n), S(n));
                else if (U(1) == 1) dy = S(n);
                else dx = S(n);
                lines.Add((x, y, x + dx, y + dy, left, right));
                (x, y) = (x + dx, y + dy);
                continue;
            }
            int change = U(5);
            if (change == 0) return lines;
            if ((change & 1) != 0) { int n = U(5); (x, y) = (S(n), S(n)); }
            if ((change & 2) != 0) left = U(fillBits);
            if ((change & 4) != 0) right = U(fillBits);
            Assert.Equal(0, change & ~7);
        }
    }

    /// <summary>The number of the fill at each pixel: 0 nothing, 1 black, 2 white.</summary>
    private static int[] Draw(List<(int X0, int Y0, int X1, int Y1, int Left, int Right)> lines)
    {
        var result = new int[Size * Size];
        for (int row = 0; row < Size; row++)
        {
            double y = -640 + (row + 0.513) * 10;               // never exactly on a corner
            var crossings = lines.Where(l => l.Y0 < y != l.Y1 < y)
                .Select(l => (X: l.X0 + (y - l.Y0) * (l.X1 - l.X0) / (l.Y1 - l.Y0), After: l.Y1 > l.Y0 ? l.Left : l.Right, Before: l.Y1 > l.Y0 ? l.Right : l.Left)).OrderBy(c => c.X).ToList();
            int inside = 0, next = 0;
            for (int column = 0; column < Size; column++)
            {
                for (; next < crossings.Count && crossings[next].X < -640 + (column + 0.5) * 10; next++)
                {
                    Assert.Equal(inside, crossings[next].Before);
                    inside = crossings[next].After;
                }
                result[row * Size + column] = inside;
            }
        }
        return result;
    }

    // ---- Archives ----

    [Fact]
    public void Files_are_replaced_in_place_when_they_fit()
    {
        var inner = new Rpf7Writer();
        inner.AddFile("a.txt", new byte[2000]);
        inner.AddFile("b.txt", [7, 7]);
        var outer = new Rpf7Writer();
        outer.AddFile("folder/in.rpf", inner.ToArray());
        outer.AddFile("last.txt", [8]);
        using var s = new MemoryStream();
        s.Write(outer.ToArray());
        long length = s.Length;
        var archive = new Rpf7Archive(s);

        byte[] content = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("hello ", 2000)));
        Assert.True(archive.TryReplace("folder/in.rpf/a.txt", content, onlyCheck: true));
        Assert.Equal(new byte[2000], archive.Read("folder/in.rpf/a.txt"));
        Assert.True(archive.TryReplace("Folder/in.rpf/A.txt", content));
        Assert.Equal(content, archive.Read("folder/in.rpf/a.txt"));

        var noise = new byte[4000];
        new Random(1).NextBytes(noise);
        Assert.False(archive.TryReplace("folder/in.rpf/a.txt", noise));
        Assert.False(archive.TryReplace("folder/none.txt", [1]));
        Assert.Null(archive.Read("folder"));
        Assert.Equal(content, archive.Read("folder/in.rpf/a.txt"));
        Assert.Equal([7, 7], archive.Read("folder/in.rpf/b.txt")!);
        Assert.Equal([8], archive.Read("last.txt")!);
        Assert.Equal(length, s.Length);

        s.Position = 12;
        s.WriteByte(0xFF);
        Assert.Throws<EncryptedArchiveException>(() => archive.Read("last.txt"));
    }

    // ---- PNG ----

    private static byte[] MakePng(int width, int height, int depth, int type, byte[] lines, byte[]? palette = null, byte[]? transparency = null, int interlace = 0)
    {
        using var ms = new MemoryStream();
        void Chunk(string name, byte[] data)
        {
            var length = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
            ms.Write([.. length, .. Encoding.ASCII.GetBytes(name), .. data, 0, 0, 0, 0]);
        }
        ms.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, width);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), height);
        (head[8], head[9], head[12]) = ((byte)depth, (byte)type, (byte)interlace);
        Chunk("IHDR", head);
        if (palette != null) Chunk("PLTE", palette);
        if (transparency != null) Chunk("tRNS", transparency);
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionMode.Compress, leaveOpen: true)) z.Write(lines);
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", []);
        return ms.ToArray();
    }

    [Fact]
    public void Png_formats_are_read()
    {
        // White at full, half and no strength: transparency turns to black.
        Assert.Equal([255, 255, 255, 128, 128, 128, 0, 0, 0], Png.Decode(MakePng(3, 1, 8, 6, [0, 255, 255, 255, 255, 255, 255, 255, 128, 255, 255, 255, 0])).Rgb);
        Assert.Equal([1, 2, 3, 0, 0, 0], Png.Decode(MakePng(2, 1, 2, 3, [0, 0b01_10_0000], [9, 9, 9, 1, 2, 3, 7, 7, 7], [255, 255, 0])).Rgb);
        Assert.Equal([255, 255, 255, 0, 0, 0], Png.Decode(MakePng(2, 1, 1, 0, [0, 0b10_000000])).Rgb);
        // Every row filter, each giving the same two grey values.
        Assert.Equal(Enumerable.Repeat(new byte[] { 10, 10, 10, 30, 30, 30 }, 5).SelectMany(p => p),
            Png.Decode(MakePng(2, 5, 8, 0, [0, 10, 30, 1, 10, 20, 2, 0, 0, 3, 5, 10, 4, 0, 0])).Rgb);
        Assert.Throws<InvalidDataException>(() => Png.Decode(MakePng(2, 1, 8, 0, [0, 1, 2], interlace: 1)));
        Assert.Throws<InvalidDataException>(() => Png.Decode(MakePng(2, 9, 8, 0, [0, 1, 2])));
        Assert.Throws<InvalidDataException>(() => Png.Decode([1, 2, 3]));
    }
}
