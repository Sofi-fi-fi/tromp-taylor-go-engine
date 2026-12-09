namespace GoEngine.Core;

// The colorings that have occurred in the game, looked up by Zobrist hash and confirmed by comparing colorings:
// a repetition is a hash match AND an equal coloring, so a hash collision can never reject a legal move. A
// 64-bit hash never collides in a test, so differential testing alone could not show collisions are handled;
// tests use tables with 1-2-bit keys instead. Costs about one byte per point per position kept.
internal sealed class SuperkoHistory
{
    // A list per hash, because different colorings can share one; usually it holds a single coloring.
    private readonly Dictionary<ulong, List<PointState[]>> _colorings = [];

    private readonly MoveJournal _journal;

    private long _comparisons;

    public SuperkoHistory(MoveJournal journal)
    {
        _journal = journal;
    }

    // Colorings compared so far, for tests: the work of one lookup must not grow with the length of the game.
    public long Comparisons => _comparisons;

    // For tests: every coloring with its hash, copied so a test cannot change the history.
    public IEnumerable<(ulong Hash, PointState[] Coloring)> Entries =>
        _colorings.SelectMany(pair => pair.Value.Select(coloring => (pair.Key, (PointState[])[.. coloring])));

    // Journaled as an append to the hash's list, so a rollback removes exactly this coloring and keeps an earlier
    // one with the same hash. A list emptied by rollback stays in the dictionary: it holds no coloring, so
    // lookups see no difference, and dropping it would need a second kind of journal entry.
    public void Add(ulong hash, ReadOnlySpan<PointState> coloring)
    {
        if (!_colorings.TryGetValue(hash, out List<PointState[]>? list))
        {
            list = [];
            _colorings.Add(hash, list);
        }

        // A copy: the caller's board changes with the next move.
        _journal.Append(list, coloring.ToArray());
    }

    public bool Contains(ulong hash, ReadOnlySpan<PointState> coloring)
    {
        if (!_colorings.TryGetValue(hash, out List<PointState[]>? list))
        {
            return false;
        }

        foreach (PointState[] seen in list)
        {
            _comparisons++;
            if (coloring.SequenceEqual(seen))
            {
                return true;
            }
        }

        return false;
    }
}
