using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Cli;

/// <summary>
/// Builds test stations from audio generated in code, to check our writers and learn how the game behaves.
/// Each station changes one thing compared with another; see the comments below. Temporary: it goes away once real station packs can be compiled.
/// </summary>
internal static class SpikePack
{
    public const string PackName = "acrol";

    /// <summary>Flags found on a base-game station that has separate music, ident and DJ lists.</summary>
    private const uint StockStationFlags = 0xAA800A54;

    /// <summary>Flags found on a community station whose DJ talks over songs.</summary>
    private const uint CommunityDjStationFlags = 0xAAA80A54;

    /// <summary>Stored name of the base-game classic rock station.</summary>
    private const string StockStation = "RADIO_01_CLASS_ROCK";

    /// <summary>Hashes of the two song lists of the base-game classic rock station.</summary>
    private static readonly uint[] StockMusicLists = { 0x4D40EE01, 0xDB4A0AC3 };

    /// <summary>Hash of the 100-entry adverts list a base-game station refers to. Its name is not known to us.</summary>
    private const uint StockAdvertsList = 0xBFEE598E;

    private static readonly double[][] Scales =
    {
        new[] { 261.63, 329.63, 392.00, 523.25, 392.00, 329.63 },
        new[] { 220.00, 261.63, 329.63, 440.00, 329.63, 261.63 },
        new[] { 293.66, 369.99, 440.00, 587.33, 440.00, 369.99 }
    };

    private static readonly string[] Titles = { "Test Tone One", "Test Tone Two", "Test Tone Three" };

    public static int Run(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("Usage: acrol-gta5 spike-pack <output-folder> <dj-clip-folder> <song-names.txt>");
            Console.Error.WriteLine("The clip folder holds 16-bit mono WAV files: song_1_01.wav, general_01.wav, morning_01.wav, evening_01.wav, to_ad_01.wav, to_news_01.wav, ...");
            Console.Error.WriteLine("The text file lists the song file names of the base-game station whose DJ is replaced, one per line.");
            return 2;
        }

        string folder = Path.Combine(Path.GetFullPath(args[0]), PackName);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "dlc.rpf");

        var pack = new RadioDlcPackWriter(PackName);

        // Two packs with correct-looking DJ lines stayed silent on our own stations. This one separates "the game does not
        // use our speech table or clips" from "the game does not let a DJ talk on our stations".

        // The base-game rock station, whose DJ is known to talk, gets our spoken lines for every song and situation.
        // Heard there: table and clips work. Its usual DJ still heard: our table is not used. No DJ at all: our clips are refused.
        var replaced = new RadioStation("replaced", StockStation, "", 0);
        foreach (string song in File.ReadAllLines(args[2]).Select(x => x.Trim()).Where(x => x.Length > 0))
            AddLines(replaced, RadioDjBank.Intro, song, args[1], "general");
        AddCommonLines(replaced, args[1]);
        pack.ReplacedDjLines.Add(StockStation, replaced.DjLines);

        // K and L as before, but with the station flags of a community station that has a talking DJ.
        RadioStation k = WithDj("RADIO_54_COMMUNITYSLOT", "RADIO_54_COMMUNITYSLOT", "ACROL K Flags", 23100, "acrol_k", "K", args[1]);
        k.Flags = CommunityDjStationFlags;
        pack.Stations.Add(k);

        RadioStation l = WithDj("RADIO_55_COMMUNITYSLOT", "RADIO_55_COMMUNITYSLOT", "ACROL L Stock songs", 23200, "acrol_l", "L", args[1], ownSongs: false);
        l.Flags = CommunityDjStationFlags;
        l.ExternalTrackLists.AddRange(StockMusicLists);
        pack.Stations.Add(l);

        // M: our songs with DJ clips from a base-game bank, so only the table is ours.
        RadioStation m = Scheduled("RADIO_50_COMMUNITYSLOT", "RADIO_50_COMMUNITYSLOT", "ACROL M Stock DJ", 22700, "acrol_m", "M", rate: 48000, stockLikeDjWindows: true);
        m.Flags = CommunityDjStationFlags;
        m.ExternalTrackLists.Add(StockAdvertsList);
        m.ExternalDjLines.Add(new RadioExternalDjLines(RadioDjBank.General, "general", "RADIO_01_CLASS_ROCK\\GENERAL", Enumerable.Repeat(6000, 10).ToArray()));
        pack.Stations.Add(m);
        pack.WriteToFile(path);
        Console.WriteLine($"Wrote {path} ({new FileInfo(path).Length:N0} bytes), {pack.Stations.Count} stations");
        return 0;
    }

    private static RadioStation WithDj(string entry, string slot, string display, int order, string prefix, string tag, string clipFolder, bool ownSongs = true)
    {
        RadioStation station = Scheduled(entry, slot, display, order, prefix, tag, rate: 48000, stockLikeDjWindows: true, ownSongs: ownSongs);
        station.ExternalTrackLists.Add(StockAdvertsList);
        for (int t = 1; ownSongs && t <= Titles.Length; t++) AddLines(station, RadioDjBank.Intro, $"{prefix}_song_{t}", clipFolder, $"song_{t}");
        AddCommonLines(station, clipFolder);
        return station;
    }

    private static void AddCommonLines(RadioStation station, string clipFolder)
    {
        AddLines(station, RadioDjBank.General, "general", clipFolder, "general");
        AddLines(station, RadioDjBank.Time, "morning", clipFolder, "morning");
        AddLines(station, RadioDjBank.Time, "evening", clipFolder, "evening");
        AddLines(station, RadioDjBank.To, "to_ad", clipFolder, "to_ad");
        AddLines(station, RadioDjBank.To, "to_news", clipFolder, "to_news");
    }

    private static void AddLines(RadioStation station, RadioDjBank bank, string context, string folder, string filePrefix)
    {
        string[] files = Directory.GetFiles(folder, filePrefix + "_??.wav").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        if (files.Length == 0) throw new FileNotFoundException($"No {filePrefix}_NN.wav in {folder}.");
        foreach (string file in files)
        {
            (int rate, short[] samples) = ReadMonoWav(file);
            station.DjLines.Add(new RadioDjLine(bank, context, rate, samples));
        }
    }

    private static (int Rate, short[] Samples) ReadMonoWav(string file)
    {
        byte[] b = File.ReadAllBytes(file);
        int rate = 0;
        for (int p = 12; p + 8 <= b.Length;)
        {
            string id = System.Text.Encoding.ASCII.GetString(b, p, 4);
            int size = BitConverter.ToInt32(b, p + 4);
            if (id == "fmt ")
            {
                if (BitConverter.ToInt16(b, p + 8) != 1 || BitConverter.ToInt16(b, p + 10) != 1 || BitConverter.ToInt16(b, p + 22) != 16)
                    throw new InvalidDataException($"{file} must be 16-bit mono PCM.");
                rate = BitConverter.ToInt32(b, p + 12);
            }
            else if (id == "data" && rate > 0)
            {
                var samples = new short[Math.Min(size, b.Length - p - 8) / 2];
                Buffer.BlockCopy(b, p + 8, samples, 0, samples.Length * 2);
                return (rate, samples);
            }
            p += 8 + size + (size & 1);
        }
        throw new InvalidDataException($"{file} is not a WAV file we can read.");
    }

    private static RadioStation Scheduled(string entry, string slot, string display, int order, string prefix, string tag,
        int rate = 32000, bool stockLikeDjWindows = false, bool ownSongs = true)
    {
        var station = new RadioStation(entry, slot, display, order) { Flags = StockStationFlags };

        for (int t = 0; ownSongs && t < Titles.Length; t++)
        {
            var audio = new Audio(rate);
            audio.Track(Scales[t], stockLikeDjWindows ? 100 : 30, noteMs: 250 + 60 * t);
            RadioStream stream = audio.ToStream($"{prefix}_song_{t + 1}");
            stream.Cues.Add(new RadioCue(0, stream.DurationMs, $"{tag}: {Titles[t]}", "ACROL Synthetic"));
            if (stockLikeDjWindows)
            {
                stream.DjIntroStartMs = 4000;
                stream.DjIntroEndMs = 20000;
                stream.DjOutroStartMs = stream.DurationMs - 22000;
                stream.DjOutroEndMs = stream.DurationMs - 4000;
            }
            (station.TrackLists.FirstOrDefault() ?? station.AddList("music", RadioTrackCategory.Music)).Streams.Add(stream);
        }

        // Idents: rising beeps, one to three groups so they can be told apart.
        RadioTrackList idents = station.AddList("idents", RadioTrackCategory.Idents);
        for (int i = 1; i <= 3; i++)
        {
            var audio = new Audio(rate);
            for (int n = 0; n < i; n++) audio.Ident();
            idents.Streams.Add(audio.ToStream($"{prefix}_id_{i}"));
        }

        // DJ clips: a low buzzing pulse, clearly different from beeps and melodies.
        RadioTrackList solos = station.AddList("djsolo", RadioTrackCategory.DjSolo);
        for (int i = 1; i <= 2; i++)
        {
            var audio = new Audio(rate);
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
