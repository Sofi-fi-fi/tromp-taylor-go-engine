using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.MonteCarlo;

public class MonteCarloMovePickerTests
{
    private const int RandomPositions = 30;

    private static readonly GoGameFactory Factory = new();

    // Black to move. The White chain on the third row is in atari at (0, 3): capturing it gives Black
    // 28 points against 21, otherwise White connects and has 28 against 21; komi 0.5 decides either way.
    private static readonly string[] CapturePosition =
    [
        "..X..X.",
        "XXXXXXX",
        "OOOOOOX",
        ".XXXXXX",
        "OOOOOOO",
        "OOOOOOO",
        "..O..O.",
    ];

    private static readonly Point CapturePoint = new(0, 3);

    // Every empty point is a Black eye, and a White stone on any of them is suicide.
    private static readonly string[] NoLegalCandidatePosition = ["X.X", ".X.", "X.X"];

    public static TheoryData<Color, int> ColorsAndBudgets => new()
    {
        { Color.Black, 0 },
        { Color.Black, 5 },
        { Color.White, 0 },
        { Color.White, 5 },
    };

    public static TheoryData<Color> Colors => new() { Color.Black, Color.White };

    [Fact]
    public void Constructor_NullFactory_Throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new MonteCarloMovePicker(null!, 1));

        Assert.Equal("factory", exception.ParamName);
    }

    [Fact]
    public void Constructor_NegativePlayouts_Throws()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new MonteCarloMovePicker(Factory, -1));

        Assert.Equal("playouts", exception.ParamName);
    }

    [Fact]
    public void Constructor_ZeroPlayouts_IsAccepted()
    {
        _ = new MonteCarloMovePicker(Factory, 0);
    }

    [Fact]
    public void Choose_NullGame_Throws()
    {
        var picker = new MonteCarloMovePicker(Factory, 1);

        var exception = Assert.Throws<ArgumentNullException>(
            () => picker.Choose(null!, RuleSet.CreateForTests(5), Color.Black, 7.5m, new Random(1)));

        Assert.Equal("game", exception.ParamName);
    }

    [Fact]
    public void Choose_NullRules_Throws()
    {
        var picker = new MonteCarloMovePicker(Factory, 1);
        IGoEngine game = Factory.NewGame(RuleSet.CreateForTests(5));

        var exception = Assert.Throws<ArgumentNullException>(
            () => picker.Choose(game, null!, Color.Black, 7.5m, new Random(1)));

        Assert.Equal("rules", exception.ParamName);
    }

    [Fact]
    public void Choose_NullRandom_Throws()
    {
        var picker = new MonteCarloMovePicker(Factory, 1);
        IGoEngine game = Factory.NewGame(RuleSet.CreateForTests(5));

        var exception = Assert.Throws<ArgumentNullException>(
            () => picker.Choose(game, RuleSet.CreateForTests(5), Color.Black, 7.5m, null!));

        Assert.Equal("random", exception.ParamName);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void Choose_RulesOfAnotherSize_Throws(int rulesSize)
    {
        var picker = new MonteCarloMovePicker(Factory, 1);
        IGoEngine game = Factory.NewGame(RuleSet.CreateForTests(5));

        var exception = Assert.Throws<ArgumentException>(
            () => picker.Choose(game, RuleSet.CreateForTests(rulesSize), Color.Black, 7.5m, new Random(1)));

        Assert.Equal("rules", exception.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Choose_UndefinedColor_Throws(int color)
    {
        var picker = new MonteCarloMovePicker(Factory, 1);
        IGoEngine game = Factory.NewGame(RuleSet.CreateForTests(5));

        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => picker.Choose(game, RuleSet.CreateForTests(5), (Color)color, 7.5m, new Random(1)));

        Assert.Equal("color", exception.ParamName);
    }

    [Theory]
    [MemberData(nameof(ColorsAndBudgets))]
    public void Choose_LeavesTheGameAndItsUndoChainUnchanged(Color color, int playouts)
    {
        RuleSet rules = RuleSet.CreateForTests(5);
        IGoEngine game = KoGame(rules);
        IGoEngine twin = KoGame(rules);
        PositionSnapshot before = game.Snapshot();

        new MonteCarloMovePicker(Factory, playouts).Choose(game, rules, color, rules.Komi, new Random(3));

        Assert.Equal(before, game.Snapshot());
        while (true)
        {
            bool undone = game.Undo();
            Assert.Equal(twin.Undo(), undone);
            Assert.Equal(twin.Snapshot(), game.Snapshot());
            if (!undone)
            {
                break;
            }
        }
    }

    // Catches: legality tested on a loaded copy, whose superko history does not hold the position before the capture.
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Choose_NeverRetakesAKoThatTheRealHistoryForbids(int playouts)
    {
        RuleSet rules = RuleSet.CreateForTests(5);
        IGoEngine game = KoGame(rules);
        var picker = new MonteCarloMovePicker(Factory, playouts);

        for (int seed = 0; seed < 50; seed++)
        {
            Assert.NotEqual(new Point(2, 1), picker.Choose(game, rules, Color.Black, rules.Komi, new Random(seed)));
        }
    }

    [Theory]
    [MemberData(nameof(ColorsAndBudgets))]
    public void Choose_OnRandomPositions_ReturnsALegalNonEyeMoveOrPassesOnlyWhenNoneIsLegal(Color color, int playouts)
    {
        var picker = new MonteCarloMovePicker(Factory, playouts);
        for (int seed = 0; seed < RandomPositions; seed++)
        {
            IGoEngine game = RandomGame(seed, out RuleSet rules);
            PositionSnapshot position = game.Snapshot();

            Point? choice = picker.Choose(game, rules, color, rules.Komi, new Random(seed));

            string context = $"seed {seed}: {Diagram.Format(position)}";
            if (choice is null)
            {
                Assert.All(TodaysCandidates(position, color), point => Assert.False(IsLegal(game, point, color), context));
            }
            else
            {
                Assert.False(TodaysIsOwnEye(position, choice.Value, color.ToPointState()), context);
                Assert.True(game.Play(choice.Value, color).IsOk, context);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Colors))]
    public void ZeroPlayouts_ChoosesLikeTodaysGenmoveAndConsumesTheSameRandomness(Color color)
    {
        var picker = new MonteCarloMovePicker(Factory, 0);
        for (int position = 0; position < RandomPositions; position++)
        {
            IGoEngine game = RandomGame(position, out RuleSet rules);
            for (int seed = 0; seed < 5; seed++)
            {
                var pickerRandom = new Random(seed);
                var oracleRandom = new Random(seed);

                Point? choice = picker.Choose(game, rules, color, rules.Komi, pickerRandom);

                Assert.Equal(TodaysChoice(game, color, oracleRandom), choice);
                Assert.Equal(oracleRandom.Next(), pickerRandom.Next());
            }
        }
    }

    // With fewer playouts than legal candidates only the first ones in shuffled order are evaluated.
    [Theory]
    [MemberData(nameof(Colors))]
    public void OnePlayout_ChoosesTheFirstLegalCandidateLikeZeroPlayouts(Color color)
    {
        var zero = new MonteCarloMovePicker(Factory, 0);
        var one = new MonteCarloMovePicker(Factory, 1);
        for (int position = 0; position < RandomPositions; position++)
        {
            IGoEngine game = RandomGame(position, out RuleSet rules);
            for (int seed = 0; seed < 5; seed++)
            {
                Assert.Equal(
                    zero.Choose(game, rules, color, rules.Komi, new Random(seed)),
                    one.Choose(game, rules, color, rules.Komi, new Random(seed)));
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    public void Choose_SameSeedAndPosition_SameAnswer(int playouts)
    {
        for (int position = 0; position < 10; position++)
        {
            IGoEngine first = RandomGame(position, out RuleSet rules);
            IGoEngine second = RandomGame(position, out _);

            Point? a = new MonteCarloMovePicker(Factory, playouts).Choose(first, rules, Color.Black, rules.Komi, new Random(7));
            Point? b = new MonteCarloMovePicker(Factory, playouts).Choose(second, rules, Color.Black, rules.Komi, new Random(7));

            Assert.Equal(a, b);
        }
    }

    [Fact]
    public void ZeroPlayouts_LoadsNoPlayoutGame()
    {
        RuleSet rules = RuleSet.CreateForTests(7, komi: 0.5m);
        var factory = new RecordingFactory();

        new MonteCarloMovePicker(factory, 0).Choose(Factory.Load(rules, Diagram.Parse(CapturePosition)), rules, Color.Black, 0.5m, new Random(1));

        Assert.Empty(factory.Loads);
    }

    // Round-robin: the first pass loads every legal candidate's position once, later passes repeat that order.
    [Theory]
    [MemberData(nameof(Colors))]
    public void Playouts_AreSpreadRoundRobinOverTheLegalCandidates(Color color)
    {
        RuleSet rules = RuleSet.CreateForTests(7, komi: 0.5m);
        IGoEngine game = Factory.Load(rules, Diagram.Parse(CapturePosition));
        PositionSnapshot[] afterLegal = AfterLegalMoves(game, color);
        int count = afterLegal.Length;
        var factory = new RecordingFactory();

        new MonteCarloMovePicker(factory, 2 * count + 1).Choose(game, rules, color, 0.5m, new Random(1));

        Assert.Equal(2 * count + 1, factory.Loads.Count);
        Assert.All(factory.Loads, load => Assert.Same(rules, load.Rules));
        PositionSnapshot[] firstPass = [.. factory.Loads.Take(count).Select(load => load.Position)];
        Assert.Equal(count, firstPass.Distinct().Count());
        Assert.True(firstPass.ToHashSet().SetEquals(afterLegal));
        for (int i = count; i < factory.Loads.Count; i++)
        {
            Assert.Equal(firstPass[i % count], factory.Loads[i].Position);
        }
    }

    [Fact]
    public void FewerPlayoutsThanCandidates_LoadsEachEvaluatedCandidateOnce()
    {
        RuleSet rules = RuleSet.CreateForTests(7, komi: 0.5m);
        IGoEngine game = Factory.Load(rules, Diagram.Parse(CapturePosition));
        PositionSnapshot[] afterLegal = AfterLegalMoves(game, Color.Black);
        var factory = new RecordingFactory();

        new MonteCarloMovePicker(factory, afterLegal.Length - 2).Choose(game, rules, Color.Black, 0.5m, new Random(1));

        Assert.Equal(afterLegal.Length - 2, factory.Loads.Count);
        Assert.Equal(afterLegal.Length - 2, factory.Loads.Select(load => load.Position).Distinct().Count());
        Assert.All(factory.Loads, load => Assert.Contains(load.Position, afterLegal));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void TwoHundredPlayouts_BlackCapturesTheChainInAtari(int seed)
    {
        RuleSet rules = RuleSet.CreateForTests(7, komi: 0.5m);
        IGoEngine game = Factory.Load(rules, Diagram.Parse(CapturePosition));

        Point? choice = new MonteCarloMovePicker(Factory, 200).Choose(game, rules, Color.Black, 0.5m, new Random(seed));

        Assert.Equal(CapturePoint, choice);
    }

    // The same position with colors swapped: komi still favours White by 0.5, so only the capture wins for White.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void TwoHundredPlayouts_WhiteCapturesTheChainInAtari(int seed)
    {
        RuleSet rules = RuleSet.CreateForTests(7, komi: 0.5m);
        IGoEngine game = Factory.Load(rules, ColorSwap.Apply(Diagram.Parse(CapturePosition)));

        Point? choice = new MonteCarloMovePicker(Factory, 200).Choose(game, rules, Color.White, 0.5m, new Random(seed));

        Assert.Equal(CapturePoint, choice);
    }

    // The rule set's komi of 100 loses every playout for Black and wins every one for White, so with it all
    // candidates tie and the first in shuffled order is returned; only the komi argument makes the capture matter.
    [Theory]
    [MemberData(nameof(Colors))]
    public void Playouts_AreJudgedByTheKomiArgumentNotTheRuleSetKomi(Color color)
    {
        RuleSet rules = RuleSet.CreateForTests(7, komi: 100m);
        PositionSnapshot black = Diagram.Parse(CapturePosition);
        IGoEngine game = Factory.Load(rules, color == Color.Black ? black : ColorSwap.Apply(black));
        var picker = new MonteCarloMovePicker(Factory, 200);

        for (int seed = 1; seed <= 5; seed++)
        {
            Assert.Equal(CapturePoint, picker.Choose(game, rules, color, 0.5m, new Random(seed)));
        }
    }

    // Komi 1000 is beyond any area margin: Black loses every playout and White wins every one, so all candidates tie.
    [Theory]
    [MemberData(nameof(Colors))]
    public void TiedPlayouts_ChooseTheFirstLegalCandidateLikeZeroPlayouts(Color color)
    {
        RuleSet rules = RuleSet.CreateForTests(7, komi: 0.5m);
        IGoEngine game = Factory.Load(rules, Diagram.Parse(CapturePosition));
        int twoEach = 2 * AfterLegalMoves(game, color).Length;
        var zero = new MonteCarloMovePicker(Factory, 0);
        var tied = new MonteCarloMovePicker(Factory, twoEach);

        for (int seed = 1; seed <= 5; seed++)
        {
            Assert.Equal(
                zero.Choose(game, rules, color, 1000m, new Random(seed)),
                tied.Choose(game, rules, color, 1000m, new Random(seed)));
        }
    }

    // The expected factor 3 is a literal, so a changed constant fails here.
    [Theory]
    [InlineData(5, false)]
    [InlineData(7, false)]
    [InlineData(5, true)] // Catches: a pass count that a move does not reset, which ends the game at White's second pass.
    public void Playout_ThatNeverEnds_StopsAfterThreeMovesPerPoint(int size, bool whiteAlwaysPasses)
    {
        RuleSet rules = RuleSet.CreateForTests(size);
        var factory = new UnchangingFactory(whiteAlwaysPasses ? [Color.White] : []);

        new MonteCarloMovePicker(factory, 1).Choose(Factory.NewGame(rules), rules, Color.Black, 7.5m, new Random(1));

        Assert.Equal(3 * size * size, factory.Moves);
    }

    [Fact]
    public void Playout_StopsAfterTwoConsecutivePasses()
    {
        RuleSet rules = RuleSet.CreateForTests(5);
        var factory = new UnchangingFactory([Color.Black, Color.White]);

        new MonteCarloMovePicker(factory, 1).Choose(Factory.NewGame(rules), rules, Color.Black, 7.5m, new Random(1));

        Assert.Equal(2, factory.Moves);
    }

    // The position never changes, so moves taken in a fixed order would all be the same point.
    [Fact]
    public void Playout_PicksItsMovesAtRandom()
    {
        RuleSet rules = RuleSet.CreateForTests(5);
        var factory = new UnchangingFactory([]);

        new MonteCarloMovePicker(factory, 1).Choose(Factory.NewGame(rules), rules, Color.Black, 7.5m, new Random(1));

        Assert.True(factory.Played.Distinct().Count() > 1);
    }

    [Theory]
    [MemberData(nameof(ColorsAndBudgets))]
    public void NoLegalCandidate_Passes(Color color, int playouts)
    {
        RuleSet rules = RuleSet.CreateForTests(3);
        IGoEngine game = Factory.Load(rules, Diagram.Parse(NoLegalCandidatePosition));
        var factory = new RecordingFactory();

        Point? choice = new MonteCarloMovePicker(factory, playouts).Choose(game, rules, color, rules.Komi, new Random(1));

        Assert.Null(choice);
        Assert.Empty(factory.Loads);
    }

    [Theory]
    [InlineData(10, 5, 4, Color.Black, 1.0)]
    [InlineData(10, 5, 6, Color.Black, 0.0)]
    [InlineData(10, 5, 5, Color.Black, 0.5)]
    [InlineData(5, 10, -6, Color.Black, 1.0)]
    [InlineData(10, 5, 4, Color.White, 0.0)]
    [InlineData(10, 5, 6, Color.White, 1.0)]
    [InlineData(10, 5, 5, Color.White, 0.5)]
    [InlineData(5, 10, -6, Color.White, 0.0)]
    public void Outcome_IsWinLossOrHalfForADraw(int blackArea, int whiteArea, int komi, Color color, double expected)
    {
        Assert.Equal(expected, MonteCarloMovePicker.Outcome(blackArea, whiteArea, komi, color));
    }

    // Black's (2, 1) was just captured by White's (1, 1): retaking at (2, 1) would repeat the earlier coloring.
    private static IGoEngine KoGame(RuleSet rules)
    {
        IGoEngine game = Factory.NewGame(rules);
        (int X, int Y, Color Color)[] moves =
        [
            (1, 0, Color.Black), (2, 0, Color.White), (0, 1, Color.Black), (3, 1, Color.White),
            (1, 2, Color.Black), (2, 2, Color.White), (2, 1, Color.Black), (1, 1, Color.White),
        ];
        foreach ((int x, int y, Color color) in moves)
        {
            Assert.True(game.Play(new Point(x, y), color).IsOk);
        }

        return game;
    }

    // Random stones of random colors on 5x5 to 7x7, with and without suicide: captures, kos and dense boards.
    private static IGoEngine RandomGame(int seed, out RuleSet rules)
    {
        var random = new Random(seed);
        int size = 5 + seed % 3;
        rules = RuleSet.CreateForTests(size, allowSuicide: seed % 2 == 1);
        IGoEngine game = Factory.NewGame(rules);
        int attempts = random.Next(size * size * 2);
        for (int i = 0; i < attempts; i++)
        {
            game.Play(new Point(random.Next(size), random.Next(size)), random.Next(2) == 0 ? Color.Black : Color.White);
        }

        return game;
    }

    private static PositionSnapshot[] AfterLegalMoves(IGoEngine game, Color color)
    {
        var after = new List<PositionSnapshot>();
        foreach (Point point in TodaysCandidates(game.Snapshot(), color))
        {
            if (game.Play(point, color).IsOk)
            {
                after.Add(game.Snapshot());
                Assert.True(game.Undo());
            }
        }

        return [.. after];
    }

    private static bool IsLegal(IGoEngine game, Point point, Color color)
    {
        if (!game.Play(point, color).IsOk)
        {
            return false;
        }

        Assert.True(game.Undo());
        return true;
    }

    // The oracle: GtpEngine.GenMove's choice before Monte Carlo, copied, except that it undoes the move it finds.
    private static Point? TodaysChoice(IGoEngine game, Color color, Random random)
    {
        Point[] candidates = TodaysCandidates(game.Snapshot(), color);
        random.Shuffle(candidates);
        foreach (Point point in candidates)
        {
            if (game.Play(point, color).IsOk)
            {
                Assert.True(game.Undo());
                return point;
            }
        }

        return null;
    }

    private static Point[] TodaysCandidates(PositionSnapshot position, Color color)
    {
        PointState own = color.ToPointState();
        var candidates = new List<Point>();
        for (int y = 0; y < position.Size; y++)
        {
            for (int x = 0; x < position.Size; x++)
            {
                var point = new Point(x, y);
                if (position[point] == PointState.Empty && !TodaysIsOwnEye(position, point, own))
                {
                    candidates.Add(point);
                }
            }
        }

        return [.. candidates];
    }

    private static bool TodaysIsOwnEye(PositionSnapshot position, Point point, PointState own)
    {
        Point[] neighbours =
        [
            point with { X = point.X - 1 },
            point with { X = point.X + 1 },
            point with { Y = point.Y - 1 },
            point with { Y = point.Y + 1 },
        ];
        return neighbours.Where(position.Contains).All(neighbour => position[neighbour] == own);
    }

    // Its games never change and accept every move except those of the rejected colors, so unless both colors
    // are rejected nothing but the cap ends a playout.
    private sealed class UnchangingFactory(Color[] rejected) : IGoEngineFactory
    {
        private Color[] Rejected { get; } = rejected;

        // Far above any expected cap: without one the test fails here instead of hanging.
        private const int Limit = 10_000;

        // Accepted moves and passes of all games.
        public int Moves { get; private set; }

        public List<Point> Played { get; } = [];

        public IGoEngine NewGame(RuleSet rules)
        {
            throw new NotSupportedException();
        }

        public IGoEngine Load(RuleSet rules, PositionSnapshot position)
        {
            return new UnchangingGame(this, position);
        }

        private MoveResult Accept()
        {
            Moves++;
            return Moves <= Limit
                ? MoveResult.Success(0)
                : throw new InvalidOperationException("The playout has no move cap.");
        }

        private sealed class UnchangingGame(UnchangingFactory owner, PositionSnapshot position) : IGoEngine
        {
            public MoveResult Play(Point point, Color color)
            {
                if (owner.Rejected.Contains(color))
                {
                    return MoveResult.Rejected(MoveStatus.Suicide);
                }

                owner.Played.Add(point);
                return owner.Accept();
            }

            public PositionSnapshot Snapshot()
            {
                return position;
            }

            public ScoreResult Score()
            {
                return new ScoreResult(0, 0, position.Size * position.Size, 0m);
            }

            public MoveResult Play(Point point)
            {
                throw new NotSupportedException();
            }

            public MoveResult Pass()
            {
                throw new NotSupportedException();
            }

            public MoveResult Pass(Color color)
            {
                return owner.Accept();
            }

            public bool Undo()
            {
                throw new NotSupportedException();
            }

            public IReadOnlySet<Point> GetChain(Point point)
            {
                throw new NotSupportedException();
            }

            public IReadOnlySet<Point> GetLiberties(Point point)
            {
                throw new NotSupportedException();
            }
        }
    }

    private sealed class RecordingFactory : IGoEngineFactory
    {
        public List<(RuleSet Rules, PositionSnapshot Position)> Loads { get; } = [];

        // The picker plays on the caller's game and loads playout games; a new empty game is never right.
        public IGoEngine NewGame(RuleSet rules)
        {
            throw new NotSupportedException();
        }

        public IGoEngine Load(RuleSet rules, PositionSnapshot position)
        {
            Loads.Add((rules, position));
            return Factory.Load(rules, position);
        }
    }
}
