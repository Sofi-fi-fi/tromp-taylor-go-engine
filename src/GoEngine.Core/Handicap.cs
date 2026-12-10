namespace GoEngine.Core;

/// <summary>Fixed handicap placement on the star points.</summary>
public static class Handicap
{
    private const int MinStones = 2;

    private const int MaxStones = 9;

    // Star point lines, counted from the left and from the bottom edge as GTP does: Low is the 3rd line on
    // 9x9 and the 4th on 13x13 and 19x19, Middle the centre line, High the line mirroring Low.
    private enum Line
    {
        Low,
        Middle,
        High,
    }

    // GTP v2 §4.1.1 fixed_handicap. GTP rows count from the bottom (from 1), and Point.Y = 0 is the top row, so
    // Y = size - row; each star point here is (column, row from the bottom). The placements of 2 and 3 stones are not symmetric under a vertical
    // flip (D4 Q16 is not D16 Q4), so the orientation is fixed by the GTP table, not by the pattern.
    // On 19x19: D4 Q16 D16 Q4 D10 Q10 K4 K16 K10.
    private static readonly (Line Column, Line Row)[] StarPoints =
    [
        (Line.Low, Line.Low),
        (Line.High, Line.High),
        (Line.Low, Line.High),
        (Line.High, Line.Low),
        (Line.Low, Line.Middle),
        (Line.High, Line.Middle),
        (Line.Middle, Line.Low),
        (Line.Middle, Line.High),
        (Line.Middle, Line.Middle),
    ];

    // Rows of the GTP table for 2 to 9 stones, as indexes into StarPoints, in the table's order.
    private static readonly int[][] Table =
    [
        [0, 1],
        [0, 1, 2],
        [0, 1, 2, 3],
        [0, 1, 2, 3, 8],
        [0, 1, 2, 3, 4, 5],
        [0, 1, 2, 3, 4, 5, 8],
        [0, 1, 2, 3, 4, 5, 6, 7],
        [0, 1, 2, 3, 4, 5, 6, 7, 8],
    ];

    /// <summary>The handicap points in placement order.</summary>
    /// <param name="size">9, 13 or 19: the sizes with standardized star points.</param>
    /// <param name="stones">From 2 to 9.</param>
    /// <exception cref="ArgumentOutOfRangeException">An argument is out of range.</exception>
    public static IReadOnlyList<Point> FixedPoints(int size, int stones)
    {
        CheckSize(size, nameof(size));
        ArgumentOutOfRangeException.ThrowIfLessThan(stones, MinStones);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stones, MaxStones);

        // GTP: the 3rd line on boards smaller than 13x13, the 4th line otherwise; as an index from 0.
        int low = size < 13 ? 2 : 3;
        return [.. Table[stones - MinStones].Select(i => new Point(
            Index(StarPoints[i].Column, size, low),
            size - 1 - Index(StarPoints[i].Row, size, low)))];
    }

    /// <summary>The start position of a handicap game: Black stones on <see cref="FixedPoints"/>, White to move.</summary>
    /// <param name="rules">Its <see cref="RuleSet.Size"/> is a size <see cref="FixedPoints"/> accepts.</param>
    /// <param name="stones">From 2 to 9.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rules"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An argument is out of range.</exception>
    public static PositionSnapshot CreatePosition(RuleSet rules, int stones)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int size = rules.Size;

        // The size comes from the rules, so the caller's argument is named.
        CheckSize(size, nameof(rules));
        IReadOnlyList<Point> points = FixedPoints(size, stones);
        PointState[] coloring = new PointState[size * size];
        foreach (Point p in points)
        {
            coloring[RowMajor.Index(size, p.X, p.Y)] = PointState.Black;
        }

        // Black has placed the handicap instead of a first move, so White moves next; nothing was passed or removed.
        return new PositionSnapshot(size, coloring, Color.White, 0, 0, 0);
    }

    // GTP allows other sizes too (odd sizes from 7, even sizes with at most 4 stones), but star points are
    // standardized only on these three, which is all the design asks for.
    private static void CheckSize(int size, string paramName)
    {
        if (size is not (9 or 13 or 19))
        {
            throw new ArgumentOutOfRangeException(paramName, size, "Fixed handicap exists for sizes 9, 13 and 19 only.");
        }
    }

    private static int Index(Line line, int size, int low)
    {
        return line switch
        {
            Line.Low => low,
            Line.Middle => size / 2,
            _ => size - 1 - low,
        };
    }
}
