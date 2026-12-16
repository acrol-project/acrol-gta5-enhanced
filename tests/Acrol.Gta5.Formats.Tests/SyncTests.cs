using System.IO.Compression;
using System.Text;
using Acrol.Core.Packs;
using Acrol.Gta5.Cli;

namespace Acrol.Gta5.Formats.Tests;

public sealed class SyncTests : IDisposable
{
    /// <summary>Four seconds generated with ffmpeg: 440 Hz on the left, 1000 Hz on the right.</summary>
    private static readonly byte[] Tone = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "tone.ogg"));
    private const int ToneFrames = 4 * 48000;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "acrol-sync-tests-" + Guid.NewGuid().ToString("N"));
    private readonly StringWriter _log = new();
    private string Stations => Path.Combine(_root, "stations");
    private string Game => Path.Combine(_root, "game");
    private string Output => Path.Combine(_root, "out", "dlc.rpf");
    private string Installed => Path.Combine(Game, "mods", "update", "x64", "dlcpacks", "acrol", "dlc.rpf");

    public SyncTests() => Directory.CreateDirectory(Stations);
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private const string FullStation = """
        "tracks": [
          { "id": "aa", "file": "audio/a.ogg", "title": "One ~r~", "artist": "Aé" },
          { "id": "bb", "file": "audio/b.ogg", "title": "Two", "artist": "B", "weight": 2 }
        ],
        "segments": [
          { "id": "talk", "kind": "chatter", "file": "audio/a.ogg" },
          { "id": "about-a", "kind": "intro", "file": "audio/a.ogg", "tracks": ["aa"] }
        ],
        "idents": [ { "id": "ii", "kind": "id", "file": "audio/a.ogg" } ],
        "ads": [ { "id": "ad", "file": "audio/a.ogg" } ],
        "rotation": { "noRepeatWindow": 1 },
        """;

    private const string OneSong = """ "tracks": [ { "id": "aa", "file": "audio/a.ogg", "title": "T", "artist": "A" } ], """;

    private string WritePack(string id, string content = OneSong, bool built = true, string? fileName = null, byte[]? audio = null)
    {
        string file = Path.Combine(Stations, (fileName ?? id) + ".radiopack");
        using ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Create);
        void Add(string name, byte[] data)
        {
            using Stream s = zip.CreateEntry(name).Open();
            s.Write(data);
        }
        content = content.Replace(".ogg\"", ".ogg\", \"durationMs\": 4000, \"loudnessLufs\": -16, \"truePeakDb\": -9");
        string build = built ? $$"""
            , "build": { "tool": "test", "toolVersion": "1", "date": "2026-01-01T00:00:00Z", "contentHash": "sha256:{{new string('0', 64)}}", "loudnessTargetLufs": -16 }
            """ : "";
        Add("station.json", Encoding.UTF8.GetBytes($$"""{ "specVersion": "1.0", "id": "{{id}}", "name": "Station {{id}}", {{content}} "logo": "logo.png"{{build}} }"""));
        Add("audio/a.ogg", audio ?? Tone);
        Add("audio/b.ogg", Tone);
        Add("logo.png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 2, 0, 0, 0, 2, 0]);
        return file;
    }

    private void WriteGame()
    {
        Directory.CreateDirectory(Path.Combine(Game, "update"));
        File.WriteAllText(Path.Combine(Game, "GTA5_Enhanced.exe"), "game");
        File.WriteAllText(Path.Combine(Game, "update", "update.rpf"), "original");
    }

    private bool Sync(bool install = false, bool answer = true, bool dryRun = false) => new SyncCommand(_log, _ => answer)
    {
        StationsFolder = Stations, GameFolder = Game, OutputFile = install || dryRun ? null : Output, DryRun = dryRun
    }.Run();

    private Dictionary<string, byte[]> Compile()
    {
        Exception? e = Record.Exception(() => Assert.True(Sync()));
        Assert.True(e == null, e + "\n" + _log);
        return ReadArchive(File.ReadAllBytes(Output));
    }

    /// <summary>Lists every file of an archive made by our writer, by full path.</summary>
    private static Dictionary<string, byte[]> ReadArchive(byte[] b)
    {
        uint U32(int o) => BitConverter.ToUInt32(b, o);
        int names = 16 + 16 * (int)U32(4);
        var files = new Dictionary<string, byte[]>();
        Walk(0, "");
        return files;

        void Walk(int index, string folder)
        {
            int e = 16 + 16 * index;
            bool isFolder = U32(e + 4) == 0x7FFFFF00;
            int start = names + (isFolder ? (int)U32(e) : BitConverter.ToUInt16(b, e));
            string name = Encoding.ASCII.GetString(b, start, Array.IndexOf(b, (byte)0, start) - start);
            if (isFolder)
                for (int i = 0; i < U32(e + 12); i++) Walk((int)U32(e + 8) + i, name.Length == 0 ? "" : folder + name + "/");
            else
                files[folder + name] = b.AsSpan((b[e + 5] | b[e + 6] << 8 | b[e + 7] << 16) * 512, (int)U32(e + 8)).ToArray();
        }
    }

    private static Dictionary<uint, byte[]> ReadRel(byte[] b)
    {
        int U32(int o) => BitConverter.ToInt32(b, o);
        int names = 8 + U32(4), index = names + 4 + U32(names);
        return Enumerable.Range(0, U32(index)).Select(i => index + 4 + 12 * i)
            .ToDictionary(o => (uint)U32(o), o => b.AsSpan(8 + U32(o + 4), U32(o + 8)).ToArray());
    }

    [Fact]
    public void Every_part_of_a_station_ends_up_in_the_archive()
    {
        WritePack("full", FullStation);
        Dictionary<string, byte[]> files = Compile();

        Assert.Equal(
            new[] { "s49_ad_001", "s49_dj_001", "s49_ident_001", "s49_song_001", "s49_song_002" },
            files.Keys.Where(f => f.EndsWith(".awc")).Select(Path.GetFileNameWithoutExtension).Order());

        Dictionary<uint, byte[]> radio = ReadRel(files["x64/audio/acrol_game.dat151.rel"]), sounds = ReadRel(files["x64/audio/acrol_sounds.dat54.rel"]);
        const string slot = "RADIO_49_COMMUNITYSLOT";
        Assert.Equal(Joaat.Hash(slot), BitConverter.ToUInt32(radio[Joaat.Hash("radio_stations_dlc")], 8));
        byte[] station = radio[Joaat.Hash(slot)];
        Assert.Equal(0xAAA809AA, BitConverter.ToUInt32(station, 4));
        uint[] lists = Enumerable.Range(0, BitConverter.ToInt32(station, 52)).Select(i => BitConverter.ToUInt32(station, 56 + 4 * i)).ToArray();
        Assert.Equal(new byte[] { 2, 1, 5, 0 }, lists.Select(l => radio[l][8]));

        // Every song or clip a list names has a sound, and the lists hold 2 songs and 1 of each other kind.
        var named = lists.Select(l => radio[l]).Select(d => Enumerable.Range(0, BitConverter.ToInt32(d, 68)).Select(i => BitConverter.ToUInt32(d, 76 + 8 * i)).ToArray()).ToArray();
        Assert.Equal(new[] { 2, 1, 1, 1 }, named.Select(n => n.Length));
        Assert.All(named.SelectMany(n => n), hash => Assert.Contains(hash, sounds.Keys));

        string text = Encoding.UTF8.GetString(ReadArchive(files["x64/data/lang/americandlc.rpf"])["global.gxt2"]);
        Assert.Contains("Station full\0", text);
        Assert.Contains("One -r-\0", text);
        Assert.Contains("Aé\0", text);

        string log = _log.ToString();
        Assert.Contains("1 DJ clip(s) about a particular song left out", log);
        Assert.Contains("weight", log);
        Assert.Contains("rotation", log);
    }

    [Fact]
    public void Game_content_is_added_only_when_the_pack_asks()
    {
        WritePack("guest", """ "gameContent": { "ads": true, "news": true }, """ + OneSong);
        byte[] station = ReadRel(Compile()["x64/audio/acrol_game.dat151.rel"])[Joaat.Hash("RADIO_49_COMMUNITYSLOT")];
        Assert.Equal(0xAA800A54, BitConverter.ToUInt32(station, 4));
        Assert.Equal(2, BitConverter.ToInt32(station, 52));
        Assert.Equal(0xBFEE598E, BitConverter.ToUInt32(station, 60));
    }

    [Fact]
    public void Sound_keeps_its_length_level_and_sides()
    {
        string pack = WritePack("sound");
        Assert.Equal(ToneFrames, PackSound.CountFrames(pack, "audio/a.ogg"));
        (short[] left, short[] right) = PackSound.Decode(pack, "audio/a.ogg", ToneFrames);
        Assert.Equal(440, Frequency(left), 2.0);
        Assert.Equal(1000, Frequency(right), 2.0);
        Assert.InRange(left.Skip(48000).Take(96000).Max(s => (int)s), 7900, 8500);       // a quarter of full scale

        static double Frequency(short[] s)
        {
            int rising = 0;
            for (int i = 48001; i < 48000 * 3; i++) if (s[i - 1] < 0 && s[i] >= 0) rising++;
            return rising / 2.0;
        }
    }

    [Fact]
    public void Same_packs_give_the_same_bytes()
    {
        WritePack("one", FullStation);
        WritePack("two");
        Assert.True(Sync());
        byte[] first = File.ReadAllBytes(Output);
        Assert.True(Sync());
        Assert.Equal(first, File.ReadAllBytes(Output));
    }

    [Fact]
    public void A_new_station_does_not_move_the_others()
    {
        WritePack("mm");
        Assert.True(Sync());
        WritePack("aa");         // sorts before "mm"
        Assert.True(Sync());
        Assert.Contains("Station mm: wheel slot 49", _log.ToString());
        Assert.Contains("Station aa: wheel slot 50", _log.ToString());
    }

    [Fact]
    public void Stations_beyond_the_last_slot_get_none()
    {
        var slots = WheelSlots.Assign(Enumerable.Range(0, 17).Select(i => $"s{i:00}"), new Dictionary<string, int> { ["s16"] = 59, ["s15"] = 7 });
        Assert.Equal(59, slots["s16"]);
        Assert.Equal(15, slots.Values.Where(v => v != null).Distinct().Count());
        Assert.Equal(["s14", "s15"], slots.Where(s => s.Value == null).Select(s => s.Key).Order());
    }

    [Fact]
    public void Installing_writes_one_file_and_only_after_a_yes()
    {
        WriteGame();
        WritePack("one");
        string[] Files() => Directory.GetFiles(Game, "*", SearchOption.AllDirectories).Order().ToArray();
        string[] before = Files();

        Assert.True(Sync(dryRun: true));
        Assert.False(Sync(install: true, answer: false));
        Assert.Equal(before, Files());
        Assert.Empty(Directory.GetFiles(Stations, "*.json"));

        Assert.True(Sync(install: true));
        Assert.Equal(before.Append(Installed).Order(), Files());
        Assert.Equal("original", File.ReadAllText(Path.Combine(Game, "update", "update.rpf")));
        Assert.Contains("x64/audio/acrol_game.dat151.rel", ReadArchive(File.ReadAllBytes(Installed)).Keys);
    }

    [Fact]
    public void Missing_prerequisites_are_listed()
    {
        WriteGame();
        WritePack("one");
        Assert.True(Sync(dryRun: true));
        Assert.Contains("ASI loader", _log.ToString());
        Assert.Contains("OpenRPF.asi", _log.ToString());
        Assert.Contains("dlcpacks:/acrol/", _log.ToString());

        string copy = Path.Combine(Game, "mods", "update", "update.rpf");
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.WriteAllText(copy, "copy");
        File.SetLastWriteTimeUtc(copy, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Assert.Contains(GameInstall.Find(Game).Missing(), m => m.Contains("was updated"));
    }

    [Fact]
    public void One_bad_pack_stops_the_sync()
    {
        WritePack("good");
        string unbuilt = WritePack("source", built: false);
        Assert.Throws<SyncException>(() => Sync());
        File.Delete(unbuilt);

        string twin = WritePack("good", fileName: "copy of good");
        Assert.Throws<SyncException>(() => Sync());
        File.Delete(twin);

        WritePack("noise", audio: Encoding.ASCII.GetBytes("this is not sound"));
        Assert.Contains("noise.radiopack", Assert.Throws<SyncException>(() => Sync()).Message);
        Assert.False(File.Exists(Output));
        Assert.False(File.Exists(Output + ".partial"));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(4088 * 127, 2)]
    [InlineData(4088 * 127 + 1, 5)]
    public void Container_size_is_known_in_advance(int samples, int markers)
    {
        var channels = new[] { new AwcChannel("l", new short[samples]), new AwcChannel("r", new short[samples]) };
        var w = new AwcStreamWriter(channels, 48000, Enumerable.Range(0, markers).Select(i => new AwcMarker("trackid", i, 0)));
        Assert.Equal(w.ToArray().Length, AwcStreamWriter.ComputeLength(2, samples, markers));
    }
}
