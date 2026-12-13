using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Sgf;
using GoEngine.Tests.Shared;
using Xunit;

namespace GoEngine.Tests.Sgf;

// Design §5, SGF2: on any input the parser only returns or throws SgfParseException, and does not hang.
public class SgfFuzzTests
{
    // Same value as TestCategory.Heavy in GoEngine.Tests, which this project cannot see.
    private const string Heavy = "Heavy";

    private const int HeavyInputs = 100_000;

    private const int HeavyBatch = 1_000;

    // A parse of these inputs (a few KB at most) takes well under a millisecond; 5 s leaves room for a machine
    // loaded by parallel test runs or Stryker and still ends a hang in a test run instead of blocking it.
    private static readonly TimeSpan ParseTimeout = TimeSpan.FromSeconds(5);

    // Escapes \] and \\, soft and plain line breaks, a compound value, nested variations, a pass in both
    // forms, a fixed handicap and a setup with a compressed list: the documents a mutation should break in
    // interesting ways.
    private static readonly string[] TrickyDocuments =
    [
        "(;FF[4]GM[1]SZ[9]KM[6.5]C[a \\] b \\\\ c\\\r\nd];B[ee];W[ce](;B[dc]C[x:y\\\nz];W[])(;B[tt];W[gg]))",
        "(;GM[1]SZ[9]HA[2]AB[cg][gc]C[line\rbreak\\\n\rsoft];W[ee](;B[cc](;W[dd])(;W[]))(;B[gg]))",
        "(;FF[4]SZ[9]AB[aa:cc]AW[dd]PL[W];W[ee])",
        "(;GM[1]SZ[9];B[bb];W[ab];B[ba](;W[aa];B[];W[]))\n(;SZ[19]KM[-0.5];B[aa])",
    ];

    private const string Structure = "()[];";

    private const string Identifiers = "ABGW";

    private const string Whitespace = " \t\n\r\v";

    // Lowercase letters, digits, ':' and '\' end a parse in the lexer when they stand outside a value.
    private const string Other = "\\:acgt0123456789";

    private static readonly char[] Alphabet = [.. Structure + Identifiers + Whitespace + Other];

    // Weighted towards structure: a lexer error ends the parse at the first bad character, so evenly drawn
    // characters would rarely reach the parser's own errors (a property without a value, a node expected).
    private static Gen<char> Character =>
        Gen.Frequency(
            (6, Gen.Elements(Structure.ToCharArray())),
            (3, Gen.Elements(Identifiers.ToCharArray())),
            (2, Gen.Elements(Whitespace.ToCharArray())),
            (2, Gen.Elements(Other.ToCharArray())),
            (1, Gen.Choose(char.MinValue, char.MaxValue).Select(c => (char)c)));

    private static Gen<string> SeedDocument =>
        Gen.OneOf(SgfGenerators.Collection.Select(SgfWriter.Write), Gen.Elements(TrickyDocuments));

    private static Gen<string> Mutated =>
        from seed in SeedDocument
        from count in Gen.Choose(1, 6)
        from edits in Edit.ArrayOf(count)
        select edits.Aggregate(seed, Apply);

    // Kind 0 inserts, 1 deletes, 2 replaces; the position is a fraction of the current length.
    private static Gen<(int Kind, double Position, char Character)> Edit =>
        from kind in Gen.Choose(0, 2)
        from position in Gen.Choose(0, 1_000_000).Select(p => p / 1_000_000.0)
        from character in Character
        select (kind, position, character);

    private static Gen<string> RandomText =>
        from length in Gen.Choose(0, 30)
        from characters in Character.ArrayOf(length)
        select new string(characters);

    private static Gen<string> Input => Gen.Frequency((4, Mutated), (1, RandomText));

    private enum Outcome
    {
        Rejected,
        Unmapped,
        Replayed,
    }

    [FixedSeedProperty]
    public Property Parse_OfFuzzedInput_ReturnsOrThrowsSgfParseExceptionInTime()
    {
        return Prop.ForAll(Arb.From(Input), text => { _ = Check(text); });
    }

    [Fact]
    [Trait(Measurement.Trait, Heavy)]
    public void Parse_OfManyFuzzedInputs_ReturnsOrThrowsSgfParseExceptionInTime()
    {
        for (int batch = 0; batch < HeavyInputs / HeavyBatch; batch++)
        {
            var random = new Rnd(FixedSeed.Seed + (ulong)batch, FixedSeed.Gamma);
            foreach (string text in Gen.Sample(Input, HeavyBatch, random, 100))
            {
                _ = Check(text);
            }
        }
    }

    // The fuzz must reach every outcome; sampled with the fixed seed.
    [Fact]
    public void Input_ReachesParseErrorsMappingErrorsAndReplays()
    {
        string[] samples = Gen.Sample(Input, 1_000, new Rnd(FixedSeed.Seed, FixedSeed.Gamma), 100);
        Outcome[] outcomes = samples.SelectMany(Check).ToArray();

        Assert.Contains(Outcome.Rejected, outcomes);
        Assert.Contains(Outcome.Unmapped, outcomes);
        Assert.Contains(Outcome.Replayed, outcomes);
        Assert.Contains(samples, s => s.Any(c => !Alphabet.Contains(c)));
    }

    // Throws on any failure; otherwise one outcome for a rejected text, or one per game tree.
    private static Outcome[] Check(string text)
    {
        SgfCollection? collection = ParseWithinTimeout(text);
        if (collection is null)
        {
            return [Outcome.Rejected];
        }

        Assert.Equal(collection, SgfParser.Parse(SgfWriter.Write(collection)));
        return [.. collection.GameTrees.Select(MapAndReplay)];
    }

    private static SgfCollection? ParseWithinTimeout(string text)
    {
        Task<SgfCollection?> parsing = Task.Run(() =>
        {
            try
            {
                return SgfParser.Parse(text);
            }
            catch (SgfParseException)
            {
                return null;
            }
        });

        // Wait rethrows any other exception, wrapped in an AggregateException.
        Assert.True(parsing.Wait(ParseTimeout), $"Parse did not finish within {ParseTimeout}.");
        return parsing.Result;
    }

    private static Outcome MapAndReplay(SgfGameTree tree)
    {
        GameRecord record;
        try
        {
            record = SgfGameMapper.ToRecord(tree);
        }
        catch (SgfMappingException)
        {
            return Outcome.Unmapped;
        }

        // From the record's start position, so a setup is replayed where its moves were played.
        _ = record.Replay(record.CreateEngine(new GoGameFactory()));
        return Outcome.Replayed;
    }

    private static string Apply(string text, (int Kind, double Position, char Character) edit)
    {
        string character = edit.Character.ToString();
        if (edit.Kind == 0)
        {
            return text.Insert((int)(edit.Position * text.Length), character);
        }

        if (text.Length == 0)
        {
            return text;
        }

        int at = Math.Min((int)(edit.Position * text.Length), text.Length - 1);
        string removed = text.Remove(at, 1);
        return edit.Kind == 1 ? removed : removed.Insert(at, character);
    }
}
