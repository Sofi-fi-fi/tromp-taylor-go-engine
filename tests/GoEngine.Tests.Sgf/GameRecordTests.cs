using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

public class GameRecordTests
{
    private static readonly ReferenceEngineFactory Engines = new();

    [Fact]
    public void Constructor_KeepsRulesAndMovesInOrder()
    {
        GameMove[] moves = [new(Color.White, new Point(1, 2)), new(Color.White, null), new(Color.Black, new Point(8, 8))];

        GameRecord record = new(RuleSet.Create(9), moves);

        Assert.Equal(RuleSet.Create(9), record.Rules);
        Assert.Equal(moves, record.Moves);
    }

    [Fact]
    public void Constructor_CopiesTheMoves()
    {
        var moves = new List<GameMove> { new(Color.Black, null) };

        GameRecord record = new(RuleSet.Create(9), moves);
        moves.Add(new GameMove(Color.White, null));

        Assert.Single(record.Moves);
        Assert.ThrowsAny<NotSupportedException>(() => ((IList<GameMove>)record.Moves).Add(new GameMove(Color.White, null)));
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new GameRecord(null!, []));
        Assert.Throws<ArgumentNullException>(() => new GameRecord(RuleSet.Create(9), null!));
    }

    [Fact]
    public void Constructor_NullMoves_NamesTheParameter()
    {
        // Catches: a missing guard, after which ToArray reports its own parameter "source".
        ArgumentNullException error = Assert.Throws<ArgumentNullException>(() => new GameRecord(RuleSet.Create(9), null!));

        Assert.Equal("moves", error.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Constructor_UndefinedColor_Throws(int color)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameRecord(RuleSet.Create(9), [new GameMove((Color)color, null)]));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(9, 0)]
    [InlineData(0, 9)]
    public void Constructor_PointOutsideTheBoard_Throws(int x, int y)
    {
        // A record is written to SGF, where an off-board point has no coordinate letters.
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GameRecord(RuleSet.Create(9), [new GameMove(Color.Black, new Point(x, y))]));
    }

    [Fact]
    public void Equals_SameRulesAndMoves_AreEqualWithEqualHashCodes()
    {
        GameRecord a = new(RuleSet.Create(9, 7.50m), [new GameMove(Color.Black, new Point(2, 2)), new GameMove(Color.White, null)]);
        GameRecord b = new(RuleSet.Create(9, 7.5m), [new GameMove(Color.Black, new Point(2, 2)), new GameMove(Color.White, null)]);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentRulesOrMoves_AreNotEqual()
    {
        GameMove black = new(Color.Black, new Point(2, 2));
        GameRecord record = new(RuleSet.Create(9), [black]);

        Assert.NotEqual(record, new GameRecord(RuleSet.Create(13), [black]));
        Assert.NotEqual(record, new GameRecord(RuleSet.Create(9, 6.5m), [black]));
        Assert.NotEqual(record, new GameRecord(RuleSet.Create(9, allowSuicide: true), [black]));
        Assert.NotEqual(record, new GameRecord(RuleSet.Create(9), [new GameMove(Color.White, new Point(2, 2))]));
        Assert.NotEqual(record, new GameRecord(RuleSet.Create(9), [new GameMove(Color.Black, null)]));
        Assert.NotEqual(record, new GameRecord(RuleSet.Create(9), [black, black]));
        Assert.NotEqual(record, new GameRecord(RuleSet.Create(9), []));
    }

    [Fact]
    public void Equals_NullOrOtherType_IsFalse()
    {
        GameRecord record = new(RuleSet.Create(9), []);

        Assert.False(record.Equals(null));
        Assert.False(record.Equals((object)RuleSet.Create(9)));
        Assert.True(record.Equals((object)new GameRecord(RuleSet.Create(9), [])));
    }

    [Fact]
    public void Replay_LegalMoves_PlaysAllWithTheirColors()
    {
        GameRecord record = new(
            RuleSet.Create(9),
            [new GameMove(Color.White, new Point(0, 0)), new GameMove(Color.White, new Point(1, 1)), new GameMove(Color.Black, null)]);
        IGoEngine engine = Engines.NewGame(record.Rules);

        IReadOnlyList<MoveResult> results = record.Replay(engine);

        Assert.Equal([MoveResult.Success(0), MoveResult.Success(0), MoveResult.Success(0)], results);
        PositionSnapshot position = engine.Snapshot();
        Assert.Equal(PointState.White, position[new Point(0, 0)]);
        Assert.Equal(PointState.White, position[new Point(1, 1)]);
        Assert.Equal(Color.White, position.ToMove);
        Assert.Equal(1, position.ConsecutivePasses);
    }

    [Fact]
    public void Replay_StopsAfterTheFirstRejectedMove()
    {
        GameRecord record = new(
            RuleSet.Create(9),
            [
                new GameMove(Color.Black, new Point(4, 4)),
                new GameMove(Color.White, new Point(4, 4)),
                new GameMove(Color.White, new Point(5, 5)),
            ]);
        IGoEngine engine = Engines.NewGame(record.Rules);

        IReadOnlyList<MoveResult> results = record.Replay(engine);

        Assert.Equal([MoveResult.Success(0), MoveResult.Rejected(MoveStatus.Occupied)], results);
        Assert.Equal(PointState.Empty, engine.Snapshot()[new Point(5, 5)]);
    }

    [Fact]
    public void Replay_MoveAfterTwoPasses_IsRejectedAsGameOver()
    {
        GameRecord record = new(
            RuleSet.Create(9),
            [new GameMove(Color.Black, null), new GameMove(Color.White, null), new GameMove(Color.Black, new Point(0, 0))]);

        IReadOnlyList<MoveResult> results = record.Replay(Engines.NewGame(record.Rules));

        Assert.Equal(MoveResult.Rejected(MoveStatus.GameOver), results[^1]);
        Assert.Equal(3, results.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Replay_Suicide_FollowsTheEngineRules(bool allowSuicide)
    {
        // Black's chain on aa and ab, surrounded by White on ba, bb and ac, has no liberty.
        // Two stones, so the board after the suicide is new; a one-stone suicide would be superko.
        GameRecord record = SgfGameMapper.ToRecord(
            Assert.Single(SgfParser.Parse("(;SZ[9];B[aa];W[ba];W[bb];W[ac];B[ab];W[ee])").GameTrees),
            allowSuicide);

        IReadOnlyList<MoveResult> results = record.Replay(Engines.NewGame(record.Rules));

        MoveResult expected = allowSuicide ? MoveResult.SelfCapture(2) : MoveResult.Rejected(MoveStatus.Suicide);
        Assert.Equal(expected, results[4]);
        Assert.Equal(allowSuicide ? 6 : 5, results.Count);
    }

    [Fact]
    public void Replay_EngineWithOtherKomiAndSuicideRule_FollowsTheEngine()
    {
        // The same two-stone suicide; the record's own rules forbid it.
        GameRecord record = SgfGameMapper.ToRecord(
            Assert.Single(SgfParser.Parse("(;SZ[9]KM[7.5];B[aa];W[ba];W[bb];W[ac];B[ab];W[ee])").GameTrees));
        IGoEngine engine = Engines.NewGame(RuleSet.Create(9, 0.5m, allowSuicide: true));

        IReadOnlyList<MoveResult> results = record.Replay(engine);

        Assert.Equal(6, results.Count);
        Assert.Equal(MoveResult.SelfCapture(2), results[4]);
        Assert.Equal(0.5m, engine.Score().Komi);
    }

    [Fact]
    public void Replay_EngineOfAnotherSize_Throws()
    {
        GameRecord record = new(RuleSet.Create(9), [new GameMove(Color.Black, new Point(0, 0))]);
        IGoEngine engine = Engines.NewGame(RuleSet.Create(13));

        Assert.Throws<ArgumentException>(() => record.Replay(engine));
        Assert.Equal(PointState.Empty, engine.Snapshot()[new Point(0, 0)]);
    }

    [Fact]
    public void Replay_NullEngine_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new GameRecord(RuleSet.Create(9), []).Replay(null!));
    }
}
