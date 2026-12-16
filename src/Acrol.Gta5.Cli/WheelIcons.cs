using Acrol.Core.Model;
using Acrol.Core.Packs;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>Makes the radio wheel icon of a station from the logos in its pack.</summary>
internal static class WheelIcons
{
    private const int Size = 128;

    /// <summary>The outline of the station's logo, or a plain ring, after saying why, when the logo cannot be used.</summary>
    public static IReadOnlyList<LogoOutline.Point[]> Make(string path, StationPack pack, Action<string> report)
    {
        // A built pack always has the small colour logo, but its light parts rarely make a good shape.
        string file = pack.LogoMono ?? pack.LogoSmall ?? pack.Logo;
        if (pack.LogoMono == null) report("no \"logoMono\": the wheel icon is made from the light parts of the colour logo.");
        try
        {
            using PackFiles files = PackFiles.Open(path);
            using var memory = new MemoryStream();
            using (Stream s = files.OpenRead(files.Find(file) ?? throw new InvalidDataException("it is missing"))) s.CopyTo(memory);
            (int width, int height, byte[] rgb) = Png.Decode(memory.ToArray());
            if (width != Size || height != Size) throw new InvalidDataException($"it is {width}x{height}, not {Size}x{Size}");

            var light = new byte[Size * Size];
            for (int i = 0; i < light.Length; i++) light[i] = (byte)((2 * rgb[3 * i] + 5 * rgb[3 * i + 1] + rgb[3 * i + 2]) / 8);
            IReadOnlyList<LogoOutline.Point[]> outline = LogoOutline.Trace(light, Size);
            return outline.Count > 0 ? outline : throw new InvalidDataException("it has no light parts");
        }
        catch (InvalidDataException e)
        {
            report($"the wheel shows a plain ring, because {file} cannot be used: {e.Message}.");
            return Ring();
        }
    }

    private static IReadOnlyList<LogoOutline.Point[]> Ring()
    {
        var light = new byte[Size * Size];
        for (int i = 0; i < light.Length; i++)
        {
            double far = Math.Sqrt(Math.Pow(i % Size - 63.5, 2) + Math.Pow(i / Size - 63.5, 2));
            light[i] = (byte)(255 * Math.Clamp(7 - Math.Abs(far - 50), 0, 1));
        }
        return LogoOutline.Trace(light, Size);
    }
}
