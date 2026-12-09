using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Scoring;

public class AreaScorerTests
{
    // SC4.
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(19)]
    public void EmptyBoard_IsAllNeutral(int size)
    {
        AreaScorer scorer = new(new BoardView(new Board(size)));

        Assert.Equal(new ScoreResult(0, 0, size * size, 7.5m), scorer.Score(7.5m));
        Assert.Equal(size * size, scorer.Visits);
    }

    [Fact]
    public void OneStone_OwnsTheWholeBoard()
    {
        AreaScorer scorer = Scorer(
            ".....",
            ".....",
            "..O..",
            ".....",
            ".....");

        Assert.Equal(new ScoreResult(0, 25, 0, -3m), scorer.Score(-3m));
    }

    // SC5.
    // Black 5 stones, White 5 stones + 10 empty (columns 3-4); column 1 reaches both: 5 neutral.
    [Fact]
    public void RegionReachingBothColors_IsNeutral()
    {
        AreaScorer scorer = Scorer(
            "X.O..",
            "X.O..",
            "X.O..",
            "X.O..",
            "X.O..");

        Assert.Equal(new ScoreResult(5, 15, 5, 0m), scorer.Score(0m));
    }

    // Black 5 stones + 3 eyes in column 0; White 4 stones + 2 eyes in column 4; the other 11 empty points reach both.
    [Fact]
    public void SeveralRegionsOfEachOwner_EachCountsForItsOwner()
    {
        AreaScorer scorer = Scorer(
            ".X.O.",
            "X...O",
            ".X.O.",
            "X...O",
            ".X...");

        Assert.Equal(new ScoreResult(8, 6, 11, 0m), scorer.Score(0m));
        Assert.Equal(16, scorer.Visits);
    }

    [Fact]
    public void FullBoard_CountsStonesWithoutVisits()
    {
        AreaScorer scorer = Scorer(
            "XXO",
            "XOO",
            "XXO");

        Assert.Equal(new ScoreResult(5, 4, 0, 0m), scorer.Score(0m));
        Assert.Equal(0, scorer.Visits);
    }

    // Black 2 stones + corner (0, 0); White 1 stone; the corner touches White only diagonally; 21 reach both.
    [Fact]
    public void RegionReachingColorOnlyDiagonally_IsNotThatColors()
    {
        AreaScorer scorer = Scorer(
            ".X...",
            "XO...",
            ".....",
            ".....",
            ".....");

        Assert.Equal(new ScoreResult(3, 1, 21, 0m), scorer.Score(0m));
    }

    // Catches: dead-stone removal; the surrounded White stone still counts for White.
    [Fact]
    public void StonesCountAsTheyStand()
    {
        AreaScorer scorer = Scorer(
            "OX.",
            "XX.",
            "...");

        Assert.Equal(new ScoreResult(8, 1, 0, 0m), scorer.Score(0m));
    }

    [Theory]
    [InlineData(new[] { "X.", ".." }, 4, 0, 0)]
    [InlineData(new[] { "XO", ".." }, 1, 1, 2)]
    [InlineData(new[] { "X.", ".O" }, 1, 1, 2)]
    public void TwoByTwo(string[] rows, int black, int white, int neutral)
    {
        Assert.Equal(new ScoreResult(black, white, neutral, 0m), Scorer(rows).Score(0m));
    }

    // Black wall in column 9 owns columns 0-9, White wall in column 10 owns columns 10-18.
    [Fact]
    public void NineteenByNineteen_WallsSplitTheBoard()
    {
        Board board = new(19);
        for (int y = 0; y < 19; y++)
        {
            board[RowMajor.Index(19, 9, y)] = PointState.Black;
            board[RowMajor.Index(19, 10, y)] = PointState.White;
        }

        AreaScorer scorer = new(new BoardView(board));

        Assert.Equal(new ScoreResult(190, 171, 0, 7.5m), scorer.Score(7.5m));
        Assert.Equal(361 - 38, scorer.Visits);
    }

    // Design §6: scoring work grows with the board. One Score visits each empty point once, and the counter
    // covers only the latest call, so the same scorer is reused as stones are added.
    [Theory]
    [InlineData(3)]
    [InlineData(9)]
    [InlineData(19)]
    public void Visits_EqualEmptyPoints_FromEmptyToNearlyFull(int size)
    {
        Board board = new(size);
        AreaScorer scorer = new(new BoardView(board));
        int count = size * size;

        // Stride 7 is coprime with 9, 81 and 361, so the order reaches every point and scatters the regions.
        for (int stones = 0; stones < count; stones++)
        {
            ScoreResult score = scorer.Score(0m);
            Assert.Equal(count - stones, scorer.Visits);
            Assert.Equal(count, score.BlackArea + score.WhiteArea + score.NeutralPoints);
            board[stones * 7 % count] = stones % 2 == 0 ? PointState.Black : PointState.White;
        }
    }

    private static AreaScorer Scorer(params string[] rows)
    {
        PositionSnapshot position = Diagram.Parse(rows);
        Board board = new(position.Size);
        for (int i = 0; i < board.PointCount; i++)
        {
            board[i] = position[board.PointAt(i)];
        }

        return new AreaScorer(new BoardView(board));
    }
}
