using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;

namespace Acrol.Gta5.Cli;

/// <summary>The player's game folder. ACROL writes only inside "mods": its own pack, and the copy of update.rpf.</summary>
public sealed class GameInstall
{
    /// <summary>File names under which an ASI loader is commonly installed.</summary>
    private static readonly string[] Loaders = ["xinput1_4.dll", "dinput8.dll", "version.dll", "dsound.dll", "winmm.dll", "winhttp.dll"];

    private GameInstall(string folder, GameEdition edition) => (Folder, Edition) = (folder, edition);

    public string Folder { get; }
    public GameEdition Edition { get; }
    public string ModsFolder => Path.Combine(Folder, "mods");
    public string PackFile => Path.Combine(ModsFolder, "update", "x64", "dlcpacks", "acrol", "dlc.rpf");
    public string UpdateCopy => Path.Combine(ModsFolder, "update", "update.rpf");
    private FileInfo UpdateOriginal => new(Path.Combine(Folder, "update", "update.rpf"));

    /// <param name="folder">The game folder, or null to look for the game.</param>
    /// <param name="edition">The wanted edition. When null, the folder decides, or else the first edition that is installed.</param>
    public static GameInstall Find(string? folder, GameEdition? edition) => Find(folder, edition, Registered);

    internal static GameInstall Find(string? folder, GameEdition? edition, Func<GameEdition, string?> registered)
    {
        IReadOnlyList<GameEdition> wanted = edition != null ? [edition] : GameEdition.All;
        foreach (GameEdition e in wanted)
            if ((folder ?? registered(e)) is { Length: > 0 } f && File.Exists(Path.Combine(f, e.Executable)))
                return new GameInstall(Path.TrimEndingDirectorySeparator(Path.GetFullPath(f)), e);
        throw new SyncException(folder != null
            ? $"\"{Path.GetFullPath(folder)}\" does not contain {string.Join(" or ", wanted.Select(e => e.Executable))}."
            : $"{edition?.Name ?? "GTA V"} was not found. Pass its folder with --game.", "game-not-found");
    }

    /// <summary>The game as the Rockstar Games Launcher installed it, or null.</summary>
    public static GameInstall? FindInstalled(GameEdition edition)
    {
        try { return Find(null, edition); }
        catch (SyncException) { return null; }
    }

    private static string? Registered(GameEdition edition) =>
        OperatingSystem.IsWindows() ? Registry.GetValue($@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Rockstar Games\{edition.RegistryKey}", "InstallFolder", null) as string : null;

    public bool HasLoader => Loaders.Any(f => File.Exists(Path.Combine(Folder, f)));

    /// <summary>What makes the game read the "mods" folder, or null when there is nothing of the kind.</summary>
    internal ModsLoader? ModsLoader => Edition.ModsLoaders.FirstOrDefault(l => File.Exists(Path.Combine(Folder, l.File)));

    /// <summary>What would keep the stations from showing up in the game. Looks only, changes nothing.</summary>
    public IEnumerable<string> Missing()
    {
        if (!HasLoader) yield return $"No ASI loader was found in the game folder. {Edition.ModsLoaders[0].Name} needs one.";
        if (ModsLoader == null) yield return $"{Edition.ModsLoaders[0].File} is not in the game folder. Without it the game ignores the mods folder.";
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

    /// <summary>Size of the copy of update.rpf, to show: it differs between the editions.</summary>
    public string CopySize => $"{Math.Max(1, Math.Round(UpdateOriginal.Length / 1e9))} GB";

    public void CheckSpaceForCopy()
    {
        long needed = UpdateOriginal.Length + 500_000_000, replaced = File.Exists(UpdateCopy) ? new FileInfo(UpdateCopy).Length : 0;
        if (new DriveInfo(Path.GetPathRoot(Folder)!).AvailableFreeSpace + replaced < needed)
            throw new SyncException($"The game's drive needs {needed / 1e9:0.0} GB of free space for the copy of update.rpf.", "disk-full");
    }

    public void CheckNotRunning()
    {
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Edition.Executable)).Length > 0) throw new SyncException("The game is running. Close it and try again.", "game-running");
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
