using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;

namespace Acrol.Gta5.Cli;

/// <summary>The player's game folder. ACROL writes only inside "mods": its own pack, and the copy of update.rpf.</summary>
public sealed class GameInstall
{
    private const string Executable = "GTA5_Enhanced.exe";

    /// <summary>File names under which an ASI loader is commonly installed.</summary>
    private static readonly string[] Loaders = ["xinput1_4.dll", "dinput8.dll", "version.dll", "dsound.dll", "winmm.dll", "winhttp.dll"];

    private GameInstall(string folder) => Folder = folder;

    public string Folder { get; }
    public string PackFile => Path.Combine(Folder, "mods", "update", "x64", "dlcpacks", "acrol", "dlc.rpf");
    public string UpdateCopy => Path.Combine(Folder, "mods", "update", "update.rpf");
    private FileInfo UpdateOriginal => new(Path.Combine(Folder, "update", "update.rpf"));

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
    }

    /// <summary>What may matter, but is not known to.</summary>
    public IEnumerable<string> Notes()
    {
        if (!File.Exists(Path.Combine(Folder, "rpf.cache.disable")))
            yield return "There is no file named rpf.cache.disable in the game folder. ACROL was only tested with it: if the stations do not show up, create it, empty.";
    }

    /// <summary>Tells one version of the game's original update.rpf from another.</summary>
    public string UpdateVersion()
    {
        FileInfo original = UpdateOriginal;
        if (!original.Exists) throw new SyncException($"The game has no update.rpf in \"{original.DirectoryName}\".");
        return string.Create(CultureInfo.InvariantCulture, $"{original.Length} bytes, {original.LastWriteTimeUtc:yyyy-MM-dd'T'HH:mm:ss'Z'}");
    }

    /// <summary>An old copy hides the files of a newer game, which can keep it from starting.</summary>
    /// <param name="madeFrom">The version the copy was made from, when known.</param>
    public bool CopyIsOutdated(string? madeFrom) =>
        File.Exists(UpdateCopy) && (madeFrom != null ? madeFrom != UpdateVersion() : UpdateOriginal.LastWriteTimeUtc > File.GetLastWriteTimeUtc(UpdateCopy));

    public void CheckSpaceForCopy()
    {
        long needed = UpdateOriginal.Length + 500_000_000;
        if (new DriveInfo(Path.GetPathRoot(Folder)!).AvailableFreeSpace < needed)
            throw new SyncException($"The game's drive needs {needed / 1e9:0.0} GB of free space for the copy of update.rpf.");
    }

    public void CheckNotRunning()
    {
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Executable)).Length > 0) throw new SyncException("The game is running. Close it and try again.");
    }

    public void InstallPack(string builtPack)
    {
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

    public void RemovePack()
    {
        string folder = Path.GetDirectoryName(PackFile)!;
        if (File.Exists(PackFile)) File.Delete(PackFile);
        if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }
}
