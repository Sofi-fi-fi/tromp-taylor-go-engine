using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

// FF[4] go.html: HA is the handicap count, AB the stones it places; read only as fixed placement.
public class HandicapGameTests
{
    private static readonly ReferenceEngineFactory Engines = new();

    [Fact]
    public void ToRecord_HandicapWithItsFixedPoints_IsRead()
    {
        GameRecord record = Map("(;SZ[19]KM[0.5]HA[2]AB[dp][pd];W[qq])");

        Assert.Equal(2, record.Handicap);
        Assert.Equal([new GameMove(Color.White, new Point(16, 16))], record.Moves);
    }

    [Fact]
    public void ToRecord_HandicapPointsInAnotherOrder_AreRead()
    {
        Assert.Equal(4, Map("(;SZ[9]HA[4]AB[gg][cc][gc][cg])").Handicap);
    }

    [Fact]
    public void ToRecord_NoHandicap_IsZero()
    {
        Assert.Equal(0, Map("(;SZ[9];B[cc])").Handicap);
    }

    [Theory]
    [InlineData("(;SZ[19]HA[2]AB[dd][pp])")]
    [InlineData("(;SZ[19]HA[2]AB[dp])")]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd][dd])")]
    [InlineData("(;SZ[19]HA[3]AB[dp][pd])")]
    public void ToRecord_AbOtherThanTheFixedPoints_Throws(string text)
    {
        // Catches: the first one, D16 Q4, is the other diagonal: GTP rows read from the top.
        AssertMappingError(text);
    }

    [Theory]
    [InlineData("(;SZ[19]AB[dp][pd])")]
    [InlineData("(;SZ[19]HA[2])")]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd]AW[aa])")]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd]AE[aa])")]
    [InlineData("(;SZ[19]AW[dp][pd])")]
    public void ToRecord_FreePlacement_Throws(string text)
    {
        AssertMappingError(text);
    }

    [Theory]
    [InlineData("(;SZ[19]HA[0])")]
    [InlineData("(;SZ[19]HA[1]AB[dp])")]
    [InlineData("(;SZ[19]HA[10]AB[dp][pd])")]
    [InlineData("(;SZ[19]HA[x]AB[dp][pd])")]
    [InlineData("(;SZ[19]HA[2][3]AB[dp][pd])")]
    [InlineData("(;SZ[10]HA[2]AB[cg][gc])")]
    public void ToRecord_HandicapCountNotSupported_Throws(string text)
    {
        AssertMappingError(text);
    }

    [Fact]
    public void ToRecord_CompressedPointList_Throws()
    {
        // FF[4] allows AB[dp:pd] for a rectangle; not supported, since fixed handicap points are never one.
        AssertMappingError("(;SZ[19]HA[2]AB[dp:pd])");
    }

    [Theory]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd][])")]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd][tt])")]
    public void ToRecord_PassValueInAb_Throws(string text)
    {
        // Catches: a pass value skipped, which leaves exactly the fixed points.
        AssertMappingError(text);
    }

    [Theory]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd];AB[aa])")]
    [InlineData("(;SZ[19];HA[2]AB[dp][pd])")]
    public void ToRecord_HandicapOutsideTheRoot_Throws(string text)
    {
        AssertMappingError(text);
    }

    [Fact]
    public void ToRecord_SetupAndMoveInOneNode_Throws()
    {
        // FF[4]: setup and move properties must not be mixed in one node.
        AssertMappingError("(;SZ[19]HA[2]AB[dp][pd]W[qq])");
    }

    [Fact]
    public void ToTree_TwoStonesOn19_WritesAbDpPd()
    {
        // SGF rows count from the top: D4 Q16 is dp pd, not dd pp.
        GameRecord record = new(RuleSet.Create(19, 0.5m), [new GameMove(Color.White, new Point(16, 16))], handicap: 2);

        Assert.Equal("(;FF[4]GM[1]SZ[19]KM[0.5]HA[2]AB[dp][pd];W[qq])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    [Fact]
    public void ToTree_NineStonesOn9_WritesTheFixedPointsInOrder()
    {
        GameRecord record = new(RuleSet.Create(9), [], handicap: 9);

        Assert.Equal(
            "(;FF[4]GM[1]SZ[9]KM[7.5]HA[9]AB[cg][gc][cc][gg][ce][ge][eg][ec][ee])",
            SgfWriter.Write(SgfGameMapper.ToTree(record)));
    }

    [Theory]
    [InlineData(19, 2)]
    [InlineData(13, 5)]
    [InlineData(9, 9)]
    public void Constructor_Handicap_IsKept(int size, int stones)
    {
        Assert.Equal(stones, new GameRecord(RuleSet.Create(size), [], stones).Handicap);
    }

    [Fact]
    public void Constructor_WithoutHandicap_IsZero()
    {
        Assert.Equal(0, new GameRecord(RuleSet.Create(10), []).Handicap);
    }

    [Theory]
    [InlineData(19, -1)]
    [InlineData(19, 1)]
    [InlineData(19, 10)]
    [InlineData(10, 2)]
    public void Constructor_HandicapNotSupported_Throws(int size, int stones)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameRecord(RuleSet.Create(size), [], stones));
    }

    [Fact]
    public void Equals_ComparesTheHandicap()
    {
        GameRecord two = new(RuleSet.Create(19), [], 2);

        Assert.Equal(two, new GameRecord(RuleSet.Create(19), [], 2));
        Assert.Equal(two.GetHashCode(), new GameRecord(RuleSet.Create(19), [], 2).GetHashCode());
        Assert.NotEqual(two, new GameRecord(RuleSet.Create(19), [], 3));
        Assert.NotEqual(two, new GameRecord(RuleSet.Create(19), []));
    }

    [Fact]
    public void CreateEngine_WithoutHandicap_IsANewGame()
    {
        GameRecord record = new(RuleSet.Create(9), []);

        Assert.Equal(Engines.NewGame(record.Rules).Snapshot(), record.CreateEngine(Engines).Snapshot());
    }

    [Fact]
    public void CreateEngine_WithHandicap_LoadsTheHandicapPosition()
    {
        GameRecord record = new(RuleSet.Create(13), [], 4);

        IGoEngine engine = record.CreateEngine(Engines);

        Assert.Equal(Handicap.CreatePosition(record.Rules, 4), engine.Snapshot());
        Assert.False(engine.Undo());
    }

    [Fact]
    public void CreateEngine_NullFactory_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new GameRecord(RuleSet.Create(9), []).CreateEngine(null!));
    }

    // SGF4 (design §5): replaying a handicap game from SGF gives the same position as playing it by hand.
    [Fact]
    public void Replay_HandicapGameFromSgf_GivesTheSamePositionAsPlayingByHand()
    {
        GameRecord record = Map("(;SZ[9]KM[0.5]HA[4]AB[cg][gc][cc][gg];W[ee];B[ec];W[ce])");
        RuleSet rules = RuleSet.Create(9, 0.5m);
        IGoEngine byHand = Engines.Load(rules, Handicap.CreatePosition(rules, 4));
        MoveResult[] handResults =
        [
            byHand.Play(new Point(4, 4)),
            byHand.Play(new Point(4, 2)),
            byHand.Play(new Point(2, 4)),
        ];
        IGoEngine replayed = record.CreateEngine(Engines);

        IReadOnlyList<MoveResult> results = record.Replay(replayed);

        Assert.Equal(handResults, results);
        Assert.Equal(byHand.Snapshot(), replayed.Snapshot());
        Assert.Equal(byHand.Score(), replayed.Score());
    }

    private static GameRecord Map(string text)
    {
        return SgfGameMapper.ToRecord(Assert.Single(SgfParser.Parse(text).GameTrees));
    }

    private static void AssertMappingError(string text)
    {
        SgfGameTree tree = Assert.Single(SgfParser.Parse(text).GameTrees);
        Assert.Throws<SgfMappingException>(() => SgfGameMapper.ToRecord(tree));
    }
}
