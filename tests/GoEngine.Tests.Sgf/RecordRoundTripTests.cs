using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

public class RecordRoundTripTests
{
    private static readonly ReferenceEngineFactory Engines = new();

    // Design §5, SGF: parse(write(game)) equals the original game, on the record level.
    [FixedSeedProperty]
    public Property ToRecordOfToTree_ReturnsTheSameRecord()
    {
        return Prop.ForAll(Arb.From(RecordGenerators.Record), record =>
        {
            SgfGameTree tree = SgfGameMapper.ToTree(record);
            return SgfGameMapper.ToRecord(tree, record.Rules.AllowSuicide).Equals(record).Label(SgfWriter.Write(tree));
        });
    }

    [FixedSeedProperty]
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

    [FixedSeedProperty]
    public Property SetupRecordThroughSgfText_ReturnsTheSameRecord()
    {
        return Prop.ForAll(Arb.From(RecordGenerators.SetupRecord), record =>
        {
            string text = SgfWriter.Write(SgfGameMapper.ToTree(record));
            return Map(text).Equals(record).Label(text);
        });
    }

    // The lists are expanded here, not by the mapper, so a mistake shared by its reader and writer is seen.
    [FixedSeedProperty]
    public Property SetupLists_HoldEveryStoneOfTheirColorOnce()
    {
        return Prop.ForAll(Arb.From(RecordGenerators.SetupRecord), record =>
        {
            SgfNode root = SgfGameMapper.ToTree(record).Sequence[0];
            return (ListHoldsExactly(root, "AB", record.Setup!, PointState.Black)
                && ListHoldsExactly(root, "AW", record.Setup!, PointState.White)).Label(SgfWriter.Write(new SgfGameTree([root])));
        });
    }

    [Fact]
    public void SetupGenerator_ProducesBlocksOneColorEmptyBoardsAndBothSidesToMove()
    {
        PositionSnapshot[] samples =
            [.. Gen.Sample(RecordGenerators.SetupRecord, 100, new Rnd(FixedSeed.Seed, FixedSeed.Gamma), 100).Select(r => r.Setup!)];

        Assert.Contains(samples, s => HasBlock(s, PointState.Black));
        Assert.Contains(samples, s => HasBlock(s, PointState.White));
        Assert.Contains(samples, s => Stones(s, PointState.Black).Count > 0 && Stones(s, PointState.White).Count == 0);
        Assert.Contains(samples, s => Stones(s, PointState.Black).Count == 0 && Stones(s, PointState.White).Count > 0);
        Assert.Contains(samples, s => Stones(s, PointState.Black).Count + Stones(s, PointState.White).Count == 0);
        Assert.Contains(samples, s => s.ToMove == Color.Black);
        Assert.Contains(samples, s => s.ToMove == Color.White);
        Assert.Contains(samples, s => s.Size == RuleSet.MinSize);
        Assert.Contains(samples, s => s.Size == RuleSet.MaxSize);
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

    private static bool ListHoldsExactly(SgfNode root, string identifier, PositionSnapshot setup, PointState color)
    {
        HashSet<Point> stones = Stones(setup, color);
        SgfProperty? list = root.Properties.SingleOrDefault(p => p.Identifier == identifier);
        if (list is null)
        {
            return stones.Count == 0;
        }

        Point[] written = [.. list.Values.SelectMany(Expand)];
        return written.Length == stones.Count && stones.SetEquals(written) && list.Values.Count <= stones.Count;
    }

    private static IEnumerable<Point> Expand(string value)
    {
        // "xy" is its own last corner.
        string last = value[^2..];
        return
            from y in Enumerable.Range(value[1], last[1] - value[1] + 1)
            from x in Enumerable.Range(value[0], last[0] - value[0] + 1)
            select new Point(x - 'a', y - 'a');
    }

    private static HashSet<Point> Stones(PositionSnapshot position, PointState color)
    {
        return
        [
            .. from y in Enumerable.Range(0, position.Size)
               from x in Enumerable.Range(0, position.Size)
               where position[new Point(x, y)] == color
               select new Point(x, y),
        ];
    }

    private static bool HasBlock(PositionSnapshot position, PointState color)
    {
        HashSet<Point> stones = Stones(position, color);
        return stones.Any(p => stones.Contains(new Point(p.X + 1, p.Y))
            && stones.Contains(new Point(p.X, p.Y + 1))
            && stones.Contains(new Point(p.X + 1, p.Y + 1)));
    }

    private static GameRecord Map(string text)
    {
        return SgfGameMapper.ToRecord(Assert.Single(SgfParser.Parse(text).GameTrees));
    }
}
