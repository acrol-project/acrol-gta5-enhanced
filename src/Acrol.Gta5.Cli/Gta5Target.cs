using Acrol.Backends;
using Acrol.Core.Model;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>One edition of GTA V during one command. All stations go into one add-on pack.</summary>
internal sealed class Gta5Target : GameTarget
{
    /// <summary>Beyond this the wheel gets crowded. Players report that it shows about 40 icons; the game has up to 27.</summary>
    private const int ComfortableStations = 12;

    private readonly GameEdition _edition;
    private readonly GameInstall? _game;
    private readonly string? _openRage;
    private readonly bool _replaceCopy;
    private readonly IArchiveTool? _tool;
    private readonly Gta5Record _record;
    private readonly RadioDlcPackWriter _writer = new("acrol");
    private readonly Dictionary<string, IReadOnlyList<LogoOutline.Point[]>> _icons = [];

    /// <param name="openRage">Location of OpenRAGE. Remembered after a successful run.</param>
    /// <param name="replaceCopy">If the copy of update.rpf is older than the game, delete it and make a new one.</param>
    public Gta5Target(GameEdition edition, string? folder, string stationsFolder, string? openRage, bool replaceCopy, IArchiveTool? tool)
    {
        (_edition, _openRage, _replaceCopy, _tool) = (edition, openRage, replaceCopy, tool);
        _game = folder == null ? null : new GameInstall(folder, edition);
        _record = Gta5Record.Load(stationsFolder, edition);
        RecordFile = Gta5Record.FileIn(stationsFolder, edition);
    }

    private GameInstall Installation => _game ?? throw new InvalidOperationException("This needs a game folder.");

    public override InstallRecord Record => _record;
    public override string RecordFile { get; }
    public override int HighestPlace => 900;

    public override void Add(string packFile, StationPack pack, int place, Action<string> note)
    {
        CompiledStation compiled = StationCompiler.Compile(pack, packFile, place);
        _writer.Stations.Add(compiled.Station);
        foreach (string n in compiled.Notes) note(n);
        _icons[compiled.Station.SlotName] = WheelIcons.Make(packFile, pack, note);
    }

    public override string? Crowded(int stations) =>
        stations > ComfortableStations ? $"{stations} stations: the wheel is said to show about 40 icons, the game's own included. Some may not be visible." : null;

    public override void Write(string file) => _writer.WriteToFile(file);

    public override string OutputNote => "The game folder was not touched, so the wheel has no icons for it.";

    public override IReadOnlyList<string> Files => [Installation.UpdateCopy, Installation.PackFile];
    public override bool IsInstalled => File.Exists(Installation.PackFile);
    public override IEnumerable<string> Missing() => Installation.Missing();

    public override int InstallSteps => 2;

    public override ChangePlan PlanInstall(string compiled)
    {
        GameInstall game = Installation;
        bool replace = OutdatedCopy(game);
        GameSetup setup = Setup(game);
        setup.ReplaceCopy = replace;
        bool setupChanges = setup.Prepare(_icons), firstCopy = setup.NeedsCopy;
        if (firstCopy) game.CheckSpaceForCopy();

        var changes = new List<PlannedChange> { new(game.PackFile, "your stations") };
        if (replace) changes.Add(new(game.UpdateCopy, "the outdated copy is deleted for good. Changes by other mods in it have to be installed again"));
        if (firstCopy) changes.Add(new(game.UpdateCopy, $"a copy of the game's own file ({game.CopySize}), with your stations added to the radio wheel"));
        else if (setupChanges) changes.Add(new(game.UpdateCopy, "icons and registration of your stations"));
        return new ChangePlan(changes,
        [
            // The pack goes first: the game must never find a registered pack that is not there.
            new("Copying the stations to the game", () => game.InstallPack(compiled)),
            new(firstCopy ? $"Copying {game.CopySize} and adding the stations to the radio wheel" : "Adding the stations to the radio wheel", () =>
            {
                if (setupChanges) setup.Apply();
                _record.GameUpdate = game.UpdateVersion();
            })
        ], ["Installed. Start the game in Story Mode to hear it."]);
    }

    public override ChangePlan PlanRemoval()
    {
        GameInstall game = Installation;
        bool outdated = game.CopyIsOutdated(_record.GameUpdate);
        GameSetup setup = Setup(game);
        bool setupChanges = !setup.NeedsCopy && setup.Prepare(null);

        var changes = new List<PlannedChange>();
        if (File.Exists(game.PackFile)) changes.Add(new(game.PackFile, "your stations"));
        if (setupChanges) changes.Add(new(game.UpdateCopy, "icons and registration of your stations"));
        var closing = new List<string> { "Removed. Your station files were not touched." };
        if (outdated) closing.Add(@"mods\update\update.rpf is older than the game. If you use no other mods, delete it.");
        else if (!setup.NeedsCopy) closing.Add(@"mods\update\update.rpf was kept, as other mods may use it. If you have none, you can delete it.");
        return new ChangePlan(changes,
        [
            new("Taking the stations off the radio wheel", () => { if (setupChanges) setup.Apply(); }),
            new("Removing the stations", game.RemovePack)
        ], closing);
    }

    /// <summary>Whether there is an outdated copy that may be replaced.</summary>
    private bool OutdatedCopy(GameInstall game)
    {
        if (!File.Exists(game.UpdateCopy)) _record.GameUpdate = null;
        else if (game.CopyIsOutdated(_record.GameUpdate))
            return _replaceCopy ? true : throw new BackendException($"The game was updated after \"{game.UpdateCopy}\" was made, so that copy is outdated. Run sync with {Gta5Backend.ReplaceCopyOption} to delete it and make a new one. Changes by other mods in it have to be installed again.", "outdated-copy");
        return false;
    }

    private GameSetup Setup(GameInstall game) => new(game, () =>
    {
        if (_tool != null) return _tool;
        OpenRage found = OpenRage.Find(_openRage ?? _record.OpenRage, game.Folder);
        _record.OpenRage = found.Program;
        return found;
    });

    public override IReadOnlyList<SetupProblem> Problems(IEnumerable<int> places)
    {
        GameInstall game = Installation;
        if (game.CopyIsOutdated(_record.GameUpdate))
            return [new("outdated-copy", $"The game was updated after \"{game.UpdateCopy}\" was made. That copy has to be replaced by a new one. Changes by other mods in it have to be installed again.", Gta5Backend.ReplaceCopyOption)];
        return GameSetup.Check(game, places) is { } damage ? [new("damaged-setup", damage, null)] : [];
    }

    public override IReadOnlyList<SetupCheck> Checks(IReadOnlyList<SetupProblem> problems)
    {
        GameInstall game = Installation;
        string? openRage = null;
        try { openRage = OpenRage.Find(_openRage ?? _record.OpenRage, game.Folder).Program; }
        catch (BackendException) { }       // reported below

        ModsLoader mods = game.ModsLoader ?? _edition.ModsLoaders[0];
        SetupLink openRageGuide = new("OpenRAGE's guide", "https://openrage.dev/modding/#a-loader-for-the-mods-folder");
        const string button = "open this game in OpenRAGE after your first Update game, and press \"Download and install\" above its file list. If OpenRAGE may not write to the game folder, start it as administrator.";
        string scriptHook = $"download Script Hook V and copy only {_edition.AsiLoader} from it to the game folder.";
        string loader = game.UnfitLoader is { } unfit
            ? $"{unfit} in the game folder is a loader for the other edition: {_edition.Name} crashes with it while loading. Take it out (Undo in OpenRAGE's History, if OpenRAGE put it there). Then {scriptHook}"
            : _edition.OpenRageHasLoader ? $"OpenRAGE can fetch one: {button} Or {scriptHook}"
            : $"D{scriptHook[1..]} Do this before OpenRAGE offers to download a loader: the one it installs, {_edition.UnfitLoaders[0]}, makes {_edition.Name} crash while loading.";
        return
        [
            new("openrage", "OpenRAGE", openRage != null, !File.Exists(game.UpdateCopy) || problems.Any(p => p.Code == "outdated-copy"),
                openRage ?? "OpenRAGE makes the copy of the game file that ACROL adds your stations to. Download it, start openrage-gui.exe once so that it finds your game, then choose openrage.exe here.",
                new SetupOption(Gta5Backend.OpenRageOption, "Choose openrage.exe", "openrage.exe", Shared: true), [new("Download page", "https://github.com/Two-Play/openrage/releases/latest")]),
            new("asi-loader", "ASI loader", game.HasLoader, false,
                game.HasLoader ? "Found in the game folder." : loader,
                null, _edition.OpenRageHasLoader ? [openRageGuide, new("Script Hook V", "http://www.dev-c.com/gtav/scripthookv/")] : [new("Download page", "http://www.dev-c.com/gtav/scripthookv/")]),
            new("openrpf", mods.Name, game.ModsLoader != null, false,
                game.ModsLoader != null ? "Found in the game folder." + (mods.Version == null ? "" : $" It has to be version {mods.Version}.")
                    : $"{mods.Name} makes the game read the mods folder. OpenRAGE can fetch it: {button} Or download it and copy {mods.File} to the game folder.",
                null, [openRageGuide, new("Download page", mods.Page)]),
            new("battleye", "BattlEye is off for Story Mode", null, false,
                "BattlEye, the anti-cheat for GTA Online, may keep mods from loading. Turn it off for Story Mode, and on again before you play online. ACROL cannot check this.",
                null, [new("Rockstar's explanation", "https://support.rockstargames.com/articles/1nenwhZlVrJY6CTFeSS2Fx/grand-theft-auto-battl-eye-faq")])
        ];
    }
}
