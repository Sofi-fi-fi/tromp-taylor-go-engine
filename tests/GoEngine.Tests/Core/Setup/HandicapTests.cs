using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Setup;

public class HandicapTests
{
    // GTP v2 §4.1.1, in its order; 13x13 and 9x9 mirror 19x19 on the 4th and 3rd lines.
    [Theory]
    [InlineData(19, "D4 Q16")]
    [InlineData(19, "D4 Q16 D16")]
    [InlineData(19, "D4 Q16 D16 Q4")]
    [InlineData(19, "D4 Q16 D16 Q4 K10")]
    [InlineData(19, "D4 Q16 D16 Q4 D10 Q10")]
    [InlineData(19, "D4 Q16 D16 Q4 D10 Q10 K10")]
    [InlineData(19, "D4 Q16 D16 Q4 D10 Q10 K4 K16")]
    [InlineData(19, "D4 Q16 D16 Q4 D10 Q10 K4 K16 K10")]
    [InlineData(13, "D4 K10")]
    [InlineData(13, "D4 K10 D10")]
    [InlineData(13, "D4 K10 D10 K4")]
    [InlineData(13, "D4 K10 D10 K4 G7")]
    [InlineData(13, "D4 K10 D10 K4 D7 K7")]
    [InlineData(13, "D4 K10 D10 K4 D7 K7 G7")]
    [InlineData(13, "D4 K10 D10 K4 D7 K7 G4 G10")]
    [InlineData(13, "D4 K10 D10 K4 D7 K7 G4 G10 G7")]
    [InlineData(9, "C3 G7")]
    [InlineData(9, "C3 G7 C7")]
    [InlineData(9, "C3 G7 C7 G3")]
    [InlineData(9, "C3 G7 C7 G3 E5")]
    [InlineData(9, "C3 G7 C7 G3 C5 G5")]
    [InlineData(9, "C3 G7 C7 G3 C5 G5 E5")]
    [InlineData(9, "C3 G7 C7 G3 C5 G5 E3 E7")]
    [InlineData(9, "C3 G7 C7 G3 C5 G5 E3 E7 E5")]
    public void FixedPoints_FollowTheGtpTable(int size, string vertices)
    {
        Point[] expected = [.. vertices.Split(' ').Select(v => Vertex(v, size))];

        Assert.Equal(expected, Handicap.FixedPoints(size, expected.Length));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(13)]
    [InlineData(19)]
    public void TwoAndThreeStones_LieOnTheLowerLeftToUpperRightDiagonal(int size)
    {
        // Catches: GTP rows read from the top, which gives the other diagonal; only 2 and 3 stones tell them apart.
        int near = size < 13 ? 2 : 3;
        int far = size - 1 - near;
        Point lowerLeft = new(near, far);
        Point upperRight = new(far, near);

        Assert.Equal([lowerLeft, upperRight], Handicap.FixedPoints(size, 2));
        Assert.Equal([lowerLeft, upperRight, new Point(near, near)], Handicap.FixedPoints(size, 3));
        Assert.False(Points(Handicap.FixedPoints(size, 2)).SetEquals(FlipRows(Handicap.FixedPoints(size, 2), size)));
    }

    [Theory]
    [MemberData(nameof(AcceptedSizesAndStones), 4)]
    public void FourOrMoreStones_AreTheSameWithRowsFromEitherEdge(int size, int stones)
    {
        IReadOnlyList<Point> points = Handicap.FixedPoints(size, stones);

        Assert.True(Points(points).SetEquals(FlipRows(points, size)));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(13)]
    [InlineData(19)]
    public void FourCorners_AreTheSameUnderEverySymmetry(int size)
    {
        IReadOnlyList<Point> corners = Handicap.FixedPoints(size, 4);
        foreach (BoardSymmetry symmetry in BoardSymmetry.All)
        {
            Assert.True(Points(corners).SetEquals(corners.Select(p => symmetry.Apply(p, size))), $"{symmetry}");
        }
    }

    [Theory]
    [MemberData(nameof(AcceptedSizesAndStones), 2)]
    public void Centre_IsIncludedExactlyForFiveSevenAndNine(int size, int stones)
    {
        // Catches: a rule 'centre for every odd count', which GTP breaks at 3.
        Point centre = new(size / 2, size / 2);

        Assert.Equal(stones is 5 or 7 or 9, Handicap.FixedPoints(size, stones).Contains(centre));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(14)]
    [InlineData(17)]
    [InlineData(18)]
    [InlineData(20)]
    public void SizeWithoutStandardStarPoints_Throws(int size)
    {
        Assert.Throws<ArgumentOutOfRangeException>("size", () => Handicap.FixedPoints(size, 2));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(13)]
    [InlineData(19)]
    public void StandardSize_IsAccepted(int size)
    {
        Assert.Equal(2, Handicap.FixedPoints(size, 2).Count);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(10)]
    public void StonesOutsideTwoToNine_Throw(int stones)
    {
        Assert.Throws<ArgumentOutOfRangeException>("stones", () => Handicap.FixedPoints(19, stones));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(9)]
    public void StonesAtTheBounds_AreAccepted(int stones)
    {
        Assert.Equal(stones, Handicap.FixedPoints(19, stones).Count);
    }

    [Fact]
    public void BadSizeAndBadStones_SizeIsReportedFirst()
    {
        Assert.Throws<ArgumentOutOfRangeException>("size", () => Handicap.FixedPoints(10, 1));
    }

    [Theory]
    [InlineData(9, 2)]
    [InlineData(13, 5)]
    [InlineData(19, 9)]
    public void CreatePosition_HasTheStonesAndWhiteToMove(int size, int stones)
    {
        RuleSet rules = RuleSet.Create(size);
        IReadOnlyList<Point> points = Handicap.FixedPoints(size, stones);
        PointState[] coloring = new PointState[size * size];
        foreach (Point p in points)
        {
            coloring[(p.Y * size) + p.X] = PointState.Black;
        }

        Assert.Equal(new PositionSnapshot(size, coloring, Color.White, 0, 0, 0), Handicap.CreatePosition(rules, stones));
    }

    [Fact]
    public void CreatePosition_BadArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>("rules", () => Handicap.CreatePosition(null!, 2));
        Assert.Throws<ArgumentOutOfRangeException>("rules", () => Handicap.CreatePosition(RuleSet.Create(10), 2));
        Assert.Throws<ArgumentOutOfRangeException>("stones", () => Handicap.CreatePosition(RuleSet.Create(19), 10));
    }

    // The loaded position is the first superko history entry. A game cannot reach it again by play, since every
    // capture leaves the capturing stones, so the history is read directly.
    [Fact]
    public void LoadedPosition_IsTheOnlySuperkoHistoryEntry()
    {
        RuleSet rules = RuleSet.Create(9);
        PositionSnapshot position = Handicap.CreatePosition(rules, 4);
        GoGame game = (GoGame)new GoGameFactory().Load(rules, position);

        (_, PointState[] coloring) = Assert.Single(game.History.Entries);
        Assert.Equal(Enumerable.Range(0, 81).Select(i => position[new Point(i % 9, i / 9)]), coloring);
    }

    public static TheoryData<int, int> AcceptedSizesAndStones(int minStones)
    {
        TheoryData<int, int> data = [];
        foreach (int size in new[] { 9, 13, 19 })
        {
            for (int stones = minStones; stones <= 9; stones++)
            {
                data.Add(size, stones);
            }
        }

        return data;
    }

    // GTP vertex: column letter without I, row counted from the bottom; Point.Y = 0 is the top row.
    private static Point Vertex(string vertex, int size)
    {
        char letter = vertex[0];
        int x = letter - 'A' - (letter > 'I' ? 1 : 0);
        int row = int.Parse(vertex[1..], System.Globalization.CultureInfo.InvariantCulture);
        return new Point(x, size - row);
    }

    private static IEnumerable<Point> FlipRows(IEnumerable<Point> points, int size)
    {
        return points.Select(p => new Point(p.X, size - 1 - p.Y));
    }

    private static HashSet<Point> Points(IEnumerable<Point> points)
    {
        return [.. points];
    }
}
