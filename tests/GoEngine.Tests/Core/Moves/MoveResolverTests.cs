using GoEngine.Core;
using GoEngine.Tests.Core.Chains;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Moves;

public class MoveResolverTests
{
    // (0, 0) is suicide for White, (4, 4) for Black.
    private static readonly string[] Corners =
    [
        ".X...",
        "X....",
        ".....",
        "....O",
        "...O.",
    ];

    // IGoEngine: GameOver is reported before any other rejection.
    [Theory]
    [InlineData(5, 0, Color.Black)]
    [InlineData(-1, 2, Color.White)]
    [InlineData(1, 0, Color.Black)]
    [InlineData(1, 0, Color.White)]
    [InlineData(0, 0, Color.White)]
    [InlineData(4, 4, Color.Black)]
    [InlineData(2, 2, Color.Black)]
    [InlineData(2, 2, Color.White)]
    public void FinishedGame_IsGameOver_BeforeEveryOtherCheck(int x, int y, Color color)
    {
        Setup s = Create(Corners, consecutivePasses: PositionSnapshot.PassesToEndGame);

        AssertRejectedAndUnchanged(s, new Point(x, y), color, MoveStatus.GameOver);
    }

    // Catches: an off-board point passed to Board.IndexOf, which throws instead of rejecting.
    [Theory]
    [InlineData(5, 2, Color.Black, MoveStatus.OutOfBounds)]
    [InlineData(2, -1, Color.White, MoveStatus.OutOfBounds)]
    [InlineData(1, 0, Color.Black, MoveStatus.Occupied)]
    [InlineData(1, 0, Color.White, MoveStatus.Occupied)]
    [InlineData(0, 0, Color.White, MoveStatus.Suicide)]
    [InlineData(4, 4, Color.Black, MoveStatus.Suicide)]
    public void Rejection_ChangesNoTrackerOrGameState(int x, int y, Color color, MoveStatus status)
    {
        Setup s = Create(Corners);

        AssertRejectedAndUnchanged(s, new Point(x, y), color, status);
    }

    // IGoEngine: opponent chains are removed first; the placed stone has no liberty until then.
    // Catches: suicide judged before captures (bug-lab defect 1).
    [Theory]
    [InlineData(false, Color.Black)]
    [InlineData(true, Color.Black)]
    [InlineData(false, Color.White)]
    [InlineData(true, Color.White)]
    public void CaptureBeforeSuicide(bool allowSuicide, Color color)
    {
        string[] rows =
        [
            "O.O..",
            "XO...",
            ".....",
            ".....",
            ".....",
        ];
        Setup s = Create(color == Color.Black ? rows : SwapColors(rows), allowSuicide);

        Assert.Equal(MoveResult.Success(1), s.Resolver.Play(new Point(1, 0), color));

        Assert.Equal(PointState.Empty, At(s, 0, 0));
        Assert.Equal(color.ToPointState(), At(s, 1, 0));
        Assert.Equal(new[] { Index(s, 0, 0) }, s.Tracker.Liberties(Index(s, 1, 0)));
    }

    // Catches: a chain removed once per side it touches the stone from; (2, 1) and (1, 2) both touch (2, 2).
    [Fact]
    public void ChainTouchingStoneFromTwoSides_IsCapturedOnce()
    {
        Setup s = Create(
            ".XXX.",
            "XOOOX",
            "XO.X.",
            ".X...",
            ".....");

        Assert.Equal(MoveResult.Success(4), s.Resolver.Play(new Point(2, 2), Color.Black));

        foreach (Point p in new Point[] { new(1, 1), new(2, 1), new(3, 1), new(1, 2) })
        {
            Assert.Equal(PointState.Empty, At(s, p.X, p.Y));
        }

        Assert.Equal(4, s.State.WhiteStonesRemoved);
    }

    // White chains (0, 0)-(1, 0) and (3, 0) both have their last liberty at (2, 0).
    [Fact]
    public void TwoCapturedChains_CountEveryStone()
    {
        Setup s = Create(
            "OO.OX",
            "XX.X.",
            ".....",
            ".....",
            ".....");

        Assert.Equal(MoveResult.Success(3), s.Resolver.Play(new Point(2, 0), Color.Black));

        Assert.Equal(PointState.Empty, At(s, 0, 0));
        Assert.Equal(PointState.Empty, At(s, 1, 0));
        Assert.Equal(PointState.Empty, At(s, 3, 0));
    }

    // (1, 0) joins (2, 0); the merged chain has no liberty until White (0, 0) is captured.
    [Fact]
    public void CaptureFreesMergedOwnChain()
    {
        Setup s = Create(
            "O.XO.",
            "XOO..",
            ".....",
            ".....",
            ".....");

        Assert.Equal(MoveResult.Success(1), s.Resolver.Play(new Point(1, 0), Color.Black));

        Assert.Equal(s.Tracker.Root(Index(s, 2, 0)), s.Tracker.Root(Index(s, 1, 0)));
        Assert.Equal(new[] { Index(s, 0, 0) }, s.Tracker.Liberties(Index(s, 2, 0)));
    }

    // Catches: a rejection that restores the board but leaves a parent, ring, stone count or
    // liberty-set write behind.
    [Fact]
    public void RejectedSuicide_LeavesTrackerStateExactlyEqual()
    {
        Setup s = Create(
            "X.O..",
            "OO...",
            ".....",
            ".....",
            ".....");
        ChainTrackerState before = s.Tracker.CaptureState();
        int mark = s.Journal.Mark();

        Assert.Equal(MoveResult.Rejected(MoveStatus.Suicide), s.Resolver.Play(new Point(1, 0), Color.Black));

        Assert.Equal(before, s.Tracker.CaptureState());
        Assert.Equal(mark, s.Journal.Mark());
    }

    // (1, 0) joins (0, 0); the merged chain has no liberty and captures nothing.
    [Fact]
    public void SelfCapture_WhenAllowed_RemovesMergedChain()
    {
        Setup s = Create(
            ["X.O..", "OO...", ".....", ".....", "....."],
            allowSuicide: true);

        Assert.Equal(MoveResult.SelfCapture(2), s.Resolver.Play(new Point(1, 0), Color.Black));

        Assert.Equal(PointState.Empty, At(s, 0, 0));
        Assert.Equal(PointState.Empty, At(s, 1, 0));
        Assert.Equal(2, s.State.BlackStonesRemoved);
        Assert.Equal(0, s.State.WhiteStonesRemoved);
        Assert.Empty(ChainTrackerChecker.Validate(s.Tracker.CaptureState()));
    }

    [Theory]
    [InlineData(Color.Black)]
    [InlineData(Color.White)]
    public void AcceptedPlay_GivesTurnToOpponent(Color color)
    {
        Setup s = Create(Corners, toMove: Color.Black, consecutivePasses: 1);

        Assert.Equal(MoveResult.Success(0), s.Resolver.Play(new Point(2, 2), color));

        Assert.Equal(color.Opposite(), s.State.ToMove);
    }

    [Theory]
    [InlineData(Color.Black)]
    [InlineData(Color.White)]
    public void AcceptedPlay_ResetsPasses(Color color)
    {
        Setup s = Create(Corners, toMove: Color.Black, consecutivePasses: 1);

        Assert.Equal(MoveResult.Success(0), s.Resolver.Play(new Point(2, 2), color));

        Assert.Equal(0, s.State.ConsecutivePasses);
    }

    [Fact]
    public void RollbackOfAcceptedCapture_RestoresTrackerAndGameState()
    {
        Setup s = Create(
            ".XXX.",
            "XOOOX",
            "XO.X.",
            ".X...",
            ".....");
        ChainTrackerState before = s.Tracker.CaptureState();
        int mark = s.Journal.Mark();
        Assert.Equal(MoveResult.Success(4), s.Resolver.Play(new Point(2, 2), Color.Black));

        s.Journal.RollbackTo(mark);

        Assert.Equal(before, s.Tracker.CaptureState());
        Assert.Equal((Color.Black, 0, 0, 0), GameValues(s.State));
    }

    private static void AssertRejectedAndUnchanged(Setup s, Point point, Color color, MoveStatus status)
    {
        ChainTrackerState tracker = s.Tracker.CaptureState();
        (Color, int, int, int) game = GameValues(s.State);

        Assert.Equal(MoveResult.Rejected(status), s.Resolver.Play(point, color));

        Assert.Equal(tracker, s.Tracker.CaptureState());
        Assert.Equal(game, GameValues(s.State));
    }

    private static (Color, int, int, int) GameValues(GameState state)
    {
        return (state.ToMove, state.ConsecutivePasses, state.BlackStonesRemoved, state.WhiteStonesRemoved);
    }

    private static Setup Create(params string[] rows)
    {
        return Create(rows, allowSuicide: false);
    }

    private static Setup Create(
        string[] rows, bool allowSuicide = false, Color toMove = Color.Black, int consecutivePasses = 0)
    {
        PositionSnapshot position = Diagram.Parse(rows, toMove, consecutivePasses);
        MoveJournal journal = new();
        ChainTracker tracker = new(position.Size, journal);
        for (int y = 0; y < position.Size; y++)
        {
            for (int x = 0; x < position.Size; x++)
            {
                PointState state = position[new Point(x, y)];
                if (state != PointState.Empty)
                {
                    tracker.Place(tracker.Board.IndexOf(new Point(x, y)), state == PointState.Black ? Color.Black : Color.White);
                }
            }
        }

        GameState game = new(journal, toMove, consecutivePasses, 0, 0);
        RuleSet rules = RuleSet.CreateForTests(position.Size, allowSuicide: allowSuicide);
        return new Setup(new MoveResolver(tracker, game, rules, journal), tracker, game, journal);
    }

    private static string[] SwapColors(string[] rows)
    {
        return [.. rows.Select(r => new string([.. r.Select(c => c switch { 'X' => 'O', 'O' => 'X', _ => c })]))];
    }

    private static int Index(Setup s, int x, int y)
    {
        return s.Tracker.Board.IndexOf(new Point(x, y));
    }

    private static PointState At(Setup s, int x, int y)
    {
        return s.Tracker.Board[Index(s, x, y)];
    }

    private sealed record Setup(MoveResolver Resolver, ChainTracker Tracker, GameState State, MoveJournal Journal);
}
