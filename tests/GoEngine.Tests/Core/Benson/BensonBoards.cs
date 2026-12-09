using GoEngine.Core;
using GoEngine.Reference;

namespace GoEngine.Tests.Core.Benson;

// Position helpers for the Benson tests.
internal static class BensonBoards
{
    public const int SymmetryCount = 8;

    public static IEnumerable<Point> AllPoints(int size)
    {
        return Enumerable.Range(0, size * size).Select(i => new Point(i % size, i / size));
    }

    // Row by row, so two results compare as sequences and a failure lists the points in order.
    public static Point[] Sorted(IEnumerable<Point> points)
    {
        return [.. points.OrderBy(p => p.Y).ThenBy(p => p.X)];
    }

    // Duplicate of the shared symmetry helper, to be replaced after merge.
    // Symmetry s: reflect in the vertical axis if s >= 4, then rotate a quarter turn s % 4 times.
    public static Point Transform(int symmetry, int size, Point point)
    {
        (int x, int y) = symmetry >= 4 ? (size - 1 - point.X, point.Y) : (point.X, point.Y);
        for (int turn = 0; turn < symmetry % 4; turn++)
        {
            (x, y) = (size - 1 - y, x);
        }

        return new Point(x, y);
    }

    // Duplicate of the shared symmetry helper, to be replaced after merge.
    public static PositionSnapshot Transform(int symmetry, PositionSnapshot position)
    {
        int size = position.Size;
        PointState[] coloring = new PointState[size * size];
        foreach (Point p in AllPoints(size))
        {
            Point q = Transform(symmetry, size, p);
            coloring[RowMajor.Index(size, q.X, q.Y)] = position[p];
        }

        return new PositionSnapshot(size, coloring, position.ToMove, 0, 0, 0);
    }

    public static PositionSnapshot SwapColors(PositionSnapshot position)
    {
        PointState[] coloring = [.. AllPoints(position.Size).Select(p => position[p] switch
        {
            PointState.Black => PointState.White,
            PointState.White => PointState.Black,
            _ => PointState.Empty,
        })];

        return new PositionSnapshot(position.Size, coloring, position.ToMove.Opposite(), 0, 0, 0);
    }

    // A legal position from random play through the Reference, decided by seed alone. Rejected moves are
    // skipped. One color gets most moves in some games, so it builds groups with eyes the other cannot fill.
    public static PositionSnapshot RandomPlay(int seed, int size)
    {
        Random random = new(seed);
        IGoEngine engine = new ReferenceEngineFactory().NewGame(RuleSet.CreateForTests(size));
        int blackPercent = random.Next(4) switch
        {
            0 => 50,
            1 => 80,
            2 => 20,
            _ => random.Next(101),
        };

        int moves = size * size * (1 + random.Next(3));
        for (int i = 0; i < moves; i++)
        {
            Color color = random.Next(100) < blackPercent ? Color.Black : Color.White;
            engine.Play(new Point(random.Next(size), random.Next(size)), color);
        }

        return engine.Snapshot();
    }
}
