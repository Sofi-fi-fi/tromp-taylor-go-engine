using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Core.Superko;

public class SuperkoHistoryTests
{
    // Every key is 1, so every coloring with one stone hashes to 1.
    private static readonly ZobristTable OneBit = new([1, 1, 1, 1], [1, 1, 1, 1]);

    private static readonly PointState[] BlackFirst = [PointState.Black, PointState.Empty, PointState.Empty, PointState.Empty];

    private static readonly PointState[] WhiteLast = [PointState.Empty, PointState.Empty, PointState.Empty, PointState.White];

    [Fact]
    public void Empty_ContainsNothing()
    {
        SuperkoHistory history = new(new MoveJournal());

        Assert.False(history.Contains(Hash(OneBit, BlackFirst), BlackFirst));
    }

    [Fact]
    public void Add_ThenContainsSameColoring()
    {
        SuperkoHistory history = new(new MoveJournal());

        history.Add(Hash(OneBit, BlackFirst), BlackFirst);

        Assert.True(history.Contains(Hash(OneBit, BlackFirst), BlackFirst));
    }

    [Fact]
    public void Collision_OnlyEqualColoringIsRepetition()
    {
        SuperkoHistory history = new(new MoveJournal());
        history.Add(Hash(OneBit, BlackFirst), BlackFirst);

        Assert.Equal(Hash(OneBit, BlackFirst), Hash(OneBit, WhiteLast));
        Assert.False(history.Contains(Hash(OneBit, WhiteLast), WhiteLast));
        Assert.True(history.Contains(Hash(OneBit, BlackFirst), BlackFirst));
    }

    // Catches: a history that keeps the caller's array, which the board overwrites on the next move.
    [Fact]
    public void Add_CopiesColoring()
    {
        SuperkoHistory history = new(new MoveJournal());
        PointState[] coloring = [.. BlackFirst];

        history.Add(Hash(OneBit, coloring), coloring);
        coloring[0] = PointState.Empty;
        coloring[3] = PointState.White;

        Assert.True(history.Contains(Hash(OneBit, BlackFirst), BlackFirst));
        Assert.False(history.Contains(Hash(OneBit, WhiteLast), WhiteLast));
    }

    [Fact]
    public void RollbackToMark_RemovesAddedEntry()
    {
        MoveJournal journal = new();
        SuperkoHistory history = new(journal);
        int mark = journal.Mark();

        history.Add(Hash(OneBit, BlackFirst), BlackFirst);
        journal.RollbackTo(mark);

        Assert.False(history.Contains(Hash(OneBit, BlackFirst), BlackFirst));
    }

    // Catches: undo that removes every entry with the hash instead of the one it added.
    [Fact]
    public void RollbackAfterCollision_KeepsEarlierColoringWithSameHash()
    {
        MoveJournal journal = new();
        SuperkoHistory history = new(journal);
        history.Add(Hash(OneBit, BlackFirst), BlackFirst);
        int mark = journal.Mark();

        history.Add(Hash(OneBit, WhiteLast), WhiteLast);
        journal.RollbackTo(mark);

        Assert.True(history.Contains(Hash(OneBit, BlackFirst), BlackFirst));
        Assert.False(history.Contains(Hash(OneBit, WhiteLast), WhiteLast));
    }

    [Fact]
    public void Comparisons_CountColoringsWithMatchingHash()
    {
        SuperkoHistory history = new(new MoveJournal());
        history.Add(Hash(OneBit, BlackFirst), BlackFirst);
        history.Add(Hash(OneBit, WhiteLast), WhiteLast);
        long before = history.Comparisons;

        history.Contains(Hash(OneBit, WhiteLast), WhiteLast);

        // Both stored colorings hash to 1; at most both are compared, at least the one that matches.
        Assert.InRange(history.Comparisons - before, 1, 2);
    }

    // Design doc §6, superko in a long game: the work of a lookup does not grow with the game. Counted, not timed.
    // With 64-bit keys a miss compares no coloring and a hit compares one, after 100 or 1000 entries alike.
    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    public void Comparisons_PerLookup_DoNotGrowWithHistory(int entries)
    {
        Random random = new(entries);
        SuperkoHistory history = new(new MoveJournal());
        PointState[] first = RandomColoring(random);
        history.Add(Hash(ZobristTable.Default, first), first);
        for (int i = 1; i < entries; i++)
        {
            PointState[] coloring = RandomColoring(random);
            history.Add(Hash(ZobristTable.Default, coloring), coloring);
        }

        PointState[] fresh = RandomColoring(random);
        long start = history.Comparisons;
        bool miss = history.Contains(Hash(ZobristTable.Default, fresh), fresh);
        long missCost = history.Comparisons - start;
        bool hit = history.Contains(Hash(ZobristTable.Default, first), first);
        long hitCost = history.Comparisons - start - missCost;

        Assert.False(miss);
        Assert.True(hit);
        Assert.Equal(0, missCost);
        Assert.Equal(1, hitCost);
    }

    private static ulong Hash(ZobristTable keys, PointState[] coloring)
    {
        ulong hash = 0;
        for (int i = 0; i < coloring.Length; i++)
        {
            if (coloring[i] != PointState.Empty)
            {
                hash ^= keys.Key(i, coloring[i]);
            }
        }

        return hash;
    }

    // A 19x19 coloring; 3^361 of them, so two random ones are never equal.
    private static PointState[] RandomColoring(Random random)
    {
        return [.. Enumerable.Range(0, RuleSet.MaxSize * RuleSet.MaxSize).Select(_ => (PointState)random.Next(3))];
    }
}
