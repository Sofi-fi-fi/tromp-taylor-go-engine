using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

public class GameRecordSetupTests
{
    private static readonly RuleSet Rules9 = RuleSet.Create(9);

    public static TheoryData<IGoEngineFactory> Factories => new() { new GoGameFactory(), new ReferenceEngineFactory() };

    [Fact]
    public void Constructor_KeepsTheSetupAndTheMoves()
    {
        PositionSnapshot setup = Position(9, black: [new(2, 2)], white: [new(6, 6)], toMove: Color.White);
        GameMove[] moves = [new(Color.White, new Point(4, 4)), new(Color.Black, null)];

        GameRecord record = new(Rules9, setup, moves);

        Assert.Equal(Rules9, record.Rules);
        Assert.Equal(setup, record.Setup);
        Assert.Equal(moves, record.Moves);
        Assert.Equal(0, record.Handicap);
    }

    [Fact]
    public void Constructor_CopiesTheMoves()
    {
        var moves = new List<GameMove> { new(Color.Black, null) };

        GameRecord record = new(Rules9, Position(9, black: [new(0, 0)]), moves);
        moves.Add(new GameMove(Color.White, null));

        Assert.Single(record.Moves);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void OtherConstructor_HasNoSetup(int handicap)
    {
        Assert.Null(new GameRecord(Rules9, [], handicap).Setup);
    }

    [Fact]
    public void Constructor_NullArguments_NameTheirParameter()
    {
        PositionSnapshot setup = Position(9, black: [new(0, 0)]);

        Assert.Equal("rules", Assert.Throws<ArgumentNullException>(() => new GameRecord(null!, setup, [])).ParamName);
        Assert.Equal("setup", Assert.Throws<ArgumentNullException>(() => new GameRecord(Rules9, null!, [])).ParamName);
        Assert.Equal("moves", Assert.Throws<ArgumentNullException>(() => new GameRecord(Rules9, setup, null!)).ParamName);
    }

    [Theory]
    [InlineData(9, 0)]
    [InlineData(0, 9)]
    public void Constructor_MoveOutsideTheBoard_Throws(int x, int y)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GameRecord(Rules9, Position(9, black: [new(4, 4)]), [new GameMove(Color.Black, new Point(x, y))]));
    }

    [Fact]
    public void Constructor_UndefinedColor_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GameRecord(Rules9, Position(9, black: [new(4, 4)]), [new GameMove((Color)3, null)]));
    }

    [Theory]
    [InlineData(13, 9)]
    [InlineData(9, 19)]
    public void Constructor_SetupOfAnotherSize_Throws(int setupSize, int rulesSize)
    {
        PositionSnapshot setup = Position(setupSize, black: [new(0, 0)]);

        AssertSetupRejected(() => new GameRecord(RuleSet.Create(rulesSize), setup, []));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Constructor_SetupWithPasses_Throws(int passes)
    {
        AssertSetupRejected(() => new GameRecord(Rules9, Position(9, black: [new(4, 4)], passes: passes), []));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    public void Constructor_SetupWithRemovedStones_Throws(int blackRemoved, int whiteRemoved)
    {
        PositionSnapshot setup = Position(9, black: [new(4, 4)], blackRemoved: blackRemoved, whiteRemoved: whiteRemoved);

        AssertSetupRejected(() => new GameRecord(Rules9, setup, []));
    }

    [Theory]
    [InlineData("black stone in the corner")]
    [InlineData("white two-stone chain on the edge")]
    [InlineData("white stone in the centre")]
    public void Constructor_ChainWithoutLiberty_Throws(string shape)
    {
        PositionSnapshot setup = shape switch
        {
            "black stone in the corner" => Position(9, black: [new(0, 0)], white: [new(1, 0), new(0, 1)]),
            "white two-stone chain on the edge" => Position(
                9, black: [new(2, 0), new(5, 0), new(3, 1), new(4, 1)], white: [new(3, 0), new(4, 0)]),
            _ => Position(9, black: [new(3, 4), new(5, 4), new(4, 3), new(4, 5)], white: [new(4, 4)]),
        };

        AssertSetupRejected(() => new GameRecord(Rules9, setup, []));
    }

    [Fact]
    public void Constructor_ChainWithOneLiberty_IsAccepted()
    {
        // Catches: an off-by-one liberty check that rejects a chain with exactly one liberty (f1 here).
        PositionSnapshot setup = Position(9, black: [new(2, 0), new(3, 1), new(4, 1)], white: [new(3, 0), new(4, 0)]);

        Assert.Equal(setup, new GameRecord(Rules9, setup, []).Setup);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(19)]
    public void Constructor_EmptyBoardWithBlackToMove_IsNoSetup(int size)
    {
        RuleSet rules = RuleSet.Create(size);
        GameMove[] moves = [new(Color.Black, new Point(3, 3))];

        GameRecord record = new(rules, Position(size), moves);

        Assert.Null(record.Setup);
        Assert.Equal(new GameRecord(rules, moves), record);
        Assert.Equal(new GameRecord(rules, moves).GetHashCode(), record.GetHashCode());
    }

    [Fact]
    public void Constructor_EmptyBoardWithWhiteToMove_IsASetup()
    {
        PositionSnapshot setup = Position(9, toMove: Color.White);

        GameRecord record = new(Rules9, setup, []);

        Assert.Equal(setup, record.Setup);
        Assert.NotEqual(new GameRecord(Rules9, []), record);
    }

    [Fact]
    public void Equals_EqualSetups_AreEqualWithEqualHashCodes()
    {
        GameRecord a = new(Rules9, Position(9, black: [new(2, 2)], white: [new(6, 6)]), [new GameMove(Color.Black, null)]);
        GameRecord b = new(Rules9, Position(9, black: [new(2, 2)], white: [new(6, 6)]), [new GameMove(Color.Black, null)]);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentSetups_AreNotEqual()
    {
        GameRecord record = new(Rules9, Position(9, black: [new(2, 2)], white: [new(6, 6)]), []);

        Assert.NotEqual(record, new GameRecord(Rules9, Position(9, black: [new(2, 2)], white: [new(6, 5)]), []));
        Assert.NotEqual(record, new GameRecord(Rules9, Position(9, black: [new(2, 2), new(6, 6)]), []));
        Assert.NotEqual(record, new GameRecord(Rules9, Position(9, black: [new(2, 2)], white: [new(6, 6)], toMove: Color.White), []));
    }

    [Fact]
    public void Equals_SetupAgainstNoSetup_IsFalseBothWays()
    {
        GameRecord withSetup = new(Rules9, Position(9, black: [new(2, 2)]), []);
        GameRecord without = new(Rules9, []);

        Assert.False(withSetup.Equals(without));
        Assert.False(without.Equals(withSetup));
    }

    [Theory]
    [MemberData(nameof(Factories))]
    public void CreateEngine_StartsFromTheSetupAndCannotUndoPastIt(IGoEngineFactory factory)
    {
        PositionSnapshot setup = Position(9, black: [new(2, 2), new(2, 3)], white: [new(6, 6)], toMove: Color.White);
        GameRecord record = new(Rules9, setup, []);

        IGoEngine engine = record.CreateEngine(factory);

        Assert.Equal(setup, engine.Snapshot());
        Assert.False(engine.Undo());
        Assert.Equal(setup, engine.Snapshot());
    }

    [Theory]
    [MemberData(nameof(Factories))]
    public void CreateEngine_UndoAfterAMove_StopsAtTheSetup(IGoEngineFactory factory)
    {
        PositionSnapshot setup = Position(9, black: [new(2, 2)]);
        IGoEngine engine = new GameRecord(Rules9, setup, []).CreateEngine(factory);
        _ = engine.Play(new Point(4, 4), Color.Black);

        Assert.True(engine.Undo());
        Assert.Equal(setup, engine.Snapshot());
        Assert.False(engine.Undo());
    }

    [Fact]
    public void Replay_CaptureInTheCorner_NeedsTheSetupStones()
    {
        GameRecord record = new(Rules9, Position(9, black: [new(1, 0)], white: [new(0, 0)]), [new GameMove(Color.Black, new Point(0, 1))]);
        IGoEngine engine = record.CreateEngine(new ReferenceEngineFactory());

        IReadOnlyList<MoveResult> results = record.Replay(engine);

        Assert.Equal([MoveResult.Success(1)], results);
        Assert.Equal(PointState.Empty, engine.Snapshot()[new Point(0, 0)]);
        Assert.Equal(1, engine.Snapshot().WhiteStonesRemoved);
    }

    [Fact]
    public void Replay_CaptureOfATwoStoneChainInTheCentre_NeedsTheSetupStones()
    {
        PositionSnapshot setup = Position(
            9, black: [new(3, 4), new(5, 4), new(3, 5), new(5, 5), new(4, 6)], white: [new(4, 4), new(4, 5)], toMove: Color.White);
        GameRecord record = new(Rules9, setup, [new GameMove(Color.White, new Point(8, 8)), new GameMove(Color.Black, new Point(4, 3))]);
        IGoEngine engine = record.CreateEngine(new GoGameFactory());

        IReadOnlyList<MoveResult> results = record.Replay(engine);

        Assert.Equal([MoveResult.Success(0), MoveResult.Success(2)], results);
        Assert.Equal(PointState.Empty, engine.Snapshot()[new Point(4, 5)]);
        Assert.Equal(2, engine.Snapshot().WhiteStonesRemoved);
    }

    [Fact]
    public void Replay_MoveOnASetupStone_IsRejectedAsOccupied()
    {
        // The constructor leaves move legality to the engine, setup or not.
        GameRecord record = new(Rules9, Position(9, white: [new(4, 4)]), [new GameMove(Color.Black, new Point(4, 4))]);

        IReadOnlyList<MoveResult> results = record.Replay(record.CreateEngine(new ReferenceEngineFactory()));

        Assert.Equal([MoveResult.Rejected(MoveStatus.Occupied)], results);
    }

    private static void AssertSetupRejected(Func<GameRecord> create)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(create);
        Assert.Equal("setup", error.ParamName);
    }

    private static PositionSnapshot Position(
        int size,
        Point[]? black = null,
        Point[]? white = null,
        Color toMove = Color.Black,
        int passes = 0,
        int blackRemoved = 0,
        int whiteRemoved = 0)
    {
        var coloring = new PointState[size * size];
        foreach (Point p in black ?? [])
        {
            coloring[(p.Y * size) + p.X] = PointState.Black;
        }

        foreach (Point p in white ?? [])
        {
            coloring[(p.Y * size) + p.X] = PointState.White;
        }

        return new PositionSnapshot(size, coloring, toMove, passes, blackRemoved, whiteRemoved);
    }
}
