using Xunit;

namespace GoEngine.Tests.Gtp;

public class FixedSeedTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseMaxTest_Unset_IsTheDefault(string? value)
    {
        Assert.Equal(100, FixedSeed.ParseMaxTest(value));
    }

    [Fact]
    public void ParseMaxTest_PositiveInteger_IsUsed()
    {
        Assert.Equal(5, FixedSeed.ParseMaxTest("5"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("+5")]
    [InlineData(" 5")]
    public void ParseMaxTest_NotAPositiveInteger_Throws(string value)
    {
        // NumberStyles.None allows neither a sign nor surrounding whitespace, so "+5" and " 5" are typos too.
        Assert.Throws<InvalidOperationException>(() => FixedSeed.ParseMaxTest(value));
    }
}
