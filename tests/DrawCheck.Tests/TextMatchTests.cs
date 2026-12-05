using DrawCheck.Core;
using Xunit;

namespace DrawCheck.Tests;

public class TextMatchTests
{
    [Theory]
    [InlineData("Tolérances générales", "TOLERANCES GENERALES")]
    [InlineData("  iso   2768-m \r\n mK ", "ISO 2768-M MK")]
    [InlineData("Ça", "CA")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Normalize_ignores_case_accents_and_extra_spaces(string input, string expected)
    {
        Assert.Equal(expected, TextMatch.Normalize(input));
    }

    [Theory]
    [InlineData("Tolérances générales : iso 2768-m", "TOLÉRANCES GÉNÉRALES", true)]
    [InlineData("Tolérances générales : iso 2768-m", "ISO 2768", true)]
    [InlineData("GENERAL TOLERANCES ISO 2768-mK", "general tolerances", true)]
    [InlineData("GENERAL\r\nTOLERANCES", "GENERAL TOLERANCES", true)]
    [InlineData("ISO2768", "ISO 2768", false)]
    [InlineData("ISO 22081", "ISO 2768", false)]
    [InlineData(null, "ISO 2768", false)]
    public void Contains(string text, string keyword, bool expected)
    {
        Assert.Equal(expected, TextMatch.Contains(text, keyword));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_keyword_never_matches(string keyword)
    {
        Assert.False(TextMatch.Contains("anything", keyword));
    }

    [Theory]
    [InlineData("a\r\n  b\tc ", 80, "a b c")]
    [InlineData("abcdef", 3, "abc...")]
    [InlineData("abc", 3, "abc")]
    [InlineData(null, 10, "")]
    public void OneLine(string text, int max, string expected)
    {
        Assert.Equal(expected, TextMatch.OneLine(text, max));
    }
}
