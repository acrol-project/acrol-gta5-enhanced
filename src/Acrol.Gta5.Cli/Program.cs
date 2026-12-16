using System.Reflection;
using Acrol.Gta5.Cli;

return args switch
{
    ["sync", .. var options] when ReadOptions(options) is { } o => Sync(o),
    [] or ["--help"] or ["-h"] => Help(Console.Out, 0),
    _ => Help(Console.Error, 2)
};

static int Help(TextWriter output, int exitCode)
{
    string version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
    output.WriteLine($"acrol-gta5 {version} (GTA V Enhanced, Story Mode only)");
    output.WriteLine();
    output.WriteLine("  acrol gta5 sync            Compile your stations and install them in the game, after asking.");
    output.WriteLine("      --stations <folder>    Where your .radiopack files are. Default: Documents\\ACROL\\stations.");
    output.WriteLine("      --game <folder>        The game folder. Default: found through the Rockstar Games Launcher.");
    output.WriteLine("      --dry-run              Show what would happen and write nothing.");
    output.WriteLine("      --output <file>        Write the compiled pack to a file and leave the game alone.");
    output.WriteLine("      --no-logos             Leave the icons of the radio wheel as they are.");
    output.WriteLine("      --yes                  Install without asking.");
    output.WriteLine();
    output.WriteLine("Exit code: 0 done, 1 not done, 2 wrong usage.");
    return exitCode;
}

static Dictionary<string, string>? ReadOptions(string[] options)
{
    var result = new Dictionary<string, string>();
    for (int i = 0; i < options.Length; i++)
    {
        string name = options[i], value = "";
        if (name is "--stations" or "--game" or "--output")
        {
            if (++i == options.Length) return null;
            value = options[i];
        }
        else if (name is not ("--dry-run" or "--yes" or "--no-logos")) return null;
        if (!result.TryAdd(name, value)) return null;
    }
    return result;
}

static int Sync(Dictionary<string, string> options)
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
        OutputFile = options.GetValueOrDefault("--output"),
        DryRun = options.ContainsKey("--dry-run"),
        Logos = !options.ContainsKey("--no-logos")
    };
    try
    {
        return command.Run() ? 0 : 1;
    }
    catch (Exception e) when (e is SyncException or IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}
