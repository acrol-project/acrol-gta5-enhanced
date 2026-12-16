using Acrol.Core.Model;

namespace Acrol.Gta5.Cli;

/// <summary>Tells which stations are in the game, and what has to be done for everything to work. Changes nothing.</summary>
public sealed class StatusCommand(TextWriter output)
{
    public string StationsFolder { get; init; } = SyncCommand.DefaultStationsFolder;
    public string? GameFolder { get; init; }

    /// <summary>Returns whether nothing has to be done.</summary>
    public bool Run()
    {
        GameInstall game = GameInstall.Find(GameFolder);
        SyncState state = SyncState.Load(StationsFolder);
        PackFolder folder = PackFolder.Read(StationsFolder);
        bool installed = File.Exists(game.PackFile);
        bool sync = false;
        output.WriteLine($"Game:     {game.Folder}");
        output.WriteLine($"Stations: {StationsFolder}");
        output.WriteLine();

        Dictionary<string, StationPack> packs = folder.Packs.ToDictionary(p => p.Pack.Id, p => p.Pack);
        Dictionary<string, InstalledStation> inGame = installed ? state.Installed ?? FromPlaces(state) : [];
        foreach ((string id, InstalledStation station) in inGame.OrderBy(s => s.Value.Place))
        {
            string text =
                !packs.TryGetValue(id, out StationPack? pack) ? "in the game, but there is no usable pack for it in the stations folder"
                : station.ContentHash == null ? "in the game; not known whether its pack changed since"
                : station.ContentHash != pack.Build!.ContentHash ? "changed since the last sync"
                : "in the game, up to date";
            sync |= pack == null || station.ContentHash != pack.Build!.ContentHash;
            output.WriteLine($"  {station.Place,2}. {pack?.Name ?? station.Name ?? id}: {text}");
        }
        foreach (StationPack pack in packs.Values.Where(p => !inGame.ContainsKey(p.Id)).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            output.WriteLine($"   +. {pack.Name}: new, not in the game yet");
            sync = true;
        }
        if (inGame.Count == 0 && packs.Count == 0) output.WriteLine("  No stations.");

        var problems = new List<string>(folder.Problems);
        if (installed)
        {
            problems.AddRange(game.Missing());
            if (game.CopyIsOutdated(state.GameUpdate))
            {
                problems.Add($"The game was updated after \"{game.UpdateCopy}\" was made. Delete that copy, then run sync. Changes by other mods in it have to be installed again.");
                sync = true;
            }
            else if (GameSetup.Check(game, inGame.Values.Select(s => s.Place)) is { } damage)
            {
                problems.Add(damage);
                sync = true;
            }
        }
        if (problems.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Problems:");
            foreach (string p in problems) output.WriteLine("  - " + p);
        }
        output.WriteLine();
        if (installed) foreach (string note in game.Notes()) output.WriteLine("Note: " + note);
        if (folder.Problems.Count > 0) output.WriteLine("Fix or remove the packs named above, then run: acrol gta5 sync");
        else if (packs.Count == 0 && installed) output.WriteLine("To take ACROL out of the game, run: acrol gta5 uninstall");
        else if (sync) output.WriteLine("To bring the game up to date, close it and run: acrol gta5 sync");
        else if (!installed) output.WriteLine("ACROL is not installed in this game.");
        else if (problems.Count == 0) output.WriteLine("Everything is up to date.");
        return !sync && problems.Count == 0;
    }

    /// <summary>Earlier versions of sync remembered only the places.</summary>
    private static Dictionary<string, InstalledStation> FromPlaces(SyncState state) => state.Places.ToDictionary(p => p.Key, p => new InstalledStation(p.Value, null, null));
}
