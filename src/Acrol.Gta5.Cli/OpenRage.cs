using System.ComponentModel;
using System.Diagnostics;
using Acrol.Backends;

namespace Acrol.Gta5.Cli;

/// <summary>Takes files out of the game's archives, and puts files into the copies in its "mods" folder.</summary>
internal interface IArchiveTool
{
    /// <param name="path">From the game folder, through archives: "update/update.rpf/common/data/dlclist.xml".</param>
    byte[] Extract(string path);

    /// <summary>Never changes the original: an archive that has no copy in "mods" yet is copied there first.</summary>
    void Put(string path, byte[] content);
}

/// <summary>
/// Runs the player's own OpenRAGE. The game's archives are encrypted, which ACROL does not deal with, so the first copy
/// has to come from a tool that can open them.
/// </summary>
internal sealed class OpenRage : IArchiveTool
{
    private readonly string _game;

    private OpenRage(string program, string game) => (Program, _game) = (program, game);

    public string Program { get; }

    public static OpenRage Find(string? program, string game)
    {
        if (program != null && Directory.Exists(program)) program = Path.Combine(program, "openrage.exe");
        program ??= (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder.Trim('"'), "openrage.exe")).FirstOrDefault(File.Exists);
        if (program == null || !File.Exists(program))
            throw new BackendException((program == null ? "OpenRAGE was not found." : $"There is no OpenRAGE at \"{program}\".")
                + " ACROL needs it to set up the game: get it from https://github.com/Two-Play/openrage and pass its location once with --openrage <file>.", "tool-missing");
        return new OpenRage(Path.GetFullPath(program), game);
    }

    public byte[] Extract(string path) => InFolder(folder =>
    {
        Run("extract", path, "-o", folder);
        string file = Path.Combine(folder, path[(path.LastIndexOf('/') + 1)..]);
        return File.Exists(file) ? File.ReadAllBytes(file) : throw new BackendException($"OpenRAGE did not find {path}.");
    });

    public void Put(string path, byte[] content) => InFolder(folder =>
    {
        string file = Path.Combine(folder, path[(path.LastIndexOf('/') + 1)..]);
        File.WriteAllBytes(file, content);
        Run("put", file, path);
        return true;
    });

    private static T InFolder<T>(Func<string, T> work)
    {
        string folder = Path.Combine(Path.GetTempPath(), "acrol-openrage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try { return work(folder); }
        finally { Directory.Delete(folder, recursive: true); }
    }

    private void Run(params string[] arguments)
    {
        var start = new ProcessStartInfo(Program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (string a in (string[])["--game", _game, .. arguments]) start.ArgumentList.Add(a);
        try
        {
            using Process p = Process.Start(start)!;
            Task<string> output = p.StandardOutput.ReadToEndAsync(), errors = p.StandardError.ReadToEndAsync();
            p.WaitForExit();
            if (p.ExitCode == 0) return;
            string reason = (errors.Result + "\n" + output.Result).Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "no explanation";
            throw new BackendException($"OpenRAGE could not do \"{arguments[0]}\": {reason}\nIf you never used OpenRAGE with this game, run this once: openrage keys --game \"{_game}\"");
        }
        catch (Win32Exception e)
        {
            throw new BackendException($"OpenRAGE could not be started (\"{Program}\"): {e.Message}");
        }
    }
}
