using Acrol.Backends;
using Acrol.Gta5.Cli;

namespace Acrol.Gta5.Formats.Tests;

public sealed class EditionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "acrol-edition-tests-" + Guid.NewGuid().ToString("N"));
    private string Stations => Path.Combine(_root, "stations");

    public EditionTests() => Directory.CreateDirectory(Stations);
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private FakeGame Game(GameEdition edition) => new(Path.Combine(_root, edition.Id), edition);

    private static FoundGame Find(string? folder, GameEdition? edition, params (GameEdition Edition, string Folder)[] registered) =>
        FoundGame.Find(GameEdition.All, "GTA V", folder, edition, e => registered.FirstOrDefault(r => r.Edition == e).Folder);

    [Fact]
    public void The_folder_decides_the_edition()
    {
        FakeGame legacy = Game(GameEdition.Legacy), enhanced = Game(GameEdition.Enhanced);
        Assert.Same(GameEdition.Legacy, Find(legacy.Folder, null).Game);
        Assert.Same(GameEdition.Enhanced, Find(enhanced.Folder + Path.DirectorySeparatorChar, null).Game);
        Assert.Equal("game-not-found", Assert.Throws<BackendException>(() => Find(enhanced.Folder, GameEdition.Legacy)).Code);
        Assert.Contains("GTA5.exe", Assert.Throws<BackendException>(() => Find(Stations, null)).Message);
    }

    [Fact]
    public void Without_a_folder_the_installed_edition_is_taken()
    {
        (GameEdition, string) legacy = (GameEdition.Legacy, Game(GameEdition.Legacy).Folder), enhanced = (GameEdition.Enhanced, Game(GameEdition.Enhanced).Folder);
        Assert.Same(GameEdition.Enhanced, Find(null, null, legacy, enhanced).Game);
        Assert.Same(GameEdition.Legacy, Find(null, GameEdition.Legacy, legacy, enhanced).Game);
        Assert.Same(GameEdition.Legacy, Find(null, null, legacy).Game);
        // The launcher may still name a folder the game is gone from.
        Assert.Same(GameEdition.Legacy, Find(null, null, legacy, (GameEdition.Enhanced, Path.Combine(_root, "gone"))).Game);
        Assert.Contains("GTA V Legacy", Assert.Throws<BackendException>(() => Find(null, GameEdition.Legacy, enhanced)).Message);
        Assert.Throws<BackendException>(() => Find(null, null));
    }

    [Theory]
    [InlineData("legacy", "dinput8.dll", "RageOpenV.asi")]
    [InlineData("legacy", "dinput8.dll", "OpenIV.asi")]
    [InlineData("enhanced", "xinput1_4.dll", "OpenRPF.asi")]
    [InlineData("enhanced", "xinput1_4.dll", "RageOpenV.asi")]
    public void Each_edition_names_what_it_needs(string id, string loader, string mods)
    {
        GameEdition edition = GameEdition.All.Single(e => e.Id == id);
        FakeGame game = Game(edition);
        SetupCheck[] Checks() => [.. new StatusCommand(new Gta5Backend(), TextWriter.Null) { StationsFolder = Stations, GameFolder = game.Folder }.Report().Checks.Where(c => c.Code is "asi-loader" or "openrpf")];
        Assert.All(Checks(), c => Assert.False(c.Ok));
        Assert.Contains(loader, Checks()[0].Message);
        Assert.Contains(edition.ModsLoaders[0].File, Checks()[1].Message);

        File.WriteAllText(Path.Combine(game.Folder, loader), "");
        File.WriteAllText(Path.Combine(game.Folder, mods), "");
        Assert.All(Checks(), c => Assert.True(c.Ok));
        Assert.Equal(Path.GetFileNameWithoutExtension(mods), Path.GetFileNameWithoutExtension(Checks()[1].Title));
    }

    [Fact]
    public void Both_editions_are_pointed_to_RageOpenV_and_to_the_button_in_OpenRAGE()
    {
        foreach (GameEdition edition in GameEdition.All)
        {
            SetupCheck mods = Checks(Game(edition)).Single(c => c.Code == "openrpf");
            Assert.Equal("RageOpenV", mods.Title);
            Assert.Contains("Download and install", mods.Message);
            Assert.Contains(mods.Links, l => l.Url.StartsWith("https://openrage.dev/", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Only_OpenRPF_asks_for_a_version()
    {
        FakeGame game = Game(GameEdition.Enhanced);
        File.WriteAllText(Path.Combine(game.Folder, "OpenRPF.asi"), "");
        Assert.Contains("0.2 or newer", Checks(game).Single(c => c.Code == "openrpf").Message);
        File.WriteAllText(Path.Combine(game.Folder, "RageOpenV.asi"), "");
        Assert.Equal("Found in the game folder.", Checks(game).Single(c => c.Code == "openrpf").Message);
    }

    [Fact]
    public void The_loader_that_OpenRAGE_fetches_is_advised_for_Legacy_only()
    {
        SetupCheck legacy = Checks(Game(GameEdition.Legacy)).Single(c => c.Code == "asi-loader"), enhanced = Checks(Game(GameEdition.Enhanced)).Single(c => c.Code == "asi-loader");
        Assert.Contains("Download and install", legacy.Message);
        Assert.DoesNotContain("Download and install", enhanced.Message);
        Assert.Contains("before OpenRAGE offers", enhanced.Message);
    }

    [Fact]
    public void A_loader_for_Legacy_does_not_count_in_Enhanced()
    {
        FakeGame enhanced = Game(GameEdition.Enhanced), legacy = Game(GameEdition.Legacy);
        File.WriteAllText(Path.Combine(enhanced.Folder, "dinput8.dll"), "");
        File.WriteAllText(Path.Combine(legacy.Folder, "dinput8.dll"), "");

        SetupCheck check = Checks(enhanced).Single(c => c.Code == "asi-loader");
        Assert.False(check.Ok);
        Assert.Contains("dinput8.dll in the game folder", check.Message);
        Assert.Contains("crashes", check.Message);
        Assert.Contains("xinput1_4.dll", check.Message);
        Assert.Contains(new GameInstall(enhanced.Folder, GameEdition.Enhanced).Missing(), m => m.Contains("dinput8.dll") && m.Contains("crashes"));
        Assert.True(Checks(legacy).Single(c => c.Code == "asi-loader").Ok);

        // With the right loader next to it, we do not know that it does harm.
        File.WriteAllText(Path.Combine(enhanced.Folder, "xinput1_4.dll"), "");
        Assert.True(Checks(enhanced).Single(c => c.Code == "asi-loader").Ok);
        Assert.DoesNotContain(new GameInstall(enhanced.Folder, GameEdition.Enhanced).Missing(), m => m.Contains("dinput8.dll"));
    }

    private IReadOnlyList<SetupCheck> Checks(FakeGame game) =>
        new StatusCommand(new Gta5Backend(), TextWriter.Null) { StationsFolder = Stations, GameFolder = game.Folder }.Report().Checks;

    [Theory]
    [InlineData("legacy", "acrol gta5 sync --edition legacy")]
    [InlineData("enhanced", "acrol gta5 sync")]
    public void Status_names_the_command_for_its_own_edition(string id, string command)
    {
        File.WriteAllText(Path.Combine(Stations, "bad.radiopack"), "damaged");
        var text = new StringWriter();
        new StatusCommand(new Gta5Backend(), text) { StationsFolder = Stations, GameFolder = Game(GameEdition.All.Single(e => e.Id == id)).Folder }.Run();
        Assert.EndsWith("run: " + command, text.ToString().TrimEnd());
    }

    [Fact]
    public void OpenRAGE_is_pointed_to_once_for_both_editions()
    {
        new Gta5Record { OpenRage = "there", Places = { ["one"] = 3 } }.Save(Gta5Record.FileIn(Stations, GameEdition.Enhanced));
        Gta5Record legacy = Gta5Record.Load(Stations, GameEdition.Legacy);
        Assert.Equal("there", legacy.OpenRage);
        Assert.Empty(legacy.Places);

        File.WriteAllText(Gta5Record.FileIn(Stations, GameEdition.Enhanced), "damaged");
        Assert.Null(Gta5Record.Load(Stations, GameEdition.Legacy).OpenRage);
        Assert.Throws<BackendException>(() => Gta5Record.Load(Stations, GameEdition.Enhanced));
    }

    [Fact]
    public void The_record_of_earlier_versions_is_still_read()
    {
        File.WriteAllText(Path.Combine(Stations, "gta5-enhanced.json"), """
            { "openRage": "there", "gameUpdate": "1 bytes", "places": { "one": 3 }, "installed": { "one": { "place": 3, "name": "One", "contentHash": "x" } } }
            """);
        Gta5Record record = Gta5Record.Load(Stations, GameEdition.Enhanced);
        Assert.Equal(("there", "1 bytes", 3, new InstalledStation(3, "One", "x")), (record.OpenRage, record.GameUpdate, record.Places["one"], record.Installed!["one"]));
    }
}
