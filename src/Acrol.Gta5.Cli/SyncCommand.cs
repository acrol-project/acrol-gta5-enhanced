using Acrol.Core;
using Acrol.Core.Model;
using Acrol.Core.Packs;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>Compiles every built pack of the stations folder into one add-on pack and installs it.</summary>
public sealed class SyncCommand(TextWriter output, Func<string, bool> confirm)
{
    public const string PackName = "acrol";

    public static string DefaultStationsFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "ACROL", "stations");

    public string StationsFolder { get; init; } = DefaultStationsFolder;
    public string? GameFolder { get; init; }

    /// <summary>Write the result here and leave the game alone.</summary>
    public string? OutputFile { get; init; }

    public bool DryRun { get; init; }

    /// <summary>Draw station logos on the radio wheel.</summary>
    public bool Logos { get; init; } = true;

    private string SlotsFile => Path.Combine(StationsFolder, "gta5-enhanced-slots.json");

    /// <summary>Returns whether the stations were compiled and, unless told otherwise, installed.</summary>
    public bool Run()
    {
        GameInstall? game = OutputFile == null ? GameInstall.Find(GameFolder) : null;
        List<(string Path, StationPack Pack)> packs = LoadPacks();

        Dictionary<string, int?> slots = WheelSlots.Assign(packs.Select(p => p.Pack.Id), WheelSlots.Load(SlotsFile));
        var writer = new RadioDlcPackWriter(PackName);
        var onWheel = new List<(int Slot, string Path, StationPack Pack)>();
        foreach ((string path, StationPack pack) in packs)
        {
            if (slots[pack.Id] is not int slot)
            {
                output.WriteLine($"{pack.Name}: left out, all {WheelSlots.All.Length} wheel slots are taken.");
                continue;
            }
            CompiledStation compiled = StationCompiler.Compile(pack, path, slot);
            writer.Stations.Add(compiled.Station);
            onWheel.Add((slot, path, pack));
            output.WriteLine($"{pack.Name}: wheel slot {slot}, {pack.Tracks.Count} song(s), {pack.Segments.Count} DJ clip(s), {pack.Idents.Count} ident(s), {pack.Ads.Count} advert(s)");
            foreach (string note in compiled.Notes) output.WriteLine("  - " + note);
        }

        if (Logos)
        {
            writer.HudTextures = WheelIcons.Draw(game ?? FindForReading(), onWheel, output.WriteLine);
            if (writer.HudTextures != null) output.WriteLine("Wheel logos: drawn on a copy of your HUD textures, kept in ACROL's own pack.");
        }

        List<string> missing = game?.Missing().ToList() ?? [];
        if (missing.Count > 0) output.WriteLine("Check before playing:");
        foreach (string m in missing) output.WriteLine("  - " + m);
        if (DryRun)
        {
            output.WriteLine("Dry run: nothing was written.");
            return true;
        }

        if (OutputFile != null)
        {
            Build(writer, Path.GetFullPath(OutputFile));
            output.WriteLine($"Wrote {Path.GetFullPath(OutputFile)}. The game folder was not touched.");
        }
        else
        {
            string temporary = Path.Combine(Path.GetTempPath(), "acrol-sync-" + Guid.NewGuid().ToString("N"), "dlc.rpf");
            try
            {
                Build(writer, temporary);
                output.WriteLine();
                output.WriteLine("Story Mode only. Never start GTA Online with mods installed.");
                if (!confirm($"{(File.Exists(game!.PackFile) ? "Replace" : "Create")} {game.PackFile}?"))
                {
                    output.WriteLine("Nothing was installed.");
                    return false;
                }
                game.Install(temporary);
            }
            finally
            {
                if (Directory.Exists(Path.GetDirectoryName(temporary))) Directory.Delete(Path.GetDirectoryName(temporary)!, recursive: true);
            }
            output.WriteLine("Installed. Start the game in Story Mode to hear it.");
        }
        WheelSlots.Save(SlotsFile, slots.Where(s => s.Value != null).ToDictionary(s => s.Key, s => s.Value!.Value));
        return true;
    }

    /// <summary>With an output file the game is optional, but its HUD is still needed to draw logos.</summary>
    private GameInstall? FindForReading()
    {
        try { return GameInstall.Find(GameFolder); }
        catch (SyncException) { return null; }
    }

    private List<(string Path, StationPack Pack)> LoadPacks()
    {
        if (!Directory.Exists(StationsFolder)) throw new SyncException($"There is no stations folder at \"{StationsFolder}\". Create it and put your .radiopack files in it, or pass another with --stations.");
        string[] files = Directory.GetFiles(StationsFolder, "*" + AcrolInfo.PackExtension).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length == 0) throw new SyncException($"There is no {AcrolInfo.PackExtension} file in \"{StationsFolder}\". Make one with: acrol build <folder>");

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
