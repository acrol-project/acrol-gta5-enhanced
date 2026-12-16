using Acrol.Core;
using Acrol.Core.Model;
using Acrol.Core.Packs;

namespace Acrol.Gta5.Cli;

/// <summary>The player's packs, and what is wrong with those that cannot be used.</summary>
internal sealed class PackFolder
{
    public List<(string Path, StationPack Pack)> Packs { get; } = [];
    public List<string> Problems { get; } = [];
    public bool IsEmpty => Packs.Count == 0 && Problems.Count == 0;

    public static PackFolder Read(string folder)
    {
        var result = new PackFolder();
        if (!Directory.Exists(folder)) return result;
        foreach (string file in Directory.GetFiles(folder, "*" + AcrolInfo.PackExtension).Order(StringComparer.OrdinalIgnoreCase))
        {
            LoadResult loaded = PackLoader.Load(file);
            string name = Path.GetFileName(file);
            if (loaded.Pack is not { } pack)
            {
                result.Problems.AddRange(loaded.Diagnostics.Where(d => d.Severity == Severity.Error).Select(d => $"{name}: {d}").DefaultIfEmpty($"{name} cannot be read."));
                continue;
            }
            if (!pack.IsBuilt) result.Problems.Add($"{name} is not built. Run: acrol build <its folder>");
            else if (result.Packs.FirstOrDefault(p => p.Pack.Id == pack.Id).Path is { } other) result.Problems.Add($"{name} and {Path.GetFileName(other)} are both the station \"{pack.Id}\". Keep one.");
            else result.Packs.Add((file, pack));
        }
        return result;
    }
}
