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

// Every 4x4 coloring through LoadedPositionCheck, with suicide forbidden and allowed. EXHAUSTIVE_4X4_LIMIT=n runs
// n codes spread evenly over the whole range (the first codes are mostly empty boards) and extrapolates the time.
public class Exhaustive4x4Tests(ITestOutputHelper output)
{
    private const string LimitVariable = "EXHAUSTIVE_4X4_LIMIT";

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
        int? limit = ParseLimit(Environment.GetEnvironmentVariable(LimitVariable), count);
        int runs = limit ?? count;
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
        if (limit is not null)
        {
            TimeSpan full = watch.Elapsed * ((double)count / runs);
            output.WriteLine($"Extrapolated to all {count} codes: {full:d\\.hh\\:mm\\:ss}.");
        }

        Assert.True(
            failures == 0,
            $"{failures} comparisons differ; first by code:\n"
            + string.Join("\n", kept.OrderBy(f => f.Code).Take(ReportedFailures).Select(f => f.Message)));
        if (limit is null)
        {
            Assert.Equal(LegalColorings, legal);
        }
    }

    // Null when the variable is unset; a malformed value throws, so a typo cannot silently start the full run.
    private static int? ParseLimit(string? value, int count)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int limit) && limit > 0 && limit <= count)
        {
            return limit;
        }

        throw new InvalidOperationException($"{LimitVariable} must be an integer from 1 to {count}, got '{value}'.");
    }
}
