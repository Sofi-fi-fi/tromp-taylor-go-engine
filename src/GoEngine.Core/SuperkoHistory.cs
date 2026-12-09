namespace GoEngine.Core;

// The colorings that have occurred in the game, looked up by Zobrist hash and confirmed by comparing colorings.
internal sealed class SuperkoHistory
{
    public SuperkoHistory(MoveJournal journal)
    {
        throw new NotImplementedException();
    }

    public long Comparisons => throw new NotImplementedException();

    public void Add(ulong hash, ReadOnlySpan<PointState> coloring)
    {
        throw new NotImplementedException();
    }

    public bool Contains(ulong hash, ReadOnlySpan<PointState> coloring)
    {
        throw new NotImplementedException();
    }
}
