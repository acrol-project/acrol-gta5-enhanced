using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>
/// Builds test stations from audio generated in code, to check our writers and learn how the game behaves.
/// Each station changes one thing compared with station A. Temporary: it goes away once real station packs can be compiled.
/// </summary>
internal static class SpikePack
{
    public const string PackName = "acrol";

    /// <summary>Flags found on a base-game station that has separate music, ident and DJ lists.</summary>
    private const uint StockStationFlags = 0xAA800A54;

    private static readonly double[][] Scales =
    {
        new[] { 261.63, 329.63, 392.00, 523.25, 392.00, 329.63 },
        new[] { 220.00, 261.63, 329.63, 440.00, 329.63, 261.63 },
        new[] { 293.66, 369.99, 440.00, 587.33, 440.00, 369.99 }
    };

    private static readonly string[] Titles = { "Test Tone One", "Test Tone Two", "Test Tone Three" };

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

        var pack = new RadioDlcPackWriter(PackName);

        // A: the control. One pre-mixed stream at 32 kHz, already seen working in the game.
        var a = new RadioStation("radio_49_acrol_a", "RADIO_49_COMMUNITYSLOT", "ACROL A Premixed", 22600);
        a.AddList("music", RadioTrackCategory.Music).Streams.Add(Premixed("acrol_a_mix", 32000, "A"));
        pack.Stations.Add(a);

        // B: like a stock station. Separate tracks, idents and DJ clips; the game decides what plays when.
        pack.Stations.Add(Scheduled("radio_50_acrol_b", "RADIO_50_COMMUNITYSLOT", "ACROL B Scheduled", 22700, "acrol_b", "B", a.Flags));

        // C: as A, at 48 kHz, the rate of the game's own radio audio.
        var c = new RadioStation("radio_51_acrol_c", "RADIO_51_COMMUNITYSLOT", "ACROL C 48 kHz", 22800);
        c.AddList("music", RadioTrackCategory.Music).Streams.Add(Premixed("acrol_c_mix", 48000, "C"));
        pack.Stations.Add(c);

        // D: as B, with the flags of a base-game station instead of those of add-on stations.
        pack.Stations.Add(Scheduled("radio_52_acrol_d", "RADIO_52_COMMUNITYSLOT", "ACROL D Stock flags", 22900, "acrol_d", "D", StockStationFlags));

        pack.WriteToFile(path);
        Console.WriteLine($"Wrote {path} ({new FileInfo(path).Length:N0} bytes), {pack.Stations.Count} stations");
        return 0;
    }

    private static RadioStream Premixed(string name, int rate, string tag)
    {
        var audio = new Audio(rate);
        var cues = new List<(int Start, int End, int Index)>();
        audio.Ident();
        for (int t = 0; t < Titles.Length; t++)
        {
            int start = audio.Ms;
            audio.Track(Scales[t], seconds: 30, noteMs: 250 + 60 * t);
            cues.Add((start, audio.Ms, t));
            audio.Ident();
        }
        RadioStream stream = audio.ToStream(name);
        foreach (var (start, end, index) in cues) stream.Cues.Add(new RadioCue(start, end, $"{tag}: {Titles[index]}", "ACROL Synthetic"));
        return stream;
    }

    private static RadioStation Scheduled(string entry, string slot, string display, int order, string prefix, string tag, uint flags)
    {
        var station = new RadioStation(entry, slot, display, order) { Flags = flags };

        RadioTrackList music = station.AddList("music", RadioTrackCategory.Music);
        for (int t = 0; t < Titles.Length; t++)
        {
            var audio = new Audio(32000);
            audio.Track(Scales[t], seconds: 30, noteMs: 250 + 60 * t);
            RadioStream stream = audio.ToStream($"{prefix}_song_{t + 1}");
            stream.Cues.Add(new RadioCue(0, stream.DurationMs, $"{tag}: {Titles[t]}", "ACROL Synthetic"));
            music.Streams.Add(stream);
        }

        // Idents: rising beeps, one to three groups so they can be told apart.
        RadioTrackList idents = station.AddList("idents", RadioTrackCategory.Idents);
        for (int i = 1; i <= 3; i++)
        {
            var audio = new Audio(32000);
            for (int n = 0; n < i; n++) audio.Ident();
            idents.Streams.Add(audio.ToStream($"{prefix}_id_{i}"));
        }

        // DJ clips: a low buzzing pulse, clearly different from beeps and melodies.
        RadioTrackList solos = station.AddList("djsolo", RadioTrackCategory.DjSolo);
        for (int i = 1; i <= 2; i++)
        {
            var audio = new Audio(32000);
            audio.Buzz(pulses: 4 + 4 * i);
            solos.Streams.Add(audio.ToStream($"{prefix}_solo_{i}"));
        }

        return station;
    }

    private sealed class Audio
    {
        private readonly int _rate;
        private readonly List<short> _left = new();
        private readonly List<short> _right = new();

        public Audio(int rate) { _rate = rate; }

        public int Ms => (int)((long)_left.Count * 1000 / _rate);

        public RadioStream ToStream(string name) => new RadioStream(name, _rate, _left.ToArray(), _right.ToArray());

        /// <summary>A melody of plain tones. The first notes alternate between left and right to show the channels are not swapped.</summary>
        public void Track(double[] notes, int seconds, int noteMs)
        {
            int noteSamples = _rate * noteMs / 1000;
            int count = seconds * 1000 / noteMs;
            for (int n = 0; n < count; n++)
            {
                double freq = notes[n % notes.Length];
                double gainLeft = n < 8 ? (n % 2 == 0 ? 1 : 0) : 0.8;
                double gainRight = n < 8 ? (n % 2 == 0 ? 0 : 1) : 0.8;
                for (int i = 0; i < noteSamples; i++)
                {
                    double time = (double)i / _rate;
                    double envelope = Math.Min(1, i / (0.01 * _rate)) * Math.Exp(-3.0 * i / noteSamples);
                    double value = 0.35 * envelope * (Math.Sin(2 * Math.PI * freq * time) + 0.3 * Math.Sin(4 * Math.PI * freq * time));
                    _left.Add((short)(value * gainLeft * short.MaxValue));
                    _right.Add((short)(value * gainRight * short.MaxValue));
                }
            }
        }

        /// <summary>Three rising beeps with silence around them, standing in for a station ident.</summary>
        public void Ident()
        {
            Silence(800);
            foreach (double freq in new[] { 880.0, 1108.73, 1318.51 })
            {
                int samples = _rate * 180 / 1000;
                for (int i = 0; i < samples; i++)
                {
                    double envelope = Math.Sin(Math.PI * i / samples);
                    Both((short)(0.3 * envelope * Math.Sin(2 * Math.PI * freq * i / _rate) * short.MaxValue));
                }
                Silence(60);
            }
            Silence(800);
        }

        /// <summary>Low pulses, standing in for a DJ talking.</summary>
        public void Buzz(int pulses)
        {
            Silence(300);
            for (int p = 0; p < pulses; p++)
            {
                int samples = _rate * 220 / 1000;
                for (int i = 0; i < samples; i++)
                {
                    double envelope = Math.Sin(Math.PI * i / samples);
                    double wave = Math.Sign(Math.Sin(2 * Math.PI * 110 * i / _rate)) * 0.5 + Math.Sin(2 * Math.PI * 165 * i / _rate) * 0.5;
                    Both((short)(0.25 * envelope * wave * short.MaxValue));
                }
                Silence(120);
            }
            Silence(300);
        }

        private void Silence(int ms)
        {
            int samples = _rate * ms / 1000;
            for (int i = 0; i < samples; i++) Both(0);
        }

        private void Both(short value)
        {
            _left.Add(value);
            _right.Add(value);
        }
    }
}
