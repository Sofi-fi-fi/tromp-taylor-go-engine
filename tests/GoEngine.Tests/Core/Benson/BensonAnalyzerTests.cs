using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Benson;

// Each position is checked for Black and, with the colors swapped, for White.
public class BensonAnalyzerTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(9)]
    [InlineData(19)]
    public void EmptyBoard_NothingIsPassAlive(int size)
    {
        AssertPassAlive(Padded(size, "."));
    }

    [Fact]
    public void NoStonesOfTheColor_NothingIsPassAlive()
    {
        AssertPassAlive(Diagram.Parse(
            ".O.",
            "OOO",
            "..."));
    }

    [Fact]
    public void TwoEyesInTheCorners_IsPassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            ".XXX.",
            "XXXXX",
            ".....",
            ".....",
            ".....");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoEyesOnTheEdge_IsPassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            "X.X.X",
            "XXXXX",
            ".....",
            ".....",
            ".....");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoEyesInTheCentre_IsPassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            ".........",
            ".........",
            "..XXXXX..",
            "..X.X.X..",
            "..XXXXX..",
            ".........",
            ".........",
            ".........",
            ".........");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoEyesOnTheLargestBoard_IsPassAlive()
    {
        PositionSnapshot position = Padded(19, ".X.X", "XXXX");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoChainsSharingTwoEyes_BothArePassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            "X.",
            ".X");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void FiveChainsSharingFourEyes_AllArePassAlive()
    {
        // Each corner stone has two one-point regions, the centre stone has four.
        PositionSnapshot position = Diagram.Parse(
            "X.X",
            ".X.",
            "X.X");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void OneBigEye_IsNotPassAlive()
    {
        AssertPassAlive(Diagram.Parse(
            "...",
            "XXX",
            "XXX"));
    }

    [Fact]
    public void FalseEye_IsNotPassAlive()
    {
        // The corner region is not vital: (0, 0) touches no black stone, so it is not a liberty. Only (3, 0) is vital.
        AssertPassAlive(Diagram.Parse(
            "..X.X",
            "..XXX",
            "XXX..",
            ".....",
            "....."));
    }

    [Fact]
    public void VitalRegionWithAnOpponentStone_StaysVital()
    {
        // The region {(2, 0), (2, 1)} holds a white stone, but its only empty point is a liberty.
        PositionSnapshot position = Diagram.Parse(
            ".X.XX",
            "XXOXX",
            "XXXXX",
            ".....",
            ".....");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void Seki_IsNotPassAlive()
    {
        // One eye each and five shared liberties: neither side can approach, yet neither has two vital regions.
        AssertPassAlive(Diagram.Parse(
            ".X.O.",
            "XX.OO",
            "XX.OO",
            "XX.OO",
            "XX.OO"));
    }

    [Fact]
    public void ChainWhoseSecondEyeDependsOnADeadChain_IsNotPassAlive()
    {
        // Catches: a single pass. The right chain has one vital region, so it goes first; the region it
        // shares with the left chain then goes too, leaving the left chain only its corner eye.
        AssertPassAlive(Diagram.Parse(
            ".X.X.",
            "XXOX.",
            ".XX..",
            ".....",
            "....."));
    }

    [Fact]
    public void BothColorsPassAlive_EachCallReturnsOnlyItsColor()
    {
        PositionSnapshot position = Diagram.Parse(
            ".X.X",
            "XXXX",
            "OOOO",
            "O.O.");

        Assert.Equal(Sorted(Stones(position, PointState.Black)), Sorted(BensonAnalyzer.PassAliveStones(position, Color.Black)));
        Assert.Equal(Sorted(Stones(position, PointState.White)), Sorted(BensonAnalyzer.PassAliveStones(position, Color.White)));
    }

    [Theory]
    [InlineData(Color.Black)]
    [InlineData(Color.White)]
    public void ChainWithoutLiberties_Throws(Color color)
    {
        // Catches: a check limited to chains of the analysed color.
        PositionSnapshot position = Diagram.Parse(
            "XO",
            "O.");

        Assert.Throws<ArgumentException>(() => BensonAnalyzer.PassAliveStones(position, color));
    }

    private static void AssertPassAlive(PositionSnapshot position, params Point[] expectedBlack)
    {
        Point[] expected = Sorted(expectedBlack);
        Assert.Equal(expected, Sorted(BensonAnalyzer.PassAliveStones(position, Color.Black)));
        Assert.Equal(expected, Sorted(BensonAnalyzer.PassAliveStones(SwapColors(position), Color.White)));
    }

    private static Point[] Stones(PositionSnapshot position, PointState state)
    {
        return [.. AllPoints(position.Size).Where(p => position[p] == state)];
    }

    private static Point[] Sorted(IEnumerable<Point> points)
    {
        return [.. points.OrderBy(p => p.Y).ThenBy(p => p.X)];
    }

    private static IEnumerable<Point> AllPoints(int size)
    {
        return Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size));
    }

    private static PositionSnapshot SwapColors(PositionSnapshot position)
    {
        PointState[] coloring = [.. AllPoints(position.Size).Select(p => position[p] switch
        {
            PointState.Black => PointState.White,
            PointState.White => PointState.Black,
            _ => PointState.Empty,
        })];

        return new PositionSnapshot(position.Size, coloring, position.ToMove.Opposite(), 0, 0, 0);
    }

    // The given rows in the top-left corner of an otherwise empty board.
    private static PositionSnapshot Padded(int size, params string[] topLeft)
    {
        return Diagram.Parse([.. Enumerable.Range(0, size)
            .Select(y => (y < topLeft.Length ? topLeft[y] : string.Empty).PadRight(size, '.'))]);
    }
}
