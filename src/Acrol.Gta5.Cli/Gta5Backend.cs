using Acrol.Backends;

namespace Acrol.Gta5.Cli;

/// <summary>GTA V, Enhanced and Legacy.</summary>
public sealed class Gta5Backend : GameBackend
{
    internal const string OpenRageOption = "--openrage", ReplaceCopyOption = "--replace-copy";

    public override string Command => "gta5";
    public override string Family => "GTA V";
    public override string Warning => "Story Mode only. Never start GTA Online with mods installed.";
    public override IReadOnlyList<Game> Games => GameEdition.All;

    public override IReadOnlyList<BackendOption> Options { get; } =
    [
        new(OpenRageOption, "file", "Where OpenRAGE is. Needed once; remembered. Default: found on the PATH."),
        new(ReplaceCopyOption, null, "after a game update, delete the outdated copy of update.rpf and make a new one.", OnlySync: true)
    ];

    /// <summary>For tests: what stands in for OpenRAGE.</summary>
    internal IArchiveTool? Tool { get; init; }

    public override GameTarget Open(Game game, string? folder, string stationsFolder, IReadOnlyDictionary<string, string> options) =>
        new Gta5Target((GameEdition)game, folder, stationsFolder, options.GetValueOrDefault(OpenRageOption), options.ContainsKey(ReplaceCopyOption), Tool);
}
