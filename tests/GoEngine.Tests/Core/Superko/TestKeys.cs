using GoEngine.Core;

namespace GoEngine.Tests.Core.Superko;

// Key tables with few bits, so different colorings share a hash on almost every move, and the hash
// from scratch the incremental one is checked against.
internal static class TestKeys
{
    // Properties, not fields: built on each use from the default table, so a failing default table
    // fails the tests that use these instead of the type initializer of every test class.
    public static ZobristTable OneBit => Masked(1);

    public static ZobristTable TwoBit => Masked(3);

    public static ulong FromScratch(ZobristTable keys, BoardView board)
    {
        return FromScratch(keys, [.. Enumerable.Range(0, board.PointCount).Select(i => board[i])]);
    }

    // Skips empty points instead of asking the table for an Empty key, so it does not rely on that key being 0.
    public static ulong FromScratch(ZobristTable keys, IReadOnlyList<PointState> coloring)
    {
        ulong hash = 0;
        for (int i = 0; i < coloring.Count; i++)
        {
            if (coloring[i] != PointState.Empty)
            {
                hash ^= keys.Key(i, coloring[i]);
            }
        }

        return hash;
    }

    private static ZobristTable Masked(ulong mask)
    {
        ZobristTable full = ZobristTable.Default;
        int[] points = [.. Enumerable.Range(0, full.PointCount)];
        return new ZobristTable(
            [.. points.Select(i => full.Key(i, PointState.Black) & mask)],
            [.. points.Select(i => full.Key(i, PointState.White) & mask)]);
    }
}
