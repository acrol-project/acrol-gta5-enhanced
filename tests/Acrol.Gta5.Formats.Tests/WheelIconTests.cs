using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Acrol.Core.Model;
using Acrol.Core.Packs;
using Acrol.Gta5.Cli;

namespace Acrol.Gta5.Formats.Tests;

/// <summary>Everything here is made by the tests: a tiny movie and texture file with the structure of the HUD's.</summary>
public sealed class WheelIconTests : IDisposable
{
    private const string Sheet = "icons_512";
    private const int Side = 512, SystemSize = 8192, PixelsAt = 0x1000;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "acrol-icon-tests-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> _log = [];

    public WheelIconTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, recursive: true);

    // ---- The movie ----

    private static byte[] Tag(int type, params byte[][] parts)
    {
        byte[] body = parts.SelectMany(p => p).ToArray();
        return [.. BitConverter.GetBytes((ushort)(type << 6 | 63)), .. BitConverter.GetBytes(body.Length), .. body];
    }

    private static byte[] U16(int v) => BitConverter.GetBytes((ushort)v);

    /// <summary>Packs numbers of a given number of bits, as the format does.</summary>
    private static byte[] Pack(params (int Value, int Count)[] fields)
    {
        string bits = string.Concat(fields.Select(f => Convert.ToString(f.Value & (int)((1L << f.Count) - 1), 2).PadLeft(f.Count, '0')));
        bits = bits.PadRight((bits.Length + 7) / 8 * 8, '0');
        return Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
    }

    private static byte[] Rectangle(int left, int right, int top, int bottom) => Pack((16, 5), (left, 16), (right, 16), (top, 16), (bottom, 16));

    private static byte[] Movie(bool compressed = false)
    {
        // Ten units of the drawing are one pixel of the picture. The second icon is placed two pixels off, as happens in practice.
        static byte[] Icon(int shape, int clip, int tileX, int tileY, int off) =>
        [
            .. Tag(2, U16(shape), Rectangle(-640, 640, -640, 640), [1, 0x40], U16(7),
                Pack((1, 1), (21, 5), (10 << 16, 21), (10 << 16, 21), (0, 1), (16, 5), (-640 - tileX * 1280 + off, 16), (-640 - tileY * 1280 - off, 16)), [0, 0x11, 0]),
            .. Tag(39, U16(clip), U16(1), Tag(26, [6], U16(1), U16(shape), Pack((0, 1), (0, 1), (0, 5))), Tag(1), Tag(0))
        ];
        byte[] body =
        [
            .. Rectangle(0, 25600, 0, 14400), .. U16(30 << 8), .. U16(1),
            .. Tag(1009, U16(7), U16(0), U16(14), U16(Side), U16(Side), [(byte)Sheet.Length], Encoding.ASCII.GetBytes(Sheet), [0]),
            .. Icon(20, 21, 3, 0, 0), .. Icon(22, 23, 1, 2, 20),
            .. Tag(56, U16(2), U16(21), "RADIO_49_COMMUNITYSLOT\0"u8.ToArray(), U16(23), "RADIO_50_COMMUNITYSLOT\0"u8.ToArray()),
            .. Tag(0)
        ];
        byte[] length = BitConverter.GetBytes(body.Length + 8);
        if (!compressed) return [.. "GFX"u8, 8, .. length, .. body];
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionMode.Compress, leaveOpen: true)) z.Write(body);
        return [.. "CFX"u8, 8, .. length, .. ms.ToArray()];
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Icons_are_found_on_their_tiles(bool compressed)
    {
        Dictionary<string, HudIcon> icons = HudMovie.FindIcons(Movie(compressed));
        Assert.Equal(2, icons.Count);
        Assert.Equal(new HudIcon(Sheet, 384, 0), icons["RADIO_49_COMMUNITYSLOT"]);
        Assert.Equal(new HudIcon(Sheet, 128, 256), icons["RADIO_50_COMMUNITYSLOT"]);
    }

    [Fact]
    public void Damaged_movies_are_refused_cleanly()
    {
        byte[] movie = Movie();
        for (int cut = 0; cut < movie.Length; cut += 3)
        {
            Exception? e = Record.Exception(() => HudMovie.FindIcons(movie[..cut]));
            Assert.True(e is null or InvalidDataException, $"{cut}: {e}");
        }
    }

    // ---- The textures ----

    private static byte[] Textures(byte format = 71)
    {
        var data = new byte[SystemSize + 0x40000];
        void Pointer(int at, int to) => BitConverter.GetBytes(0x50000000L + to).CopyTo(data, at);
        Pointer(0x30, 0x100);
        data[0x38] = 1;
        Pointer(0x100, 0x200);
        U16(Side).CopyTo(data, 0x218);
        U16(Side).CopyTo(data, 0x21A);
        data[0x21F] = format;
        Pointer(0x228, 0x300);
        BitConverter.GetBytes(0x60000000L + PixelsAt).CopyTo(data, 0x238);
        Encoding.ASCII.GetBytes(Sheet.ToUpperInvariant()).CopyTo(data, 0x300);
        for (int i = SystemSize; i < data.Length; i++) data[i] = 0xA5;
        using var ms = new MemoryStream();
        ms.Write([.. "RSC7"u8, 5, 0, 0, 0, .. BitConverter.GetBytes(0x00020000), .. BitConverter.GetBytes(0x00020005)]);     // 16 units of 512 bytes, 16 of 16 KB
        using (var d = new DeflateStream(ms, CompressionLevel.Fastest, leaveOpen: true)) d.Write(data);
        return ms.ToArray();
    }

    private static byte[] Inflate(byte[] resource)
    {
        using var d = new DeflateStream(new MemoryStream(resource, 16, resource.Length - 16), CompressionMode.Decompress);
        using var ms = new MemoryStream();
        d.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>Decodes one pixel of the sheet the way a graphics card does.</summary>
    private static (int R, int G, int B) Pixel(byte[] data, int x, int y)
    {
        int at = SystemSize + PixelsAt + (y / 4 * (Side / 4) + x / 4) * 8, a = BitConverter.ToUInt16(data, at), b = BitConverter.ToUInt16(data, at + 2);
        int choice = (int)(BitConverter.ToUInt32(data, at + 4) >> 2 * (y % 4 * 4 + x % 4)) & 3;
        Assert.True(a > b || choice == 0);      // otherwise the block could hold transparent pixels
        static (int, int, int) Colour(int c) => ((c >> 11) * 255 / 31, (c >> 5 & 63) * 255 / 63, (c & 31) * 255 / 31);
        var (p, q) = (Colour(a), Colour(b));
        int Mix(int u, int v) => choice switch { 0 => u, 1 => v, 2 => (2 * u + v) / 3, _ => (u + 2 * v) / 3 };
        return (Mix(p.Item1, q.Item1), Mix(p.Item2, q.Item2), Mix(p.Item3, q.Item3));
    }

    [Fact]
    public void Drawing_changes_one_tile_only()
    {
        byte[] before = Textures(), rgb = new byte[128 * 128 * 3];
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                int p = (y * 128 + x) * 3;
                if (y < 64) rgb[p] = rgb[p + 1] = rgb[p + 2] = (byte)(x * 2);                   // a smooth ramp
                else if (x is > 30 and < 90) (rgb[p], rgb[p + 1], rgb[p + 2]) = (255, 0, 0);    // a red box on black, off the block grid
            }
        var file = new TextureDictionary(before);
        Assert.True(file.Draw(Sheet, 384, 0, 128, rgb));
        Assert.False(file.Draw("other", 0, 0, 128, rgb));
        byte[] after = file.ToArray(), was = Inflate(before), now = Inflate(after);

        Assert.Equal(before[..16], after[..16]);
        Assert.Equal(was.Length, now.Length);
        for (int i = 0; i < now.Length; i++)
        {
            int inSheet = i - SystemSize - PixelsAt, row = inSheet / 1024, column = inSheet % 1024;
            bool drawn = inSheet >= 0 && row < 32 && column >= 384 * 2;
            if (!drawn && was[i] != now[i]) Assert.Fail($"byte {i} changed");
        }
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                int p = (y * 128 + x) * 3;
                (int r, int g, int b) = Pixel(now, 384 + x, y);
                Assert.True(Math.Abs(r - rgb[p]) <= 9 && Math.Abs(g - rgb[p + 1]) <= 9 && Math.Abs(b - rgb[p + 2]) <= 9, $"{x},{y}: {r},{g},{b}");
            }
    }

    // ---- PNG ----

    private static byte[] MakePng(int width, int height, int depth, int type, byte[] lines, byte[]? palette = null, byte[]? transparency = null, int side = 0)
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
        (head[8], head[9], head[12]) = ((byte)depth, (byte)type, (byte)side);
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
        Assert.Throws<InvalidDataException>(() => Png.Decode(MakePng(2, 1, 8, 0, [0, 1, 2], side: 1)));
        Assert.Throws<InvalidDataException>(() => Png.Decode(MakePng(2, 9, 8, 0, [0, 1, 2])));
        Assert.Throws<InvalidDataException>(() => Png.Decode([1, 2, 3]));
    }

    // ---- All together ----

    private string WritePack(string id, bool mono)
    {
        string file = Path.Combine(_root, id + ".radiopack");
        using ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create);
        void Add(string name, byte[] data)
        {
            using Stream s = zip.CreateEntry(name).Open();
            s.Write(data);
        }
        byte[] Plain(int side, byte grey) => MakePng(side, side, 8, 0, Enumerable.Repeat(new byte[] { 0 }.Concat(Enumerable.Repeat(grey, side)), side).SelectMany(l => l).ToArray());
        Add("station.json", Encoding.UTF8.GetBytes($$"""
            { "specVersion": "1.0", "id": "{{id}}", "name": "{{id}}", "logo": "logo.png", "logoSmall": "small.png", {{(mono ? "\"logoMono\": \"mono.png\"," : "")}}
              "tracks": [ { "id": "aa", "file": "a.ogg", "title": "T", "artist": "A", "durationMs": 4000, "loudnessLufs": -16, "truePeakDb": -9 } ],
              "build": { "tool": "test", "toolVersion": "1", "date": "2026-01-01T00:00:00Z", "contentHash": "sha256:{{new string('0', 64)}}", "loudnessTargetLufs": -16 } }
            """));
        Add("a.ogg", File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "tone.ogg")));
        Add("logo.png", Plain(512, 90));
        Add("small.png", Plain(128, 60));
        if (mono) Add("mono.png", Plain(128, 255));
        return file;
    }

    private GameInstall WriteGame(byte[] movie, byte[] textures)
    {
        string game = Path.Combine(_root, "game");
        Directory.CreateDirectory(Path.Combine(game, "mods", "update"));
        File.WriteAllText(Path.Combine(game, "GTA5_Enhanced.exe"), "game");
        var inner = new Rpf7Writer();
        inner.AddFile("hud.gfx", movie);
        inner.AddResource("hud.ytd", textures);
        var outer = new Rpf7Writer();
        outer.AddFile("other/file.txt", [1]);
        outer.AddFile("x64/data/cdimages/scaleform_generic.rpf", inner.ToArray());
        File.WriteAllBytes(Path.Combine(game, "mods", "update", "update.rpf"), outer.ToArray());
        return GameInstall.Find(game);
    }

    private (int Slot, string Path, StationPack Pack) Station(int slot, string id, bool mono)
    {
        string path = WritePack(id, mono);
        LoadResult result = PackLoader.Load(path);
        Assert.False(result.HasErrors, string.Join("\n", result.Diagnostics));
        return (slot, path, result.Pack!);
    }

    [Fact]
    public void Logos_reach_the_pack_and_the_players_files_stay_as_they_are()
    {
        GameInstall game = WriteGame(Movie(), Textures());
        byte[] copy = File.ReadAllBytes(game.UpdateCopy);
        byte[] hud = WheelIcons.Draw(game, [Station(49, "with-mono", true), Station(50, "colour-only", false), Station(51, "unknown-slot", true)], _log.Add)!;
        Assert.Equal(copy, File.ReadAllBytes(game.UpdateCopy));
        Assert.Contains("slot 51", Assert.Single(_log));

        var writer = new RadioDlcPackWriter("acrol") { HudTextures = hud };
        var station = new RadioStation("RADIO_49_COMMUNITYSLOT", "RADIO_49_COMMUNITYSLOT", "S", 22600);
        station.AddList("music", RadioTrackCategory.Music).Streams.Add(new RadioStream("song", 48000, 100, () => (new short[100], new short[100])));
        writer.Stations.Add(station);
        using var pack = new MemoryStream();
        writer.Write(pack);

        var reader = new Rpf7Reader(pack);
        byte[] stored = reader.Read("x64/data/cdimages/acrol_hud.rpf/hud.ytd")!;
        Assert.Equal(hud, stored);
        byte[] pixels = Inflate(stored);
        Assert.Equal((255, 255, 255), Pixel(pixels, 400, 20));
        Assert.Equal(60, Pixel(pixels, 140, 300).G, 4.0);
        string content = Encoding.UTF8.GetString(reader.Read("content.xml")!);
        Assert.Matches(@"acrol_hud\.rpf</filename>\s*<fileType>RPF_FILE</fileType>\s*<overlay value=""true""", content);
        Assert.Equal(2, content.Split("acrol_hud.rpf").Length - 1);     // declared and enabled
        Assert.Null(reader.Read("x64/data/nothing"));
    }

    [Fact]
    public void Without_a_usable_hud_stations_still_install()
    {
        var station = Station(49, "one", true);
        Assert.Null(WheelIcons.Draw(null, [station], _log.Add));
        Assert.Null(WheelIcons.Draw(WriteGame("not a movie, but long enough"u8.ToArray(), Textures()), [station], _log.Add));
        Assert.Null(WheelIcons.Draw(WriteGame(Movie(), Textures(format: 98)), [station], _log.Add));
        GameInstall game = WriteGame(Movie(), Textures());
        byte[] locked = File.ReadAllBytes(game.UpdateCopy);
        locked[12] = 0xFF;
        File.WriteAllBytes(game.UpdateCopy, locked);
        Assert.Null(WheelIcons.Draw(game, [station], _log.Add));
        Assert.Equal(4, _log.Count);
        Assert.Contains("encrypted", _log[3]);
    }
}
