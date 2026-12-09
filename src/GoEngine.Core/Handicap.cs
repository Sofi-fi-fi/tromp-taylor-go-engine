namespace GoEngine.Core;

/// <summary>Fixed handicap placement on the star points.</summary>
public static class Handicap
{
    /// <summary>The handicap points in placement order.</summary>
    /// <param name="size">9, 13 or 19: the sizes with standardized star points.</param>
    /// <param name="stones">From 2 to 9.</param>
    /// <exception cref="ArgumentOutOfRangeException">An argument is out of range.</exception>
    public static IReadOnlyList<Point> FixedPoints(int size, int stones)
    {
        throw new NotImplementedException();
    }

    /// <summary>The start position of a handicap game: Black stones on <see cref="FixedPoints"/>, White to move.</summary>
    /// <param name="rules">Its <see cref="RuleSet.Size"/> is a size <see cref="FixedPoints"/> accepts.</param>
    /// <param name="stones">From 2 to 9.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rules"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An argument is out of range.</exception>
    public static PositionSnapshot CreatePosition(RuleSet rules, int stones)
    {
        throw new NotImplementedException();
    }
}
