using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Core.Benson;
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

    private static readonly RuleSet Rules9 = RuleSet.CreateForTests(9);

    private static readonly RuleSet Rules3Suicide = RuleSet.CreateForTests(3, allowSuicide: true);

    // Black and White each have one chain with two one-point eyes.
    private static readonly string[] TwoPassAliveChains =
    [
        ".X.X.....",
        "XXXX.....",
        ".........",
        ".........",
        ".........",
        ".........",
        ".........",
        ".....OOOO",
        ".....O.O.",
    ];

    private static readonly string[] OneEye =
    [
        ".X.......",
        "XX.......",
        ".........",
        ".........",
        ".........",
        ".........",
        "......O..",
        ".........",
        ".........",
    ];

    // Black has a one-point eye and a plus-shaped eye whose centre holds a White stone, so every empty point
    // of the big eye is a Black liberty.
    private static readonly string[] WhiteStoneInsideBigEye =
    [
        ".XXXX....",
        "XX.XX....",
        "X.O.X....",
        "XX.XX....",
        "XXXXX....",
        ".........",
        ".........",
        ".........",
        ".........",
    ];

    private static readonly string[] SuicideCounterexample =
    [
        "..X",
        "OO.",
        ".O.",
    ];

    private static readonly string[] BlackStoneWithoutLiberties =
    [
        "XO.",
        "O..",
        "...",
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

    // Catches: a guard that analyses one color only, or names the stone first in board order.
    [Theory]
    [InlineData(PointState.Black)]
    [InlineData(PointState.White)]
    public void PassAliveChain_Throws(PointState color)
    {
        PositionSnapshot position = Diagram.Parse(TwoPassAliveChains);
        Point[] chain = [.. Enumerable.Reverse(Stones(position, color))];

        ArgumentException error = AssertRefused(Rules9, position, chain, "deadStones");

        Assert.Contains($"({chain[0].X}, {chain[0].Y})", error.Message);
    }

    [Fact]
    public void ChainWithOneEye_CanBeMarked()
    {
        PositionSnapshot position = Diagram.Parse(OneEye);
        Point[] chain = Stones(position, PointState.Black);
        PositionSnapshot cleared = Diagram.Parse([.. OneEye.Select(row => row.Replace('X', '.'))]);

        DeadStoneMarker.Validate(Rules9, position, chain);

        Assert.Equal(new GoGameFactory().Load(Rules9, cleared).Score(), DeadStoneMarker.Score(Rules9, position, chain));
    }

    // Judged as given: the marked chains are still on the board while the players agree, so marking one
    // chain must not make another one markable.
    [Fact]
    public void PassAlive_IsJudgedBeforeTheOtherMarkedChainsAreRemoved()
    {
        PositionSnapshot position = Diagram.Parse(WhiteStoneInsideBigEye);
        Point[] black = Stones(position, PointState.Black);

        // Guard: without the White stone the big eye has an inner point, so Black is not pass-alive.
        PositionSnapshot cleared = Diagram.Parse([.. WhiteStoneInsideBigEye.Select(row => row.Replace('O', '.'))]);
        DeadStoneMarker.Validate(Rules9, cleared, black);

        ArgumentException error = AssertRefused(Rules9, position, [new Point(2, 2), .. black], "deadStones");
        Assert.Contains($"({black[0].X}, {black[0].Y})", error.Message);
    }

    // With suicide allowed White's A2 B2 B1 are captured although Benson finds them pass-alive: Black plays
    // A3 B3 C2 C1 (the last a suicide removing the five-stone chain, C3 included), the same four again, then A1.
    [Fact]
    public void SuicideAllowed_NonEmptyMarkingThrows()
    {
        PositionSnapshot position = Diagram.Parse(SuicideCounterexample);
        Point[] black = [new Point(2, 0)];

        // Guard: the same marking is accepted when suicide is forbidden.
        DeadStoneMarker.Validate(RuleSet.CreateForTests(3), position, black);

        ArgumentException error = AssertRefused(Rules3Suicide, position, black, "rules");
        Assert.Contains("suicide", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SuicideAllowed_EmptyMarkingGivesTheOrdinaryScore()
    {
        PositionSnapshot position = Diagram.Parse(SuicideCounterexample);

        DeadStoneMarker.Validate(Rules3Suicide, position, []);

        Assert.Equal(new GoGameFactory().Load(Rules3Suicide, position).Score(), DeadStoneMarker.Score(Rules3Suicide, position, []));
    }

    [Fact]
    public void BoardFullOfBlack_ThrowsAsLoadDoes()
    {
        AssertRefusedAsLoad(new PositionSnapshot(9, Enumerable.Repeat(PointState.Black, 81).ToArray(), Color.Black, 0, 0, 0));
    }

    [Fact]
    public void StoneWithoutLiberties_ThrowsAsLoadDoes()
    {
        AssertRefusedAsLoad(Diagram.Parse(BlackStoneWithoutLiberties));
    }

    [Fact]
    public void NullMarking_IsCheckedBeforeTheSize()
    {
        PositionSnapshot position = Diagram.Parse(TwoStoneChain);

        Assert.Throws<ArgumentNullException>("deadStones", () => DeadStoneMarker.Validate(Rules9, position, null!));
        Assert.Throws<ArgumentNullException>("deadStones", () => DeadStoneMarker.Score(Rules9, position, null!));
    }

    [Fact]
    public void Size_IsCheckedBeforeAChainWithoutLiberties()
    {
        ArgumentException error = AssertRefused(Rules9, Diagram.Parse(BlackStoneWithoutLiberties), [], "position");

        Assert.Contains("3x3", error.Message);
    }

    [Fact]
    public void ChainWithoutLiberties_IsCheckedBeforeSuicide()
    {
        ArgumentException error = AssertRefused(
            Rules3Suicide, Diagram.Parse(BlackStoneWithoutLiberties), [new Point(1, 0)], "position");

        Assert.Contains("liberties", error.Message);
    }

    [Fact]
    public void Suicide_IsCheckedBeforeThePoints()
    {
        AssertRefused(Rules3Suicide, Diagram.Parse(SuicideCounterexample), [new Point(-1, 0)], "rules");
    }

    [Fact]
    public void PartlyMarked_IsCheckedBeforePassAlive()
    {
        PositionSnapshot position = Diagram.Parse(TwoPassAliveChains);
        Point[] black = Stones(position, PointState.Black);

        ArgumentException error = AssertRefused(Rules9, position, black[1..], "deadStones");

        Assert.Contains("partly", error.Message);
    }

    // Catches: every partly marked check run before the first pass-alive check.
    [Fact]
    public void PassAlivePointBeforeAPartlyMarkedPoint_ThePassAliveOneIsNamed()
    {
        PositionSnapshot position = Diagram.Parse(TwoPassAliveChains);
        Point[] black = Stones(position, PointState.Black);

        ArgumentException error = AssertRefused(Rules9, position, [.. black, new Point(5, 7)], "deadStones");

        Assert.Contains($"({black[0].X}, {black[0].Y})", error.Message);
        Assert.DoesNotContain("partly", error.Message);
    }

    [SeededProperty]
    public Property ValidateAndScore_ThrowTheSame()
    {
        return Prop.ForAll(Arb.From(Gen.Choose(0, int.MaxValue - 1)), seed =>
        {
            (RuleSet rules, PositionSnapshot position, Point[] dead) = RandomMarking(seed);

            Exception? validate = Record.Exception(() => DeadStoneMarker.Validate(rules, position, dead));
            Exception? score = Record.Exception(() => DeadStoneMarker.Score(rules, position, dead));

            Assert.Equal(score?.GetType(), validate?.GetType());
            Assert.Equal((score as ArgumentException)?.ParamName, (validate as ArgumentException)?.ParamName);
        });
    }

    // Half legal positions from random play, half random colorings that may hold a chain without liberties;
    // the marking mixes whole chains with arbitrary points, some off the board.
    private static (RuleSet Rules, PositionSnapshot Position, Point[] Dead) RandomMarking(int seed)
    {
        Random random = new(seed);
        int size = random.Next(2, 6);
        RuleSet rules = RuleSet.CreateForTests(random.Next(8) == 0 ? size + 1 : size, allowSuicide: random.Next(4) == 0);
        PositionSnapshot position = random.Next(2) == 0
            ? BensonBoards.RandomPlay(random.Next(), size)
            : new PositionSnapshot(
                size,
                [.. Enumerable.Range(0, size * size).Select(_ => random.Next(5) switch
                {
                    0 => PointState.Black,
                    1 => PointState.White,
                    _ => PointState.Empty,
                })],
                Color.Black,
                0,
                0,
                0);

        List<Point> dead = [];
        for (int i = random.Next(4); i > 0; i--)
        {
            Point p = new(random.Next(-1, size + 1), random.Next(-1, size + 1));
            dead.AddRange(random.Next(2) == 0 && position.Contains(p) ? Chain(position, p) : [p]);
        }

        return (rules, position, [.. dead]);
    }

    // Flood fill of one color; an empty point gives itself, so the marking still holds an empty point.
    private static List<Point> Chain(PositionSnapshot position, Point start)
    {
        PointState color = position[start];
        List<Point> chain = [start];
        if (color == PointState.Empty)
        {
            return chain;
        }

        for (int i = 0; i < chain.Count; i++)
        {
            Point p = chain[i];
            foreach (Point n in new Point[] { new(p.X - 1, p.Y), new(p.X + 1, p.Y), new(p.X, p.Y - 1), new(p.X, p.Y + 1) })
            {
                if (position.Contains(n) && position[n] == color && !chain.Contains(n))
                {
                    chain.Add(n);
                }
            }
        }

        return chain;
    }

    private static Point[] Stones(PositionSnapshot position, PointState color)
    {
        return [.. BensonBoards.AllPoints(position.Size).Where(p => position[p] == color)];
    }

    // Validate and Score both refuse; returns Score's exception.
    private static ArgumentException AssertRefused(RuleSet rules, PositionSnapshot position, Point[] deadStones, string paramName)
    {
        Assert.Throws<ArgumentException>(paramName, () => DeadStoneMarker.Validate(rules, position, deadStones));
        return Assert.Throws<ArgumentException>(paramName, () => DeadStoneMarker.Score(rules, position, deadStones));
    }

    private static void AssertRefusedAsLoad(PositionSnapshot position)
    {
        RuleSet rules = RuleSet.CreateForTests(position.Size);
        ArgumentException load = Assert.Throws<ArgumentException>("position", () => new GoGameFactory().Load(rules, position));

        ArgumentException error = AssertRefused(rules, position, [], "position");

        Assert.Equal(load.Message, error.Message);
    }

    private static void AssertRejected(string[] rows, Point[] deadStones, Point named)
    {
        ArgumentException error = Assert.Throws<ArgumentException>(
            "deadStones", () => DeadStoneMarker.Score(Rules5, Diagram.Parse(rows), deadStones));
        Assert.Contains($"({named.X}, {named.Y})", error.Message);
    }
}
