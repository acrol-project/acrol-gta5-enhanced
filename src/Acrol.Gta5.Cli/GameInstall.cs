using System.Globalization;
using Acrol.Backends;

namespace Acrol.Gta5.Cli;

/// <summary>The player's game folder. ACROL writes only inside "mods": its own pack, and the copy of update.rpf.</summary>
public sealed class GameInstall(string folder, GameEdition edition)
{
    /// <summary>File names under which an ASI loader is commonly installed.</summary>
    private static readonly string[] Loaders = ["xinput1_4.dll", "dinput8.dll", "version.dll", "dsound.dll", "winmm.dll", "winhttp.dll"];

    public string Folder => folder;
    public GameEdition Edition => edition;
    public string ModsFolder => Path.Combine(Folder, Edition.ModsFolderName);
    public string PackFile => Path.Combine(ModsFolder, "update", "x64", "dlcpacks", "acrol", "dlc.rpf");
    public string UpdateCopy => Path.Combine(ModsFolder, "update", "update.rpf");
    private FileInfo UpdateOriginal => new(Path.Combine(Folder, "update", "update.rpf"));

    public bool HasLoader => Loaders.Except(Edition.UnfitLoaders).Any(InFolder);

    /// <summary>An ASI loader for the other edition, when it is the only one there.</summary>
    public string? UnfitLoader => HasLoader ? null : Edition.UnfitLoaders.FirstOrDefault(InFolder);

    private bool InFolder(string file) => File.Exists(Path.Combine(Folder, file));

    /// <summary>What makes the game read the "mods" folder, or null when there is nothing of the kind.</summary>
    internal ModsLoader? ModsLoader => Edition.ModsLoaders.FirstOrDefault(l => InFolder(l.File));

    /// <summary>What would keep the stations from showing up in the game. Looks only, changes nothing.</summary>
    public IEnumerable<string> Missing()
    {
        if (UnfitLoader is { } unfit) yield return $"{unfit} in the game folder is an ASI loader for the other edition. {Edition.Name} crashes with it while loading, and needs {Edition.AsiLoader}.";
        else if (!HasLoader) yield return $"No ASI loader was found in the game folder. {Edition.ModsLoaders[0].Name} needs one.";
        if (ModsLoader == null) yield return $"{Edition.ModsLoaders[0].File} is not in the game folder. Without it the game ignores the mods folder.";
    }

    /// <summary>Tells one version of the game's original update.rpf from another.</summary>
    public string UpdateVersion()
    {
        FileInfo original = UpdateOriginal;
        if (!original.Exists) throw new BackendException($"The game has no update.rpf in \"{original.DirectoryName}\".");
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
            throw new BackendException($"The game's drive needs {needed / 1e9:0.0} GB of free space for the copy of update.rpf.", "disk-full");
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
