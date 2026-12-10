using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf.Performance;

// Fast suite, no timing: allocated bytes are deterministic, so linear growth is checked here even though the time
// ratios (SgfPerformanceTests) are blurred by GC and the memory hierarchy.
public class SgfAllocationTests
{
    [Fact]
    public void Parse_AllocatesInProportionToTheRecord()
    {
        long small = Allocation(1000, Parse);
        long large = Allocation(8000, Parse);

        // Linear is 8 and measured 7.98; 9 leaves 12% for fixed costs and is far below quadratic (64).
        AssertRatio("Parse", large, small, 9);
    }

    [Fact]
    public void Serialize_AllocatesInProportionToTheRecord()
    {
        long small = Allocation(1000, Serialize);
        long large = Allocation(8000, Serialize);

        // Linear is 8 and measured 7.91; a `string +=` serializer copies the text so far on every append (quadratic, ~64).
        AssertRatio("Serialize", large, small, 16);
    }

    private static void AssertRatio(string operation, long large, long small, double max)
    {
        double ratio = (double)large / small;
        Assert.True(
            ratio <= max,
            $"{operation} allocated {large} B for 8000 moves and {small} B for 1000: ratio {ratio:F2} > {max}.");
    }

    // prepare builds the input untimed and returns the counted call.
    private static long Allocation(int moves, Func<GameRecord, Action> prepare)
    {
        Action operation = prepare(SgfPerformanceTests.Record(moves));

        // The first call also allocates one-time state (static tables, JIT); only the second is counted.
        operation();
        long before = GC.GetAllocatedBytesForCurrentThread();
        operation();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static Action Parse(GameRecord record)
    {
        string text = SgfWriter.Write(SgfGameMapper.ToTree(record));
        return () => SgfGameMapper.ToRecord(SgfParser.Parse(text).GameTrees[0]);
    }

    private static Action Serialize(GameRecord record)
    {
        return () => SgfWriter.Write(SgfGameMapper.ToTree(record));
    }
}
