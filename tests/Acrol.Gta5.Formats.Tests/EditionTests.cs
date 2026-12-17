using Acrol.Gta5.Cli;

namespace Acrol.Gta5.Formats.Tests;

public sealed class EditionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "acrol-edition-tests-" + Guid.NewGuid().ToString("N"));
    private string Stations => Path.Combine(_root, "stations");

    public EditionTests() => Directory.CreateDirectory(Stations);
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private FakeGame Game(GameEdition edition) => new(Path.Combine(_root, edition.Id), edition);

    private static GameInstall Find(string? folder, GameEdition? edition, params (GameEdition Edition, string Folder)[] registered) =>
        GameInstall.Find(folder, edition, e => registered.FirstOrDefault(r => r.Edition == e).Folder);

    [Fact]
    public void The_folder_decides_the_edition()
    {
        FakeGame legacy = Game(GameEdition.Legacy), enhanced = Game(GameEdition.Enhanced);
        Assert.Same(GameEdition.Legacy, Find(legacy.Folder, null).Edition);
        Assert.Same(GameEdition.Enhanced, Find(enhanced.Folder + Path.DirectorySeparatorChar, null).Edition);
        Assert.Equal("game-not-found", Assert.Throws<SyncException>(() => Find(enhanced.Folder, GameEdition.Legacy)).Code);
        Assert.Contains("GTA5.exe", Assert.Throws<SyncException>(() => Find(Stations, null)).Message);
    }

    [Fact]
    public void Without_a_folder_the_installed_edition_is_taken()
    {
        (GameEdition, string) legacy = (GameEdition.Legacy, Game(GameEdition.Legacy).Folder), enhanced = (GameEdition.Enhanced, Game(GameEdition.Enhanced).Folder);
        Assert.Same(GameEdition.Enhanced, Find(null, null, legacy, enhanced).Edition);
        Assert.Same(GameEdition.Legacy, Find(null, GameEdition.Legacy, legacy, enhanced).Edition);
        Assert.Same(GameEdition.Legacy, Find(null, null, legacy).Edition);
        // The launcher may still name a folder the game is gone from.
        Assert.Same(GameEdition.Legacy, Find(null, null, legacy, (GameEdition.Enhanced, Path.Combine(_root, "gone"))).Edition);
        Assert.Contains("GTA V Legacy", Assert.Throws<SyncException>(() => Find(null, GameEdition.Legacy, enhanced)).Message);
        Assert.Throws<SyncException>(() => Find(null, null));
    }

    [Theory]
    [InlineData("legacy", "dinput8.dll", "RageOpenV.asi")]
    [InlineData("legacy", "dinput8.dll", "OpenIV.asi")]
    [InlineData("enhanced", "xinput1_4.dll", "OpenRPF.asi")]
    [InlineData("enhanced", "xinput1_4.dll", "RageOpenV.asi")]
    public void Each_edition_names_what_it_needs(string id, string loader, string mods)
    {
        GameEdition edition = GameEdition.Find(id)!;
        FakeGame game = Game(edition);
        SetupCheck[] Checks() => [.. new StatusCommand(TextWriter.Null) { StationsFolder = Stations, GameFolder = game.Folder }.Report().Checks.Where(c => c.Code is "asi-loader" or "openrpf")];
        Assert.All(Checks(), c => Assert.False(c.Ok));
        Assert.Contains(loader, Checks()[0].Message);
        Assert.Contains(edition.ModsLoaders[0].File, Checks()[1].Message);

        File.WriteAllText(Path.Combine(game.Folder, loader), "");
        File.WriteAllText(Path.Combine(game.Folder, mods), "");
        Assert.All(Checks(), c => Assert.True(c.Ok));
        Assert.Equal(Path.GetFileNameWithoutExtension(mods), Path.GetFileNameWithoutExtension(Checks()[1].Title));
    }

    [Theory]
    [InlineData("legacy", "acrol gta5 sync --edition legacy")]
    [InlineData("enhanced", "acrol gta5 sync")]
    public void Status_names_the_command_for_its_own_edition(string id, string command)
    {
        File.WriteAllText(Path.Combine(Stations, "bad.radiopack"), "damaged");
        var text = new StringWriter();
        new StatusCommand(text) { StationsFolder = Stations, GameFolder = Game(GameEdition.Find(id)!).Folder }.Run();
        Assert.EndsWith("run: " + command, text.ToString().TrimEnd());
    }

    [Fact]
    public void OpenRAGE_is_pointed_to_once_for_both_editions()
    {
        new SyncState { OpenRage = "there", Places = { ["one"] = 3 } }.Save(Stations, GameEdition.Enhanced);
        SyncState legacy = SyncState.Load(Stations, GameEdition.Legacy);
        Assert.Equal("there", legacy.OpenRage);
        Assert.Empty(legacy.Places);

        File.WriteAllText(Path.Combine(Stations, SyncState.FileName(GameEdition.Enhanced)), "damaged");
        Assert.Null(SyncState.Load(Stations, GameEdition.Legacy).OpenRage);
        Assert.Throws<SyncException>(() => SyncState.Load(Stations, GameEdition.Enhanced));
    }

    [Fact]
    public void The_record_of_earlier_versions_is_still_found() => Assert.Equal("gta5-enhanced.json", SyncState.FileName(GameEdition.Enhanced));
}
