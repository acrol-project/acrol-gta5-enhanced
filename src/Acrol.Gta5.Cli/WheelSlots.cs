using System.Text.Json;

namespace Acrol.Gta5.Cli;

/// <summary>Which wheel slot each station has. Kept in a small file so that adding a station never moves another.</summary>
internal static class WheelSlots
{
    /// <summary>The slots the community HUD file knows. 30 to 35 come last because other radio packs tend to use them.</summary>
    public static readonly int[] All = [49, 50, 51, 52, 53, 54, 55, 56, 59, 30, 31, 32, 33, 34, 35];

    public static string NameOf(int slot) => $"RADIO_{slot}_COMMUNITYSLOT";

    /// <summary>Gives every station its remembered slot, or the first free one. Null: no slot left.</summary>
    public static Dictionary<string, int?> Assign(IEnumerable<string> stationIds, IReadOnlyDictionary<string, int> remembered)
    {
        List<string> ids = stationIds.Order(StringComparer.Ordinal).ToList();
        var result = new Dictionary<string, int?>();
        var taken = new HashSet<int>();
        foreach (string id in ids)
            if (remembered.TryGetValue(id, out int slot) && All.Contains(slot) && taken.Add(slot)) result[id] = slot;
        foreach (string id in ids.Where(id => !result.ContainsKey(id)))
        {
            int free = All.FirstOrDefault(s => !taken.Contains(s), -1);
            result[id] = free < 0 ? null : free;
            taken.Add(free);
        }
        return result;
    }

    public static Dictionary<string, int> Load(string file)
    {
        if (!File.Exists(file)) return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(file)) ?? [];
        }
        catch (JsonException e)
        {
            throw new SyncException($"\"{file}\" is damaged: {e.Message} Correct it, or delete it to hand out wheel slots anew.");
        }
    }

    public static void Save(string file, Dictionary<string, int> slots)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(slots, new JsonSerializerOptions { WriteIndented = true }));
    }
}
