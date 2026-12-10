using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf.Performance;

// Fast suite, no timing: allocated bytes are deterministic, so parse's linear growth is checked here even though its
// time ratio (SgfPerformanceTests) is blurred by the memory hierarchy.
public class SgfAllocationTests
{
    [Fact]
    public void Parse_AllocatesInProportionToTheRecord()
    {
        long small = ParseAllocation(1000);
        long large = ParseAllocation(8000);

        // Linear is 8 and measured 7.98; 9 leaves 12% for fixed costs and is far below quadratic (64).
        double ratio = (double)large / small;
        Assert.True(ratio <= 9, $"Parse allocated {large} B for 8000 moves and {small} B for 1000: ratio {ratio:F2} > 9.");
    }

    private static long ParseAllocation(int moves)
    {
        string text = SgfWriter.Write(SgfGameMapper.ToTree(SgfPerformanceTests.Record(moves)));

        // The first call also allocates one-time state (static tables, JIT); only the second is counted.
        Parse(text);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Parse(text);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static void Parse(string text)
    {
        SgfGameMapper.ToRecord(SgfParser.Parse(text).GameTrees[0]);
    }
}
