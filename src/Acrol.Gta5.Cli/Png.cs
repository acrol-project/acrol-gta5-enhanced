using System.Buffers.Binary;
using System.IO.Compression;

namespace Acrol.Gta5.Cli;

/// <summary>Just enough of PNG to read a station's logo.</summary>
internal static class Png
{
    private const int MaxSide = 4096;

    /// <summary>Three bytes per pixel, with transparent parts turned black.</summary>
    public static (int Width, int Height, byte[] Rgb) Decode(byte[] file)
    {
        if (file.Length < 33 || !file.AsSpan(0, 8).SequenceEqual<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) throw new InvalidDataException("it is not a PNG");
        int width = 0, height = 0, depth = 0, type = 0;
        byte[] palette = [], transparency = [];
        using var packed = new MemoryStream();
        for (int at = 8; at + 12 <= file.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(at));
            if (length < 0 || length > file.Length - at - 12) throw new InvalidDataException("it is damaged");
            ReadOnlySpan<byte> name = file.AsSpan(at + 4, 4), data = file.AsSpan(at + 8, length);
            if (name.SequenceEqual("IHDR"u8) && length == 13)
            {
                width = BinaryPrimitives.ReadInt32BigEndian(data);
                height = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                (depth, type) = (data[8], data[9]);
                if (data[12] != 0) throw new InvalidDataException("it is interlaced; save it without that option");
            }
            else if (name.SequenceEqual("PLTE"u8)) palette = data.ToArray();
            else if (name.SequenceEqual("tRNS"u8)) transparency = data.ToArray();
            else if (name.SequenceEqual("IDAT"u8)) packed.Write(data);
            at += length + 12;
        }
        int channels = type switch { 0 or 3 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 };
        bool depthFits = depth is 8 || depth is 16 && type != 3 || depth is 1 or 2 or 4 && channels == 1;
        if (width is < 1 or > MaxSide || height is < 1 or > MaxSide || !depthFits) throw new InvalidDataException("its format is not supported");

        int stride = (width * channels * depth + 7) / 8, step = Math.Max(1, channels * depth / 8);
        var raw = new byte[(stride + 1) * height];
        packed.Position = 0;
        try
        {
            using var zlib = new ZLibStream(packed, CompressionMode.Decompress);
            zlib.ReadExactly(raw);
        }
        catch (EndOfStreamException)
        {
            throw new InvalidDataException("it is damaged");
        }

        var rgb = new byte[width * height * 3];
        byte[] line = new byte[stride], above = new byte[stride];
        for (int y = 0; y < height; y++)
        {
            int start = y * (stride + 1);
            for (int i = 0; i < stride; i++)
            {
                int a = i >= step ? line[i - step] : 0, b = above[i], c = i >= step ? above[i - step] : 0;
                int expected = raw[start] switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) / 2, 4 => Paeth(a, b, c), _ => throw new InvalidDataException("it is damaged") };
                line[i] = (byte)(raw[start + 1 + i] + expected);
            }
            for (int x = 0; x < width; x++)
            {
                int r, g, b, alpha = 255;
                if (type == 3)
                {
                    int index = Sample(line, x, depth);
                    if (index * 3 + 2 >= palette.Length) throw new InvalidDataException("it is damaged");
                    (r, g, b) = (palette[index * 3], palette[index * 3 + 1], palette[index * 3 + 2]);
                    if (index < transparency.Length) alpha = transparency[index];
                }
                else
                {
                    int V(int channel) => depth >= 8 ? line[(x * channels + channel) * depth / 8] : Sample(line, x, depth) * 255 / ((1 << depth) - 1);
                    r = V(0);
                    (g, b) = channels >= 3 ? (V(1), V(2)) : (r, r);
                    if (channels is 2 or 4) alpha = V(channels - 1);
                }
                int to = (y * width + x) * 3;
                (rgb[to], rgb[to + 1], rgb[to + 2]) = ((byte)(r * alpha / 255), (byte)(g * alpha / 255), (byte)(b * alpha / 255));
            }
            (line, above) = (above, line);
        }
        return (width, height, rgb);
    }

    /// <summary>A value of up to 8 bits, in a line with one value per pixel.</summary>
    private static int Sample(byte[] line, int x, int depth) => line[x * depth / 8] >> (8 - depth - x * depth % 8) & ((1 << depth) - 1);

    private static int Paeth(int a, int b, int c)
    {
        int pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
