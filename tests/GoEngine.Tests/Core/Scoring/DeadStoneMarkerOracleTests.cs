using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Core.Benson;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Scoring;

// The pass-alive guard against brute force: a chain marked alone is refused exactly when the opponent cannot
// capture it while its owner only passes. The oracle and the Reference share no code with Core.
public class DeadStoneMarkerOracleTests
{
    private static readonly PointState[] States = [PointState.Empty, PointState.Black, PointState.White];

    [Theory]
    [InlineData(3, 400)]
    [InlineData(4, 40)]
    public void SingleChain_IsRefusedExactlyWhenTheOracleCannotCaptureIt(int size, int samples)
    {
        Random random = new((int)SeededPropertyAttribute.Seed);
        RuleSet rules = RuleSet.CreateForTests(size);
        int legal = 0;
        int refused = 0;
        int accepted = 0;

        while (legal < samples)
        {
            PositionSnapshot position = new(
                size, [.. Enumerable.Range(0, size * size).Select(_ => States[random.Next(3)])], Color.Black, 0, 0, 0);
            IGoEngine engine;
            try
            {
                engine = new ReferenceEngineFactory().Load(rules, position);
            }
            catch (ArgumentException)
            {
                // A chain without liberties: no game reaches it.
                continue;
            }

            legal++;
            foreach (Color owner in new[] { Color.Black, Color.White })
            {
                PassAliveOracle oracle = PassAliveOracle.Analyze(position, owner);
                foreach (Point[] chain in Chains(engine, position, owner.ToPointState()))
                {
                    // The owner never plays, so a chain is captured whole: one stone's verdict is the chain's.
                    OracleVerdict verdict = oracle.Verdict(chain[0]);
                    if (verdict == OracleVerdict.Unknown)
                    {
                        continue;
                    }

                    Exception? error = Record.Exception(() => DeadStoneMarker.Validate(rules, position, chain));
                    bool isRefused = error is ArgumentException { ParamName: "deadStones" };
                    string where = $"{owner} chain at {chain[0]} in {Diagram.Format(position)}";
                    Assert.True(error is null || isRefused, $"{where}: {error}");
                    Assert.True(isRefused == (verdict == OracleVerdict.NotCapturable), $"{where}: oracle {verdict}, refused {isRefused}");
                    if (isRefused)
                    {
                        refused++;
                    }
                    else
                    {
                        accepted++;
                    }
                }
            }
        }

        // Catches: a sample in which every chain is accepted, or every chain refused.
        Assert.True(refused > 0 && accepted > 0, $"refused {refused}, accepted {accepted}");
    }

    private static IEnumerable<Point[]> Chains(IGoEngine engine, PositionSnapshot position, PointState color)
    {
        HashSet<Point> seen = [];
        foreach (Point p in BensonBoards.AllPoints(position.Size))
        {
            if (position[p] == color && !seen.Contains(p))
            {
                Point[] chain = BensonBoards.Sorted(engine.GetChain(p));
                seen.UnionWith(chain);
                yield return chain;
            }
        }
    }
}
