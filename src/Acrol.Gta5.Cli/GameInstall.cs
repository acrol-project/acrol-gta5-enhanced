using System.Diagnostics;
using Microsoft.Win32;

namespace Acrol.Gta5.Cli;

/// <summary>The player's game folder. ACROL writes one file in it: <see cref="PackFile"/>, inside "mods".</summary>
public sealed class GameInstall
{
    private const string Executable = "GTA5_Enhanced.exe";

    /// <summary>File names under which an ASI loader is commonly installed.</summary>
    private static readonly string[] Loaders = ["xinput1_4.dll", "dinput8.dll", "version.dll", "dsound.dll", "winmm.dll", "winhttp.dll"];

    private GameInstall(string folder) => Folder = folder;

    public string Folder { get; }
    public string PackFile => Path.Combine(Folder, "mods", "update", "x64", "dlcpacks", "acrol", "dlc.rpf");

    /// <summary>The player's own copy of the game's update archive, with the HUD for extra stations. Only ever read.</summary>
    public string UpdateCopy => Path.Combine(Folder, "mods", "update", "update.rpf");

    public static GameInstall Find(string? folder)
    {
        folder ??= Registered() ?? throw new SyncException("GTA V Enhanced was not found. Pass its folder with --game.");
        folder = Path.GetFullPath(folder);
        if (!File.Exists(Path.Combine(folder, Executable))) throw new SyncException($"\"{folder}\" does not contain {Executable}.");
        return new GameInstall(folder);
    }

    private static string? Registered() =>
        OperatingSystem.IsWindows() ? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Rockstar Games\GTAV Enhanced", "InstallFolder", null) as string : null;

    /// <summary>What would keep the stations from showing up in the game. Looks only, changes nothing.</summary>
    public IEnumerable<string> Missing()
    {
        if (!Loaders.Any(f => File.Exists(Path.Combine(Folder, f)))) yield return "No ASI loader was found in the game folder. OpenRPF needs one.";
        if (!File.Exists(Path.Combine(Folder, "OpenRPF.asi"))) yield return "OpenRPF.asi is not in the game folder. Without it the game ignores the mods folder.";

        var original = new FileInfo(Path.Combine(Folder, "update", "update.rpf"));
        var copy = new FileInfo(UpdateCopy);
        if (!copy.Exists) yield return @"mods\update\update.rpf does not exist. The game needs a copy with the line dlcpacks:/acrol/ in its dlclist.xml.";
        else if (original.Exists && original.LastWriteTimeUtc > copy.LastWriteTimeUtc)
            yield return @"The game was updated after mods\update\update.rpf was made. Make a fresh copy and add dlcpacks:/acrol/ to its dlclist.xml again.";
        if (!File.Exists(PackFile)) yield return "First installation: dlclist.xml in the mods copy of update.rpf must contain the line dlcpacks:/acrol/.";
    }

    public void Install(string builtPack)
    {
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Executable)).Length > 0) throw new SyncException("The game is running. Close it and run sync again.");
        Directory.CreateDirectory(Path.GetDirectoryName(PackFile)!);
        string partial = PackFile + ".partial";
        try
        {
            File.Copy(builtPack, partial, overwrite: true);     // an interrupted copy must not leave half a pack behind
            File.Move(partial, PackFile, overwrite: true);
        }
        finally
        {
            if (File.Exists(partial)) File.Delete(partial);
        }
    }
}
