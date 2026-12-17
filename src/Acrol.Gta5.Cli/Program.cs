using System.Reflection;
using Acrol.Gta5.Cli;

return args switch
{
    ["sync", .. var options] when ReadOptions(options) is { } o => Execute(o, c => c.Run()),
    ["uninstall", .. var options] when ReadOptions(options) is { } o && !o.ContainsKey("--output") && !o.ContainsKey("--replace-copy") => Execute(o, c => c.Uninstall()),
    ["status", .. var options] when ReadOptions(options) is { } o && o.Keys.All(k => k is "--stations" or "--game" or "--edition" or "--openrage" or "--json") => Status(o),
    ["games"] or ["games", "--json"] => Games(args.Length > 1),
    [ModsPermission.Command, "--game", var game, "--edition", var edition, "--user", var user] when GameEdition.Find(edition) is { } e => Permit(game, e, user),
    [] or ["--help"] or ["-h"] => Help(Console.Out, 0),
    _ => Help(Console.Error, 2)
};

static int Help(TextWriter output, int exitCode)
{
    string version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
    output.WriteLine($"acrol-gta5 {version} (GTA V Enhanced and Legacy, Story Mode only)");
    output.WriteLine();
    output.WriteLine("  acrol gta5 sync            Compile your stations and install them in the game, after asking.");
    output.WriteLine("  acrol gta5 status          Show which stations are in the game and what needs doing. Changes nothing.");
    output.WriteLine("  acrol gta5 uninstall       Take ACROL out of the game, after asking. Your station files stay.");
    output.WriteLine("  acrol gta5 games           Show which editions of the game are on this computer.");
    output.WriteLine();
    output.WriteLine("      --stations <folder>    Where your .radiopack files are. Default: Documents\\ACROL\\stations.");
    output.WriteLine("      --game <folder>        The game folder. Default: found through the Rockstar Games Launcher.");
    output.WriteLine("      --edition <name>       enhanced or legacy. Default: what is in the game folder; if both are installed, enhanced.");
    output.WriteLine("      --openrage <file>      Where OpenRAGE is. Needed once; remembered. Default: found on the PATH.");
    output.WriteLine("      --dry-run              Show what would happen and write nothing.");
    output.WriteLine("      --output <file>        Only for sync: write the compiled pack to a file and leave the game alone.");
    output.WriteLine("      --replace-copy         Only for sync: after a game update, delete the outdated copy of update.rpf and make a new one.");
    output.WriteLine("      --yes                  Do not ask.");
    output.WriteLine("      --json                 For programs: print JSON instead of text.");
    output.WriteLine();
    output.WriteLine("status takes only --stations, --game, --edition, --openrage and --json.");
    output.WriteLine("Exit code: 0 done (status: nothing to do), 1 not done, 2 wrong usage.");
    return exitCode;
}

static Dictionary<string, string>? ReadOptions(string[] options)
{
    var result = new Dictionary<string, string>();
    for (int i = 0; i < options.Length; i++)
    {
        string name = options[i], value = "";
        if (name is "--stations" or "--game" or "--edition" or "--output" or "--openrage")
        {
            if (++i == options.Length) return null;
            value = options[i];
            if (name == "--edition" && GameEdition.Find(value) == null) return null;
        }
        else if (name is not ("--dry-run" or "--yes" or "--json" or "--replace-copy")) return null;
        if (!result.TryAdd(name, value)) return null;
    }
    return result;
}

static GameEdition? Edition(Dictionary<string, string> options) => options.TryGetValue("--edition", out string? id) ? GameEdition.Find(id) : null;

// Started as administrator by sync and uninstall, or by the program that runs them. See ModsPermission.
static int Permit(string folder, GameEdition edition, string user) => Guard(() =>
{
    if (!OperatingSystem.IsWindows()) return false;
    ModsPermission.Give(GameInstall.Find(folder, edition), user);
    return true;
});

static int Games(bool json)
{
    if (json) new JsonOutput(Console.Out).Write(new GamesReport());
    else foreach (GameInfo g in new GamesReport().Games) Console.WriteLine($"{g.Id,-10}{g.Name,-16}{g.Folder ?? "not found"}");
    return 0;
}

static int Status(Dictionary<string, string> options)
{
    var command = new StatusCommand(Console.Out)
    {
        StationsFolder = options.GetValueOrDefault("--stations") ?? SyncCommand.DefaultStationsFolder,
        GameFolder = options.GetValueOrDefault("--game"),
        Edition = Edition(options),
        OpenRageFile = options.GetValueOrDefault("--openrage")
    };
    if (!options.ContainsKey("--json")) return Guard(command.Run);
    var json = new JsonOutput(Console.Out);
    return Guard(() =>
    {
        json.Write(command.Report());
        return true;
    }, json);
}

static int Execute(Dictionary<string, string> options, Func<SyncCommand, bool> run)
{
    bool Confirm(string question)
    {
        if (options.ContainsKey("--yes")) return true;
        Console.Write(question + " [y/N] ");
        return Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes";
    }

    JsonOutput? json = options.ContainsKey("--json") ? new JsonOutput(Console.Out) : null;
    bool Ask(Question question)
    {
        json!.Write(question);
        return options.ContainsKey("--yes") || Console.ReadLine()?.Trim() == "yes";
    }

    var command = new SyncCommand(json?.Log() ?? Console.Out, Confirm)
    {
        StationsFolder = options.GetValueOrDefault("--stations") ?? SyncCommand.DefaultStationsFolder,
        GameFolder = options.GetValueOrDefault("--game"),
        Edition = Edition(options),
        OpenRageFile = options.GetValueOrDefault("--openrage"),
        OutputFile = options.GetValueOrDefault("--output"),
        DryRun = options.ContainsKey("--dry-run"),
        ReplaceCopy = options.ContainsKey("--replace-copy"),
        Ask = json == null ? null : Ask,
        Progress = json == null ? null : (done, total, text) => json.Write(new { type = "progress", done, total, text })
    };
    return Guard(() =>
    {
        bool done = run(command);
        json?.Write(new { type = "result", done });
        return done;
    }, json);
}

static int Guard(Func<bool> run, JsonOutput? json = null)
{
    try
    {
        return run() ? 0 : 1;
    }
    catch (Exception e) when (e is SyncException or IOException or UnauthorizedAccessException)
    {
        if (json != null) json.Error(e);
        else Console.Error.WriteLine(e.Message);
        return 1;
    }
}
