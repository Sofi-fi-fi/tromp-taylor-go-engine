namespace GoEngine.Core;

// The points genmove and Monte Carlo playouts may try: empty points other than the mover's own eyes. Filling an
// own eye is legal but never helps (it can only remove a liberty of the mover's own group), and without this
// filter a random player fills its eyes until its groups die, so neither moves nor playouts would end sensibly.
// Row-major order, so the caller's one shuffle alone decides which candidate comes first.
internal static class MoveCandidates
{
    public static Point[] For(PositionSnapshot position, Color color)
    {
        PointState own = color.ToPointState();
        var candidates = new List<Point>();
        for (int y = 0; y < position.Size; y++)
        {
            for (int x = 0; x < position.Size; x++)
            {
                var point = new Point(x, y);
                if (position[point] == PointState.Empty && !IsOwnEye(position, point, own))
                {
                    candidates.Add(point);
                }
            }
        }

        return [.. candidates];
    }

    // An own eye: every on-board neighbour is the mover's stone. Off-board neighbours are skipped, so edge and
    // corner eyes count too. A cheap one-point test, not a real eye analysis: a "false eye" also counts, which
    // only removes a candidate that random play would rarely want.
    private static bool IsOwnEye(PositionSnapshot position, Point point, PointState own)
    {
        return IsOwnOrOffBoard(position, point with { X = point.X - 1 }, own)
            && IsOwnOrOffBoard(position, point with { X = point.X + 1 }, own)
            && IsOwnOrOffBoard(position, point with { Y = point.Y - 1 }, own)
            && IsOwnOrOffBoard(position, point with { Y = point.Y + 1 }, own);
    }

    private static bool IsOwnOrOffBoard(PositionSnapshot position, Point neighbour, PointState own)
    {
        return !position.Contains(neighbour) || position[neighbour] == own;
    }
}
