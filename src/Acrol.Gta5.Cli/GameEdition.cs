namespace Acrol.Gta5.Cli;

/// <summary>A program that makes the game read its "mods" folder.</summary>
public sealed record ModsLoader(string Name, string File, string Page);

/// <summary>
/// What differs between the two editions of GTA V for us. The stations themselves do not: both editions read the same
/// radio data, sound format and HUD.
/// </summary>
public sealed class GameEdition
{
    private static readonly ModsLoader RageOpenV = new("RageOpenV", "RageOpenV.asi", "https://github.com/Chiheb-Bacha/RageOpenV/releases/latest");

    public static readonly GameEdition Enhanced = new()
    {
        Id = "enhanced", Name = "GTA V Enhanced", Executable = "GTA5_Enhanced.exe", RegistryKey = "GTAV Enhanced", AsiLoader = "xinput1_4.dll",
        ModsLoaders = [new("OpenRPF", "OpenRPF.asi", "https://www.gta5-mods.com/tools/openrpf-openiv-asi-for-gta-v-enhanced"), RageOpenV],
        ModsLoaderVersion = "0.2 or newer"
    };

    public static readonly GameEdition Legacy = new()
    {
        Id = "legacy", Name = "GTA V Legacy", Executable = "GTA5.exe", RegistryKey = "Grand Theft Auto V", AsiLoader = "dinput8.dll",
        ModsLoaders = [RageOpenV, new("OpenIV.asi", "OpenIV.asi", "https://openiv.com")]
    };

    public static IReadOnlyList<GameEdition> All { get; } = [Enhanced, Legacy];

    private GameEdition() { }

    /// <summary>For --edition, and in the name of the file that remembers what was installed.</summary>
    public required string Id { get; init; }

    public required string Name { get; init; }
    public required string Executable { get; init; }

    /// <summary>Where the Rockstar Games Launcher notes the folder.</summary>
    public required string RegistryKey { get; init; }

    /// <summary>The ASI loader in Script Hook V that works with this edition.</summary>
    public required string AsiLoader { get; init; }

    /// <summary>Any one of these will do. The first is the one to recommend.</summary>
    public required IReadOnlyList<ModsLoader> ModsLoaders { get; init; }

    /// <summary>Which versions of the recommended one will do, when not all of them.</summary>
    public string? ModsLoaderVersion { get; init; }

    public static GameEdition? Find(string id) => All.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}
