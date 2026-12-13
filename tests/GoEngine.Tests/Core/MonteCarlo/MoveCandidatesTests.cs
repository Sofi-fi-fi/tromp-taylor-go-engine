using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.MonteCarlo;

public class MoveCandidatesTests
{
    public static TheoryData<Color> Colors => new() { Color.Black, Color.White };

    public static TheoryData<Color, int, int> OpponentNeighbourDirections
    {
        get
        {
            TheoryData<Color, int, int> data = new();
            foreach (Color color in new[] { Color.Black, Color.White })
            {
                data.Add(color, -1, 0);
                data.Add(color, 1, 0);
                data.Add(color, 0, -1);
                data.Add(color, 0, 1);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Colors))]
    public void EmptyBoard_ListsEveryPointInRowMajorOrder(Color color)
    {
        PositionSnapshot position = Position(color, "...", "...", "...");

        Point[] expected =
        [
            new(0, 0), new(1, 0), new(2, 0),
            new(0, 1), new(1, 1), new(2, 1),
            new(0, 2), new(1, 2), new(2, 2),
        ];
        Assert.Equal(expected, MoveCandidates.For(position, color));
    }

    [Theory]
    [MemberData(nameof(Colors))]
    public void OccupiedPoints_AreExcluded(Color color)
    {
        PositionSnapshot position = Position(color, "M.T", "...", "T.M");

        Point[] expected = [new(1, 0), new(0, 1), new(1, 1), new(2, 1), new(1, 2)];
        Assert.Equal(expected, MoveCandidates.For(position, color));
    }

    [Theory]
    [MemberData(nameof(Colors))]
    public void OwnEyeInTheCentre_IsExcluded(Color color)
    {
        PositionSnapshot position = Position(color, ".....", "..M..", ".M.M.", "..M..", ".....");

        Assert.DoesNotContain(new Point(2, 2), MoveCandidates.For(position, color));
        Assert.Equal(25 - 4 - 1, MoveCandidates.For(position, color).Length);
    }

    // Catches: off-board neighbours counted as "not own", which would never exclude an edge eye.
    [Theory]
    [MemberData(nameof(Colors))]
    public void OwnEyeOnAnEdge_IsExcluded(Color color)
    {
        PositionSnapshot position = Position(color, ".M.M.", "..M..", ".....", ".....", ".....");

        Assert.DoesNotContain(new Point(2, 0), MoveCandidates.For(position, color));
        Assert.Equal(25 - 3 - 1, MoveCandidates.For(position, color).Length);
    }

    [Theory]
    [MemberData(nameof(Colors))]
    public void OwnEyeInACorner_IsExcluded(Color color)
    {
        PositionSnapshot position = Position(color, "...M.", "....M", ".....", ".....", ".....");

        Assert.DoesNotContain(new Point(4, 0), MoveCandidates.For(position, color));
        Assert.Equal(25 - 2 - 1, MoveCandidates.For(position, color).Length);
    }

    [Theory]
    [MemberData(nameof(OpponentNeighbourDirections))]
    public void PointWithOneOpponentNeighbour_IsACandidate(Color color, int dx, int dy)
    {
        var centre = new Point(2, 2);
        var opponentAt = new Point(centre.X + dx, centre.Y + dy);
        Point[] neighbours = [new(1, 2), new(3, 2), new(2, 1), new(2, 3)];
        PointState[] coloring = new PointState[25];
        foreach (Point neighbour in neighbours)
        {
            coloring[neighbour.Y * 5 + neighbour.X] = neighbour == opponentAt
                ? color.Opposite().ToPointState()
                : color.ToPointState();
        }

        var position = new PositionSnapshot(5, coloring, color, 0, 0, 0);

        Assert.Contains(centre, MoveCandidates.For(position, color));
    }

    [Theory]
    [MemberData(nameof(Colors))]
    public void PointWithOneEmptyNeighbour_IsACandidate(Color color)
    {
        PositionSnapshot position = Position(color, ".....", "..M..", ".M...", "..M..", ".....");

        Assert.Contains(new Point(2, 2), MoveCandidates.For(position, color));
    }

    [Theory]
    [MemberData(nameof(Colors))]
    public void OpponentEye_IsACandidate(Color color)
    {
        PositionSnapshot position = Position(color, ".T...", "T....", ".....", "..T..", ".T.T.");

        Point[] candidates = MoveCandidates.For(position, color);

        Assert.Contains(new Point(0, 0), candidates);
        Assert.Contains(new Point(2, 4), candidates);
    }

    [Fact]
    public void SamePosition_OtherColor_SwapsWhichEyesAreExcluded()
    {
        // Black eye in the top-left corner, White eye in the bottom-right corner.
        PositionSnapshot position = Diagram.Parse(".X.", "X.O", ".O.");

        Point[] forBlack = MoveCandidates.For(position, Color.Black);
        Point[] forWhite = MoveCandidates.For(position, Color.White);

        Assert.Equal([new Point(2, 0), new Point(1, 1), new Point(0, 2), new Point(2, 2)], forBlack);
        Assert.Equal([new Point(0, 0), new Point(2, 0), new Point(1, 1), new Point(0, 2)], forWhite);
    }

    // Rows with 'M' for the mover's stones and 'T' for the opponent's, so one diagram serves both colors.
    private static PositionSnapshot Position(Color mover, params string[] rows)
    {
        char own = mover == Color.Black ? 'X' : 'O';
        char other = mover == Color.Black ? 'O' : 'X';
        string[] parsed = [.. rows.Select(row => row.Replace('M', own).Replace('T', other))];
        return Diagram.Parse(parsed, mover);
    }
}
