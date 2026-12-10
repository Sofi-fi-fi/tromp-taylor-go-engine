using System.Diagnostics;
using System.Globalization;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Shared;

// Timing for the Performance category of all three test projects. One source file linked into each test
// csproj (<Compile Include Link>) instead of a shared project: the test projects must not reference each
// other, and three copies would drift apart, so one threshold could silently mean different things.
internal static class Measurement
{
    public const string Trait = "Category";

    // Same value as TestCategory.Performance in GoEngine.Tests, which the other test projects cannot see.
    public const string Category = "Performance";

    public const string Collection = "Performance";

    public const string RunsVariable = "PERF_RUNS";

    public const int DefaultRuns = 7;

    // One Reference move on 9x9 takes ~15 us, far below timer and scheduler noise, so a sample repeats the
    // operation until it lasts at least this long.
    public static readonly TimeSpan MinSampleTime = TimeSpan.FromMilliseconds(5);

    public const int SamplesPerWarmupRound = 5;

    // Tiered compilation promotes a method after a 100 ms quiet period; 10 rounds of 5 samples of >= 5 ms
    // give >= 250 ms of warm-up before a steady state may be declared.
    public const int MinWarmupRounds = 10;

    public const int MaxWarmupRounds = 60;

    public const double WarmupTolerance = 0.05;

    public static Benchmark Operation(Action operation)
    {
        return new Benchmark(repetitions =>
        {
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < repetitions; i++)
            {
                operation();
            }

            return Stopwatch.GetTimestamp() - start;
        });
    }

    // prepare runs before every repetition, outside the timed region, e.g. to undo the previous repetition.
    public static Benchmark Operation<TState>(Func<TState> prepare, Action<TState> operation)
    {
        return new Benchmark(repetitions =>
        {
            long ticks = 0;
            for (int i = 0; i < repetitions; i++)
            {
                TState state = prepare();
                long start = Stopwatch.GetTimestamp();
                operation(state);
                ticks += Stopwatch.GetTimestamp() - start;
            }

            return ticks;
        });
    }

    public static Measured Measure(Action operation)
    {
        return Measure([Operation(operation)])[0];
    }

    public static Measured Measure<TState>(Func<TState> prepare, Action<TState> operation)
    {
        return Measure([Operation(prepare, operation)])[0];
    }

    // Each benchmark is warmed up first; then their samples alternate, so a change in machine load or clock speed
    // during the run (other processes share the CPU) hits all of them alike instead of skewing the ratio.
    public static Measured[] Measure(params Benchmark[] benchmarks)
    {
        int runs = ParseRuns(Environment.GetEnvironmentVariable(RunsVariable));
        (int Repetitions, int Rounds, bool Steady)[] warm = [.. benchmarks.Select(WarmUp)];
        double[][] samples = [.. benchmarks.Select(_ => new double[runs])];
        for (int run = 0; run < runs; run++)
        {
            // The starting benchmark rotates, so none is always sampled right after a collection of another's garbage.
            for (int k = 0; k < benchmarks.Length; k++)
            {
                int b = (run + k) % benchmarks.Length;

                // Garbage from earlier samples is collected outside the timed region; the operation's own still counts.
                GC.Collect();
                GC.WaitForPendingFinalizers();
                samples[b][run] = Microseconds(benchmarks[b].Sample(warm[b].Repetitions)) / warm[b].Repetitions;
            }
        }

        return [.. warm.Select((w, b) => new Measured(Median(samples[b]), w.Repetitions, w.Rounds, w.Steady, runs))];
    }

    public static void AssertRatioAtMost(ITestOutputHelper output, string label, Measured numerator, Measured denominator, double max)
    {
        double ratio = numerator.Median / denominator.Median;
        Check(output, Describe(label, numerator, denominator, ratio, "<=", max), ratio <= max);
    }

    public static void AssertRatioAtLeast(ITestOutputHelper output, string label, Measured numerator, Measured denominator, double min)
    {
        double ratio = numerator.Median / denominator.Median;
        Check(output, Describe(label, numerator, denominator, ratio, ">=", min), ratio >= min);
    }

    // An unparsable value throws instead of falling back, so a typo cannot silently run the default count.
    public static int ParseRuns(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultRuns;
        }

        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int runs) && runs > 0)
        {
            return runs;
        }

        throw new InvalidOperationException($"{RunsVariable} must be a positive integer, got '{value}'.");
    }

    public static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            throw new ArgumentException("The median of no values is undefined.", nameof(values));
        }

        double[] sorted = [.. values];
        Array.Sort(sorted);
        int middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
    }

    // Relative to the smaller value, so the check is symmetric in its arguments.
    public static bool Agree(double previous, double current, double tolerance)
    {
        return Math.Abs(current - previous) <= tolerance * Math.Min(previous, current);
    }

    public static string Describe(string label, Measured numerator, Measured denominator, double ratio, string relation, double threshold)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{label}: {numerator.Median:F3} us / {denominator.Median:F3} us = {ratio:F2} (threshold {relation} {threshold}); "
            + $"warm-up rounds {numerator.WarmupRounds}{Unsteady(numerator)} / {denominator.WarmupRounds}{Unsteady(denominator)}; "
            + $"repetitions {numerator.Repetitions} / {denominator.Repetitions}; runs {numerator.Runs}");
    }

    private static string Unsteady(Measured measured)
    {
        return measured.Steady ? "" : " (not steady)";
    }

    // Printed on success too, so a run on demand shows the measured ratios.
    private static void Check(ITestOutputHelper output, string description, bool passed)
    {
        output.WriteLine(description);
        if (!passed)
        {
            Assert.Fail(description);
        }
    }

    private static (int Repetitions, int Rounds, bool Steady) WarmUp(Benchmark benchmark)
    {
        int repetitions = 1;
        double? previous = null;
        int rounds = 0;
        bool steady = false;
        double[] round = new double[SamplesPerWarmupRound];
        while (rounds < MaxWarmupRounds && !steady)
        {
            long shortest = long.MaxValue;
            for (int i = 0; i < round.Length; i++)
            {
                long ticks = benchmark.Sample(repetitions);
                shortest = Math.Min(shortest, ticks);
                round[i] = Microseconds(ticks) / repetitions;
            }

            rounds++;
            double median = Median(round);
            steady = rounds >= MinWarmupRounds && previous is double p && Agree(p, median, WarmupTolerance);
            previous = median;

            // Recalibrated every round: the first rounds run unoptimised code and would leave samples too short.
            double shortestMicroseconds = Microseconds(shortest);
            double minMicroseconds = MinSampleTime.TotalMicroseconds;
            if (shortestMicroseconds < minMicroseconds)
            {
                repetitions = (int)Math.Min(int.MaxValue, Math.Ceiling(repetitions * 1.5 * minMicroseconds / Math.Max(shortestMicroseconds, 1)));
            }
        }

        return (repetitions, rounds, steady);
    }

    private static double Microseconds(long ticks)
    {
        return ticks * 1_000_000.0 / Stopwatch.Frequency;
    }
}

// Sample(repetitions) runs the operation that many times and returns the Stopwatch ticks of the timed region.
internal sealed record Benchmark(Func<int, long> Sample);

// Median is microseconds per operation.
internal sealed record Measured(double Median, int Repetitions, int WarmupRounds, bool Steady, int Runs);

// Performance tests run alone: parallel tests would compete for the CPU and distort the ratios.
[CollectionDefinition(Measurement.Collection, DisableParallelization = true)]
public sealed class PerformanceCollection
{
}
