using Acrol.Core.Packs;
using NVorbis;

namespace Acrol.Gta5.Cli;

/// <summary>A problem the player can act on. The message is shown as it is.</summary>
/// <param name="code">For programs: which of the known problems it is. See docs/backend-protocol.md in acrol-core.</param>
public sealed class SyncException(string message, string code = "failed") : Exception(message)
{
    public string Code => code;
}

/// <summary>Reads the Ogg Vorbis files of a built pack.</summary>
internal static class PackSound
{
    public const int SampleRate = 48000;

    /// <summary>Length in samples per channel. Also checks that the file is in the format a built pack must have.</summary>
    public static int CountFrames(string packPath, string file) => Read(packPath, file, reader =>
    {
        if (reader.SampleRate != SampleRate) throw new InvalidDataException($"its sample rate is {reader.SampleRate} Hz, not {SampleRate}");
        if (reader.Channels is not (1 or 2)) throw new InvalidDataException($"it has {reader.Channels} channels");
        if (reader.TotalSamples is <= 0 or > int.MaxValue) throw new InvalidDataException("its length is not usable");
        return (int)reader.TotalSamples;
    });

    /// <summary>Decodes a file to exactly the number of samples announced earlier.</summary>
    public static (short[] Left, short[] Right) Decode(string packPath, string file, int frames) => Read(packPath, file, reader =>
    {
        short[] left = new short[frames], right = new short[frames];
        int channels = reader.Channels, at = 0, read;
        var buffer = new float[channels * 8192];
        while (at < frames && (read = reader.ReadSamples(buffer, 0, buffer.Length)) > 0)
            for (int i = 0; i + channels <= read && at < frames; i += channels, at++)
            {
                left[at] = ToPcm(buffer[i]);
                right[at] = ToPcm(buffer[i + channels - 1]);
            }
        if (at < frames - SampleRate / 10) throw new InvalidDataException("it ends too early");
        return (left, right);
    });

    private static short ToPcm(float value) => (short)Math.Clamp(MathF.Round(value * 32767f), short.MinValue, short.MaxValue);

    private static T Read<T>(string packPath, string file, Func<VorbisReader, T> use)
    {
        try
        {
            using PackFiles files = PackFiles.Open(packPath);
            using var memory = new MemoryStream();      // the decoder needs to seek, which a zip entry cannot
            using (Stream s = files.OpenRead(files.Find(file)!)) s.CopyTo(memory);
            memory.Position = 0;
            using var reader = new VorbisReader(memory, closeOnDispose: false);
            return use(reader);
        }
        catch (Exception e) when (e is not (OutOfMemoryException or SyncException))
        {
            // A damaged file can make the decoder fail in many ways. All of them mean the same to the player.
            throw new SyncException($"{Path.GetFileName(packPath)}: \"{file}\" cannot be used: {e.Message}");
        }
    }
}
