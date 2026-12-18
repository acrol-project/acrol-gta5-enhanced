using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Acrol.Backends;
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

    private string WritePack(string id, string content = OneSong, bool built = true, string? fileName = null, byte[]? audio = null, char hash = '0')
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
            , "build": { "tool": "test", "toolVersion": "1", "date": "2026-01-01T00:00:00Z", "contentHash": "sha256:{{new string(hash, 64)}}", "loudnessTargetLufs": -16 }
            """ : "";
        Add("station.json", Encoding.UTF8.GetBytes($$"""{ "specVersion": "1.0", "id": "{{id}}", "name": "Station {{id}}", {{content}} "logo": "logo.png"{{build}} }"""));
        Add("audio/a.ogg", audio ?? Tone);
        Add("audio/b.ogg", Tone);
        Add("logo.png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52, 0, 0, 2, 0, 0, 0, 2, 0]);
        return file;
    }

    private FakeGame WriteGame() => new(Game);

    private Dictionary<string, string> NoOpenRage => new() { ["--openrage"] = Path.Combine(_root, "none.exe") };

    private SyncCommand Command(FakeGame? game = null, bool answer = true, bool dryRun = false) => new(new Gta5Backend { Tool = game }, _log, _ => answer)
    {
        StationsFolder = Stations, GameFolder = Game, OutputFile = game == null ? Output : null, DryRun = dryRun
    };

    private bool Sync(FakeGame? game = null, bool answer = true, bool dryRun = false) => Command(game, answer, dryRun).Run();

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
            new[] { "s01_ad_001", "s01_dj_001", "s01_ident_001", "s01_song_001", "s01_song_002" },
            files.Keys.Where(f => f.EndsWith(".awc")).Select(Path.GetFileNameWithoutExtension).Order());

        Dictionary<uint, byte[]> radio = ReadRel(files["x64/audio/acrol_game.dat151.rel"]), sounds = ReadRel(files["x64/audio/acrol_sounds.dat54.rel"]);
        const string slot = "RADIO_100_ACROL";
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
        byte[] station = ReadRel(Compile()["x64/audio/acrol_game.dat151.rel"])[Joaat.Hash("RADIO_100_ACROL")];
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

    /// <summary>A 1000 Hz tone on both sides, with a short burst at full scale every half second.</summary>
    private static short[] Tones(double amplitude, double burst) => Enumerable.Range(0, 10 * 48000)
        .Select(i => (short)(32767 * (i % 24000 < 480 ? burst : amplitude) * Math.Sin(2 * Math.PI * 1000 * i / 48000))).ToArray();

    private static double Lufs(short[] left, short[] right)
    {
        var meter = new LoudnessMeter();
        for (int i = 0; i < left.Length; i++) meter.Add(left[i] / 32768.0, right[i] / 32768.0);
        return meter.Lufs;
    }

    [Fact]
    public void Loudness_is_measured_as_the_standard_says()
    {
        // EBU Tech 3341: a 1000 Hz stereo tone with peaks at -23 dB reads -23 LUFS.
        short[] tone = Tones(Math.Pow(10, -23 / 20.0), Math.Pow(10, -23 / 20.0));
        Assert.Equal(-23, Lufs(tone, tone), 0.1);
        Assert.Equal(double.NegativeInfinity, Lufs(new short[96000], new short[96000]));
    }

    [Theory]
    [InlineData(0.12, 0.12, 0, -9.5)]       // only turned up
    [InlineData(0.12, 0.7, 0, -9.5)]        // peaks in the way
    [InlineData(0.12, 0.12, -3, -12.5)]     // quieter on the author's wish
    [InlineData(0.12, 0.12, 20, -6)]        // never louder than the loudest of the game
    public void Sound_gets_the_level_of_the_games_own_stations(double amplitude, double burst, double authorGain, double expected)
    {
        short[] left = Tones(amplitude, burst), right = (short[])left.Clone();
        GameLevel.Apply(left, right, Lufs(left, right), authorGain);
        Assert.Equal(expected, Lufs(left, right), 0.4);
        Assert.True(left.Max(s => Math.Abs((int)s)) <= 29200);      // -1 dB
        Assert.Equal(left, right);
    }

    [Fact]
    public void Very_short_or_silent_sound_is_no_problem()
    {
        foreach (int length in new[] { 0, 1, 100, 48000 })
        {
            short[] left = new short[length], right = new short[length];
            if (length == 1) left[0] = short.MinValue;
            GameLevel.Apply(left, right, -16, 0);
            Assert.All(left, s => Assert.InRange((int)s, -29200, 0));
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
        Assert.Contains("Station mm: place 1 on", _log.ToString());
        Assert.Contains("Station aa: place 2 on", _log.ToString());
    }

    private string[] GameFiles() => Directory.GetFiles(Game, "*", SearchOption.AllDirectories).Order().ToArray();

    [Fact]
    public void Installing_sets_up_a_clean_game_and_only_after_a_yes()
    {
        FakeGame game = WriteGame();
        WritePack("one");
        string[] before = GameFiles();
        Assert.True(Sync(game, dryRun: true));
        Assert.False(Sync(game, answer: false));
        Assert.Equal(before, GameFiles());
        Assert.Empty(Directory.GetFiles(Stations, "*.json"));

        Assert.True(Sync(game));
        Assert.Equal(before.Append(Installed).Append(game.Copy).Order(), GameFiles());
        Assert.Equal("original", File.ReadAllText(game.Original));
        Assert.Contains("x64/audio/acrol_game.dat151.rel", ReadArchive(File.ReadAllBytes(Installed)).Keys);
        Assert.Contains("RADIO_100_ACROL", HudMovie.StationIcons(game.ReadCopy(FakeGame.Hud)));
        Assert.Equal(FakeGame.DlcList.Replace("\t</Paths>", "\t\t<Item>dlcpacks:/acrol/</Item>\r\n\t</Paths>"), Encoding.UTF8.GetString(game.ReadCopy(FakeGame.List)));
    }

    [Fact]
    public void Later_changes_need_no_tool_and_do_not_grow_the_copy()
    {
        FakeGame game = WriteGame();
        WritePack("one");
        Assert.True(Sync(game));
        (int puts, long size) = (game.Puts, new FileInfo(game.Copy).Length);
        DateTime written = File.GetLastWriteTimeUtc(game.Copy);
        Assert.True(Sync(game));
        Assert.Equal(written, File.GetLastWriteTimeUtc(game.Copy));      // nothing new, so not written

        WritePack("two");
        Assert.True(Sync(game));
        Assert.Contains("RADIO_101_ACROL", HudMovie.StationIcons(game.ReadCopy(FakeGame.Hud)));
        Assert.Equal((puts, size), (game.Puts, new FileInfo(game.Copy).Length));
    }

    [Fact]
    public void Uninstalling_leaves_the_files_as_they_were()
    {
        FakeGame game = WriteGame();
        WritePack("one");
        Assert.True(Command(game).Uninstall());
        Assert.Contains("not installed", _log.ToString());
        Assert.True(Sync(game));
        string[] installed = GameFiles();

        Assert.True(Command(game, dryRun: true).Uninstall());
        Assert.False(Command(game, answer: false).Uninstall());
        Assert.Equal(installed, GameFiles());
        Assert.True(Command(game).Uninstall());
        Assert.False(File.Exists(Installed));
        Assert.Equal(FakeGame.Movie(), game.ReadCopy(FakeGame.Hud));
        Assert.Equal(FakeGame.DlcList, Encoding.UTF8.GetString(game.ReadCopy(FakeGame.List)));
        Assert.Single(Directory.GetFiles(Stations, "*.radiopack"));
    }

    [Fact]
    public void An_outdated_copy_stops_the_sync()
    {
        FakeGame game = WriteGame();
        WritePack("one");
        Assert.True(Sync(game));
        byte[] pack = File.ReadAllBytes(Installed);
        File.WriteAllText(game.Original, "the game was updated");
        Assert.Contains("updated", Assert.Throws<BackendException>(() => Sync(game)).Message);
        Assert.Equal(pack, File.ReadAllBytes(Installed));

        File.Delete(game.Copy);
        Assert.True(Sync(game));
        Assert.True(Sync(game));
    }

    /// <summary>Both editions can have stations at the same time, from the same folder, without knowing of each other.</summary>
    [Fact]
    public void Both_editions_get_the_same_stations()
    {
        FakeGame enhanced = WriteGame(), legacy = new(Path.Combine(_root, "legacy"), GameEdition.Legacy);
        SyncCommand For(FakeGame game) => new(new Gta5Backend { Tool = game }, _log, _ => true) { StationsFolder = Stations, GameFolder = game.Folder };
        StatusReport Report(FakeGame game) => new StatusCommand(new Gta5Backend(), TextWriter.Null) { StationsFolder = Stations, GameFolder = game.Folder }.Report();
        string legacyPack = Path.Combine(legacy.Folder, "mods", "update", "x64", "dlcpacks", "acrol", "dlc.rpf");
        WritePack("one");
        Assert.True(For(enhanced).Run());
        Assert.False(File.Exists(legacyPack));
        Assert.Equal(("GTA V Legacy", false, StationState.New), (Report(legacy).GameName, Report(legacy).Installed, Report(legacy).Stations.Single().State));

        Assert.True(For(legacy).Run());
        Assert.Equal(File.ReadAllBytes(Installed), File.ReadAllBytes(legacyPack));
        Assert.Equal(enhanced.ReadCopy(FakeGame.Hud), legacy.ReadCopy(FakeGame.Hud));
        Assert.Equal("original", File.ReadAllText(legacy.Original));

        Assert.True(For(legacy).Uninstall());
        Assert.False(File.Exists(legacyPack));
        Assert.Equal(FakeGame.Movie(), legacy.ReadCopy(FakeGame.Hud).Take(FakeGame.Movie().Length));
        Assert.Equal(StationState.Current, Report(enhanced).Stations.Single().State);
        Assert.False(Report(enhanced).NeedsSync);
    }

    [Fact]
    public void Without_openrage_nothing_is_installed()
    {
        WriteGame();
        WritePack("one");
        string[] before = GameFiles();
        var command = new SyncCommand(new Gta5Backend(), _log, _ => true) { StationsFolder = Stations, GameFolder = Game, Options = NoOpenRage };
        Assert.Contains("--openrage", Assert.Throws<BackendException>(() => command.Run()).Message);
        Assert.Equal(before, GameFiles());
    }

    [Fact]
    public void Missing_prerequisites_are_listed()
    {
        FakeGame game = WriteGame();
        WritePack("one");
        Assert.True(Sync(game, dryRun: true));
        Assert.Contains("ASI loader", _log.ToString());
        Assert.Contains("RageOpenV.asi", _log.ToString());
    }

    /// <summary>Runs status and returns what it printed. It must never change a file.</summary>
    private string Status(bool fine)
    {
        Dictionary<string, DateTime> Files() => Directory.GetFiles(_root, "*", SearchOption.AllDirectories).ToDictionary(f => f, File.GetLastWriteTimeUtc);
        var text = new StringWriter();
        Dictionary<string, DateTime> before = Files();
        bool result = new StatusCommand(new Gta5Backend(), text) { StationsFolder = Stations, GameFolder = Game }.Run();
        Assert.Equal(before, Files());
        Assert.True(fine == result, text.ToString());
        return text.ToString();
    }

    private FakeGame WriteReadyGame()
    {
        FakeGame game = WriteGame();
        foreach (string name in new[] { "OpenRPF.asi", "version.dll" }) File.WriteAllText(Path.Combine(Game, name), "");
        return game;
    }

    [Fact]
    public void Status_compares_the_stations_folder_with_the_game()
    {
        FakeGame game = WriteReadyGame();
        Assert.Contains("No stations.", Status(true));
        string one = WritePack("one");
        Assert.Contains("Station one: new", Status(false));
        WritePack("two");
        Assert.True(Sync(game));
        Assert.Contains("Everything is up to date.", Status(true));

        File.Delete(one);
        WritePack("one", hash: '1');
        WritePack("three");
        string text = Status(false);
        Assert.Contains("1. Station one: changed", text);
        Assert.Contains("2. Station two: in the game, up to date", text);
        Assert.Contains("Station three: new", text);
        Assert.Contains("acrol gta5 sync", text);

        File.Delete(one);
        Assert.Contains("Station one: in the game, but there is no usable pack", Status(false));
        File.WriteAllText(one, "damaged");
        Assert.Contains("one.radiopack", Status(false));
        File.Delete(one);
        Assert.True(Sync(game));
        Status(true);
        Assert.True(Command(game).Uninstall());
        Assert.Contains("Station two: new", Status(false));
    }

    [Fact]
    public void Status_notices_a_broken_setup()
    {
        FakeGame game = WriteReadyGame();
        WritePack("one");
        Assert.True(Sync(game));

        File.Delete(Path.Combine(Game, "OpenRPF.asi"));
        Assert.Contains("RageOpenV.asi is not", Status(false));
        File.WriteAllText(Path.Combine(Game, "OpenRPF.asi"), "");

        byte[] hud = game.ReadCopy(FakeGame.Hud), list = game.ReadCopy(FakeGame.List);
        game.Put("update/update.rpf/" + FakeGame.Hud, FakeGame.Movie());
        Assert.Contains("icons are missing", Status(false));
        game.Put("update/update.rpf/" + FakeGame.Hud, hud);
        game.Put("update/update.rpf/" + FakeGame.List, Encoding.UTF8.GetBytes(FakeGame.DlcList));
        Assert.Contains("does not name", Status(false));
        game.Put("update/update.rpf/" + FakeGame.List, list);
        Status(true);

        byte[] copy = File.ReadAllBytes(game.Copy);
        File.WriteAllText(game.Copy, "damaged");
        Assert.Contains("cannot be checked", Status(false));
        File.Delete(game.Copy);
        Assert.Contains("is missing", Status(false));
        File.WriteAllBytes(game.Copy, copy);
        File.WriteAllText(game.Original, "the game was updated");
        Assert.Contains("updated", Status(false));
    }

    [Fact]
    public void Status_copes_with_the_record_of_an_earlier_version()
    {
        FakeGame game = WriteReadyGame();
        WritePack("one");
        Assert.True(Sync(game));
        Gta5Record record = Gta5Record.Load(Stations, GameEdition.Enhanced);
        record.Installed = null;
        record.Save(Gta5Record.FileIn(Stations, GameEdition.Enhanced));
        Assert.Contains("1. Station one: in the game; not known", Status(false));
    }

    [Theory]
    [InlineData("<a><Paths><Item>dlcpacks:/x/</Item></Paths></a>")]
    [InlineData("<a>\n  <Paths>\n  </Paths>\n</a>")]
    public void The_pack_list_is_changed_and_restored(string list)
    {
        string changed = GameSetup.AddLine(list);
        Assert.Contains("<Item>dlcpacks:/acrol/</Item>", changed);
        Assert.Equal(changed, GameSetup.AddLine(changed));
        Assert.Equal(list, GameSetup.RemoveLine(changed));
        Assert.Throws<BackendException>(() => GameSetup.AddLine("<a></a>"));
    }

    [Fact]
    public void One_bad_pack_stops_the_sync()
    {
        WritePack("good");
        string unbuilt = WritePack("source", built: false);
        Assert.Throws<BackendException>(() => Sync());
        File.Delete(unbuilt);

        string twin = WritePack("good", fileName: "copy of good");
        Assert.Throws<BackendException>(() => Sync());
        File.Delete(twin);

        WritePack("noise", audio: Encoding.ASCII.GetBytes("this is not sound"));
        Assert.Contains("noise.radiopack", Assert.Throws<BackendException>(() => Sync()).Message);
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

    [Fact]
    public void An_outdated_copy_is_replaced_only_on_request()
    {
        FakeGame game = WriteReadyGame();
        WritePack("one");
        Assert.True(Sync(game));
        File.AppendAllText(game.Original, " updated");
        Assert.Equal("outdated-copy", Assert.Throws<BackendException>(() => Sync(game)).Code);
        Assert.Contains("--replace-copy", Status(false));

        int puts = game.Puts;
        SyncCommand Replace(bool answer) => new(new Gta5Backend { Tool = game }, _log, _ => answer) { StationsFolder = Stations, GameFolder = Game, Options = new Dictionary<string, string> { ["--replace-copy"] = "" } };
        byte[] before = File.ReadAllBytes(game.Copy);
        Assert.False(Replace(false).Run());
        Assert.Equal(before, File.ReadAllBytes(game.Copy));
        game.Reset();       // the updated game's own files
        Assert.True(Replace(true).Run());
        Assert.True(game.Puts > puts);
        Assert.Contains("deleted for good", _log.ToString());
        Assert.Contains("Everything is up to date.", Status(true));

        puts = game.Puts;
        Assert.True(Replace(true).Run());      // not outdated: nothing to replace
        Assert.Equal(puts, game.Puts);
    }

    private static List<JsonElement> Messages(StringWriter output) =>
        output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => JsonDocument.Parse(l).RootElement).ToList();

    [Fact]
    public void Programs_get_the_status_as_JSON()
    {
        JsonElement Report(string? game)
        {
            var output = new StringWriter();
            new JsonOutput(output).Write(new StatusCommand(new Gta5Backend(), TextWriter.Null) { StationsFolder = Stations, GameFolder = game, Options = NoOpenRage }.Report());
            return Assert.Single(Messages(output));
        }
        JsonElement none = Report(Path.Combine(_root, "nowhere"));
        Assert.Equal(1, none.GetProperty("protocol").GetInt32());
        Assert.Equal(JsonValueKind.Null, none.GetProperty("gameFolder").ValueKind);
        Assert.False(Assert.Single(none.GetProperty("checks").EnumerateArray()).GetProperty("ok").GetBoolean());

        WriteReadyGame();
        WritePack("one");
        File.WriteAllText(Path.Combine(Stations, "bad.radiopack"), "damaged");
        JsonElement report = Report(Game);
        JsonElement station = Assert.Single(report.GetProperty("stations").EnumerateArray());
        Assert.Equal(("one", "new", JsonValueKind.Null), (station.GetProperty("id").GetString(), station.GetProperty("state").GetString(), station.GetProperty("place").ValueKind));
        Assert.Contains("bad.radiopack", report.GetProperty("brokenPacks")[0].GetProperty("message").GetString());
        Assert.True(report.GetProperty("needsSync").GetBoolean());
        Dictionary<string, bool?> checks = report.GetProperty("checks").EnumerateArray()
            .ToDictionary(c => c.GetProperty("code").GetString()!, c => c.GetProperty("ok").ValueKind == JsonValueKind.Null ? (bool?)null : c.GetProperty("ok").GetBoolean());
        Assert.Equal(new Dictionary<string, bool?> { ["game"] = true, ["openrage"] = false, ["asi-loader"] = true, ["openrpf"] = true, ["battleye"] = null }, checks);
    }

    [Fact]
    public void Programs_are_asked_with_the_changes_and_told_the_progress()
    {
        FakeGame game = WriteGame();
        WritePack("one");
        var output = new StringWriter();
        var json = new JsonOutput(output);
        var progress = new List<(int Done, int Total)>();
        IReadOnlyList<PlannedChange>? asked = null;
        bool Run(bool answer) => new SyncCommand(new Gta5Backend { Tool = game }, json.Log(), _ => throw new InvalidOperationException())
        {
            StationsFolder = Stations, GameFolder = Game,
            Progress = (done, total, _) => progress.Add((done, total)),
            Ask = question =>
            {
                json.Write(question);
                asked = question.Changes;
                Assert.Equal(2, question.Warnings.Count);
                return answer;
            }
        }.Run();
        Assert.False(Run(false));
        Assert.Equal([Installed, game.Copy], asked!.Select(c => c.Path));
        Assert.False(File.Exists(Installed));
        progress.Clear();
        Assert.True(Run(true));
        Assert.Equal([(0, 4), (1, 4), (2, 4), (3, 4), (4, 4)], progress);
        Assert.All(Messages(output), m => Assert.Contains(m.GetProperty("type").GetString(), new[] { "log", "question" }));
        JsonElement sent = Messages(output).First(m => m.GetProperty("type").GetString() == "question");
        Assert.Equal(("install", 2, 2, JsonValueKind.Null), (sent.GetProperty("question").GetString(), sent.GetProperty("changes").GetArrayLength(), sent.GetProperty("warnings").GetArrayLength(), sent.GetProperty("permission").ValueKind));
    }
}
