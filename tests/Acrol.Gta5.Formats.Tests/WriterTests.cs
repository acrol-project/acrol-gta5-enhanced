using System.Text;
using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Formats.Tests;

public class WriterTests
{
    private static uint U32(byte[] b, int o) => BitConverter.ToUInt32(b, o);

    [Fact]
    public void Gxt2_sorts_keys_and_points_to_text()
    {
        var w = new Gxt2Writer();
        w.Add(0x20u, "second");
        w.Add(0x10u, "first");
        byte[] b = w.ToArray();

        Assert.Equal("2TXG", Encoding.ASCII.GetString(b, 0, 4));
        Assert.Equal(2u, U32(b, 4));
        Assert.Equal(0x10u, U32(b, 8));
        Assert.Equal(0x20u, U32(b, 16));
        Assert.Equal("2TXG", Encoding.ASCII.GetString(b, 24, 4));
        Assert.Equal((uint)b.Length, U32(b, 28));
        Assert.Equal("first\0second\0", Encoding.UTF8.GetString(b, (int)U32(b, 12), 13));
        Assert.Equal(32u + 6, U32(b, 20));
    }

    [Fact]
    public void Rpf7_lists_sorted_entries_and_places_files_on_block_boundaries()
    {
        var w = new Rpf7Writer();
        w.AddFile("x64/b.bin", new byte[] { 1, 2, 3 });
        w.AddFile("a.txt", new byte[600]);
        byte[] b = w.ToArray();

        Assert.Equal(w.ComputeLength(), b.Length);
        Assert.Equal(0, b.Length % 512);
        Assert.Equal("7FPR", Encoding.ASCII.GetString(b, 0, 4));
        Assert.Equal(4u, U32(b, 4));                              // root, a.txt, x64, b.bin
        Assert.Equal("OPEN", Encoding.ASCII.GetString(b, 12, 4));

        // Root directory: two children starting at entry 1.
        Assert.Equal(0x7FFFFF00u, U32(b, 16 + 4));
        Assert.Equal(1u, U32(b, 16 + 8));
        Assert.Equal(2u, U32(b, 16 + 12));

        // a.txt: uncompressed, 600 bytes, at block 1.
        int e = 16 + 16;
        Assert.Equal(0, b[e + 2] | b[e + 3] | b[e + 4]);
        Assert.Equal(1, b[e + 5] | (b[e + 6] << 8) | (b[e + 7] << 16));
        Assert.Equal(600u, U32(b, e + 8));

        // x64 directory, then b.bin at block 3 (a.txt takes two blocks).
        Assert.Equal(0x7FFFFF00u, U32(b, 16 + 32 + 4));
        e = 16 + 48;
        int block = b[e + 5] | (b[e + 6] << 8) | (b[e + 7] << 16);
        Assert.Equal(3, block);
        Assert.Equal(new byte[] { 1, 2, 3 }, b.Skip(block * 512).Take(3).ToArray());

        string names = Encoding.ASCII.GetString(b, 16 + 4 * 16, (int)U32(b, 8));
        Assert.StartsWith("\0a.txt\0x64\0b.bin\0", names);
    }

    [Fact]
    public void Adpcm_round_trip_stays_close_to_the_source()
    {
        var source = new short[ImaAdpcm.SamplesPerChunk * 3];
        for (int i = 0; i < source.Length; i++) source[i] = (short)(8000 * Math.Sin(2 * Math.PI * 440 * i / 32000.0));

        var state = new ImaAdpcm.State();
        var encoded = new byte[ImaAdpcm.ChunkBytes * 3];
        var decoded = new short[source.Length];
        for (int c = 0; c < 3; c++)
        {
            ImaAdpcm.EncodeChunk(source, (long)c * ImaAdpcm.SamplesPerChunk, ref state, encoded, c * ImaAdpcm.ChunkBytes);
            ImaAdpcm.DecodeChunk(encoded, c * ImaAdpcm.ChunkBytes, decoded, c * ImaAdpcm.SamplesPerChunk);
        }

        // Skip the first samples, where the step size is still adapting.
        double worst = Enumerable.Range(2000, source.Length - 2000).Max(i => Math.Abs(source[i] - decoded[i]));
        Assert.True(worst < 400, $"worst error {worst}");
    }

    [Fact]
    public void Awc_has_expected_size_and_header()
    {
        var samples = new short[ImaAdpcm.SamplesPerChunk * 127 + 10];       // one full block and a little more
        var w = new AwcStreamWriter(
            new[] { new AwcChannel("t_left", samples), new AwcChannel("t_right", samples) },
            32000,
            new[] { new AwcMarker("trackid", 1f, 0) });
        byte[] b = w.ToArray();

        Assert.Equal(w.ComputeLength(), b.Length);
        Assert.Equal("ADAT", Encoding.ASCII.GetString(b, 0, 4));
        Assert.Equal(0xFF050001u, U32(b, 4));
        Assert.Equal(3u, U32(b, 8));
        int dataOffset = b.Length - 2 * 0x80000;
        Assert.Equal(0, dataOffset % 16);

        // First block: channel 0 has 127 chunks; second block: one chunk holding 10 samples.
        Assert.Equal(127u, U32(b, dataOffset + 4));
        Assert.Equal(127u, U32(b, dataOffset + 24));                        // channel 1 starts after channel 0's chunks
        Assert.Equal(1u, U32(b, dataOffset + 0x80000 + 4));
        Assert.Equal(10u, U32(b, dataOffset + 0x80000 + 12));
    }

    [Fact]
    public void Rel_index_is_ordered_by_low_byte_then_hash()
    {
        var w = new RelWriter(RelWriter.GameVersion);
        var first = new RelItem("a", new byte[] { 1, 2, 3, 4 });
        first.HashOffsets.Add(0);
        w.Add(first);
        w.Add(new RelItem("b", new byte[] { 5, 6, 7, 8 }));
        byte[] b = w.ToArray();

        Assert.Equal(151u, U32(b, 0));
        Assert.Equal(12u, U32(b, 4));                                       // 4 prefix bytes + two entries
        int p = 8 + 12;
        Assert.Equal(4u, U32(b, p));                                        // empty name table
        Assert.Equal(0u, U32(b, p + 4));
        Assert.Equal(2u, U32(b, p + 8));
        var hashes = new[] { U32(b, p + 12), U32(b, p + 24) };
        var expected = new[] { Joaat.Hash("a"), Joaat.Hash("b") }.OrderBy(h => h & 0xFF).ThenBy(h => h).ToArray();
        Assert.Equal(expected, hashes);
        Assert.Equal(1u, U32(b, p + 36));                                   // one hash position
        Assert.Equal(12u, U32(b, p + 40));                                  // entry "a" starts at data offset 4, file offset 12
        Assert.Equal(0u, U32(b, p + 44));
    }

    [Fact]
    public void Radio_pack_builds_from_generated_audio()
    {
        var tone = new short[32000 * 3];
        for (int i = 0; i < tone.Length; i++) tone[i] = (short)(4000 * Math.Sin(2 * Math.PI * 330 * i / 32000.0));
        var stream = new RadioStream("unit_1", 32000, tone, tone);
        stream.Cues.Add(new RadioCue(500, 2500, "Title", "Artist"));
        var station = new RadioStation("radio_49_unit", "RADIO_49_COMMUNITYSLOT", "Unit FM", 22600);
        station.AddList("music", RadioTrackCategory.Music).Streams.Add(stream);
        var pack = new RadioDlcPackWriter("unit");
        pack.Stations.Add(station);

        using var ms = new MemoryStream();
        pack.Write(ms);
        byte[] b = ms.ToArray();

        Assert.Equal("7FPR", Encoding.ASCII.GetString(b, 0, 4));
        Assert.Equal(0, b.Length % 512);
        string names = Encoding.ASCII.GetString(b, 16 + (int)U32(b, 4) * 16, (int)U32(b, 8));
        Assert.Contains("unit_game.dat151.rel", names);
        Assert.Contains("unit_sounds.dat54.rel", names);
        Assert.Contains("unit_1.awc", names);
        Assert.Contains("americandlc.rpf", names);
    }
}
