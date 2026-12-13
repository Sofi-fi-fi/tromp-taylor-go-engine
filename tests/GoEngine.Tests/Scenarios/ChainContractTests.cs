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

        AssertMarked(
            engine.GetChain(new Point(1, 1)),
            ".....",
            ".**..",
            "..*..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 1)),
            ".**..",
            "*XX*.",
            ".*X*.",
            "..*..",
            ".....");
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

        AssertMarked(
            engine.GetChain(new Point(1, 1)),
            "....",
            ".*..",
            "..X.",
            "....");
        AssertMarked(
            engine.GetChain(new Point(2, 2)),
            "....",
            ".X..",
            "..*.",
            "....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 1)),
            ".*..",
            "*X*.",
            ".*X.",
            "....");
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

        AssertMarked(
            engine.GetChain(new Point(x, y)),
            "**.",
            ".*.",
            "...");
        AssertMarked(
            engine.GetLiberties(new Point(x, y)),
            "XX*",
            "*X*",
            ".*.");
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
        AssertMarked(
            liberties,
            "*X*.",
            "*XX*",
            ".**.",
            "....");
    }

    // Rule 3 and comment 3.
    [Fact]
    public void AdjacentOpponentStones_AreNeitherMembersNorLiberties()
    {
        IGoEngine engine = Load(
            ".O.",
            "OXO",
            "...");

        AssertMarked(
            engine.GetChain(new Point(1, 1)),
            ".O.",
            "O*O",
            "...");
        AssertMarked(
            engine.GetLiberties(new Point(1, 1)),
            ".O.",
            "OXO",
            ".*.");
        AssertMarked(
            engine.GetChain(new Point(1, 0)),
            ".*.",
            "OXO",
            "...");
        AssertMarked(
            engine.GetLiberties(new Point(1, 0)),
            "*O*",
            "OXO",
            "...");
    }

    // Rule 3.
    [Fact]
    public void SameColorChainsSeparatedByEmptyPoint_StaySeparate()
    {
        IGoEngine engine = Load(
            "X.X",
            "...",
            "...");

        AssertMarked(
            engine.GetChain(new Point(0, 0)),
            "*.X",
            "...",
            "...");
        AssertMarked(
            engine.GetChain(new Point(2, 0)),
            "X.*",
            "...",
            "...");
        AssertMarked(
            engine.GetLiberties(new Point(0, 0)),
            "X*X",
            "*..",
            "...");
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

        AssertMarked(
            engine.GetChain(new Point(1, 2)),
            "***..",
            "*.*..",
            "***..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 2)),
            "XXX*.",
            "X*X*.",
            "XXX*.",
            "***..",
            ".....");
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

        AssertMarked(
            engine.GetChain(new Point(2, 2)),
            ".....",
            ".**..",
            ".X*..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(2, 2)),
            ".**..",
            "*OO*.",
            ".XO*.",
            "..*..",
            ".....");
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

        AssertMarked(
            engine.GetChain(new Point(0, 0)),
            "*.",
            "..");
        AssertMarked(
            engine.GetLiberties(new Point(0, 0)),
            "X*",
            "*.");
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

    // IGoEngineFactory.
    [Fact]
    public void Loading_HistoryNoGameCanHave_IsAccepted()
    {
        // No game has removed stones and an empty board: a capture leaves the capturing stone, and a suicide that
        // empties the board is superko.
        PositionSnapshot position = Diagram.Parse(
            ["...", "...", "..."], Color.White, consecutivePasses: 0, blackStonesRemoved: 5, whiteStonesRemoved: 900);

        Assert.Equal(position, CreateEngine(RuleSet.CreateForTests(3), position).Snapshot());
    }

    // IGoEngineFactory.
    [Fact]
    public void NewGame_NullRules_Throws()
    {
        ArgumentNullException ex = Assert.Throws<ArgumentNullException>(() => Factory.NewGame(null!));

        Assert.Equal("rules", ex.ParamName);
    }

    // IGoEngineFactory.
    [Fact]
    public void Loading_NullRules_Throws()
    {
        PositionSnapshot position = Diagram.Parse("...", "...", "...");

        ArgumentNullException ex = Assert.Throws<ArgumentNullException>(() => Factory.Load(null!, position));

        Assert.Equal("rules", ex.ParamName);
    }

    // IGoEngineFactory.
    [Fact]
    public void Loading_NullPosition_Throws()
    {
        ArgumentNullException ex = Assert.Throws<ArgumentNullException>(
            () => Factory.Load(RuleSet.CreateForTests(3), null!));

        Assert.Equal("position", ex.ParamName);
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

        AssertMarked(
            engine.GetChain(new Point(2, 2)),
            "XX.",
            "...",
            ".**");
        AssertMarked(
            black,
            "**.",
            "...",
            ".OO");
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

        AssertMarked(
            engine.GetLiberties(new Point(2, 2)),
            "XX.",
            ".**",
            "*OO");
        AssertMarked(
            black,
            "XX*",
            "**.",
            ".OO");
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

        AssertMarked(
            engine.GetChain(new Point(0, 0)),
            "**.",
            "...",
            "...");

        IReadOnlySet<Point> kept = engine.GetChain(new Point(0, 0));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 0)));

        AssertMarked(
            engine.GetChain(new Point(0, 0)),
            "***",
            "...",
            "...");
        AssertMarked(
            kept,
            "**X",
            "...",
            "...");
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

        AssertMarked(
            engine.GetLiberties(new Point(0, 0)),
            "XX*",
            "**.",
            "...");

        IReadOnlySet<Point> kept = engine.GetLiberties(new Point(0, 0));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(1, 1)));

        AssertMarked(
            engine.GetLiberties(new Point(0, 0)),
            "XX*",
            "*X*",
            ".*.");
        AssertMarked(
            kept,
            "XX*",
            "**.",
            "...");
    }
}
