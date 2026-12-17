using Acrol.Backends;

namespace Acrol.Gta5.Cli;

/// <summary>What sync remembers about one edition of GTA V.</summary>
internal sealed class Gta5Record : InstallRecord
{
    /// <summary>Where the player's OpenRAGE is.</summary>
    public string? OpenRage { get; set; }

    /// <summary>The game's original update.rpf when its copy was made. When it differs, the game was updated since.</summary>
    public string? GameUpdate { get; set; }

    public static string FileIn(string stationsFolder, GameEdition edition) => Path.Combine(stationsFolder, $"gta5-{edition.Id}.json");

    public static Gta5Record Load(string stationsFolder, GameEdition edition)
    {
        Gta5Record record = Load<Gta5Record>(FileIn(stationsFolder, edition));
        // One OpenRAGE serves both editions, so nobody has to point to it twice.
        record.OpenRage ??= GameEdition.All.Where(e => e != edition).Select(e => Known(FileIn(stationsFolder, e))).FirstOrDefault(p => p != null);
        return record;

        static string? Known(string file)
        {
            try { return Load<Gta5Record>(file).OpenRage; }
            catch (BackendException) { return null; }       // the other edition's problem
        }
    }
}
