using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Scoring;

public class DeadStoneMarkerTests
{
    private static readonly RuleSet Rules5 = RuleSet.CreateForTests(5, komi: 0.5m);

    // A Black stone inside White's territory.
    private static readonly string[] DeadStoneInTerritory =
    [
        "...O.",
        ".X.O.",
        "...O.",
        "OOOO.",
        ".....",
    ];

    private static readonly string[] TwoStoneChain =
    [
        "XX...",
        ".....",
        "..O..",
        ".....",
        ".....",
    ];

    private static readonly string[] ChainsOfBothColors =
    [
        "XXX.O",
        "X...O",
        "X.OOO",
        ".....",
        "XX.OO",
    ];

    private static readonly Point[][] ChainStones =
    [
        [new(0, 0), new(1, 0), new(2, 0), new(0, 1), new(0, 2)],
        [new(4, 0), new(4, 1), new(4, 2), new(3, 2), new(2, 2)],
        [new(0, 4), new(1, 4)],
        [new(3, 4), new(4, 4)],
    ];

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(5, 0)]
    [InlineData(0, 5)]
    public void PointOffTheBoard_Throws(int x, int y)
    {
        AssertRejected(TwoStoneChain, [new Point(x, y)], new Point(x, y));
    }

    [Fact]
    public void EmptyPoint_Throws()
    {
        AssertRejected(TwoStoneChain, [new Point(4, 4)], new Point(4, 4));
    }

    [Fact]
    public void PartOfAChain_Throws()
    {
        AssertRejected(TwoStoneChain, [new Point(1, 0)], new Point(1, 0));
    }

    public static TheoryData<int, int> EveryStoneOfEveryChain()
    {
        TheoryData<int, int> data = [];
        for (int chain = 0; chain < ChainStones.Length; chain++)
        {
            for (int omitted = 0; omitted < ChainStones[chain].Length; omitted++)
            {
                data.Add(chain, omitted);
            }
        }

        return data;
    }

    // Catches: a whole-chain check that looks at one representative stone, such as the union-find root.
    [Theory]
    [MemberData(nameof(EveryStoneOfEveryChain))]
    public void ChainMarkedWithoutOneStone_Throws(int chain, int omitted)
    {
        Point[] stones = ChainStones[chain];
        Point[] deadStones = [.. stones.Where((_, i) => i != omitted)];

        // Guard: the listed stones are the whole chain, so the full list is accepted.
        DeadStoneMarker.Score(Rules5, Diagram.Parse(ChainsOfBothColors), stones);

        ArgumentException error = Assert.Throws<ArgumentException>(
            "deadStones", () => DeadStoneMarker.Score(Rules5, Diagram.Parse(ChainsOfBothColors), deadStones));
        Assert.Contains(stones, p => error.Message.Contains($"({p.X}, {p.Y})", StringComparison.Ordinal));
    }

    [Fact]
    public void SeveralBadPoints_TheFirstIsNamed()
    {
        // Catches: a message naming the last bad point, or a check that stops at the first point.
        AssertRejected(
            TwoStoneChain,
            [new Point(0, 0), new Point(1, 0), new Point(3, 3), new Point(-1, 0)],
            new Point(3, 3));
    }

    [Fact]
    public void RulesOfAnotherSize_Throws()
    {
        PositionSnapshot position = Diagram.Parse(TwoStoneChain);

        Assert.Throws<ArgumentException>(
            "position", () => DeadStoneMarker.Score(RuleSet.CreateForTests(9), position, []));
    }

    [Fact]
    public void NullArgument_Throws()
    {
        PositionSnapshot position = Diagram.Parse(TwoStoneChain);

        Assert.Throws<ArgumentNullException>("rules", () => DeadStoneMarker.Score(null!, position, []));
        Assert.Throws<ArgumentNullException>("position", () => DeadStoneMarker.Score(Rules5, null!, []));
        Assert.Throws<ArgumentNullException>("deadStones", () => DeadStoneMarker.Score(Rules5, position, null!));
    }

    // Black 1 stone; White 7 stones + 9 empty on the right and bottom; the 8 empty points around X reach both.
    [Fact]
    public void EmptyCollection_GivesTheOrdinaryScore()
    {
        PositionSnapshot position = Diagram.Parse(DeadStoneInTerritory);

        ScoreResult score = DeadStoneMarker.Score(Rules5, position, []);

        Assert.Equal(new ScoreResult(1, 16, 8, 0.5m), score);
        Assert.Equal(new GoGameFactory().Load(Rules5, position).Score(), score);
    }

    [Fact]
    public void DeadStoneInTerritory_TurnsTheRegionToTheOtherColor()
    {
        ScoreResult score = DeadStoneMarker.Score(Rules5, Diagram.Parse(DeadStoneInTerritory), [new Point(1, 1)]);

        Assert.Equal(new ScoreResult(0, 25, 0, 0.5m), score);
    }

    [Fact]
    public void WholeBlackChain_IsRemoved()
    {
        ScoreResult score = DeadStoneMarker.Score(Rules5, Diagram.Parse(TwoStoneChain), [new Point(1, 0), new Point(0, 0)]);

        Assert.Equal(new ScoreResult(0, 25, 0, 0.5m), score);
    }

    [Fact]
    public void WholeWhiteChain_IsRemoved()
    {
        PositionSnapshot position = Diagram.Parse(
            "OO...",
            ".....",
            "..X..",
            ".....",
            ".....");

        ScoreResult score = DeadStoneMarker.Score(Rules5, position, [new Point(0, 0), new Point(1, 0)]);

        Assert.Equal(new ScoreResult(25, 0, 0, 0.5m), score);
    }

    // Two Black chains and one White chain marked; White's other 2 stones own the 23 empty points.
    [Fact]
    public void SeveralChainsOfBothColors_AreRemoved()
    {
        PositionSnapshot position = Diagram.Parse(
            "XX..O",
            ".....",
            "..O..",
            ".....",
            "X...O");

        ScoreResult score = DeadStoneMarker.Score(
            Rules5, position, [new Point(0, 0), new Point(1, 0), new Point(4, 0), new Point(0, 4)]);

        Assert.Equal(new ScoreResult(0, 25, 0, 0.5m), score);
    }

    [Fact]
    public void Duplicates_AreIgnored()
    {
        ScoreResult score = DeadStoneMarker.Score(
            Rules5, Diagram.Parse(TwoStoneChain), [new Point(0, 0), new Point(1, 0), new Point(0, 0), new Point(1, 0)]);

        Assert.Equal(new ScoreResult(0, 25, 0, 0.5m), score);
    }

    [Fact]
    public void SmallestBoard_IsScored()
    {
        ScoreResult score = DeadStoneMarker.Score(
            RuleSet.CreateForTests(2, komi: 0m), Diagram.Parse("X.", ".O"), [new Point(0, 0)]);

        Assert.Equal(new ScoreResult(0, 4, 0, 0m), score);
    }

    [Theory]
    [InlineData(3, 3, 0, 361)]
    [InlineData(15, 15, 361, 0)]
    public void LargestBoard_IsScored(int x, int y, int black, int white)
    {
        PointState[] coloring = new PointState[19 * 19];
        coloring[(3 * 19) + 3] = PointState.Black;
        coloring[(15 * 19) + 15] = PointState.White;
        PositionSnapshot position = new(19, coloring, Color.Black, 0, 0, 0);

        ScoreResult score = DeadStoneMarker.Score(RuleSet.Create(19), position, [new Point(x, y)]);

        Assert.Equal(new ScoreResult(black, white, 0, 7.5m), score);
    }

    [Fact]
    public void Score_DoesNotChangeTheSnapshot()
    {
        string[] rows = ["XX...", ".....", "..O..", ".....", "....."];
        PositionSnapshot position = Diagram.Parse(rows, Color.White, 1, 3, 2);

        DeadStoneMarker.Score(Rules5, position, [new Point(0, 0), new Point(1, 0)]);

        Assert.Equal(Diagram.Parse(rows, Color.White, 1, 3, 2), position);
    }

    private static void AssertRejected(string[] rows, Point[] deadStones, Point named)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(
            "deadStones", () => DeadStoneMarker.Score(Rules5, Diagram.Parse(rows), deadStones));
        Assert.Contains($"({named.X}, {named.Y})", error.Message);
    }
}
