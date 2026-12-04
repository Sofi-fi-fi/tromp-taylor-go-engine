using FsCheck;
using FsCheck.Fluent;
using Microsoft.FSharp.Core;
using Xunit;

namespace GoEngine.Tests.Support;

// Design §6: properties run with a fixed FsCheck seed.
public class SeededPropertyTests
{
    private static readonly (ulong, ulong, int?) Fixed = (SeededPropertyAttribute.Seed, SeededPropertyAttribute.Gamma, null);

    // The inputs the attribute's run may see: the same generator under the same seed.
    private static readonly Lazy<HashSet<string>> ExpectedInputs = new(() => [.. Inputs(SeededPropertyAttribute.SeedFromEnvironment(SeededPropertyAttribute.ProcessEnvironment))]);

    [Fact]
    public void SameSeed_TwoRuns_SeeTheSameInputs()
    {
        Assert.Equal(Inputs(Fixed), Inputs(Fixed));
    }

    [Fact]
    public void SeededRun_MakesMaxTestCases()
    {
        Assert.Equal(SeededPropertyAttribute.MaxTestFromEnvironment(SeededPropertyAttribute.ProcessEnvironment), Inputs(Fixed).Count);
    }

    // Catches: a generator that ignores the seed, which would make SameSeed_TwoRuns_SeeTheSameInputs pass vacuously.
    [Fact]
    public void DifferentSeed_SeesDifferentInputs()
    {
        Assert.NotEqual(Inputs(Fixed), Inputs((SeededPropertyAttribute.Seed + 1, SeededPropertyAttribute.Gamma, null)));
    }

    // Membership, not position: no per-run state, so a second run in the same process (Stryker, IDE)
    // sees the same result. Catches: an ignored Replay (FsCheck then picks a random seed).
    [SeededProperty]
    public void Attribute_RunsWithTheConfiguredSeed(int[] xs)
    {
        Assert.Contains(Format(xs), ExpectedInputs.Value);
    }

    [Theory]
    [InlineData(null, SeededPropertyAttribute.DefaultMaxTest)]
    [InlineData("", SeededPropertyAttribute.DefaultMaxTest)]
    [InlineData(" ", SeededPropertyAttribute.DefaultMaxTest)]
    [InlineData("1", 1)]
    [InlineData("250", 250)]
    public void ParseMaxTest_AcceptsUnsetOrPositive(string? value, int expected)
    {
        Assert.Equal(expected, SeededPropertyAttribute.ParseMaxTest(value));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("abc")]
    [InlineData("1e3")]
    [InlineData("99999999999")]
    public void ParseMaxTest_RejectsInvalid(string value)
    {
        Assert.Throws<InvalidOperationException>(() => SeededPropertyAttribute.ParseMaxTest(value));
    }

    [Fact]
    public void Attribute_TakesMaxTestFromEnvironment()
    {
        Assert.Equal(SeededPropertyAttribute.MaxTestFromEnvironment(SeededPropertyAttribute.ProcessEnvironment), new SeededPropertyAttribute().MaxTest);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void ParseSeed_Unset_ReturnsFixedSeed(string? value)
    {
        Assert.Equal(Fixed, SeededPropertyAttribute.ParseSeed(value));
    }

    [Theory]
    [InlineData("123,457", 123UL, 457UL, null)]
    [InlineData("(123,457)", 123UL, 457UL, null)]
    [InlineData(" (123, 457) ", 123UL, 457UL, null)]
    [InlineData("(123,457,10)", 123UL, 457UL, 10)]
    [InlineData("18446744073709551615,1", ulong.MaxValue, 1UL, null)]
    [InlineData("(1,3,0)", 1UL, 3UL, 0)]
    [InlineData("(1,3,2147483647)", 1UL, 3UL, int.MaxValue)]
    public void ParseSeed_AcceptsReplayFormat(string value, ulong seed, ulong gamma, int? size)
    {
        Assert.Equal((seed, gamma, size), SeededPropertyAttribute.ParseSeed(value));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("123")]
    [InlineData("123,456")] // Catches: an even gamma, which FsCheck rejects only when the property runs.
    [InlineData("1,3,5,7")]
    [InlineData("-1,3")]
    [InlineData("1,3,-2")]
    [InlineData("1;3")]
    [InlineData("18446744073709551616,1")]
    [InlineData("((1,3))")]
    [InlineData("(1,3")]
    [InlineData("1,3)")]
    [InlineData("(1,3,2147483648)")] // Catches: a size FsCheck rejects (it converts UInt32 to Int32).
    public void ParseSeed_RejectsInvalid_NamingTheVariable(string value)
    {
        var e = Assert.Throws<InvalidOperationException>(() => SeededPropertyAttribute.ParseSeed(value));
        Assert.Contains(SeededPropertyAttribute.SeedVariable, e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Attribute_TakesReplayFromEnvironment()
    {
        Assert.Equal(
            SeededPropertyAttribute.FormatReplay(SeededPropertyAttribute.SeedFromEnvironment(SeededPropertyAttribute.ProcessEnvironment)),
            new SeededPropertyAttribute().Replay);
    }

    [Fact]
    public void Attribute_SettingsUnset_UsesFixedDefaults()
    {
        var attribute = new SeededPropertyAttribute(Settings());

        Assert.Equal(SeededPropertyAttribute.FormatReplay(Fixed), attribute.Replay);
        Assert.Equal(SeededPropertyAttribute.DefaultMaxTest, attribute.MaxTest);
    }

    [Theory]
    [InlineData("123,457", "(123,457)")]
    [InlineData("(123,457,10)", "(123,457,10)")]
    public void Attribute_SeedSet_ReachesReplay(string value, string expected)
    {
        Assert.Equal(expected, new SeededPropertyAttribute(Settings(SeededPropertyAttribute.SeedVariable, value)).Replay);
    }

    [Fact]
    public void Attribute_MaxTestSet_ReachesMaxTest()
    {
        Assert.Equal(7, new SeededPropertyAttribute(Settings(SeededPropertyAttribute.MaxTestVariable, "7")).MaxTest);
    }

    [Theory]
    [InlineData(SeededPropertyAttribute.SeedVariable, "1,2")]
    [InlineData(SeededPropertyAttribute.MaxTestVariable, "0")]
    public void Attribute_MalformedSetting_ThrowsNamingTheVariable(string variable, string value)
    {
        var e = Assert.Throws<InvalidOperationException>(() => new SeededPropertyAttribute(Settings(variable, value)));
        Assert.Contains(variable, e.Message, StringComparison.Ordinal);
    }

    // A unique variable name keeps these tests parallel-safe although the environment is process-wide.
    [Fact]
    public void ProcessEnvironment_ReadsTheRealEnvironment()
    {
        string name = UniqueVariableName();
        try
        {
            Environment.SetEnvironmentVariable(name, "set");
            Assert.Equal("set", SeededPropertyAttribute.ProcessEnvironment(name));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }

        Assert.Null(SeededPropertyAttribute.ProcessEnvironment(name));
    }

    // Catches: a default constructor wired to a reader other than the process environment.
    [Fact]
    public void DefaultAttribute_ReadsTheRealEnvironment()
    {
        string name = UniqueVariableName();
        try
        {
            Environment.SetEnvironmentVariable(name, "set");
            Assert.Equal("set", new SeededPropertyAttribute().Read(name));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    private static string UniqueVariableName()
    {
        return "GOENGINE_TEST_" + Guid.NewGuid().ToString("N");
    }

    // A settings source with one variable set; every other name reads as unset.
    private static Func<string, string?> Settings(string? variable = null, string? value = null)
    {
        return name => name == variable ? value : null;
    }

    private static List<string> Inputs((ulong Seed, ulong Gamma, int? Size) replay)
    {
        FSharpOption<int> size = replay.Size is int s ? FSharpOption<int>.Some(s) : FSharpOption<int>.None;
        Config config = Config.QuickThrowOnFailure
            .WithReplay(FSharpOption<Replay>.Some(new Replay(new Rnd(replay.Seed, replay.Gamma), size)))
            .WithMaxTest(SeededPropertyAttribute.MaxTestFromEnvironment(SeededPropertyAttribute.ProcessEnvironment))
            .WithQuietOnSuccess(true);

        List<string> inputs = [];
        Check.One(config, Prop.ForAll<int[]>(xs => inputs.Add(Format(xs))));
        return inputs;
    }

    private static string Format(int[] xs)
    {
        return string.Join(",", xs);
    }
}
