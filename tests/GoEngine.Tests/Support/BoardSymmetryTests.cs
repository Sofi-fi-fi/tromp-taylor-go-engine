using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Support;

public class BoardSymmetryTests
{
    private static readonly PositionSnapshot Sample = Diagram.Parse(
        ["XO.", "..X", "O.."], Color.White, consecutivePasses: 1, blackStonesRemoved: 2, whiteStonesRemoved: 5);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(9)]
    public void EachSymmetry_IsABijectionOfTheBoard(int size)
    {
        Point[] points = AllPoints(size);
        foreach (BoardSymmetry symmetry in BoardSymmetry.All)
        {
            Point[] images = [.. points.Select(p => symmetry.Apply(p, size))];
            Assert.Equal(Sorted(points), Sorted(images));
        }
    }

    [Fact]
    public void TheEightSymmetries_AreDistinctOnThreeByThree()
    {
        Point[] points = AllPoints(3);
        string[] images = [.. BoardSymmetry.All.Select(s => string.Join(" ", points.Select(p => s.Apply(p, 3))))];

        Assert.Equal(8, images.Distinct().Count());
    }

    [Fact]
    public void SymmetryThenInverse_IsTheIdentity()
    {
        Point[] points = [.. AllPoints(5), new Point(-1, 2), new Point(5, 0)];
        foreach (BoardSymmetry symmetry in BoardSymmetry.All)
        {
            BoardSymmetry inverse = symmetry.Inverse;
            Assert.All(points, p => Assert.Equal(p, inverse.Apply(symmetry.Apply(p, 5), 5)));
            Assert.Equal(Sample, inverse.Apply(symmetry.Apply(Sample)));
        }
    }

    // Catches: an Apply that keeps the coloring, which would make every metamorphic test trivially pass.
    [Fact]
    public void Transpose_MovesTheCorners()
    {
        PositionSnapshot transposed = new BoardSymmetry(true, false, false).Apply(Sample);

        Assert.Equal(Diagram.Parse(["X.O", "O..", ".X."], Color.White, 1, 2, 5), transposed);
    }

    [Fact]
    public void OffBoardPoints_StayOffTheBoard()
    {
        Point[] offBoard = [new(-1, 0), new(0, -1), new(3, 1), new(1, 3), new(-1, 3)];
        foreach (BoardSymmetry symmetry in BoardSymmetry.All)
        {
            Assert.All(offBoard, p => Assert.False(IsOnBoard(symmetry.Apply(p, 3), 3), $"{symmetry} maps {p} onto the board."));
        }
    }

    [Fact]
    public void ColorSwap_ExchangesColorsAndCounters()
    {
        Assert.Equal(
            Diagram.Parse(["OX.", "..O", "X.."], Color.Black, consecutivePasses: 1, blackStonesRemoved: 5, whiteStonesRemoved: 2),
            ColorSwap.Apply(Sample));
    }

    [Fact]
    public void ColorSwapTwice_IsTheIdentity()
    {
        Assert.All(Enum.GetValues<Color>(), c => Assert.Equal(c, ColorSwap.Apply(ColorSwap.Apply(c))));
        Assert.All(Enum.GetValues<PointState>(), s => Assert.Equal(s, ColorSwap.Apply(ColorSwap.Apply(s))));
        Assert.Equal(Sample, ColorSwap.Apply(ColorSwap.Apply(Sample)));
    }

    private static Point[] AllPoints(int size)
    {
        return [.. Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size))];
    }

    private static Point[] Sorted(IEnumerable<Point> points)
    {
        return [.. points.OrderBy(p => p.Y).ThenBy(p => p.X)];
    }

    private static bool IsOnBoard(Point p, int size)
    {
        return p.X >= 0 && p.X < size && p.Y >= 0 && p.Y < size;
    }
}
