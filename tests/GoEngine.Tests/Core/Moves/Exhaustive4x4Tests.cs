using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace GoEngine.Tests.Core.Moves;

// 4x4 colorings through LoadedPositionCheck, with suicide forbidden and allowed. The full range takes hours, so by
// default a sample of codes spread evenly over it (the first codes are mostly empty boards) runs and the time is
// extrapolated; EXHAUSTIVE_4X4_LIMIT=n sets the sample size, and EXHAUSTIVE_4X4_LIMIT=all runs every code.
public class Exhaustive4x4Tests(ITestOutputHelper output)
{
    private const string LimitVariable = "EXHAUSTIVE_4X4_LIMIT";

    private const string FullRange = "all";

    private const int DefaultSample = 20_000;

    private const int Size = 4;

    // The instructor's count in the feedback on the design.
    private const int LegalColorings = 24_318_165;

    private const int ReportedFailures = 5;

    // Failures kept for the report; the rest are only counted.
    private const int KeptFailures = 100;

    [Fact]
    [Trait(TestCategory.Name, TestCategory.Exhaustive)]
    public void EveryMoveOnEveryLegalColoring_MatchesReference()
    {
        int count = ColoringEnumeration.Count(Size);
        (int runs, bool full) = ParseLimit(Environment.GetEnvironmentVariable(LimitVariable), count);
        RuleSet forbidden = RuleSet.CreateForTests(Size, allowSuicide: false);
        RuleSet allowed = RuleSet.CreateForTests(Size, allowSuicide: true);
        ConcurrentBag<(int Code, string Message)> kept = [];
        int failures = 0;
        long legal = 0;
        Stopwatch watch = Stopwatch.StartNew();

        Parallel.ForEach(
            Partitioner.Create(0, runs),
            () => (Reference: new ReferenceEngineFactory(), Core: new GoGameFactory(), Coloring: new PointState[Size * Size], Legal: 0L),
            (range, _, worker) =>
            {
                for (int k = range.Item1; k < range.Item2; k++)
                {
                    // Spread over the range: k * count / runs, so without a limit every code once.
                    int code = (int)((long)k * count / runs);
                    ColoringEnumeration.Decode(code, worker.Coloring);
                    PositionSnapshot position = new(Size, worker.Coloring, Color.Black, 0, 0, 0);
                    foreach (RuleSet rules in new[] { forbidden, allowed })
                    {
                        try
                        {
                            if (LoadedPositionCheck.Compare(worker.Reference, worker.Core, rules, position) && rules == forbidden)
                            {
                                worker.Legal++;
                            }
                        }
                        catch (XunitException e)
                        {
                            if (Interlocked.Increment(ref failures) <= KeptFailures)
                            {
                                kept.Add((code, $"AllowSuicide={rules.AllowSuicide}: {e.Message}"));
                            }
                        }
                    }
                }

                return worker;
            },
            worker => Interlocked.Add(ref legal, worker.Legal));

        watch.Stop();
        output.WriteLine($"{runs} of {count} codes, {legal} legal colorings, {watch.Elapsed.TotalSeconds:F1} s on {Environment.ProcessorCount} logical cores.");
        if (!full)
        {
            TimeSpan extrapolated = watch.Elapsed * ((double)count / runs);
            output.WriteLine($"A sample, not the full range: extrapolated to all {count} codes {extrapolated:d\\.hh\\:mm\\:ss}. "
                + $"Set {LimitVariable}={FullRange} to run every code.");
        }

        Assert.True(
            failures == 0,
            $"{failures} comparisons differ; first by code:\n"
            + string.Join("\n", kept.OrderBy(f => f.Code).Take(ReportedFailures).Select(f => f.Message)));
        if (full)
        {
            Assert.Equal(LegalColorings, legal);
        }
    }

    [Theory]
    [InlineData(null, DefaultSample, false)]
    [InlineData("", DefaultSample, false)]
    [InlineData("2000", 2000, false)]
    [InlineData("43046721", 43046721, false)]
    [InlineData(FullRange, 43046721, true)]
    public void ParseLimit_AcceptsUnsetNumberAndAll(string? value, int runs, bool full)
    {
        Assert.Equal((runs, full), ParseLimit(value, ColoringEnumeration.Count(Size)));
    }

    [Theory]
    [InlineData("2k")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData(" 2000")]
    [InlineData("43046722")]
    [InlineData("ALL")]
    public void ParseLimit_MalformedValue_Throws(string value)
    {
        Assert.Throws<InvalidOperationException>(() => ParseLimit(value, ColoringEnumeration.Count(Size)));
    }

    // Unset runs the default sample; a malformed value throws, so a typo can neither start the full run nor
    // silently run the default.
    private static (int Runs, bool Full) ParseLimit(string? value, int count)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return (DefaultSample, false);
        }

        if (value == FullRange)
        {
            return (count, true);
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int limit) && limit > 0 && limit <= count)
        {
            return (limit, false);
        }

        throw new InvalidOperationException($"{LimitVariable} must be '{FullRange}' or an integer from 1 to {count}, got '{value}'.");
    }
}
