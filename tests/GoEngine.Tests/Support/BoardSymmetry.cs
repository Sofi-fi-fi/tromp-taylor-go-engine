using GoEngine.Core;

namespace GoEngine.Tests.Support;

// One of the 8 symmetries of a square board: an optional transpose (swap X and Y), then optional
// reflections of X and of Y. Points off the board map to points off the board, so random games with
// off-board points can be transformed too.
internal readonly record struct BoardSymmetry(bool Transpose, bool FlipX, bool FlipY)
{
    public static IReadOnlyList<BoardSymmetry> All { get; } =
    [
        .. from transpose in new[] { false, true }
           from flipX in new[] { false, true }
           from flipY in new[] { false, true }
           select new BoardSymmetry(transpose, flipX, flipY),
    ];

    // A reflection is its own inverse; after a transpose, a flip of X undoes the flip of Y and vice versa.
    public BoardSymmetry Inverse => Transpose ? this with { FlipX = FlipY, FlipY = FlipX } : this;

    public Point Apply(Point point, int size)
    {
        (int x, int y) = Transpose ? (point.Y, point.X) : (point.X, point.Y);
        return new Point(FlipX ? size - 1 - x : x, FlipY ? size - 1 - y : y);
    }

    public PositionSnapshot Apply(PositionSnapshot position)
    {
        int size = position.Size;
        PointState[] coloring = new PointState[size * size];
        for (int i = 0; i < coloring.Length; i++)
        {
            Point p = new(i % size, i / size);
            Point image = Apply(p, size);
            coloring[image.Y * size + image.X] = position[p];
        }

        return new PositionSnapshot(
            size, coloring, position.ToMove, position.ConsecutivePasses, position.BlackStonesRemoved, position.WhiteStonesRemoved);
    }

    public override string ToString()
    {
        return $"{(Transpose ? "T" : "-")}{(FlipX ? "X" : "-")}{(FlipY ? "Y" : "-")}";
    }
}

// Black and White exchanged: in the coloring, the player to move and the removed-stone counters.
internal static class ColorSwap
{
    public static Color Apply(Color color)
    {
        return color == Color.Black ? Color.White : Color.Black;
    }

    public static PointState Apply(PointState state)
    {
        return state switch
        {
            PointState.Black => PointState.White,
            PointState.White => PointState.Black,
            _ => state,
        };
    }

    public static PositionSnapshot Apply(PositionSnapshot position)
    {
        int size = position.Size;
        PointState[] coloring = [.. Enumerable.Range(0, size * size).Select(i => Apply(position[new Point(i % size, i / size)]))];
        return new PositionSnapshot(
            size, coloring, Apply(position.ToMove), position.ConsecutivePasses, position.WhiteStonesRemoved, position.BlackStonesRemoved);
    }
}
