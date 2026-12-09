namespace GoEngine.Core;

// A copy of every ChainTracker array, stale entries of empty points included, so tests can compare
// hidden state exactly and the checker can validate it. Liberties[i] is null where the tracker has no
// set and otherwise the set's members in ascending order.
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
        throw new NotImplementedException();
    }

    public override int GetHashCode()
    {
        throw new NotImplementedException();
    }
}
