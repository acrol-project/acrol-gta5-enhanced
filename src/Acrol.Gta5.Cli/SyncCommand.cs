using Acrol.Core;
using Acrol.Core.Model;
using Acrol.Core.Packs;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>Compiles every built pack of the stations folder into one add-on pack, and installs it or takes it out again.</summary>
public sealed class SyncCommand(TextWriter output, Func<string, bool> confirm)
{
    public const string PackName = "acrol";

    public static string DefaultStationsFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ACROL", "stations");

    public string StationsFolder { get; init; } = DefaultStationsFolder;
    public string? GameFolder { get; init; }

    /// <summary>Location of OpenRAGE. Remembered after a successful run.</summary>
    public string? OpenRageFile { get; init; }

    /// <summary>Write the compiled pack here and leave the game alone.</summary>
    public string? OutputFile { get; init; }

    public bool DryRun { get; init; }

    /// <summary>For tests: what stands in for OpenRAGE.</summary>
    internal IArchiveTool? Tool { get; init; }

    /// <summary>Returns whether the stations were compiled and, unless told otherwise, installed.</summary>
    public bool Run()
    {
        GameInstall? game = OutputFile == null ? GameInstall.Find(GameFolder) : null;
        List<(string Path, StationPack Pack)> packs = LoadPacks();
        SyncState state = SyncState.Load(StationsFolder);

        state.Places = state.Assign(packs.Select(p => p.Pack.Id));
        var writer = new RadioDlcPackWriter(PackName);
        var icons = new Dictionary<string, IReadOnlyList<LogoOutline.Point[]>>();
        foreach ((string path, StationPack pack) in packs.OrderBy(p => state.Places[p.Pack.Id]))
        {
            int place = state.Places[pack.Id];
            CompiledStation compiled = StationCompiler.Compile(pack, path, place);
            writer.Stations.Add(compiled.Station);
            output.WriteLine($"{pack.Name}: place {place} on the wheel, {pack.Tracks.Count} song(s), {pack.Segments.Count} DJ clip(s), {pack.Idents.Count} ident(s), {pack.Ads.Count} advert(s)");
            foreach (string note in compiled.Notes) output.WriteLine("  - " + note);
            icons[compiled.Station.SlotName] = WheelIcons.Make(path, pack, note => output.WriteLine("  - " + note));
        }
        if (packs.Count > SyncState.ComfortableStations)
            output.WriteLine($"{packs.Count} stations: the wheel is said to show about 40 icons, the game's own included. Some may not be visible.");

        if (OutputFile != null)
        {
            if (!DryRun)
            {
                Build(writer, Path.GetFullPath(OutputFile));
                state.Save(StationsFolder);
            }
            output.WriteLine(DryRun ? "Dry run: nothing was written." : $"Wrote {Path.GetFullPath(OutputFile)}. The game folder was not touched, so the wheel has no icons for it.");
            return true;
        }

        CheckCopy(game!, state);
        GameSetup setup = Setup(game!, state);
        bool setupChanges = setup.Prepare(icons), firstCopy = setup.NeedsCopy;
        if (firstCopy) game!.CheckSpaceForCopy();

        List<string> missing = game!.Missing().ToList();
        if (missing.Count > 0) output.WriteLine("Check before playing:");
        foreach (string m in missing) output.WriteLine("  - " + m);
        output.WriteLine("In the game's mods folder, this " + (DryRun ? "would be" : "will be") + " written:");
        output.WriteLine($"  - {game.PackFile}: your stations");
        if (firstCopy) output.WriteLine($"  - {game.UpdateCopy}: a copy of the game's own file (3 GB), with your stations added to the radio wheel");
        else if (setupChanges) output.WriteLine($"  - {game.UpdateCopy}: icons and registration of your stations");
        if (DryRun)
        {
            output.WriteLine("Dry run: nothing was written.");
            return true;
        }

        string temporary = Path.Combine(Path.GetTempPath(), "acrol-sync-" + Guid.NewGuid().ToString("N"), "dlc.rpf");
        try
        {
            Build(writer, temporary);
            output.WriteLine("Story Mode only. Never start GTA Online with mods installed.");
            if (!confirm("Install?"))
            {
                output.WriteLine("Nothing was installed.");
                return false;
            }
            game.CheckNotRunning();
            // The pack goes first: the game must never find a registered pack that is not there.
            game.InstallPack(temporary);
            if (setupChanges) setup.Apply();
        }
        finally
        {
            if (Directory.Exists(Path.GetDirectoryName(temporary))) Directory.Delete(Path.GetDirectoryName(temporary)!, recursive: true);
        }
        state.GameUpdate = game.UpdateVersion();
        state.Save(StationsFolder);
        output.WriteLine("Installed. Start the game in Story Mode to hear it.");
        return true;
    }

    /// <summary>Takes out everything of ours. The player's station files stay.</summary>
    public bool Uninstall()
    {
        GameInstall game = GameInstall.Find(GameFolder);
        SyncState state = SyncState.Load(StationsFolder);
        bool outdated = game.CopyIsOutdated(state.GameUpdate);
        GameSetup setup = Setup(game, state);
        bool setupChanges = !setup.NeedsCopy && setup.Prepare(null);
        if (!setupChanges && !File.Exists(game.PackFile))
        {
            output.WriteLine("ACROL is not installed in this game.");
            return true;
        }
        output.WriteLine("This " + (DryRun ? "would be" : "will be") + " removed from the game's mods folder:");
        if (File.Exists(game.PackFile)) output.WriteLine($"  - {game.PackFile}");
        if (setupChanges) output.WriteLine($"  - icons and registration of your stations, from {game.UpdateCopy}");
        if (DryRun)
        {
            output.WriteLine("Dry run: nothing was removed.");
            return true;
        }
        if (!confirm("Remove?"))
        {
            output.WriteLine("Nothing was removed.");
            return false;
        }
        game.CheckNotRunning();
        if (setupChanges) setup.Apply();
        game.RemovePack();
        output.WriteLine("Removed. Your station files were not touched.");
        if (outdated) output.WriteLine(@"mods\update\update.rpf is older than the game. If you use no other mods, delete it.");
        else if (!setup.NeedsCopy) output.WriteLine(@"mods\update\update.rpf was kept, as other mods may use it. If you have none, you can delete it.");
        return true;
    }

    private static void CheckCopy(GameInstall game, SyncState state)
    {
        if (!File.Exists(game.UpdateCopy)) state.GameUpdate = null;
        else if (game.CopyIsOutdated(state.GameUpdate))
            throw new SyncException($"The game was updated after \"{game.UpdateCopy}\" was made, so that copy is outdated. Delete it and run sync again: a new one is made. Changes by other mods in it have to be installed again.");
    }

    private GameSetup Setup(GameInstall game, SyncState state) => new(game, () =>
    {
        if (Tool != null) return Tool;
        OpenRage found = OpenRage.Find(OpenRageFile ?? state.OpenRage, game.Folder);
        state.OpenRage = found.Program;
        return found;
    });

    private List<(string Path, StationPack Pack)> LoadPacks()
    {
        if (!Directory.Exists(StationsFolder)) throw new SyncException($"There is no stations folder at \"{StationsFolder}\". Create it and put your .radiopack files in it, or pass another with --stations.");
        string[] files = Directory.GetFiles(StationsFolder, "*" + AcrolInfo.PackExtension).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length == 0) throw new SyncException($"There is no {AcrolInfo.PackExtension} file in \"{StationsFolder}\". Make one with: acrol build <folder>. To take ACROL out of the game, run: acrol gta5 uninstall");

        // One bad pack stops everything: leaving it out would silently remove a station that is already in the game.
        bool failed = false;
        var packs = new List<(string Path, StationPack Pack)>();
        foreach (string file in files)
        {
            LoadResult result = PackLoader.Load(file);
            string name = Path.GetFileName(file);
            foreach (Diagnostic d in result.Diagnostics.Where(d => d.Severity == Severity.Error)) output.WriteLine($"{name}: {d}");
            if (result.Pack is not { } pack) failed = true;
            else if (!pack.IsBuilt) Fail($"{name} is not built. Run: acrol build <its folder>");
            else if (packs.FirstOrDefault(p => p.Pack.Id == pack.Id).Path is { } other) Fail($"{name} and {Path.GetFileName(other)} are both the station \"{pack.Id}\". Keep one.");
            else packs.Add((file, pack));
        }
        if (failed) throw new SyncException("Fix or remove these packs first. Nothing was installed.");
        return packs;

        void Fail(string message)
        {
            output.WriteLine(message);
            failed = true;
        }
    }

    private void Build(RadioDlcPackWriter writer, string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string partial = file + ".partial";
        try
        {
            writer.WriteToFile(partial);
            File.Move(partial, file, overwrite: true);
            output.WriteLine($"Compiled {writer.Stations.Count} station(s), {new FileInfo(file).Length / 1048576.0:0.0} MB");
        }
        finally
        {
            File.Delete(partial);
        }
    }
}
