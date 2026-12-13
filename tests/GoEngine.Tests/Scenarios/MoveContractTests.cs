using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Scenarios;

public abstract class MoveContractTests : EngineContractTests
{
    // Black to move. (0,0) is suicide for Black, (2,1) is occupied, (3,3) is empty.
    private static readonly string[] Endgame =
    [
        ".O...",
        "O.X..",
        ".....",
        ".....",
        ".....",
    ];

    private IGoEngine LoadAllowingSuicide(params string[] rows)
    {
        return Load(rows, allowSuicide: true);
    }

    // A pass count and removed counters that a rejected move must not reset or touch.
    private IGoEngine LoadMidGame(params string[] rows)
    {
        return Load(rows, consecutivePasses: 1, blackStonesRemoved: 4, whiteStonesRemoved: 6);
    }

    // Diagrams in colour theories draw the mover as X; for White the colours are swapped.
    private static string[] ForMover(Color mover, params string[] rows)
    {
        return mover == Color.Black
            ? rows
            : [.. rows.Select(r => new string([.. r.Select(c => c switch { 'X' => 'O', 'O' => 'X', _ => c })]))];
    }

    // Each name states the overload (NoColor: the one without a color), the color and the Endgame point.
    public enum Turn
    {
        PlayNoColor_Empty_3_3,
        PlayNoColor_Occupied_2_1,
        PlayNoColor_OffBoard_Minus1_0,
        PlayNoColor_Suicide_0_0,
        PlayWhite_Empty_3_3,
        PassNoColor,
        PassWhite,
    }

    private static MoveResult Call(IGoEngine engine, Turn turn)
    {
        return turn switch
        {
            Turn.PlayNoColor_Empty_3_3 => engine.Play(new Point(3, 3)),
            Turn.PlayNoColor_Occupied_2_1 => engine.Play(new Point(2, 1)),
            Turn.PlayNoColor_OffBoard_Minus1_0 => engine.Play(new Point(-1, 0)),
            Turn.PlayNoColor_Suicide_0_0 => engine.Play(new Point(0, 0)),
            Turn.PlayWhite_Empty_3_3 => engine.Play(new Point(3, 3), Color.White),
            Turn.PassNoColor => engine.Pass(),
            Turn.PassWhite => engine.Pass(Color.White),
            _ => throw new ArgumentOutOfRangeException(nameof(turn), turn, "Unknown turn."),
        };
    }

    // Rules 5 and 7.
    [Fact]
    public void EmptyBoard_PlaysBlackStone_TurnGoesToWhite()
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 2)));

        PositionSnapshot after = engine.Snapshot();
        AssertBoard(
            after,
            ".....",
            ".....",
            "..X..",
            ".....",
            ".....");
        Assert.Equal(Color.White, after.ToMove);
        Assert.Equal(0, after.ConsecutivePasses);
        Assert.Equal(0, after.BlackStonesRemoved);
        Assert.Equal(0, after.WhiteStonesRemoved);
    }

    // Rule 5.
    [Fact]
    public void PlayWithoutColor_UsesPlayerToMove()
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(0, 0)));
        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(1, 1)));

        PositionSnapshot after = engine.Snapshot();
        AssertBoard(
            after,
            "X....",
            ".O...",
            ".....",
            ".....",
            ".....");
        Assert.Equal(Color.Black, after.ToMove);
    }

    // Rule 7 and IGoEngine.
    [Fact]
    public void ExplicitBlackTwice_IsAccepted_TurnGoesToWhiteEachTime()
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(0, 0), Color.Black));
        Assert.Equal(Color.White, engine.Snapshot().ToMove);

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(1, 1), Color.Black));

        PositionSnapshot after = engine.Snapshot();
        AssertBoard(
            after,
            "X....",
            ".X...",
            ".....",
            ".....",
            ".....");
        Assert.Equal(Color.White, after.ToMove);
    }

    // Rule 7 and IGoEngine.
    [Fact]
    public void ExplicitWhiteOnFreshBoard_TurnGoesToBlack()
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(0, 0), Color.White));

        PositionSnapshot after = engine.Snapshot();
        AssertBoard(
            after,
            "O....",
            ".....",
            ".....",
            ".....",
            ".....");
        Assert.Equal(Color.Black, after.ToMove);
    }

    // Rule 1 and IGoEngine.
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(5, 0)]
    [InlineData(0, 5)]
    public void PointOutsideBoard_IsRejectedAsOutOfBounds(int x, int y)
    {
        IGoEngine engine = LoadMidGame(
            ".....",
            ".X...",
            ".....",
            "...O.",
            ".....");

        AssertRejected(engine, new Point(x, y), MoveStatus.OutOfBounds);
    }

    // Rule 1.
    // Catches: an off-by-one bound, or RuleSet.MaxSize instead of the board size (9x9 would accept (9, 0)).
    [Theory]
    [InlineData(9)]
    [InlineData(19)]
    public void PublicSize_LastPointIsOk_FirstOutsideIsOutOfBounds(int size)
    {
        IGoEngine engine = CreateEngine(RuleSet.Create(size));

        AssertRejected(engine, new Point(size, 0), MoveStatus.OutOfBounds);
        AssertRejected(engine, new Point(0, size), MoveStatus.OutOfBounds);
        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(size - 1, size - 1)));
        Assert.Equal(PointState.Black, engine.Snapshot()[new Point(size - 1, size - 1)]);
    }

    // Rule 7.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void OccupiedPoint_IsRejectedAsOccupied(int x, int y)
    {
        IGoEngine engine = LoadMidGame(
            ".....",
            ".XO..",
            ".....",
            ".....",
            ".....");

        AssertRejected(engine, new Point(x, y), MoveStatus.Occupied);
    }

    // Rules 1 and 7.
    // Adds to the Play(point) tests above: the explicit-colour overload, and White as the moving colour.
    [Theory]
    [InlineData(Color.Black)]
    [InlineData(Color.White)]
    public void PlayWithColor_OffBoardOrOccupied_IsRejected(Color color)
    {
        IGoEngine engine = LoadMidGame(
            ".....",
            ".XO..",
            ".....",
            ".....",
            ".....");

        AssertRejected(engine, new Point(5, 0), color, MoveStatus.OutOfBounds);
        AssertRejected(engine, new Point(0, -1), color, MoveStatus.OutOfBounds);
        AssertRejected(engine, new Point(1, 1), color, MoveStatus.Occupied);
        AssertRejected(engine, new Point(2, 1), color, MoveStatus.Occupied);
    }

    // Rule 7.
    // Catches: liberties returned only to the mover's chain.
    [Fact]
    public void CaptureInMiddle_RemovesStone_CapturingStoneGainsLiberty()
    {
        IGoEngine engine = Load(
            ".....",
            "..X..",
            ".XO..",
            "..X..",
            ".....");

        Assert.Equal(MoveResult.Success(1), engine.Play(new Point(3, 2)));

        AssertBoard(
            engine.Snapshot(),
            ".....",
            "..X..",
            ".X.X.",
            "..X..",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(3, 2)),
            ".....",
            "..X*.",
            ".X*X*",
            "..X*.",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(2, 1)),
            "..*..",
            ".*X*.",
            ".X*X.",
            "..X..",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 2)),
            ".....",
            ".*X..",
            "*X*X.",
            ".*X..",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(2, 3)),
            ".....",
            "..X..",
            ".X*X.",
            ".*X*.",
            "..*..");
    }

    // Rule 7.
    [Fact]
    public void CaptureOnEdge_RemovesStone_CapturingStoneGainsLiberty()
    {
        IGoEngine engine = Load(
            ".XO..",
            "..X..",
            ".....",
            ".....",
            ".....");

        Assert.Equal(MoveResult.Success(1), engine.Play(new Point(3, 0)));

        AssertBoard(
            engine.Snapshot(),
            ".X.X.",
            "..X..",
            ".....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(3, 0)),
            ".X*X*",
            "..X*.",
            ".....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 0)),
            "*X*X.",
            ".*X..",
            ".....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(2, 1)),
            ".X*X.",
            ".*X*.",
            "..*..",
            ".....",
            ".....");
    }

    // Rule 7.
    [Fact]
    public void CaptureInCorner_RemovesStone_CapturingStoneGainsLiberty()
    {
        IGoEngine engine = Load(
            "OX...",
            ".....",
            ".....",
            ".....",
            ".....");

        Assert.Equal(MoveResult.Success(1), engine.Play(new Point(0, 1)));

        AssertBoard(
            engine.Snapshot(),
            ".X...",
            "X....",
            ".....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(0, 1)),
            "*X...",
            "X*...",
            "*....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 0)),
            "*X*..",
            "X*...",
            ".....",
            ".....",
            ".....");
    }

    // Rule 7.
    [Fact]
    public void CaptureOfTwoChains_CapturedIsSumOfBoth()
    {
        IGoEngine engine = Load(
            "OO.OX",
            "XX.X.",
            ".....",
            ".....",
            ".....");

        Assert.Equal(MoveResult.Success(3), engine.Play(new Point(2, 0)));

        AssertBoard(
            engine.Snapshot(),
            "..X.X",
            "XX.X.",
            ".....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(2, 0)),
            ".*X*X",
            "XX*X.",
            ".....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(0, 1)),
            "**X.X",
            "XX*X.",
            "**...",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(3, 1)),
            "..X*X",
            "XX*X*",
            "...*.",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(4, 0)),
            "..X*X",
            "XX.X*",
            ".....",
            ".....",
            ".....");
    }

    // Rule 7 and comment 7.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CaptureBeforeSuicide_PlayedStoneStays(bool allowSuicide)
    {
        IGoEngine engine = Load(
            [
                ".XO..",
                "XO.O.",
                ".XO..",
                ".....",
                ".....",
            ],
            allowSuicide: allowSuicide);

        Assert.Equal(MoveResult.Success(1), engine.Play(new Point(2, 1)));

        AssertBoard(
            engine.Snapshot(),
            ".XO..",
            "X.XO.",
            ".XO..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(2, 1)),
            ".XO..",
            "X*XO.",
            ".XO..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 0)),
            "*XO..",
            "X*XO.",
            ".XO..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(0, 1)),
            "*XO..",
            "X*XO.",
            "*XO..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 2)),
            ".XO..",
            "X*XO.",
            "*XO..",
            ".*...",
            ".....");
    }

    // Rule 7.
    // Catches: suicide or the merged chain's liberties judged on the board before the capture.
    [Fact]
    public void CaptureFreesMergedOwnChain_MoveStands()
    {
        IGoEngine engine = Load(
            "XXO..",
            "O.O..",
            "XO...",
            ".....",
            ".....");

        Assert.Equal(MoveResult.Success(1), engine.Play(new Point(1, 1)));

        AssertBoard(
            engine.Snapshot(),
            "XXO..",
            ".XO..",
            "XO...",
            ".....",
            ".....");
        AssertMarked(
            engine.GetChain(new Point(1, 1)),
            "**O..",
            ".*O..",
            "XO...",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(0, 0)),
            "XXO..",
            "*XO..",
            "XO...",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(0, 2)),
            "XXO..",
            "*XO..",
            "XO...",
            "*....",
            ".....");
    }

    // Rule 7.
    // Catches: a capture loop that skips a direction; no other test captures downward.
    [Fact]
    public void CaptureInFourDirections_RemovesAllFourStones()
    {
        IGoEngine engine = Load(
            "..X..",
            ".XOX.",
            "XO.OX",
            ".XOX.",
            "..X..");

        Assert.Equal(MoveResult.Success(4), engine.Play(new Point(2, 2)));

        AssertBoard(
            engine.Snapshot(),
            "..X..",
            ".X.X.",
            "X.X.X",
            ".X.X.",
            "..X..");
        AssertMarked(
            engine.GetLiberties(new Point(2, 2)),
            "..X..",
            ".X*X.",
            "X*X*X",
            ".X*X.",
            "..X..");
        AssertMarked(
            engine.GetLiberties(new Point(2, 0)),
            ".*X*.",
            ".X*X.",
            "X.X.X",
            ".X.X.",
            "..X..");
        AssertMarked(
            engine.GetLiberties(new Point(1, 1)),
            ".*X..",
            "*X*X.",
            "X*X.X",
            ".X.X.",
            "..X..");
        AssertMarked(
            engine.GetLiberties(new Point(3, 1)),
            "..X*.",
            ".X*X*",
            "X.X*X",
            ".X.X.",
            "..X..");
        AssertMarked(
            engine.GetLiberties(new Point(0, 2)),
            "..X..",
            "*X.X.",
            "X*X.X",
            "*X.X.",
            "..X..");
        AssertMarked(
            engine.GetLiberties(new Point(4, 2)),
            "..X..",
            ".X.X*",
            "X.X*X",
            ".X.X*",
            "..X..");
        AssertMarked(
            engine.GetLiberties(new Point(1, 3)),
            "..X..",
            ".X.X.",
            "X*X.X",
            "*X*X.",
            ".*X..");
        AssertMarked(
            engine.GetLiberties(new Point(3, 3)),
            "..X..",
            ".X.X.",
            "X.X*X",
            ".X*X*",
            "..X*.");
        AssertMarked(
            engine.GetLiberties(new Point(2, 4)),
            "..X..",
            ".X.X.",
            "X.X.X",
            ".X*X.",
            ".*X*.");
    }

    // Rule 7 and comment 3.
    [Fact]
    public void StoneTouchingOneChainThreeTimes_RemovesOneLiberty()
    {
        IGoEngine engine = Load(
            "OOO..",
            "O.O..",
            ".....",
            ".....",
            ".....");

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(1, 1)));

        AssertMarked(
            engine.GetLiberties(new Point(0, 0)),
            "OOO*.",
            "OXO*.",
            "*.*..",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(1, 1)),
            "OOO..",
            "OXO..",
            ".*...",
            ".....",
            ".....");
    }

    // Rule 3.
    [Fact]
    public void MoveJoiningChainsOnAllFourSides_MergesThemIntoOneChain()
    {
        IGoEngine engine = Load(
            "..X..",
            "..X..",
            "XX.XX",
            "..X..",
            "..X..");

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 2)));

        Point[] cross =
        [
            new(2, 0), new(2, 1), new(0, 2), new(1, 2), new(2, 2), new(3, 2), new(4, 2), new(2, 3), new(2, 4),
        ];
        Point[] liberties =
        [
            new(1, 0), new(3, 0), new(0, 1), new(1, 1), new(3, 1), new(4, 1),
            new(0, 3), new(1, 3), new(3, 3), new(4, 3), new(1, 4), new(3, 4),
        ];
        foreach (Point query in new Point[] { new(2, 2), new(2, 0), new(0, 2), new(4, 2), new(2, 4) })
        {
            AssertPoints(cross, engine.GetChain(query));
            AssertPoints(liberties, engine.GetLiberties(query));
        }
    }

    // Comments 4 and 7.
    [Fact]
    public void SingleStoneSuicide_NotAllowed_IsRejected()
    {
        IGoEngine engine = LoadMidGame(
            ".O...",
            "O....",
            ".....",
            ".....",
            ".....");

        AssertRejected(engine, new Point(0, 0), MoveStatus.Suicide);
    }

    // Comments 4 and 7.
    [Fact]
    public void MultiStoneSuicide_NotAllowed_IsRejected()
    {
        IGoEngine engine = LoadMidGame(
            "X.O..",
            "OO...",
            ".....",
            ".....",
            ".....");

        AssertRejected(engine, new Point(1, 0), MoveStatus.Suicide);
    }

    // Rule 7.
    // Multi-stone only: a single-stone suicide recreates the coloring and is Superko.
    [Fact]
    public void SuicideInCorner_Allowed_SelfCapturesChain()
    {
        IGoEngine engine = LoadAllowingSuicide(
            "X.O..",
            "OO...",
            ".....",
            ".....",
            ".....");

        Assert.Equal(MoveResult.SelfCapture(2), engine.Play(new Point(1, 0)));

        PositionSnapshot after = engine.Snapshot();
        AssertBoard(
            after,
            "..O..",
            "OO...",
            ".....",
            ".....",
            ".....");
        Assert.Equal(Color.White, after.ToMove);
        AssertMarked(
            engine.GetLiberties(new Point(2, 0)),
            ".*O*.",
            "OO*..",
            ".....",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(0, 1)),
            "**O..",
            "OO*..",
            "**...",
            ".....",
            ".....");
    }

    // Rule 7.
    [Fact]
    public void SuicideInMiddle_Allowed_SelfCapturesChain()
    {
        IGoEngine engine = LoadAllowingSuicide(
            ".OOO.",
            "OX.XO",
            ".OOO.",
            ".....",
            ".....");

        Assert.Equal(MoveResult.SelfCapture(3), engine.Play(new Point(2, 1)));

        PositionSnapshot after = engine.Snapshot();
        AssertBoard(
            after,
            ".OOO.",
            "O...O",
            ".OOO.",
            ".....",
            ".....");
        Assert.Equal(Color.White, after.ToMove);
        AssertMarked(
            engine.GetLiberties(new Point(2, 0)),
            "*OOO*",
            "O***O",
            ".OOO.",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(0, 1)),
            "*OOO.",
            "O*..O",
            "*OOO.",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(4, 1)),
            ".OOO*",
            "O..*O",
            ".OOO*",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(2, 2)),
            ".OOO.",
            "O***O",
            "*OOO*",
            ".***.",
            ".....");
    }

    // Rule 7 and IGoEngine.
    // 3 stones captured: Black moving gives White 6 + 3 = 9; White moving gives Black 4 + 3 = 7.
    // Catches: assignment instead of addition, or a swapped counter (non-zero start values).
    [Theory]
    [InlineData(Color.Black, 4, 9)]
    [InlineData(Color.White, 7, 6)]
    public void Capture_AddsCapturedToOpponentRemovedCounter(Color mover, int black, int white)
    {
        IGoEngine engine = Load(
            ForMover(
                mover,
                "OO.OX",
                "XX.X.",
                ".....",
                ".....",
                "....."),
            blackStonesRemoved: 4,
            whiteStonesRemoved: 6);

        Assert.Equal(MoveResult.Success(3), engine.Play(new Point(2, 0), mover));

        PositionSnapshot after = engine.Snapshot();
        Assert.Equal(black, after.BlackStonesRemoved);
        Assert.Equal(white, after.WhiteStonesRemoved);
    }

    // Rules 5 and 7.
    [Fact]
    public void WhiteToMove_PlayWithoutColor_CapturesForWhite()
    {
        IGoEngine engine = Load(
            [
                "XX.XO",
                "OO.O.",
                ".....",
                ".....",
                ".....",
            ],
            Color.White,
            blackStonesRemoved: 4,
            whiteStonesRemoved: 6);

        Assert.Equal(MoveResult.Success(3), engine.Play(new Point(2, 0)));

        PositionSnapshot after = engine.Snapshot();
        AssertBoard(
            after,
            "..O.O",
            "OO.O.",
            ".....",
            ".....",
            ".....");
        Assert.Equal(7, after.BlackStonesRemoved);
        Assert.Equal(6, after.WhiteStonesRemoved);
        Assert.Equal(Color.Black, after.ToMove);
        AssertMarked(
            engine.GetLiberties(new Point(0, 1)),
            "**O.O",
            "OO*O.",
            "**...",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(3, 1)),
            "..O*O",
            "OO*O*",
            "...*.",
            ".....",
            ".....");
        AssertMarked(
            engine.GetLiberties(new Point(4, 0)),
            "..O*O",
            "OO.O*",
            ".....",
            ".....",
            ".....");
    }

    // Rule 7 and IGoEngine.
    // 3 own stones removed: Black moving gives 4 + 3 = 7; White moving gives 6 + 3 = 9.
    [Theory]
    [InlineData(Color.Black, 7, 6)]
    [InlineData(Color.White, 4, 9)]
    public void SelfCapture_AddsSelfCapturedToMoverRemovedCounter(Color mover, int black, int white)
    {
        IGoEngine engine = Load(
            ForMover(
                mover,
                ".OOO.",
                "OX.XO",
                ".OOO.",
                ".....",
                "....."),
            blackStonesRemoved: 4,
            whiteStonesRemoved: 6,
            allowSuicide: true);

        Assert.Equal(MoveResult.SelfCapture(3), engine.Play(new Point(2, 1), mover));

        PositionSnapshot after = engine.Snapshot();
        Assert.Equal(black, after.BlackStonesRemoved);
        Assert.Equal(white, after.WhiteStonesRemoved);
    }

    // Rule 8.
    [Fact]
    public void AcceptedPlay_ResetsConsecutivePasses()
    {
        IGoEngine engine = Load(
            [
                ".....",
                ".X...",
                ".....",
                "...O.",
                ".....",
            ],
            consecutivePasses: 1);

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 2)));

        Assert.Equal(0, engine.Snapshot().ConsecutivePasses);
    }

    // Rule 1 and IGoEngine.
    // Catches: an off-board point reported as OutOfBounds before the colour is checked.
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 0, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(3, 5, 0)]
    public void UndefinedColor_Throws(int color, int x, int y)
    {
        IGoEngine engine = Load(
            ".....",
            ".X...",
            ".....",
            ".....",
            ".....");
        PositionSnapshot before = engine.Snapshot();

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Play(new Point(x, y), (Color)color));
        Assert.Equal(before, engine.Snapshot());
    }

    // IGoEngine.
    [Fact]
    public void LibertiesTakenBeforeMove_AreNotChangedByMove()
    {
        IGoEngine engine = Load(
            ".....",
            ".XX..",
            ".....",
            ".....",
            ".....");
        IReadOnlySet<Point> before = engine.GetLiberties(new Point(1, 1));

        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(1, 0), Color.White));

        AssertMarked(
            before,
            ".**..",
            "*XX*.",
            ".**..",
            ".....",
            ".....");
        Assert.DoesNotContain(new Point(1, 0), engine.GetLiberties(new Point(1, 1)));
    }

    // Rules 5, 6 and 8.
    [Fact]
    public void Pass_MidGame_ChangesOnlyTurnAndPassCount()
    {
        IGoEngine engine = Load(Endgame, blackStonesRemoved: 4, whiteStonesRemoved: 6);

        Assert.Equal(MoveResult.Success(0), engine.Pass());

        PositionSnapshot after = engine.Snapshot();
        Assert.Equal(
            Diagram.Parse(Endgame, Color.White, consecutivePasses: 1, blackStonesRemoved: 4, whiteStonesRemoved: 6),
            after);
        Assert.False(after.IsOver);
    }

    // Rule 6 and IGoEngine.
    [Fact]
    public void PassWhiteOnFreshBoard_TurnGoesToBlack()
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));

        Assert.Equal(MoveResult.Success(0), engine.Pass(Color.White));

        PositionSnapshot after = engine.Snapshot();
        Assert.Equal(Color.Black, after.ToMove);
        Assert.Equal(1, after.ConsecutivePasses);
    }

    // Rule 5 and IGoEngine.
    [Fact]
    public void WhiteToMove_PassWithoutColor_PassesForWhite()
    {
        IGoEngine engine = Load(Endgame, Color.White, blackStonesRemoved: 4, whiteStonesRemoved: 6);

        Assert.Equal(MoveResult.Success(0), engine.Pass());

        Assert.Equal(
            Diagram.Parse(Endgame, Color.Black, consecutivePasses: 1, blackStonesRemoved: 4, whiteStonesRemoved: 6),
            engine.Snapshot());
    }

    // Rule 8 and IGoEngine.
    [Theory]
    [InlineData(Color.Black, Color.White)]
    [InlineData(Color.Black, Color.Black)]
    [InlineData(Color.White, Color.Black)]
    [InlineData(Color.White, Color.White)]
    public void TwoConsecutivePasses_EndGame(Color first, Color second)
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));

        Assert.Equal(MoveResult.Success(0), engine.Pass(first));
        Assert.False(engine.Snapshot().IsOver);

        Assert.Equal(MoveResult.Success(0), engine.Pass(second));
        PositionSnapshot after = engine.Snapshot();
        Assert.True(after.IsOver);
        Assert.Equal(PositionSnapshot.PassesToEndGame, after.ConsecutivePasses);
    }

    // Rule 8.
    [Fact]
    public void PassPlayPass_DoesNotEndGame()
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));

        Assert.Equal(MoveResult.Success(0), engine.Pass());
        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 2)));
        Assert.Equal(MoveResult.Success(0), engine.Pass());

        PositionSnapshot after = engine.Snapshot();
        Assert.False(after.IsOver);
        Assert.Equal(1, after.ConsecutivePasses);
    }

    // Rule 8 and IGoEngine.
    // Catches: OutOfBounds, Occupied or Suicide reported before GameOver.
    [Theory]
    [InlineData(Turn.PlayNoColor_Empty_3_3)]
    [InlineData(Turn.PlayNoColor_Occupied_2_1)]
    [InlineData(Turn.PlayNoColor_OffBoard_Minus1_0)]
    [InlineData(Turn.PlayNoColor_Suicide_0_0)]
    [InlineData(Turn.PlayWhite_Empty_3_3)]
    [InlineData(Turn.PassNoColor)]
    [InlineData(Turn.PassWhite)]
    public void LoadedGameOver_EveryTurnIsRejected(Turn turn)
    {
        IGoEngine engine = Load(Endgame, consecutivePasses: 2, blackStonesRemoved: 4, whiteStonesRemoved: 6);

        AssertRejected(engine, () => Call(engine, turn), MoveStatus.GameOver);
    }

    // Rule 8.
    [Theory]
    [InlineData(Turn.PlayNoColor_Empty_3_3)]
    [InlineData(Turn.PlayNoColor_Occupied_2_1)]
    [InlineData(Turn.PlayNoColor_OffBoard_Minus1_0)]
    [InlineData(Turn.PlayNoColor_Suicide_0_0)]
    [InlineData(Turn.PlayWhite_Empty_3_3)]
    [InlineData(Turn.PassNoColor)]
    [InlineData(Turn.PassWhite)]
    public void GameEndedByTwoPasses_EveryTurnIsRejected(Turn turn)
    {
        IGoEngine engine = Load(Endgame, blackStonesRemoved: 4, whiteStonesRemoved: 6);
        Assert.Equal(MoveResult.Success(0), engine.Pass());
        Assert.Equal(MoveResult.Success(0), engine.Pass());

        AssertRejected(engine, () => Call(engine, turn), MoveStatus.GameOver);
    }

    // Rule 1 and IGoEngine.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 0)]
    [InlineData(0, 2)]
    [InlineData(3, 2)]
    public void PassUndefinedColor_Throws(int color, int consecutivePasses)
    {
        IGoEngine engine = Load(
            Endgame, consecutivePasses: consecutivePasses, blackStonesRemoved: 4, whiteStonesRemoved: 6);
        PositionSnapshot before = engine.Snapshot();

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Pass((Color)color));
        Assert.Equal(before, engine.Snapshot());
    }

    // IGoEngine.
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void PlayUndefinedColor_AfterGameOver_Throws(int color)
    {
        IGoEngine engine = Load(Endgame, consecutivePasses: 2, blackStonesRemoved: 4, whiteStonesRemoved: 6);
        PositionSnapshot before = engine.Snapshot();

        Assert.Throws<ArgumentOutOfRangeException>(() => engine.Play(new Point(3, 3), (Color)color));
        Assert.Equal(before, engine.Snapshot());
    }

    // IGoEngine.
    // Catches: an undo entry pushed before the colour is checked, so Undo reverts nothing.
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void PlayUndefinedColor_AfterAcceptedMove_ChangesNothing_UndoRevertsThatMove(int color)
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));
        EngineState start = CaptureState(engine);
        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 2)));

        AssertThrowsAndChangesNothing<ArgumentOutOfRangeException>(
            engine, () => engine.Play(new Point(3, 3), (Color)color), undoTo: start);
    }

    // T12, IGoEngine: a rejected Play changes nothing, the undo history included.
    // Catches: an undo entry pushed before a rule rejects the move, so Undo reverts nothing.
    // (0, 0) is suicide for White, (4, 4) for Black; Black plays (2, 2) first.
    [Theory]
    [InlineData(2, 2, Color.Black, MoveStatus.Occupied)]
    [InlineData(2, 2, Color.White, MoveStatus.Occupied)]
    [InlineData(5, 2, Color.Black, MoveStatus.OutOfBounds)]
    [InlineData(-1, 0, Color.White, MoveStatus.OutOfBounds)]
    [InlineData(0, 0, Color.White, MoveStatus.Suicide)]
    [InlineData(4, 4, Color.Black, MoveStatus.Suicide)]
    public void RejectedPlayWithColor_AfterAcceptedMove_ChangesNothing_UndoRevertsThatMove(
        int x, int y, Color color, MoveStatus status)
    {
        IGoEngine engine = Load(
            ".X...",
            "X....",
            ".....",
            "....O",
            "...O.");
        EngineState start = CaptureState(engine);
        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 2)));

        AssertRejected(engine, new Point(x, y), color, status, undoTo: start);
    }

    // IGoEngine.
    // Catches: an undo entry pushed before the colour is checked, so Undo reverts nothing.
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void PassUndefinedColor_AfterAcceptedMove_ChangesNothing_UndoRevertsThatMove(int color)
    {
        IGoEngine engine = CreateEngine(RuleSet.CreateForTests(5));
        EngineState start = CaptureState(engine);
        Assert.Equal(MoveResult.Success(0), engine.Play(new Point(2, 2)));

        AssertThrowsAndChangesNothing<ArgumentOutOfRangeException>(
            engine, () => engine.Pass((Color)color), undoTo: start);
    }
}
