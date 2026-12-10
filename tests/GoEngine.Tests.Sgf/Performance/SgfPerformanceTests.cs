using GoEngine.Core;
using GoEngine.Sgf;
using GoEngine.Tests.Shared;
using Xunit;
using Xunit.Abstractions;

namespace GoEngine.Tests.Sgf.Performance;

// Design §6 "SGF": a record is parsed and serialized whole (text <-> GameRecord), at 1000 and 8000 moves; the design has
// 1000/2000 and <= 3, where a `string +=` serializer measured 2.97-3.52, caught only sometimes. Linear is 8 and
// quadratic 64: serialize <= 16. Parse <= 24, because even without GC pauses (subtracted by Measurement) an 8000-move
// parse measured 8.0-15.8: it allocates ~10 MB per call, beyond the processor caches, while bytes per move stay constant
// (SgfAllocationTests); no code path is superlinear (each phase is one pass, ToRecord flat up to 64000 moves).
[Collection(Measurement.Collection)]
[Trait(Measurement.Trait, Measurement.Category)]
public class SgfPerformanceTests(ITestOutputHelper output)
{
    [Fact]
    public void Serialize_GrowsLinearly()
    {
        GameRecord small = Record(1000);
        GameRecord large = Record(8000);

        Measured[] measured = Measurement.Measure(Serialize(small), Serialize(large));

        Measurement.AssertRatioAtMost(output, "SGF serialize t(8000)/t(1000)", measured[1], measured[0], 16);
    }

    [Fact]
    public void Parse_GrowsLinearly()
    {
        Benchmark small = Parse(Record(1000));
        Benchmark large = Parse(Record(8000));

        Measured[] measured = Measurement.Measure(small, large);

        Measurement.AssertRatioAtMost(output, "SGF parse t(8000)/t(1000)", measured[1], measured[0], 24);
    }

    private static Benchmark Serialize(GameRecord record)
    {
        return Measurement.Operation(() => SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    private static Benchmark Parse(GameRecord record)
    {
        string text = SgfWriter.Write(SgfGameMapper.ToTree(record));
        Assert.Equal(record, SgfGameMapper.ToRecord(SgfParser.Parse(text).GameTrees[0]));
        return Measurement.Operation(() => SgfGameMapper.ToRecord(SgfParser.Parse(text).GameTrees[0]));
    }

    // Synthetic: the SGF layer does not check legality, so moves are random points on 19x19, about one in 50 a pass.
    internal static GameRecord Record(int moves)
    {
        Random random = new((int)FixedSeed.Seed);
        RuleSet rules = RuleSet.Create(19);
        return new GameRecord(
            rules,
            Enumerable.Range(0, moves).Select(i => new GameMove(
                i % 2 == 0 ? Color.Black : Color.White,
                random.Next(50) == 0 ? null : new Point(random.Next(rules.Size), random.Next(rules.Size)))));
    }
}
