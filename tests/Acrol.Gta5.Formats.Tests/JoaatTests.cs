using Acrol.Gta5.Formats;

namespace Acrol.Gta5.Formats.Tests;

public class JoaatTests
{
    // Published test vectors for the Jenkins one-at-a-time hash.
    [Theory]
    [InlineData("", 0x00000000u)]
    [InlineData("a", 0xCA2E9442u)]
    public void Matches_known_vectors(string text, uint expected)
    {
        Assert.Equal(expected, Joaat.Hash(text));
    }

    [Fact]
    public void Is_case_insensitive_for_ascii_letters()
    {
        Assert.Equal(Joaat.Hash("radio_01_class_rock"), Joaat.Hash("RADIO_01_CLASS_ROCK"));
    }

    [Fact]
    public void Treats_backslash_as_forward_slash()
    {
        Assert.Equal(Joaat.Hash("dlc/acrol"), Joaat.Hash(@"dlc\acrol"));
    }
}
