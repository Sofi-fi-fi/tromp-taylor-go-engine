using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Core.Superko;

public class ZobristTableTests
{
    [Fact]
    public void FromSeed_SameSeed_GivesSameKeys()
    {
        Assert.Equal(AllKeys(ZobristTable.FromSeed(42)), AllKeys(ZobristTable.FromSeed(42)));
    }

    [Fact]
    public void FromSeed_DifferentSeeds_GiveDifferentKeys()
    {
        Assert.NotEqual(AllKeys(ZobristTable.FromSeed(42)), AllKeys(ZobristTable.FromSeed(43)));
    }

    // Catches: a changed mixer; the keys are fixed by the algorithm, not by a runtime version.
    [Fact]
    public void FromSeed_GivesSplitMix64Output()
    {
        // The first three SplitMix64 outputs for state 0, keys handed out Black, White per point.
        ZobristTable table = ZobristTable.FromSeed(0);

        Assert.Equal(0xE220A8397B1DCDAFUL, table.Key(0, PointState.Black));
        Assert.Equal(0x6E789E6AA1B965F4UL, table.Key(0, PointState.White));
        Assert.Equal(0x06C45D188009454FUL, table.Key(1, PointState.Black));
    }

    [Fact]
    public void FromSeed_CoversLargestBoard()
    {
        Assert.Equal(RuleSet.MaxSize * RuleSet.MaxSize, ZobristTable.FromSeed(42).PointCount);
    }

    [Fact]
    public void Default_IsTableOfFixedSeed()
    {
        Assert.Equal(AllKeys(ZobristTable.FromSeed(ZobristTable.DefaultSeed)), AllKeys(ZobristTable.Default));
    }

    // Catches: a repeated or zero key, which would make two different colorings hash alike in production.
    [Fact]
    public void Default_KeysAreDistinctAndNonZero()
    {
        ulong[] keys = AllKeys(ZobristTable.Default);

        Assert.Equal(2 * RuleSet.MaxSize * RuleSet.MaxSize, keys.Length);
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.DoesNotContain(0UL, keys);
    }

    [Fact]
    public void Constructor_UsesGivenKeys()
    {
        ZobristTable table = new([1, 2, 3], [4, 5, 6]);

        Assert.Equal(3, table.PointCount);
        Assert.Equal(2UL, table.Key(1, PointState.Black));
        Assert.Equal(6UL, table.Key(2, PointState.White));
    }

    [Fact]
    public void Key_OfEmpty_IsZero()
    {
        ZobristTable table = new([1, 2, 3], [4, 5, 6]);

        Assert.Equal(0UL, table.Key(1, PointState.Empty));
    }

    // Catches: a table that keeps the caller's arrays, so a later write changes every hash made with it.
    [Fact]
    public void Constructor_CopiesKeys()
    {
        ulong[] black = [1, 2];
        ZobristTable table = new(black, [3, 4]);

        black[0] = 99;

        Assert.Equal(1UL, table.Key(0, PointState.Black));
    }

    [Fact]
    public void Constructor_DifferentLengths_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ZobristTable([1, 2], [3]));
    }

    [Fact]
    public void Constructor_NullKeys_Throw()
    {
        Assert.Throws<ArgumentNullException>("black", () => new ZobristTable(null!, [1]));
        Assert.Throws<ArgumentNullException>("white", () => new ZobristTable([1], null!));
    }

    private static ulong[] AllKeys(ZobristTable table)
    {
        return
        [
            .. Enumerable.Range(0, table.PointCount).Select(i => table.Key(i, PointState.Black)),
            .. Enumerable.Range(0, table.PointCount).Select(i => table.Key(i, PointState.White)),
        ];
    }
}
