using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;
using static GoEngine.Tests.Core.Benson.BensonBoards;

namespace GoEngine.Tests.Core.Benson;

// A position from random play through the Reference, rebuilt from its size and seed so a failure reproduces.
public sealed record RandomPosition(int Size, int Seed)
{
    public PositionSnapshot Build()
    {
        return RandomPlay(Seed, Size);
    }
}

// Design §5: the result does not depend on the order chains are examined in and is invariant under the board
// symmetries; color swap is checked as well.
public class BensonPropertyTests
{
    private const int MaxSize = 9;

    private const int ShuffledOrders = 5;

    private static readonly Color[] Colors = [Color.Black, Color.White];

    [SeededProperty]
    public Property ChainOrder_DoesNotChangeTheResult()
    {
        return Prop.ForAll(Positions(), generated =>
        {
            PositionSnapshot position = generated.Build();
            foreach (Color color in Colors)
            {
                Point[] expected = Sorted(BensonAnalyzer.PassAliveStones(position, color));
                Assert.Equal(expected, Sorted(BensonAnalyzer.Analyze(position, color, roots => [.. Enumerable.Reverse(roots)]).Stones));
                for (int k = 0; k < ShuffledOrders; k++)
                {
                    Random random = new(HashCode.Combine(generated.Seed, k));
                    BensonAnalysis shuffled = BensonAnalyzer.Analyze(position, color, roots => [.. roots.OrderBy(_ => random.Next())]);
                    Assert.Equal(expected, Sorted(shuffled.Stones));
                }
            }

            return true.ToProperty();
        });
    }

    [SeededProperty]
    public Property Symmetry_TransformsTheResult()
    {
        return Prop.ForAll(Positions(), generated =>
        {
            PositionSnapshot position = generated.Build();
            foreach (Color color in Colors)
            {
                IReadOnlySet<Point> original = BensonAnalyzer.PassAliveStones(position, color);
                for (int symmetry = 0; symmetry < SymmetryCount; symmetry++)
                {
                    Point[] expected = Sorted(original.Select(p => Transform(symmetry, position.Size, p)));
                    Assert.Equal(expected, Sorted(BensonAnalyzer.PassAliveStones(Transform(symmetry, position), color)));
                }
            }

            return true.ToProperty();
        });
    }

    [SeededProperty]
    public Property ColorSwap_GivesTheSameStonesForTheSwappedColor()
    {
        return Prop.ForAll(Positions(), generated =>
        {
            PositionSnapshot position = generated.Build();
            foreach (Color color in Colors)
            {
                Assert.Equal(
                    Sorted(BensonAnalyzer.PassAliveStones(position, color)),
                    Sorted(BensonAnalyzer.PassAliveStones(SwapColors(position), color.Opposite())));
            }

            return true.ToProperty();
        });
    }

    // Each iteration examines every chain and region still present at most once, and every iteration but the
    // last removes a chain (a region goes only with a chain it borders), so iterations <= chains + 1 and
    // examinations <= (chains + regions) * iterations: linear in the board per iteration.
    [SeededProperty]
    public Property Work_StaysWithinBound()
    {
        return Prop.ForAll(Positions(), generated =>
        {
            PositionSnapshot position = generated.Build();
            foreach (Color color in Colors)
            {
                BensonAnalysis analysis = BensonAnalyzer.Analyze(position, color, roots => roots);
                Assert.InRange(analysis.Iterations, 1, analysis.Chains + 1);
                Assert.InRange(analysis.Examinations, 0, (analysis.Chains + analysis.Regions) * analysis.Iterations);
            }

            return true.ToProperty();
        });
    }

    [Fact]
    public void RandomPositions_IncludePassAliveChainsAndCascades()
    {
        // Catches: a generator whose positions make every property above vacuous.
        int withPassAlive = 0;
        int withCascade = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            PositionSnapshot position = RandomPlay(seed, RuleSet.MinTestSize + (seed % (MaxSize - 1)));
            foreach (Color color in Colors)
            {
                BensonAnalysis analysis = BensonAnalyzer.Analyze(position, color, roots => roots);
                withPassAlive += analysis.Stones.Count > 0 ? 1 : 0;

                // Three iterations: a chain removed only after an earlier removal took one of its regions.
                withCascade += analysis.Iterations >= 3 ? 1 : 0;
            }
        }

        Assert.True(withPassAlive > 0);
        Assert.True(withCascade > 0);
    }

    private static Arbitrary<RandomPosition> Positions()
    {
        return Arb.From(
            from size in Gen.Choose(RuleSet.MinTestSize, MaxSize)
            from seed in Gen.Choose(0, int.MaxValue - 1)
            select new RandomPosition(size, seed));
    }
}
