using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

// Design §5, SGF: parse(write(game)) equals the original, here on the game tree level.
public class SgfRoundTripTests
{
    [Property(Replay = FixedSeed.Replay)]
    public Property ParseOfWrite_ReturnsTheSameCollection()
    {
        return Prop.ForAll(Arb.From(SgfGenerators.Collection), collection =>
        {
            string text = SgfWriter.Write(collection);
            return SgfParser.Parse(text).Equals(collection).Label(text);
        });
    }

    [Property(Replay = FixedSeed.Replay)]
    public Property ParseOfWrite_ReturnsTheSameGameTree()
    {
        return Prop.ForAll(Arb.From(SgfGenerators.Tree(SgfGenerators.MaxDepth)), tree =>
        {
            string text = SgfWriter.Write(tree);
            return SgfParser.Parse(text).Equals(new SgfCollection(tree)).Label(text);
        });
    }

    // The generator must reach the cases the round trip exists for; sampled with the fixed seed.
    [Fact]
    public void Generator_ProducesEscapesLineBreaksDeepNestingAndSeveralVariations()
    {
        SgfCollection[] samples = Gen.Sample(SgfGenerators.Collection, 100, new Rnd(FixedSeed.Seed, FixedSeed.Gamma), 100);
        SgfGameTree[] trees = samples.SelectMany(SgfGenerators.AllTrees).ToArray();
        string[] values = trees
            .SelectMany(t => t.Sequence)
            .SelectMany(n => n.Properties)
            .SelectMany(p => p.Values)
            .ToArray();

        Assert.Contains(values, v => v.Contains('\\', StringComparison.Ordinal));
        Assert.Contains(values, v => v.Contains(']', StringComparison.Ordinal));
        Assert.Contains(values, v => v.Contains("\r\n", StringComparison.Ordinal));
        Assert.Contains(values, v => v.EndsWith('\\'));
        Assert.Contains(values, v => v.Length == 0);
        Assert.Contains(samples, c => c.GameTrees.Count > 1);
        Assert.Contains(trees, t => t.Variations.Count > 1);
        Assert.Contains(samples, c => c.GameTrees.Any(t => SgfGenerators.Nesting(t) == SgfGenerators.MaxDepth + 1));
    }
}
