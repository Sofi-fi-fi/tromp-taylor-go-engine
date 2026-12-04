using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Scenarios;

public abstract class ChainContractTests : EngineContractTests
{
    // Comment 3.
    [Fact]
    public void EmptyPoint_HasEmptyChainAndNoLiberties()
    {
        IGoEngine engine = Load(
            "...",
            ".X.",
            "...");

        Assert.Empty(engine.GetChain(new Point(0, 0)));
        Assert.Empty(engine.GetLiberties(new Point(0, 0)));
    }

    // Comment 3.
    [Theory]
    [InlineData(2, 2, new[] { 2, 1, 1, 2, 3, 2, 2, 3 })]
    [InlineData(2, 0, new[] { 1, 0, 3, 0, 2, 1 })]
    [InlineData(0, 0, new[] { 1, 0, 0, 1 })]
    public void SingleStone_LibertiesAreOnBoardNeighbours(int x, int y, int[] liberties)
    {
        char[][] rows = [.. Enumerable.Range(0, 5).Select(_ => ".....".ToCharArray())];
        rows[y][x] = 'X';
        IGoEngine engine = Load([.. rows.Select(r => new string(r))]);

        AssertPoints([new Point(x, y)], engine.GetChain(new Point(x, y)));
        AssertPoints(Points(liberties), engine.GetLiberties(new Point(x, y)));
    }

    // Rule 3 and comment 3.
    [Fact]
    public void OrthogonalNeighbours_FormOneChain()
    {
        IGoEngine engine = Load(
            ".....",
            ".XX..",
            "..X..",
            ".....",
            ".....");

        AssertPoints([new(1, 1), new(2, 1), new(2, 2)], engine.GetChain(new Point(1, 1)));
        AssertPoints(
            [new(1, 0), new(2, 0), new(0, 1), new(3, 1), new(1, 2), new(3, 2), new(2, 3)],
            engine.GetLiberties(new Point(1, 1)));
    }

    // Rule 3.
    [Fact]
    public void DiagonalNeighbours_AreSeparateChains()
    {
        IGoEngine engine = Load(
            "....",
            ".X..",
            "..X.",
            "....");

        AssertPoints([new(1, 1)], engine.GetChain(new Point(1, 1)));
        AssertPoints([new(2, 2)], engine.GetChain(new Point(2, 2)));
        AssertPoints([new(1, 0), new(0, 1), new(2, 1), new(1, 2)], engine.GetLiberties(new Point(1, 1)));
    }

    // Comment 3.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    public void AnyStoneOfChain_GivesSameChainAndLiberties(int x, int y)
    {
        IGoEngine engine = Load(
            "XX.",
            ".X.",
            "...");

        AssertPoints([new(0, 0), new(1, 0), new(1, 1)], engine.GetChain(new Point(x, y)));
        AssertPoints([new(2, 0), new(0, 1), new(2, 1), new(1, 2)], engine.GetLiberties(new Point(x, y)));
    }

    // Comment 3.
    [Fact]
    public void SharedLiberty_IsCountedOnce()
    {
        IGoEngine engine = Load(
            ".X..",
            ".XX.",
            "....",
            "....");

        IReadOnlySet<Point> liberties = engine.GetLiberties(new Point(1, 0));

        Assert.Equal(6, liberties.Count);
        AssertPoints([new(0, 0), new(2, 0), new(0, 1), new(3, 1), new(1, 2), new(2, 2)], liberties);
    }

    // Rule 3 and comment 3.
    [Fact]
    public void AdjacentOpponentStones_AreNeitherMembersNorLiberties()
    {
        IGoEngine engine = Load(
            ".O.",
            "OXO",
            "...");

        AssertPoints([new(1, 1)], engine.GetChain(new Point(1, 1)));
        AssertPoints([new(1, 2)], engine.GetLiberties(new Point(1, 1)));
        AssertPoints([new(1, 0)], engine.GetChain(new Point(1, 0)));
        AssertPoints([new(0, 0), new(2, 0)], engine.GetLiberties(new Point(1, 0)));
    }

    // Rule 3.
    [Fact]
    public void SameColourChainsSeparatedByEmptyPoint_StaySeparate()
    {
        IGoEngine engine = Load(
            "X.X",
            "...",
            "...");

        AssertPoints([new(0, 0)], engine.GetChain(new Point(0, 0)));
        AssertPoints([new(2, 0)], engine.GetChain(new Point(2, 0)));
        AssertPoints([new(1, 0), new(0, 1)], engine.GetLiberties(new Point(0, 0)));
    }

    // Comment 3.
    [Fact]
    public void ChainAroundEye_EyeIsLiberty()
    {
        IGoEngine engine = Load(
            "XXX..",
            "X.X..",
            "XXX..",
            ".....",
            ".....");

        AssertPoints(
            [new(0, 0), new(1, 0), new(2, 0), new(0, 1), new(2, 1), new(0, 2), new(1, 2), new(2, 2)],
            engine.GetChain(new Point(1, 2)));
        AssertPoints(
            [new(3, 0), new(1, 1), new(3, 1), new(3, 2), new(0, 3), new(1, 3), new(2, 3)],
            engine.GetLiberties(new Point(1, 2)));
    }

    // Comment 3.
    [Fact]
    public void WhiteChain_BehavesLikeBlack()
    {
        IGoEngine engine = Load(
            ".....",
            ".OO..",
            ".XO..",
            ".....",
            ".....");

        AssertPoints([new(1, 1), new(2, 1), new(2, 2)], engine.GetChain(new Point(2, 2)));
        AssertPoints(
            [new(1, 0), new(2, 0), new(0, 1), new(3, 1), new(3, 2), new(2, 3)],
            engine.GetLiberties(new Point(2, 2)));
    }

    // Rule 3.
    [Fact]
    public void LargestBoard_AllBlackButOnePoint_ChainCoversBoard()
    {
        string[] rows = [.. Enumerable.Repeat(new string('X', 19), 19)];
        rows[9] = new string('X', 9) + "." + new string('X', 9);
        IGoEngine engine = Load(rows);

        IReadOnlySet<Point> chain = engine.GetChain(new Point(0, 0));

        Assert.Equal(360, chain.Count);
        Assert.DoesNotContain(new Point(9, 9), chain);
        AssertPoints([new(9, 9)], engine.GetLiberties(new Point(18, 18)));
    }

    // Comment 3.
    [Fact]
    public void SmallestBoard_SingleStone()
    {
        IGoEngine engine = Load(
            "X.",
            "..");

        AssertPoints([new(0, 0)], engine.GetChain(new Point(0, 0)));
        AssertPoints([new(1, 0), new(0, 1)], engine.GetLiberties(new Point(0, 0)));
    }

    // Rule 1.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(3, 0)]
    [InlineData(0, 3)]
    public void GetChain_PointOutsideBoard_Throws(int x, int y)
    {
        IGoEngine engine = Load(
            "X..",
            "...",
            "...");

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.GetChain(new Point(x, y)));
    }

    // Rule 1.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(3, 0)]
    [InlineData(0, 3)]
    public void GetLiberties_PointOutsideBoard_Throws(int x, int y)
    {
        IGoEngine engine = Load(
            "X..",
            "...",
            "...");

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.GetLiberties(new Point(x, y)));
    }

    // Rule 2.
    [Fact]
    public void Snapshot_AfterLoading_EqualsLoadedPosition()
    {
        PositionSnapshot position = Diagram.Parse(
            [
                "XO.",
                ".X.",
                "..O",
            ],
            Color.White,
            consecutivePasses: 1,
            blackStonesRemoved: 3,
            whiteStonesRemoved: 2);
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(3), position);

        Assert.Equal(position, engine.Snapshot());
    }

    // Rule 1.
    [Fact]
    public void Loading_SizeDifferentFromRules_Throws()
    {
        PositionSnapshot position = Diagram.Parse(
            "....",
            "....",
            "....",
            "....");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => CreateEngine(RuleSet.CreateForTests(3), position));

        Assert.Equal("position", ex.ParamName);
    }

    // Comment 4.
    [Fact]
    public void Loading_BlackChainWithoutLiberties_Throws()
    {
        PositionSnapshot position = Diagram.Parse(
            "XO.",
            "O..",
            "...");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => CreateEngine(RuleSet.CreateForTests(3), position));

        Assert.Equal("position", ex.ParamName);
    }

    // Comment 4.
    [Fact]
    public void Loading_WhiteChainWithoutLiberties_Throws()
    {
        PositionSnapshot position = Diagram.Parse(
            "OX.",
            "X..",
            "...");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => CreateEngine(RuleSet.CreateForTests(3), position));

        Assert.Equal("position", ex.ParamName);
    }

    // Comment 4.
    // Catches: checking only the first stone in row-major order.
    [Fact]
    public void Loading_DeadMultiStoneChainAfterLiveStones_Throws()
    {
        PositionSnapshot position = Diagram.Parse(
            "...",
            ".XX",
            "XOO");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => CreateEngine(RuleSet.CreateForTests(3), position));

        Assert.Equal("position", ex.ParamName);
    }

    // Comment 4.
    [Fact]
    public void Loading_FullBoard_Throws()
    {
        PositionSnapshot position = Diagram.Parse(
            "XXO",
            "XOO",
            "XXO");

        ArgumentException ex = Assert.Throws<ArgumentException>(
            () => CreateEngine(RuleSet.CreateForTests(3), position));

        Assert.Equal("position", ex.ParamName);
    }

    // IGoEngine.
    [Fact]
    public void GetChain_KeptResult_IsNotChangedByLaterQuery()
    {
        IGoEngine engine = Load(
            "XX.",
            "...",
            ".OO");
        IReadOnlySet<Point> black = engine.GetChain(new Point(0, 0));

        AssertPoints([new(1, 2), new(2, 2)], engine.GetChain(new Point(2, 2)));
        AssertPoints([new(0, 0), new(1, 0)], black);
    }

    // IGoEngine.
    [Fact]
    public void GetLiberties_KeptResult_IsNotChangedByLaterQuery()
    {
        IGoEngine engine = Load(
            "XX.",
            "...",
            ".OO");
        IReadOnlySet<Point> black = engine.GetLiberties(new Point(0, 0));

        AssertPoints([new(0, 2), new(1, 1), new(2, 1)], engine.GetLiberties(new Point(2, 2)));
        AssertPoints([new(2, 0), new(0, 1), new(1, 1)], black);
    }

    // IGoEngine.
    [Fact]
    public void GetChain_ReturnsCopy()
    {
        IGoEngine engine = Load(
            "XX.",
            "...",
            "...");

        // A read-only result cannot be modified, so it passes this half by construction.
        if (engine.GetChain(new Point(0, 0)) is ISet<Point> { IsReadOnly: false } s)
        {
            s.Clear();
        }

        AssertPoints([new(0, 0), new(1, 0)], engine.GetChain(new Point(0, 0)));

        IReadOnlySet<Point> kept = engine.GetChain(new Point(0, 0));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 0)));

        AssertPoints([new(0, 0), new(1, 0), new(2, 0)], engine.GetChain(new Point(0, 0)));
        AssertPoints([new(0, 0), new(1, 0)], kept);
    }

    // IGoEngine.
    [Fact]
    public void GetLiberties_ReturnsCopy()
    {
        IGoEngine engine = Load(
            "XX.",
            "...",
            "...");

        // A read-only result cannot be modified, so it passes this half by construction.
        if (engine.GetLiberties(new Point(0, 0)) is ISet<Point> { IsReadOnly: false } s)
        {
            s.Clear();
        }

        AssertPoints([new(2, 0), new(0, 1), new(1, 1)], engine.GetLiberties(new Point(0, 0)));

        IReadOnlySet<Point> kept = engine.GetLiberties(new Point(0, 0));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(1, 1)));

        AssertPoints([new(2, 0), new(0, 1), new(2, 1), new(1, 2)], engine.GetLiberties(new Point(0, 0)));
        AssertPoints([new(2, 0), new(0, 1), new(1, 1)], kept);
    }
}
