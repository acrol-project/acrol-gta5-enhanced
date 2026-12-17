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

    /// <summary>Null to let the game folder decide, or what is installed.</summary>
    public GameEdition? Edition { get; init; }

    /// <summary>Location of OpenRAGE. Remembered after a successful run.</summary>
    public string? OpenRageFile { get; init; }

    /// <summary>Write the compiled pack here and leave the game alone.</summary>
    public string? OutputFile { get; init; }

    public bool DryRun { get; init; }

    /// <summary>If the copy of update.rpf is older than the game, delete it and make a new one.</summary>
    public bool ReplaceCopy { get; init; }

    /// <summary>For programs: asks instead of confirm. Whoever answers yes has seen to the permission, if the question names one.</summary>
    internal Func<Question, bool>? Ask { get; init; }

    /// <summary>Runs this program with these arguments as administrator. For tests it can be something else.</summary>
    internal Action<IReadOnlyList<string>> AskWindows { get; init; } = ModsPermission.AskWindows;

    /// <summary>For programs: steps done, steps in all, and what comes next.</summary>
    internal Action<int, int, string>? Progress { get; init; }

    /// <summary>For tests: what stands in for OpenRAGE.</summary>
    internal IArchiveTool? Tool { get; init; }

    /// <summary>Returns whether the stations were compiled and, unless told otherwise, installed.</summary>
    public bool Run()
    {
        GameInstall? game = OutputFile == null ? GameInstall.Find(GameFolder, Edition) : null;
        GameEdition edition = game?.Edition ?? Edition ?? GameEdition.Enhanced;
        if (game != null) output.WriteLine($"Game: {edition.Name}, {game.Folder}");
        List<(string Path, StationPack Pack)> packs = LoadPacks();
        SyncState state = SyncState.Load(StationsFolder, edition);

        state.Places = state.Assign(packs.Select(p => p.Pack.Id));
        var writer = new RadioDlcPackWriter(PackName);
        var icons = new Dictionary<string, IReadOnlyList<LogoOutline.Point[]>>();
        int done = 0, steps = packs.Count + 3;
        var warnings = new List<string>();
        foreach ((string path, StationPack pack) in packs.OrderBy(p => state.Places[p.Pack.Id]))
        {
            Progress?.Invoke(done++, steps, $"Preparing {pack.Name}");
            int place = state.Places[pack.Id];
            CompiledStation compiled = StationCompiler.Compile(pack, path, place);
            writer.Stations.Add(compiled.Station);
            output.WriteLine($"{pack.Name}: place {place} on the wheel, {pack.Tracks.Count} song(s), {pack.Segments.Count} DJ clip(s), {pack.Idents.Count} ident(s), {pack.Ads.Count} advert(s)");
            foreach (string note in compiled.Notes) output.WriteLine("  - " + note);
            icons[compiled.Station.SlotName] = WheelIcons.Make(path, pack, note => output.WriteLine("  - " + note));
        }
        if (packs.Count > SyncState.ComfortableStations)
        {
            warnings.Add($"{packs.Count} stations: the wheel is said to show about 40 icons, the game's own included. Some may not be visible.");
            output.WriteLine(warnings[0]);
        }

        if (OutputFile != null)
        {
            if (!DryRun)
            {
                Build(writer, Path.GetFullPath(OutputFile));
                state.Save(StationsFolder, edition);
            }
            output.WriteLine(DryRun ? "Dry run: nothing was written." : $"Wrote {Path.GetFullPath(OutputFile)}. The game folder was not touched, so the wheel has no icons for it.");
            return true;
        }

        bool replace = OutdatedCopy(game!, state);
        GameSetup setup = Setup(game!, state);
        setup.ReplaceCopy = replace;
        bool setupChanges = setup.Prepare(icons), firstCopy = setup.NeedsCopy;
        if (firstCopy) game!.CheckSpaceForCopy();

        List<string> missing = game!.Missing().ToList();
        if (missing.Count > 0) output.WriteLine("Check before playing:");
        foreach (string m in missing) output.WriteLine("  - " + m);
        output.WriteLine("In the game's mods folder, this " + (DryRun ? "would be" : "will be") + " written:");
        var changes = new List<PlannedChange> { new(game.PackFile, "your stations") };
        if (replace) changes.Add(new(game.UpdateCopy, "the outdated copy is deleted for good. Changes by other mods in it have to be installed again"));
        if (firstCopy) changes.Add(new(game.UpdateCopy, $"a copy of the game's own file ({game.CopySize}), with your stations added to the radio wheel"));
        else if (setupChanges) changes.Add(new(game.UpdateCopy, "icons and registration of your stations"));
        foreach (PlannedChange c in changes) output.WriteLine($"  - {c.Path}: {c.Text}");
        if (DryRun)
        {
            output.WriteLine("Dry run: nothing was written.");
            return true;
        }

        string temporary = Path.Combine(Path.GetTempPath(), "acrol-sync-" + Guid.NewGuid().ToString("N"), "dlc.rpf");
        try
        {
            Progress?.Invoke(done++, steps, "Putting the stations together");
            Build(writer, temporary);
            output.WriteLine(StatusCommand.Warning);
            if (!MayChange(game, "install", "Install?", changes, [.. missing, .. warnings]))
            {
                output.WriteLine("Nothing was installed.");
                return false;
            }
            game.CheckNotRunning();
            // The pack goes first: the game must never find a registered pack that is not there.
            Progress?.Invoke(done++, steps, "Copying the stations to the game");
            game.InstallPack(temporary);
            Progress?.Invoke(done++, steps, firstCopy ? $"Copying {game.CopySize} and adding the stations to the radio wheel" : "Adding the stations to the radio wheel");
            if (setupChanges) setup.Apply();
            Progress?.Invoke(steps, steps, "Done");
        }
        finally
        {
            if (Directory.Exists(Path.GetDirectoryName(temporary))) Directory.Delete(Path.GetDirectoryName(temporary)!, recursive: true);
        }
        state.GameUpdate = game.UpdateVersion();
        state.Installed = packs.ToDictionary(p => p.Pack.Id, p => new InstalledStation(state.Places[p.Pack.Id], p.Pack.Name, p.Pack.Build!.ContentHash));
        state.Save(StationsFolder, edition);
        output.WriteLine("Installed. Start the game in Story Mode to hear it.");
        return true;
    }

    /// <summary>Takes out everything of ours. The player's station files stay.</summary>
    public bool Uninstall()
    {
        GameInstall game = GameInstall.Find(GameFolder, Edition);
        output.WriteLine($"Game: {game.Edition.Name}, {game.Folder}");
        SyncState state = SyncState.Load(StationsFolder, game.Edition);
        bool outdated = game.CopyIsOutdated(state.GameUpdate);
        GameSetup setup = Setup(game, state);
        bool setupChanges = !setup.NeedsCopy && setup.Prepare(null);
        if (!setupChanges && !File.Exists(game.PackFile))
        {
            output.WriteLine("ACROL is not installed in this game.");
            return true;
        }
        output.WriteLine("This " + (DryRun ? "would be" : "will be") + " removed from the game's mods folder:");
        var changes = new List<PlannedChange>();
        if (File.Exists(game.PackFile)) changes.Add(new(game.PackFile, "your stations"));
        if (setupChanges) changes.Add(new(game.UpdateCopy, "icons and registration of your stations"));
        foreach (PlannedChange c in changes) output.WriteLine($"  - {c.Path}: {c.Text}");
        if (DryRun)
        {
            output.WriteLine("Dry run: nothing was removed.");
            return true;
        }
        if (!MayChange(game, "remove", "Remove?", changes, []))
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

    /// <summary>Asks the player, and then Windows if the game's folder is protected.</summary>
    private bool MayChange(GameInstall game, string question, string text, IReadOnlyList<PlannedChange> changes, IReadOnlyList<string> warnings)
    {
        IReadOnlyList<string>? permission = ModsPermission.IsMissing(game) ? ModsPermission.Request(game) : null;
        if (permission != null) output.WriteLine("The game's folder is protected, so Windows will ask for your permission. This happens once for each game, and only lets your account write in the mods folder.");
        if (!(Ask?.Invoke(new Question(question, changes, warnings, permission)) ?? confirm(text))) return false;
        if (permission == null) return true;
        if (Ask == null) AskWindows(permission);
        if (ModsPermission.IsMissing(game)) throw new SyncException($"Windows does not let your account write in \"{game.ModsFolder}\". Nothing was changed.", "access-denied");
        return true;
    }

    /// <summary>Whether there is an outdated copy that may be replaced.</summary>
    private bool OutdatedCopy(GameInstall game, SyncState state)
    {
        if (!File.Exists(game.UpdateCopy)) state.GameUpdate = null;
        else if (game.CopyIsOutdated(state.GameUpdate))
            return ReplaceCopy ? true : throw new SyncException($"The game was updated after \"{game.UpdateCopy}\" was made, so that copy is outdated. Run sync with --replace-copy to delete it and make a new one. Changes by other mods in it have to be installed again.", "outdated-copy");
        return false;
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
        if (!Directory.Exists(StationsFolder)) throw new SyncException($"There is no stations folder at \"{StationsFolder}\". Create it and put your .radiopack files in it, or pass another with --stations.", "no-stations");
        PackFolder folder = PackFolder.Read(StationsFolder);
        if (folder.IsEmpty) throw new SyncException($"There is no {AcrolInfo.PackExtension} file in \"{StationsFolder}\". Make one with: acrol build <folder>. To take ACROL out of the game, run: acrol gta5 uninstall", "no-stations");
        // One bad pack stops everything: leaving it out would silently remove a station that is already in the game.
        foreach (BrokenPack broken in folder.Broken) output.WriteLine(broken.Message);
        if (folder.Broken.Count > 0) throw new SyncException("Fix or remove these packs first. Nothing was installed.", "broken-packs");
        return folder.Packs;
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
