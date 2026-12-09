namespace GoEngine.Core;

// A copy of every ChainTracker array, stale entries of empty points included, so tests can compare
// hidden state exactly and the checker can validate it. Liberties[i] is null where the tracker has no
// set and otherwise the set's members in ascending order.
// It stays in Core, unlike the checker: ChainTracker.CaptureState must read the private arrays to fill it.
// Equality is by content: record equality would compare the arrays by reference.
internal sealed record ChainTrackerState(
    int Size,
    PointState[] Points,
    int[] Parent,
    int[] StoneCount,
    int[] Next,
    int[]?[] Liberties)
{
    public bool Equals(ChainTrackerState? other)
    {
        return other is not null
            && Size == other.Size
            && Points.AsSpan().SequenceEqual(other.Points)
            && Parent.AsSpan().SequenceEqual(other.Parent)
            && StoneCount.AsSpan().SequenceEqual(other.StoneCount)
            && Next.AsSpan().SequenceEqual(other.Next)
            && Liberties.Length == other.Liberties.Length
            && Liberties.Zip(other.Liberties).All(pair => SameSet(pair.First, pair.Second));
    }

    // Size and coloring only: equal states still hash equally, and the stale arrays rarely differ alone.
    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Size);
        foreach (PointState state in Points)
        {
            hash.Add(state);
        }

        return hash.ToHashCode();
    }

    private static bool SameSet(int[]? a, int[]? b)
    {
        return a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b);
    }
}
