using Acrol.Core.Model;
using Acrol.Core.Packs;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>
/// Puts station logos on the radio wheel. The icons are tiles of shared textures that belong to the HUD the player
/// installed. We read those textures from the player's "mods" copy, draw on them, and carry the result in our own pack.
/// </summary>
internal static class WheelIcons
{
    private const string Hud = "x64/data/cdimages/scaleform_generic.rpf/hud";

    /// <summary>Returns the HUD's textures with the logos drawn in, or null, after saying why, when that is not possible.</summary>
    public static byte[]? Draw(GameInstall? game, IEnumerable<(int Slot, string Path, StationPack Pack)> stations, Action<string> report)
    {
        if (game == null) return Skip("the game was not found");
        if (!File.Exists(game.UpdateCopy)) return Skip(@"mods\update\update.rpf does not exist");
        try
        {
            byte[]? movie, textures;
            using (FileStream s = File.OpenRead(game.UpdateCopy))
            {
                var archive = new Rpf7Reader(s);
                (movie, textures) = (archive.Read(Hud + ".gfx"), archive.Read(Hud + ".ytd"));
            }
            if (movie == null || textures == null) return Skip(@"mods\update\update.rpf has no HUD files");

            Dictionary<string, HudIcon> icons = HudMovie.FindIcons(movie);
            var target = new TextureDictionary(textures);
            int drawn = 0;
            foreach ((int slot, string path, StationPack pack) in stations)
            {
                string? problem = null;
                try
                {
                    if (!icons.TryGetValue(WheelSlots.NameOf(slot), out HudIcon icon)) problem = $"the installed HUD has no icon for slot {slot}";
                    else if (!target.Draw(icon.Texture, icon.X, icon.Y, HudMovie.IconSize, Logo(path, pack))) problem = "the installed HUD stores its icons in a way that is not supported";
                }
                catch (InvalidDataException e)
                {
                    problem = "its logo cannot be used: " + e.Message;
                }
                if (problem == null) drawn++;
                else report($"{pack.Name}: no wheel logo, {problem}.");
            }
            return drawn > 0 ? target.ToArray() : null;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or OverflowException)
        {
            return Skip("the HUD files cannot be read. " + e.Message.TrimEnd('.'));
        }

        byte[]? Skip(string reason)
        {
            report($"No wheel logos: {reason}.");
            return null;
        }
    }

    private static byte[] Logo(string path, StationPack pack)
    {
        // Flat white shapes fit the other icons best. A built pack always has the small colour logo.
        string file = pack.LogoMono ?? pack.LogoSmall ?? pack.Logo;
        using PackFiles files = PackFiles.Open(path);
        using var memory = new MemoryStream();
        using (Stream s = files.OpenRead(files.Find(file) ?? throw new InvalidDataException("it is missing"))) s.CopyTo(memory);
        (int width, int height, byte[] rgb) = Png.Decode(memory.ToArray());
        return width == HudMovie.IconSize && height == HudMovie.IconSize ? rgb : throw new InvalidDataException($"it is {width}x{height}, not 128x128");
    }
}
