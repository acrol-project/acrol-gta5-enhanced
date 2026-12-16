namespace Acrol.Gta5.Cli;

/// <summary>
/// Brings sound to the level of the game's own stations, which is far louder than that of a built pack.
/// Works in place, on 48 kHz stereo.
/// </summary>
internal static class GameLevel
{
    /// <summary>Typical for songs, idents and adverts of the base game. See docs/native-findings.md.</summary>
    public const double StockLufs = -9.5;

    /// <summary>About the loudest base-game song we measured. An author's gain cannot go beyond it.</summary>
    private const double LoudestLufs = -6;

    private const double Ceiling = 0.891;           // -1 dB
    private const double MaxExtraGainDb = 3;        // to make up for what the limiter takes away
    private const double ToleranceDb = 0.2;
    private const int MaxAttempts = 5;
    private const int LookAhead = 240;              // 5 ms
    private const double Release = 1.0 / 7200;      // 150 ms

    /// <param name="lufs">Loudness of the sound as it is.</param>
    /// <param name="authorGainDb">How much louder or quieter than the rest the author wants it.</param>
    public static void Apply(short[] left, short[] right, double lufs, double authorGainDb)
    {
        double wanted = Math.Min(StockLufs + authorGainDb, LoudestLufs);
        double gain = wanted - lufs, maxGain = gain + MaxExtraGainDb;
        for (int attempt = 1; attempt < MaxAttempts; attempt++)
        {
            var meter = new LoudnessMeter();
            bool limited = Limit(left, right, gain, (_, l, r) => meter.Add(l, r));
            double missing = Math.Min(wanted - meter.Lufs, maxGain - gain);
            // Without limiting, the level is already exact. Sound too short to measure gives no number to act on.
            if (!limited || !double.IsFinite(missing) || missing <= ToleranceDb) break;
            gain += missing;
        }
        // Safe in place: the limiter has read past every sample it hands out.
        Limit(left, right, gain, (i, l, r) => (left[i], right[i]) = (ToPcm(l), ToPcm(r)));
    }

    /// <summary>Turns the sound up and lowers the gain smoothly around peaks, equally on both sides. Returns whether it had to.</summary>
    private static bool Limit(short[] left, short[] right, double gainDb, Action<int, double, double> output)
    {
        double gain = Math.Pow(10, gainDb / 20) / 32768;
        int length = left.Length;
        bool limited = false;

        // Lowest gain needed in the coming 5 ms: a queue of candidates, each lower than the ones before it are old.
        var queue = new (int At, double Gain)[LookAhead + 1];
        int head = 0, count = 0, next = 0;
        double Lowest(int from)
        {
            for (; next < Math.Min(from + LookAhead, length); next++)
            {
                double peak = Math.Max(Math.Abs((double)left[next]), Math.Abs((double)right[next])) * gain;
                double needed = peak > Ceiling ? Ceiling / peak : 1;
                limited |= needed < 1;
                while (count > 0 && queue[(head + count - 1) % queue.Length].Gain >= needed) count--;
                queue[(head + count++) % queue.Length] = (next, needed);
            }
            while (queue[head].At < from)
            {
                head = (head + 1) % queue.Length;
                count--;
            }
            return queue[head].Gain;
        }

        // The average over the same 5 ms makes the change gradual, and still reaches the needed gain in time for the peak.
        var recent = new double[LookAhead];
        double held = length > 0 ? Lowest(0) : 1, sum = held * LookAhead;
        Array.Fill(recent, held);
        for (int i = 0; i < length; i++)
        {
            held = Math.Min(Lowest(i), held + (1 - held) * Release);
            sum += held - recent[i % LookAhead];
            recent[i % LookAhead] = held;
            double g = gain * sum / LookAhead;
            output(i, left[i] * g, right[i] * g);
        }
        return limited;
    }

    private static short ToPcm(double value) => (short)Math.Clamp(Math.Round(value * 32768), short.MinValue, short.MaxValue);
}

/// <summary>Integrated loudness of 48 kHz stereo sound, according to ITU-R BS.1770.</summary>
internal sealed class LoudnessMeter
{
    private const int Step = 4800;                  // 100 ms; a block is four steps

    private readonly List<double> _steps = [];
    private Filter _left, _right;
    private double _energy;
    private int _samples;

    public void Add(double left, double right)
    {
        double l = _left.Next(left), r = _right.Next(right);
        _energy += l * l + r * r;
        if (++_samples < Step) return;
        _steps.Add(_energy / Step);
        (_energy, _samples) = (0, 0);
    }

    /// <summary>Negative infinity for silence, or less than 0.4 s of sound.</summary>
    public double Lufs
    {
        get
        {
            List<double> blocks = Enumerable.Range(0, Math.Max(0, _steps.Count - 3))
                .Select(i => (_steps[i] + _steps[i + 1] + _steps[i + 2] + _steps[i + 3]) / 4).Where(e => ToLufs(e) > -70).ToList();
            if (blocks.Count == 0) return double.NegativeInfinity;
            double gate = blocks.Average() / 10;    // 10 LU below the average
            return ToLufs(blocks.Where(e => e > gate).Average());
        }
    }

    private static double ToLufs(double energy) => -0.691 + 10 * Math.Log10(energy);

    /// <summary>The standard's two filters, with its coefficients for 48 kHz.</summary>
    private struct Filter
    {
        private double _a1, _a2, _b1, _b2;

        public double Next(double x)
        {
            double a = x + 1.69065929318241 * _a1 - 0.73248077421585 * _a2;
            double y = 1.53512485958697 * a - 2.69169618940638 * _a1 + 1.19839281085285 * _a2;
            (_a2, _a1) = (_a1, a);
            double b = y + 1.99004745483398 * _b1 - 0.99007225036621 * _b2;
            double z = b - 2 * _b1 + _b2;
            (_b2, _b1) = (_b1, b);
            return z;
        }
    }
}
