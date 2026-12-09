using System.Diagnostics;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Core.Benson;

// Design §5: a chain Benson marks pass-alive cannot be captured by any sequence of opponent moves. Benson's
// theorem makes this an exact characterization, so the converse is checked too: every chain the oracle cannot
// capture is marked. A chain whose search hit the budget proves nothing either way; it is only counted.
public class BensonOracleTests(ITestOutputHelper output)
{
    // 3x3 colorings without a liberty-less chain, as in Exhaustive3x3Tests.
    private const int LegalColorings3x3 = 12675;

    private const int Samples4x4 = 20000;

    private static readonly PointState[] States = [PointState.Empty, PointState.Black, PointState.White];

    [Fact]
    public void Every3x3Coloring_PassAliveExactlyWhenOracleCannotCapture()
    {
        const int size = 3;
        Tally tally = new();
        PointState[] coloring = new PointState[size * size];
        int legal = 0;
        Stopwatch watch = Stopwatch.StartNew();

        for (int code = 0; code < 19683; code++)
        {
            for (int i = 0, rest = code; i < coloring.Length; i++, rest /= 3)
            {
                coloring[i] = States[rest % 3];
            }

            if (Check(new PositionSnapshot(size, coloring, Color.Black, 0, 0, 0), tally))
            {
                legal++;
            }
        }

        Report("3x3, every legal coloring", legal, tally, watch);
        Assert.Equal(LegalColorings3x3, legal);

        // Catches: a vacuous run in which Benson never marks anything.
        Assert.True(tally.PassAlive > 0);
    }

    [Fact]
    [Trait(TestCategory.Name, TestCategory.Exhaustive)]
    public void Sampled4x4Colorings_PassAliveExactlyWhenOracleCannotCapture()
    {
        // All 3^16 colorings would take days with the oracle, so a fixed-seed sample of legal ones.
        const int size = 4;
        Random random = new((int)SeededPropertyAttribute.Seed);
        Tally tally = new();
        PointState[] coloring = new PointState[size * size];
        int legal = 0;
        Stopwatch watch = Stopwatch.StartNew();

        while (legal < Samples4x4)
        {
            for (int i = 0; i < coloring.Length; i++)
            {
                coloring[i] = States[random.Next(3)];
            }

            if (Check(new PositionSnapshot(size, coloring, Color.Black, 0, 0, 0), tally))
            {
                legal++;
            }
        }

        Report("4x4, fixed-seed sample of legal colorings", legal, tally, watch);
        Assert.True(tally.PassAlive > 0);
    }

    // Checks both colors of a legal position; false for a coloring with a liberty-less chain, which no game reaches.
    private static bool Check(PositionSnapshot position, Tally tally)
    {
        IGoEngine reference;
        try
        {
            reference = new ReferenceEngineFactory().Load(RuleSet.CreateForTests(position.Size), position);
        }
        catch (ArgumentException)
        {
            return false;
        }

        foreach (Color color in new[] { Color.Black, Color.White })
        {
            IReadOnlySet<Point> passAlive = BensonAnalyzer.PassAliveStones(position, color);
            PassAliveOracle oracle = PassAliveOracle.Analyze(position, color);
            foreach (Point stone in passAlive)
            {
                OracleVerdict verdict = oracle.Verdict(stone);
                Assert.True(
                    verdict == OracleVerdict.NotCapturable,
                    $"{color} {stone} is pass-alive by Benson but {verdict} by the oracle on {Diagram.Format(position)}.");
            }

            foreach (IReadOnlySet<Point> chain in Chains(reference, position, color))
            {
                Point stone = chain.First();
                if (passAlive.Contains(stone))
                {
                    tally.PassAlive++;
                }
                else if (oracle.Verdict(stone) == OracleVerdict.Unknown)
                {
                    tally.Unknown++;
                }
                else
                {
                    Assert.True(
                        oracle.Verdict(stone) == OracleVerdict.Capturable,
                        $"{color} {stone} is not capturable by the oracle but not pass-alive by Benson on {Diagram.Format(position)}.");
                }
            }
        }

        return true;
    }

    private static List<IReadOnlySet<Point>> Chains(IGoEngine reference, PositionSnapshot position, Color color)
    {
        PointState own = color.ToPointState();
        List<IReadOnlySet<Point>> chains = [];
        HashSet<Point> seen = [];
        for (int i = 0; i < position.Size * position.Size; i++)
        {
            Point p = new(i % position.Size, i / position.Size);
            if (position[p] == own && !seen.Contains(p))
            {
                IReadOnlySet<Point> chain = reference.GetChain(p);
                seen.UnionWith(chain);
                chains.Add(chain);
            }
        }

        return chains;
    }

    private void Report(string what, int positions, Tally tally, Stopwatch watch)
    {
        output.WriteLine(
            $"{what}: {positions} positions x 2 colors in {watch.Elapsed.TotalSeconds:F1} s; pass-alive chains " +
            $"{tally.PassAlive}; chains with the oracle budget hit {tally.Unknown}.");
    }

    private sealed class Tally
    {
        public int PassAlive { get; set; }

        public int Unknown { get; set; }
    }
}
