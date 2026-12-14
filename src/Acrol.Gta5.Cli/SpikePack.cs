using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>
/// Builds a small test station from audio generated in code, to check our writers in the game.
/// Temporary: it goes away once real station packs can be compiled.
/// </summary>
internal static class SpikePack
{
    private const int Rate = 32000;
    public const string PackName = "acrol";

    public static int Run(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Usage: acrol-gta5 spike-pack <output-folder>");
            return 2;
        }

        string folder = Path.Combine(Path.GetFullPath(args[0]), PackName);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "dlc.rpf");

        var left = new List<short>();
        var right = new List<short>();
        var stream = new List<(int Start, int End, string Title)>();

        Ident(left, right);
        string[] titles = { "Test Tone One", "Test Tone Two", "Test Tone Three" };
        double[][] scales =
        {
            new[] { 261.63, 329.63, 392.00, 523.25, 392.00, 329.63 },
            new[] { 220.00, 261.63, 329.63, 440.00, 329.63, 261.63 },
            new[] { 293.66, 369.99, 440.00, 587.33, 440.00, 369.99 }
        };
        for (int t = 0; t < titles.Length; t++)
        {
            int start = Ms(left.Count);
            Track(left, right, scales[t], seconds: 30, noteMs: 250 + 60 * t);
            stream.Add((start, Ms(left.Count), titles[t]));
            Ident(left, right);
        }

        var radioStream = new RadioStream("acrol_test_1", Rate, left.ToArray(), right.ToArray());
        // Each track puts its text in a different table, to learn which one the game reads for an add-on pack.
        var placements = new[] { RadioCueText.Both, RadioCueText.TrackTable, RadioCueText.GlobalTable };
        string[] artists = { "Both tables", "Track table only", "Global table only" };
        for (int i = 0; i < stream.Count; i++)
        {
            var (start, end, title) = stream[i];
            radioStream.Cues.Add(new RadioCue(start, end, title, artists[i]) { Text = placements[i] });
        }

        var station = new RadioStation("radio_49_acrol_test", "RADIO_49_COMMUNITYSLOT", "ACROL Test FM", wheelOrder: 22600);
        station.Streams.Add(radioStream);

        var pack = new RadioDlcPackWriter(PackName);
        pack.Stations.Add(station);
        pack.WriteToFile(path);

        Console.WriteLine($"Wrote {path} ({new FileInfo(path).Length:N0} bytes)");
        Console.WriteLine($"Stream length: {radioStream.DurationMs / 1000.0:F1} s, {radioStream.Cues.Count} tracks");
        return 0;
    }

    private static int Ms(int samples) => (int)((long)samples * 1000 / Rate);

    /// <summary>A melody of plain tones. The first notes alternate between left and right to show the channels are not swapped.</summary>
    private static void Track(List<short> left, List<short> right, double[] notes, int seconds, int noteMs)
    {
        int noteSamples = Rate * noteMs / 1000;
        int count = seconds * 1000 / noteMs;
        for (int n = 0; n < count; n++)
        {
            double freq = notes[n % notes.Length];
            double gainLeft = n < 8 ? (n % 2 == 0 ? 1 : 0) : 0.8;
            double gainRight = n < 8 ? (n % 2 == 0 ? 0 : 1) : 0.8;
            for (int i = 0; i < noteSamples; i++)
            {
                double time = (double)i / Rate;
                double envelope = Math.Min(1, i / (0.01 * Rate)) * Math.Exp(-3.0 * i / noteSamples);
                double value = 0.35 * envelope * (Math.Sin(2 * Math.PI * freq * time) + 0.3 * Math.Sin(4 * Math.PI * freq * time));
                left.Add((short)(value * gainLeft * short.MaxValue));
                right.Add((short)(value * gainRight * short.MaxValue));
            }
        }
    }

    /// <summary>Three rising beeps between tracks, standing in for a station ident, with silence around them.</summary>
    private static void Ident(List<short> left, List<short> right)
    {
        Silence(left, right, 800);
        foreach (double freq in new[] { 880.0, 1108.73, 1318.51 })
        {
            int samples = Rate * 180 / 1000;
            for (int i = 0; i < samples; i++)
            {
                double envelope = Math.Sin(Math.PI * i / samples);
                short value = (short)(0.3 * envelope * Math.Sin(2 * Math.PI * freq * i / Rate) * short.MaxValue);
                left.Add(value);
                right.Add(value);
            }
            Silence(left, right, 60);
        }
        Silence(left, right, 800);
    }

    private static void Silence(List<short> left, List<short> right, int ms)
    {
        int samples = Rate * ms / 1000;
        for (int i = 0; i < samples; i++)
        {
            left.Add(0);
            right.Add(0);
        }
    }
}
