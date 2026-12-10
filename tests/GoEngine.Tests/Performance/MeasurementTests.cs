using GoEngine.Tests.Shared;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace GoEngine.Tests.Performance;

// Pure parts of the shared helper; fast suite, no timing.
public class MeasurementTests
{
    [Theory]
    [InlineData(new[] { 5.0 }, 5.0)]
    [InlineData(new[] { 3.0, 1.0, 2.0 }, 2.0)]
    [InlineData(new[] { 9.0, 1.0, 1.0, 1.0, 9.0, 9.0, 5.0 }, 5.0)]
    public void Median_OddCount_IsTheMiddleValue(double[] values, double expected)
    {
        Assert.Equal(expected, Measurement.Median(values));
    }

    [Theory]
    [InlineData(new[] { 1.0, 2.0 }, 1.5)]
    [InlineData(new[] { 4.0, 1.0, 3.0, 2.0 }, 2.5)]
    [InlineData(new[] { 7.0, 7.0, 1.0, 100.0 }, 7.0)]
    public void Median_EvenCount_IsTheMeanOfTheTwoMiddleValues(double[] values, double expected)
    {
        Assert.Equal(expected, Measurement.Median(values));
    }

    [Fact]
    public void Median_LeavesTheInputUnsorted()
    {
        double[] values = [3.0, 1.0, 2.0];

        Measurement.Median(values);

        Assert.Equal([3.0, 1.0, 2.0], values);
    }

    [Fact]
    public void Median_Empty_Throws()
    {
        Assert.Throws<ArgumentException>(() => Measurement.Median([]));
    }

    [Theory]
    [InlineData(null, Measurement.DefaultRuns)]
    [InlineData("", Measurement.DefaultRuns)]
    [InlineData(" ", Measurement.DefaultRuns)]
    [InlineData("1", 1)]
    [InlineData("15", 15)]
    public void ParseRuns_AcceptsUnsetOrPositive(string? value, int expected)
    {
        Assert.Equal(expected, Measurement.ParseRuns(value));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-7")]
    [InlineData("seven")]
    [InlineData("7.5")]
    [InlineData("1e3")]
    [InlineData("99999999999")]
    public void ParseRuns_RejectsInvalid_NamingTheVariable(string value)
    {
        var e = Assert.Throws<InvalidOperationException>(() => Measurement.ParseRuns(value));
        Assert.Contains(Measurement.RunsVariable, e.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(100.0, 105.0, true)]
    [InlineData(105.0, 100.0, true)]
    [InlineData(100.0, 106.0, false)]
    [InlineData(106.0, 100.0, false)]
    public void Agree_IsRelativeToTheSmallerValue(double previous, double current, bool expected)
    {
        Assert.Equal(expected, Measurement.Agree(previous, current, 0.05));
    }

    [Theory]
    [InlineData(1000L, 250L, 750L, 0.25)]
    [InlineData(1000L, 0L, 1000L, 0.0)]
    [InlineData(0L, 0L, 0L, 0.0)]
    [InlineData(1000L, 1200L, 0L, 1.0)] // Catches: pause clock and Stopwatch disagreeing by a few ticks.
    public void Timing_SubtractsPausesAndReportsTheirShare(long elapsed, long paused, long without, double share)
    {
        Timing timing = new(elapsed, paused);

        Assert.Equal(without, timing.WithoutPauses);
        Assert.Equal(share, timing.PauseShare);
    }

    [Fact]
    public void AssertRatioAtMost_Exceeded_FailsPrintingMediansRatioThresholdRoundsAndPauseShare()
    {
        Measured large = new(30.0, 100, 12, true, 7, 0.25);
        Measured small = new(10.0, 400, 15, false, 7, 0.031);
        var output = new Lines();

        var e = Assert.Throws<FailException>(() => Measurement.AssertRatioAtMost(output, "t(19)/t(9)", large, small, 2));

        Assert.Equal(
            "t(19)/t(9): 30.000 us / 10.000 us = 3.00 (threshold <= 2); warm-up rounds 12 / 15 (not steady); repetitions 100 / 400; runs 7; "
            + "GC pause share 25% / 3% (excluded from the medians)",
            e.Message);
        Assert.Equal([e.Message], output.Written);
    }

    [Fact]
    public void AssertRatioAtMost_Within_PassesAndPrints()
    {
        var output = new Lines();

        Measurement.AssertRatioAtMost(output, "r", new(20.0, 1, 10, true, 7), new(10.0, 1, 10, true, 7), 2);

        Assert.Single(output.Written);
    }

    [Fact]
    public void AssertRatioAtLeast_Below_Fails()
    {
        var e = Assert.Throws<FailException>(
            () => Measurement.AssertRatioAtLeast(new Lines(), "Reference/Core", new(90.0, 1, 10, true, 7), new(10.0, 1, 10, true, 7), 10));

        Assert.Contains("= 9.00 (threshold >= 10)", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AssertRatioAtLeast_AtThreshold_Passes()
    {
        Measurement.AssertRatioAtLeast(new Lines(), "r", new(100.0, 1, 10, true, 7), new(10.0, 1, 10, true, 7), 10);
    }

    // Takes ~0.3 s of warm-up; checks only counts, never time, so it is deterministic enough for the fast suite.
    [Fact]
    public void Measure_ShortOperation_RepeatsItWithinOneSample()
    {
        Measured measured = Measurement.Measure(() => { });

        Assert.True(measured.Repetitions > 1);
        Assert.InRange(measured.WarmupRounds, Measurement.MinWarmupRounds, Measurement.MaxWarmupRounds);
        Assert.Equal(Measurement.ParseRuns(Environment.GetEnvironmentVariable(Measurement.RunsVariable)), measured.Runs);
    }

    [Fact]
    public void Measure_WithPrepare_PreparesEveryRepetition()
    {
        int prepared = 0;
        int operated = 0;

        Measurement.Measure(() => prepared++, _ => operated++);

        Assert.Equal(prepared, operated);
    }

    private sealed class Lines : ITestOutputHelper
    {
        public List<string> Written { get; } = [];

        public void WriteLine(string message)
        {
            Written.Add(message);
        }

        public void WriteLine(string format, params object[] args)
        {
            Written.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, format, args));
        }
    }
}
