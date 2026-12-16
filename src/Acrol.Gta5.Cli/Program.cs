using System.Reflection;
using Acrol.Gta5.Cli;

return args switch
{
    ["sync", .. var options] when ReadOptions(options) is { } o => Execute(o, c => c.Run()),
    ["uninstall", .. var options] when ReadOptions(options) is { } o && !o.ContainsKey("--output") => Execute(o, c => c.Uninstall()),
    ["status", .. var options] when ReadOptions(options) is { } o && o.Keys.All(k => k is "--stations" or "--game") => Guard(() => new StatusCommand(Console.Out)
    {
        StationsFolder = o.GetValueOrDefault("--stations") ?? SyncCommand.DefaultStationsFolder,
        GameFolder = o.GetValueOrDefault("--game")
    }.Run()),
    [] or ["--help"] or ["-h"] => Help(Console.Out, 0),
    _ => Help(Console.Error, 2)
};

static int Help(TextWriter output, int exitCode)
{
    string version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
    output.WriteLine($"acrol-gta5 {version} (GTA V Enhanced, Story Mode only)");
    output.WriteLine();
    output.WriteLine("  acrol gta5 sync            Compile your stations and install them in the game, after asking.");
    output.WriteLine("  acrol gta5 status          Show which stations are in the game and what needs doing. Changes nothing.");
    output.WriteLine("  acrol gta5 uninstall       Take ACROL out of the game, after asking. Your station files stay.");
    output.WriteLine();
    output.WriteLine("      --stations <folder>    Where your .radiopack files are. Default: Documents\\ACROL\\stations.");
    output.WriteLine("      --game <folder>        The game folder. Default: found through the Rockstar Games Launcher.");
    output.WriteLine("      --openrage <file>      Where OpenRAGE is. Needed once; remembered. Default: found on the PATH.");
    output.WriteLine("      --dry-run              Show what would happen and write nothing.");
    output.WriteLine("      --output <file>        Only for sync: write the compiled pack to a file and leave the game alone.");
    output.WriteLine("      --yes                  Do not ask.");
    output.WriteLine();
    output.WriteLine("status takes only --stations and --game.");
    output.WriteLine("Exit code: 0 done (status: nothing to do), 1 not done, 2 wrong usage.");
    return exitCode;
}

static Dictionary<string, string>? ReadOptions(string[] options)
{
    var result = new Dictionary<string, string>();
    for (int i = 0; i < options.Length; i++)
    {
        string name = options[i], value = "";
        if (name is "--stations" or "--game" or "--output" or "--openrage")
        {
            if (++i == options.Length) return null;
            value = options[i];
        }
        else if (name is not ("--dry-run" or "--yes")) return null;
        if (!result.TryAdd(name, value)) return null;
    }
    return result;
}

static int Execute(Dictionary<string, string> options, Func<SyncCommand, bool> run)
{
    bool Confirm(string question)
    {
        if (options.ContainsKey("--yes")) return true;
        Console.Write(question + " [y/N] ");
        return Console.ReadLine()?.Trim().ToLowerInvariant() is "y" or "yes";
    }

    var command = new SyncCommand(Console.Out, Confirm)
    {
        StationsFolder = options.GetValueOrDefault("--stations") ?? SyncCommand.DefaultStationsFolder,
        GameFolder = options.GetValueOrDefault("--game"),
        OpenRageFile = options.GetValueOrDefault("--openrage"),
        OutputFile = options.GetValueOrDefault("--output"),
        DryRun = options.ContainsKey("--dry-run")
    };
    return Guard(() => run(command));
}

static int Guard(Func<bool> run)
{
    try
    {
        return run() ? 0 : 1;
    }
    catch (Exception e) when (e is SyncException or IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}
