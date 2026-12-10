using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

public class RecordRoundTripTests
{
    private static readonly ReferenceEngineFactory Engines = new();

    // Design §5, SGF: parse(write(game)) equals the original game, on the record level.
    [Property(Replay = FixedSeed.Replay)]
    public Property ToRecordOfToTree_ReturnsTheSameRecord()
    {
        return Prop.ForAll(Arb.From(RecordGenerators.Record), record =>
        {
            SgfGameTree tree = SgfGameMapper.ToTree(record);
            return SgfGameMapper.ToRecord(tree, record.Rules.AllowSuicide).Equals(record).Label(SgfWriter.Write(tree));
        });
    }

    [Property(Replay = FixedSeed.Replay)]
    public Property RecordThroughSgfText_ReturnsTheSameRecord()
    {
        return Prop.ForAll(Arb.From(RecordGenerators.Record), record =>
        {
            string text = SgfWriter.Write(SgfGameMapper.ToTree(record));
            SgfGameTree parsed = Assert.Single(SgfParser.Parse(text).GameTrees);
            return SgfGameMapper.ToRecord(parsed, record.Rules.AllowSuicide).Equals(record).Label(text);
        });
    }

    // The generator must reach trailing-zero komi, passes, occupied points and handicap; sampled with the fixed seed.
    [Fact]
    public void Generator_ProducesTrailingZeroKomiPassesRepeatedPointsAndHandicap()
    {
        GameRecord[] samples = Gen.Sample(RecordGenerators.Record, 100, new Rnd(FixedSeed.Seed, FixedSeed.Gamma), 100);

        Assert.Contains(samples, r => r.Rules.Komi.Scale > 0 && r.Rules.Komi % 0.1m == 0);
        Assert.Contains(samples, r => r.Moves.Count == 0);
        Assert.Contains(samples, r => r.Moves.Any(m => m.Point is null));
        Assert.Contains(samples, r => r.Moves.Where(m => m.Point is not null).GroupBy(m => m.Point).Any(g => g.Count() > 1));
        Assert.Contains(samples, r => r.Rules.AllowSuicide);
        Assert.Contains(samples, r => r.Rules.Size == RuleSet.MaxSize);
        Assert.Contains(samples, r => r.Handicap == 2);
        Assert.Contains(samples, r => r.Handicap == 9);
    }

    // SGF4 (design §5): replaying a game from SGF gives the same position as playing it by hand.
    [Fact]
    public void Replay_GameFromSgf_GivesTheSamePositionAsPlayingByHand()
    {
        GameRecord record = Map("(;FF[4]GM[1]SZ[9]KM[6.5];B[cc];W[gg];B[cg];W[gc];B[ee])");
        IGoEngine byHand = Engines.NewGame(RuleSet.Create(9, 6.5m));
        MoveResult[] handResults =
        [
            byHand.Play(new Point(2, 2)),
            byHand.Play(new Point(6, 6)),
            byHand.Play(new Point(2, 6)),
            byHand.Play(new Point(6, 2)),
            byHand.Play(new Point(4, 4)),
        ];
        IGoEngine replayed = Engines.NewGame(record.Rules);

        IReadOnlyList<MoveResult> results = record.Replay(replayed);

        Assert.Equal(handResults, results);
        Assert.Equal(byHand.Snapshot(), replayed.Snapshot());
        Assert.Equal(byHand.Score(), replayed.Score());
    }

    [Fact]
    public void Replay_GameWithCaptureAndPasses_GivesTheSamePositionAsPlayingByHand()
    {
        // White's corner stone at aa loses its last liberty to B[ab]; W[] and W[tt] are passes.
        GameRecord record = Map("(;SZ[9];B[ba];W[aa];B[ab];W[];B[cc];W[tt])");
        IGoEngine byHand = Engines.NewGame(RuleSet.Create(9));
        MoveResult[] handResults =
        [
            byHand.Play(new Point(1, 0)),
            byHand.Play(new Point(0, 0)),
            byHand.Play(new Point(0, 1)),
            byHand.Pass(),
            byHand.Play(new Point(2, 2)),
            byHand.Pass(),
        ];
        IGoEngine replayed = Engines.NewGame(record.Rules);

        IReadOnlyList<MoveResult> results = record.Replay(replayed);

        Assert.Equal(MoveResult.Success(1), results[2]);
        Assert.Equal(handResults, results);
        Assert.Equal(byHand.Snapshot(), replayed.Snapshot());
    }

    [Fact]
    public void Replay_GameWithVariations_PlaysTheMainLine()
    {
        GameRecord record = Map("(;SZ[9];B[cc](;W[dd];B[ee])(;W[gg]))");
        IGoEngine byHand = Engines.NewGame(RuleSet.Create(9));
        byHand.Play(new Point(2, 2));
        byHand.Play(new Point(3, 3));
        byHand.Play(new Point(4, 4));
        IGoEngine replayed = Engines.NewGame(record.Rules);

        record.Replay(replayed);

        Assert.Equal(byHand.Snapshot(), replayed.Snapshot());
    }

    private static GameRecord Map(string text)
    {
        return SgfGameMapper.ToRecord(Assert.Single(SgfParser.Parse(text).GameTrees));
    }
}
