using Acrol.Core.Model;

namespace Acrol.Gta5.Cli;

/// <summary>Tells which stations are in the game, and what has to be done for everything to work. Changes nothing.</summary>
public sealed class StatusCommand(TextWriter output)
{
    internal const string Warning = "Story Mode only. Never start GTA Online with mods installed.";

    public string StationsFolder { get; init; } = SyncCommand.DefaultStationsFolder;
    public string? GameFolder { get; init; }

    /// <summary>Null to let the game folder decide, or what is installed.</summary>
    public GameEdition? Edition { get; init; }
    public string? OpenRageFile { get; init; }

    /// <summary>Prints the report for people, and returns whether nothing has to be done.</summary>
    public bool Run()
    {
        GameInstall game = GameInstall.Find(GameFolder, Edition);
        StatusReport report = Report(game);
        output.WriteLine($"Game:     {game.Edition.Name}, {game.Folder}");
        output.WriteLine($"Stations: {StationsFolder}");
        output.WriteLine();

        foreach (StationStatus s in report.Stations)
            output.WriteLine($"  {s.Place?.ToString() ?? "+",2}. {s.Name}: " + s.State switch
            {
                StationState.Removed => "in the game, but there is no usable pack for it in the stations folder",
                StationState.Unknown => "in the game; not known whether its pack changed since",
                StationState.Changed => "changed since the last sync",
                StationState.Current => "in the game, up to date",
                _ => "new, not in the game yet"
            });
        if (report.Stations.Count == 0) output.WriteLine("  No stations.");

        List<string> problems = [.. report.BrokenPacks.Select(p => p.Message), .. report.Installed ? game.Missing() : [], .. report.Problems.Select(p => p.Message)];
        if (problems.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Problems:");
            foreach (string p in problems) output.WriteLine("  - " + p);
        }
        output.WriteLine();
        string edition = game.Edition == GameEdition.Enhanced ? "" : " --edition " + game.Edition.Id;
        string option = edition + (report.Problems.Select(p => p.SyncOption).FirstOrDefault(o => o != null) is { } o ? " " + o : "");
        if (report.BrokenPacks.Count > 0) output.WriteLine("Fix or remove the packs named above, then run: acrol gta5 sync" + edition);
        else if (report.Installed && report.Stations.All(s => s.File == null)) output.WriteLine("To take ACROL out of the game, run: acrol gta5 uninstall" + edition);
        else if (report.NeedsSync) output.WriteLine("To bring the game up to date, close it and run: acrol gta5 sync" + option);
        else if (!report.Installed) output.WriteLine("ACROL is not installed in this game.");
        else if (problems.Count == 0) output.WriteLine("Everything is up to date.");
        return !report.NeedsSync && problems.Count == 0;
    }

    /// <summary>The same for programs. A game that cannot be found is one of the checks here, not an error.</summary>
    internal StatusReport Report()
    {
        try
        {
            return Report(GameInstall.Find(GameFolder, Edition));
        }
        catch (SyncException e) when (e.Code == "game-not-found")
        {
            return Report(null, e.Message);
        }
    }

    private StatusReport Report(GameInstall? game, string? notFound = null)
    {
        GameEdition edition = game?.Edition ?? Edition ?? GameEdition.Enhanced;
        SyncState state = SyncState.Load(StationsFolder, edition);
        PackFolder folder = PackFolder.Read(StationsFolder);
        bool installed = game != null && File.Exists(game.PackFile);

        var packs = folder.Packs.ToDictionary(p => p.Pack.Id);
        Dictionary<string, InstalledStation> inGame = installed ? state.Installed ?? FromPlaces(state) : [];
        var stations = new List<StationStatus>();
        foreach ((string id, InstalledStation station) in inGame.OrderBy(s => s.Value.Place))
        {
            bool found = packs.TryGetValue(id, out (string Path, StationPack Pack) pack);
            StationState now =
                !found ? StationState.Removed
                : station.ContentHash == null ? StationState.Unknown
                : station.ContentHash != pack.Pack.Build!.ContentHash ? StationState.Changed
                : StationState.Current;
            stations.Add(new StationStatus(id, (found ? pack.Pack.Name : station.Name) ?? id, now, station.Place, found ? pack.Path : null));
        }
        stations.AddRange(folder.Packs.Where(p => !inGame.ContainsKey(p.Pack.Id)).OrderBy(p => p.Pack.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new StationStatus(p.Pack.Id, p.Pack.Name, StationState.New, null, p.Path)));

        var problems = new List<SetupProblem>();
        if (installed && game!.CopyIsOutdated(state.GameUpdate))
            problems.Add(new("outdated-copy", $"The game was updated after \"{game.UpdateCopy}\" was made. That copy has to be replaced by a new one. Changes by other mods in it have to be installed again.", "--replace-copy"));
        else if (installed && GameSetup.Check(game!, inGame.Values.Select(s => s.Place)) is { } damage)
            problems.Add(new("damaged-setup", damage, null));

        return new StatusReport(edition.Name, Warning, game?.Folder, StationsFolder, installed,
            problems.Count > 0 || stations.Any(s => s.State != StationState.Current), stations, folder.Broken, Checks(game, edition, notFound, state, problems), problems);
    }

    private List<SetupCheck> Checks(GameInstall? game, GameEdition edition, string? notFound, SyncState state, List<SetupProblem> problems)
    {
        var checks = new List<SetupCheck>
        {
            new("game", "The game", game != null, true, game?.Folder ?? (GameFolder == null ? $"{edition.Name} was not found. Choose the folder that contains {edition.Executable}." : notFound!),
                new SetupOption("--game", "Choose folder", null), [])
        };
        if (game == null) return checks;

        string? openRage = null;
        try { openRage = OpenRage.Find(OpenRageFile ?? state.OpenRage, game.Folder).Program; }
        catch (SyncException) { }       // reported below

        checks.Add(new("openrage", "OpenRAGE", openRage != null, !File.Exists(game.UpdateCopy) || problems.Any(p => p.Code == "outdated-copy"),
            openRage ?? "OpenRAGE makes the copy of the game file that ACROL adds your stations to. Download it, start openrage-gui.exe once so that it finds your game, then choose openrage.exe here.",
            new SetupOption("--openrage", "Choose openrage.exe", "openrage.exe", Shared: true), [new("Download page", "https://github.com/Two-Play/openrage/releases/latest")]));
        checks.Add(new("asi-loader", "ASI loader", game.HasLoader, false,
            game.HasLoader ? "Found in the game folder." : $"Download Script Hook V and copy only {edition.AsiLoader} from it to the game folder.",
            null, [new("Download page", "http://www.dev-c.com/gtav/scripthookv/")]));
        ModsLoader advised = edition.ModsLoaders[0], mods = game.ModsLoader ?? advised;
        string? version = mods == advised ? edition.ModsLoaderVersion : null;
        checks.Add(new("openrpf", mods.Name, game.ModsLoader != null, false,
            game.ModsLoader != null ? "Found in the game folder." + (version == null ? "" : $" It has to be version {version}.")
                : $"Download {mods.Name}{(version == null ? "" : " " + version)} and copy {mods.File} to the game folder. It makes the game read the mods folder.",
            null, [new("Download page", mods.Page)]));
        checks.Add(new("battleye", "BattlEye is off for Story Mode", null, false,
            "BattlEye, the anti-cheat for GTA Online, may keep mods from loading. Turn it off for Story Mode, and on again before you play online. ACROL cannot check this.",
            null, [new("Rockstar's explanation", "https://support.rockstargames.com/articles/1nenwhZlVrJY6CTFeSS2Fx/grand-theft-auto-battl-eye-faq")]));
        return checks;
    }

    /// <summary>Earlier versions of sync remembered only the places.</summary>
    private static Dictionary<string, InstalledStation> FromPlaces(SyncState state) => state.Places.ToDictionary(p => p.Key, p => new InstalledStation(p.Value, null, null));
}
