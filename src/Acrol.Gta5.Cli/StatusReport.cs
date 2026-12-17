using System.Text.Json;
using System.Text.Json.Serialization;

namespace Acrol.Gta5.Cli;

/// <summary>What "games --json" prints.</summary>
internal sealed record GamesReport
{
    public int Protocol => 1;
    public IReadOnlyList<GameInfo> Games { get; } = [.. GameEdition.All.Select(e => new GameInfo(e.Id, e.Name, GameInstall.FindInstalled(e)?.Folder))];
}

/// <param name="Folder">Null when the game was not found.</param>
internal sealed record GameInfo(string Id, string Name, string? Folder);

/// <summary>What "status --json" prints. Every game backend prints the same: see docs/backend-protocol.md in acrol-core.</summary>
internal sealed record StatusReport(
    string GameName, string Warning, string? GameFolder, string StationsFolder, bool Installed, bool NeedsSync,
    IReadOnlyList<StationStatus> Stations, IReadOnlyList<BrokenPack> BrokenPacks, IReadOnlyList<SetupCheck> Checks, IReadOnlyList<SetupProblem> Problems)
{
    public int Protocol => 1;
}

internal enum StationState { Current, Changed, New, Removed, Unknown }

/// <param name="File">The pack, or null when it is no longer in the stations folder.</param>
internal sealed record StationStatus(string Id, string Name, StationState State, int? Place, string? File);

internal sealed record BrokenPack(string File, string Message);

/// <param name="Ok">Null when only the player can tell.</param>
/// <param name="BlocksSync">Whether sync cannot work without it. The others matter only for playing.</param>
internal sealed record SetupCheck(string Code, string Title, bool? Ok, bool BlocksSync, string Message, SetupOption? Choose, IReadOnlyList<SetupLink> Links);

/// <summary>Something the player can point to. The app passes it as this option from then on.</summary>
/// <param name="File">The name of the file to choose, or null for a folder.</param>
/// <param name="Shared">Whether the choice holds for every edition.</param>
internal sealed record SetupOption(string Option, string Label, string? File, bool Shared = false);

internal sealed record SetupLink(string Text, string Url);

/// <param name="SyncOption">The option with which sync solves it, after asking; null when plain sync does.</param>
internal sealed record SetupProblem(string Code, string Message, string? SyncOption);

/// <summary>Something sync is about to do to the game.</summary>
internal sealed record PlannedChange(string Path, string Text);

/// <param name="Name">"install" or "remove".</param>
/// <param name="Permission">Null, or the arguments to start this program with as administrator before saying yes.</param>
internal sealed record Question([property: JsonPropertyName("question")] string Name, IReadOnlyList<PlannedChange> Changes, IReadOnlyList<string> Warnings, IReadOnlyList<string>? Permission)
{
    public string Type => "question";
}

/// <summary>Writes one JSON object per line, for programs. Text meant for people goes out as "log" lines.</summary>
internal sealed class JsonOutput(TextWriter output)
{
    // Everything beyond ASCII is escaped, so the console's encoding does not matter.
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public void Write(object message)
    {
        output.WriteLine(JsonSerializer.Serialize(message, Options));
        output.Flush();
    }

    public void Error(Exception e) => Write(new
    {
        type = "error",
        code = e switch { SyncException s => s.Code, UnauthorizedAccessException => "access-denied", _ => "file-error" },
        message = e.Message
    });

    public TextWriter Log() => new LogWriter(this);

    private sealed class LogWriter(JsonOutput json) : StringWriter
    {
        public override void WriteLine(string? text) => json.Write(new { type = "log", text });
        public override void WriteLine() { }
    }
}
