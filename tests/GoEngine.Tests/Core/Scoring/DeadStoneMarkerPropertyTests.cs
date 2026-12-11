using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Tests.Core.Superko;
using GoEngine.Tests.Scenarios;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Scoring;

// A random game through Core and a seed that picks which of its chains are marked dead, each with probability 1/2.
public sealed record DeadStoneCase(RandomGame Game, int MarkSeed);

// Design §5 marking rows: scoring with marked chains equals scoring the board with them physically removed.
public class DeadStoneMarkerPropertyTests
{
    private const int MaxSize = 9;

    [SeededProperty]
    public Property Score_EqualsReferenceOnTheClearedBoard()
    {
        return Prop.ForAll(Cases(), generated =>
        {
            Marked marked = Build(generated);
            PositionSnapshot cleared = Cleared(marked.Position, marked.DeadStones);

            // The Reference shares no scoring or chain code with Core, and never sees the marking.
            ScoreResult expected = new ReferenceEngineFactory().Load(marked.Rules, cleared).Score();
            Assert.Equal(expected, DeadStoneMarker.Score(marked.Rules, marked.Position, marked.DeadStones));
        });
    }

    // SC1.
    [SeededProperty]
    public Property Score_AreasAndNeutralCoverTheBoard()
    {
        return Prop.ForAll(Cases(), generated =>
        {
            Marked marked = Build(generated);
            ScoreResult score = DeadStoneMarker.Score(marked.Rules, marked.Position, marked.DeadStones);
            Assert.Equal(marked.Position.Size * marked.Position.Size, score.BlackArea + score.WhiteArea + score.NeutralPoints);
        });
    }

    [SeededProperty]
    public Property Symmetry_GivesTheSameScore()
    {
        return Prop.ForAll(Cases(), generated =>
        {
            Marked marked = Build(generated);
            ScoreResult expected = DeadStoneMarker.Score(marked.Rules, marked.Position, marked.DeadStones);
            int size = marked.Position.Size;
            foreach (BoardSymmetry symmetry in BoardSymmetry.All)
            {
                Point[] dead = [.. marked.DeadStones.Select(p => symmetry.Apply(p, size))];
                Assert.Equal(expected, DeadStoneMarker.Score(marked.Rules, symmetry.Apply(marked.Position), dead));
            }
        });
    }

    [SeededProperty]
    public Property ColorSwap_SwapsTheAreas()
    {
        return Prop.ForAll(Cases(), generated =>
        {
            Marked marked = Build(generated);
            ScoreResult score = DeadStoneMarker.Score(marked.Rules, marked.Position, marked.DeadStones);
            ScoreResult swapped = DeadStoneMarker.Score(marked.Rules, ColorSwap.Apply(marked.Position), marked.DeadStones);
            Assert.Equal(new ScoreResult(score.WhiteArea, score.BlackArea, score.NeutralPoints, score.Komi), swapped);
        });
    }

    // Same seed and count as the properties.
    [Fact]
    public void Cases_MarkChainsOfBothColorsFromGamesUnderBothSuicideRules()
    {
        // Catches: a generator whose markings are always empty or one-colored, which makes the properties vacuous.
        Rnd seed = new(SeededPropertyAttribute.Seed, SeededPropertyAttribute.Gamma);
        HashSet<(bool AllowSuicide, PointState Color)> seen = [];
        foreach (DeadStoneCase generated in Cases().Generator.Sample(50, seed, SeededPropertyAttribute.DefaultMaxTest))
        {
            Marked marked = Build(generated);
            foreach (Point p in marked.DeadStones)
            {
                seen.Add((generated.Game.AllowSuicide, marked.Position[p]));
            }
        }

        Assert.Equal(4, seen.Count);
    }

    private static Arbitrary<DeadStoneCase> Cases()
    {
        return Arb.From(
            from game in RandomGames.Games(MaxSize)
            from seed in Gen.Choose(0, int.MaxValue - 1)
            select new DeadStoneCase(game, seed));
    }

    private static Marked Build(DeadStoneCase generated)
    {
        RandomGame game = generated.Game;
        GoGame core = RandomGames.StartCore(game, ZobristTable.Default);
        foreach (EngineAction action in game.Actions)
        {
            RandomGames.Apply(core, action);
        }

        PositionSnapshot position = core.Snapshot();

        // Only chains Benson does not find pass-alive, since marking one is refused; the refusal itself is
        // checked against the brute-force oracle in DeadStoneMarkerOracleTests.
        HashSet<Point> passAlive =
        [
            .. BensonAnalyzer.PassAliveStones(position, Color.Black),
            .. BensonAnalyzer.PassAliveStones(position, Color.White),
        ];
        Random random = new(generated.MarkSeed);
        HashSet<Point> seen = [];
        List<Point> dead = [];
        for (int i = 0; i < game.Size * game.Size; i++)
        {
            Point p = new(i % game.Size, i / game.Size);
            if (position[p] == PointState.Empty || seen.Contains(p))
            {
                continue;
            }

            IReadOnlySet<Point> chain = core.GetChain(p);
            seen.UnionWith(chain);
            if (random.Next(2) == 0 && !passAlive.Contains(p))
            {
                dead.AddRange(chain);
            }
        }

        // Suicide forbidden: a non-empty marking is refused otherwise. Games under both rules still supply positions.
        return new Marked(RuleSet.CreateForTests(game.Size), position, dead);
    }

    private static PositionSnapshot Cleared(PositionSnapshot position, IReadOnlyCollection<Point> dead)
    {
        int size = position.Size;
        PointState[] coloring = [.. Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size))
            .Select(p => dead.Contains(p) ? PointState.Empty : position[p])];
        return new PositionSnapshot(
            size, coloring, position.ToMove, position.ConsecutivePasses, position.BlackStonesRemoved, position.WhiteStonesRemoved);
    }

    private sealed record Marked(RuleSet Rules, PositionSnapshot Position, IReadOnlyCollection<Point> DeadStones);
}
