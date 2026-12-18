using Acrol.Backends;
using Microsoft.Win32;

namespace Acrol.Gta5.Cli;

/// <summary>A program that makes the game read its "mods" folder.</summary>
/// <param name="Version">Which versions will do, when not all of them.</param>
public sealed record ModsLoader(string Name, string File, string Page, string? Version = null);

/// <summary>
/// What differs between the two editions of GTA V for us. The stations themselves do not: both editions read the same
/// radio data, sound format and HUD.
/// </summary>
public sealed class GameEdition : Game
{
    private static readonly ModsLoader RageOpenV = new("RageOpenV", "RageOpenV.asi", "https://github.com/Chiheb-Bacha/RageOpenV/releases/latest");

    public static readonly GameEdition Enhanced = new()
    {
        Id = "enhanced", Name = "GTA V Enhanced", Executable = "GTA5_Enhanced.exe", RegistryKey = "GTAV Enhanced", AsiLoader = "xinput1_4.dll",
        ModsLoaders = [RageOpenV, new("OpenRPF", "OpenRPF.asi", "https://www.gta5-mods.com/tools/openrpf-openiv-asi-for-gta-v-enhanced", "0.2 or newer")],
        // Tested on 1.0.1158.16 with Ultimate ASI Loader 10.1.2 under this name, as OpenRAGE 0.9.0 installs it: the game
        // loads it late, through another library, and crashes while loading.
        UnfitLoaders = ["dinput8.dll"]
    };

    public static readonly GameEdition Legacy = new()
    {
        Id = "legacy", Name = "GTA V Legacy", Executable = "GTA5.exe", RegistryKey = "Grand Theft Auto V", AsiLoader = "dinput8.dll",
        ModsLoaders = [RageOpenV, new("OpenIV.asi", "OpenIV.asi", "https://openiv.com")],
        OpenRageHasLoader = true
    };

    public static IReadOnlyList<GameEdition> All { get; } = [Enhanced, Legacy];

    private GameEdition() { }

    /// <summary>Where the Rockstar Games Launcher notes the folder.</summary>
    public required string RegistryKey { get; init; }

    /// <summary>The ASI loader in Script Hook V that works with this edition.</summary>
    public required string AsiLoader { get; init; }

    /// <summary>Any one of these will do. The first is the one to recommend.</summary>
    public required IReadOnlyList<ModsLoader> ModsLoaders { get; init; }

    /// <summary>ASI loaders under these file names do not work with this edition.</summary>
    public IReadOnlyList<string> UnfitLoaders { get; init; } = [];

    /// <summary>Whether the ASI loader that OpenRAGE offers to download works with this edition.</summary>
    public bool OpenRageHasLoader { get; init; }

    public override string? RegisteredFolder() =>
        OperatingSystem.IsWindows() ? Registry.GetValue($@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Rockstar Games\{RegistryKey}", "InstallFolder", null) as string : null;
}
