using System.Text.Json;

namespace Acrol.Gta5.Cli;

/// <summary>A station as the last sync put it into the game. Name and hash are null when that was not recorded.</summary>
internal sealed record InstalledStation(int Place, string? Name, string? ContentHash);

/// <summary>What sync remembers between runs, in a small file in the stations folder.</summary>
internal sealed class SyncState
{
    public static string FileName(GameEdition edition) => $"gta5-{edition.Id}.json";

    /// <summary>Beyond this the wheel gets crowded. Players report that it shows about 40 icons; the game has up to 27.</summary>
    public const int ComfortableStations = 12;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Where the player's OpenRAGE is.</summary>
    public string? OpenRage { get; set; }

    /// <summary>The game's original update.rpf when its copy was made. When it differs, the game was updated since.</summary>
    public string? GameUpdate { get; set; }

    /// <summary>Place of each station on the wheel, from 1, by station id. Adding a station never moves another.</summary>
    public Dictionary<string, int> Places { get; set; } = [];

    /// <summary>What the last sync installed, by station id, or null when an earlier version of ACROL did it.</summary>
    public Dictionary<string, InstalledStation>? Installed { get; set; }

    public static SyncState Load(string folder, GameEdition edition)
    {
        SyncState state = LoadFile(Path.Combine(folder, FileName(edition)));
        // One OpenRAGE serves both editions, so nobody has to point to it twice.
        state.OpenRage ??= GameEdition.All.Where(e => e != edition).Select(e => Known(Path.Combine(folder, FileName(e)))).FirstOrDefault(p => p != null);
        return state;

        static string? Known(string file)
        {
            try { return LoadFile(file).OpenRage; }
            catch (SyncException) { return null; }       // the other edition's problem
        }
    }

    private static SyncState LoadFile(string file)
    {
        if (!File.Exists(file)) return new SyncState();
        try
        {
            SyncState state = JsonSerializer.Deserialize<SyncState>(File.ReadAllText(file), Options) ?? new SyncState();
            state.Places ??= [];
            return state;
        }
        catch (JsonException e)
        {
            throw new SyncException($"\"{file}\" is damaged: {e.Message} Correct it, or delete it to hand out places on the wheel anew.");
        }
    }

    public void Save(string folder, GameEdition edition)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, FileName(edition)), JsonSerializer.Serialize(this, Options));
    }

    /// <summary>Gives every station its remembered place, or the first free one.</summary>
    public Dictionary<string, int> Assign(IEnumerable<string> stationIds)
    {
        List<string> ids = stationIds.Order(StringComparer.Ordinal).ToList();
        var result = new Dictionary<string, int>();
        var taken = new HashSet<int>();
        foreach (string id in ids)
            if (Places.TryGetValue(id, out int place) && place is >= 1 and <= 900 && taken.Add(place)) result[id] = place;
        foreach (string id in ids.Where(id => !result.ContainsKey(id)))
        {
            int place = 1;
            while (!taken.Add(place)) place++;
            result[id] = place;
        }
        return result;
    }
}
