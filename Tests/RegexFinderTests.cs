using RegexCrafter.Core;
using Xunit;

namespace RegexCrafter.Tests;

public class RegexFinderTests
{
    private const string Text = """
        Rarity: Rare
        Monster Pack Size: +25%
        Players have 20% less Accuracy Rating
        """;

    [Theory]
    [InlineData("\"pack size\"", true)]
    [InlineData("\"PACK SIZE\"", true)]                    // case-insensitive
    [InlineData("\"pack size\" \"accuracy\"", true)]       // all includes must match
    [InlineData("\"pack size\" \"quantity\"", false)]
    [InlineData("\"!accuracy\"", false)]                   // exclude
    [InlineData("\"!quantity\"", true)]
    [InlineData("\"!quantity\" \"rare\"", true)]
    [InlineData("\"~pack\" \"~accuracy\"", false)]         // at most one of ~
    [InlineData("\"~pack\" \"~quantity\"", true)]
    [InlineData("\"^rarity: rare\"", true)]                // ^ anchors to the line start
    [InlineData("\"^rare\"", false)]
    [InlineData("pack", true)]                             // unquoted token
    public void Matches(string pattern, bool expected)
    {
        Assert.Equal(expected, RegexFinder.ContainsPatternInText(Text, pattern));
    }

    [Fact]
    public void Regex_does_not_span_lines()
    {
        Assert.False(RegexFinder.ContainsPatternInText(Text, "\"rare.*monster\""));
    }

    [Fact]
    public void Empty_pattern_throws()
    {
        Assert.Throws<ArgumentException>(() => RegexFinder.ContainsPatternInText(Text, "  "));
    }

    [Theory]
    [InlineData("\"a(b\"", false)]
    [InlineData("\"!\"", false)]
    [InlineData("\"ok\" \"!fine\"", true)]
    public void Validate(string pattern, bool valid)
    {
        Assert.Equal(valid, RegexFinder.Validate(pattern, out var error));
        Assert.Equal(valid, error == null);
    }
}
