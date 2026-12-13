using GoEngine.Core;
using GoEngine.Reference;
using GoEngine.Sgf;
using Xunit;

namespace GoEngine.Tests.Sgf;

// FF[4] go.html: HA is the handicap count, AB the stones it places. Fixed placement is read as a Handicap,
// any other placement as a Setup with White to move.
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
    [InlineData("(;SZ[19]HA[2]AB[dd][pp])", 19, "dd pp")]
    [InlineData("(;SZ[19]HA[1]AB[dp])", 19, "dp")]
    [InlineData("(;SZ[10]HA[2]AB[cg][gc])", 10, "cg gc")]
    [InlineData("(;SZ[9]HA[3]AB[aa:ca])", 9, "aa ba ca")]
    [InlineData("(;SZ[13]HA[4]AB[cc:dd])", 13, "cc dc cd dd")]
    public void ToRecord_FreeHandicap_IsASetupWithWhiteToMove(string text, int size, string black)
    {
        // Catches: the first one, D16 Q4, is the other diagonal (GTP rows read from the top), so not the fixed points.
        GameRecord record = Map(text);

        Assert.Equal(0, record.Handicap);
        Assert.Equal(SgfGameMapperTests.Position(size, black, toMove: Color.White), record.Setup);
    }

    [Theory]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd]AW[aa])", "aa", Color.White)]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd]AE[aa])", "", Color.White)]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd]PL[B])", "", Color.Black)]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd]PL[W])", "", Color.White)]
    public void ToRecord_FixedPointsWithOtherSetup_IsASetup(string text, string white, Color toMove)
    {
        // A Handicap is the fixed stones alone: with AW, AE or PL the position is a Setup.
        GameRecord record = Map(text);

        Assert.Equal(0, record.Handicap);
        Assert.Equal(SgfGameMapperTests.Position(19, "dp pd", white, toMove), record.Setup);
    }

    [Theory]
    [InlineData("(;SZ[19]AB[dp][pd])", "dp pd", "")]
    [InlineData("(;SZ[19]AW[dp][pd])", "", "dp pd")]
    public void ToRecord_PlacementWithoutHa_IsASetupWithBlackToMove(string text, string black, string white)
    {
        Assert.Equal(SgfGameMapperTests.Position(19, black, white), Map(text).Setup);
    }

    [Fact]
    public void ToRecord_HaZeroAlone_IsAGameWithoutHandicap()
    {
        // HA counts the AB stones: zero stones, zero handicap.
        Assert.Equal(Map("(;SZ[19])"), Map("(;SZ[19]HA[0])"));
    }

    [Theory]
    [InlineData("(;SZ[9]HA[0]AW[aa])", "aa")]
    [InlineData("(;SZ[9]HA[0]AE[aa])", "")]
    public void ToRecord_HaZeroWithOtherSetup_LeavesBlackToMove(string text, string white)
    {
        // Catches: White given the first move because HA is there, whatever its value.
        Assert.Equal(SgfGameMapperTests.Position(9, "", white), Map(text).CreateEngine(Engines).Snapshot());
    }

    [Theory]
    [InlineData("(;SZ[19]HA[2])", 2, 0)]
    [InlineData("(;SZ[19]HA[2]AB[dp])", 2, 1)]
    [InlineData("(;SZ[19]HA[2]AB[dp][pd][dd])", 2, 3)]
    [InlineData("(;SZ[19]HA[3]AB[dp][pd])", 3, 2)]
    [InlineData("(;SZ[19]HA[10]AB[dp][pd])", 10, 2)]
    [InlineData("(;SZ[9]HA[3]AB[aa:bb])", 3, 4)]
    [InlineData("(;SZ[9]HA[2]AW[cc][gg])", 2, 0)]
    [InlineData("(;SZ[9]HA[0]AB[aa]AW[bb])", 0, 1)]
    public void ToRecord_HaNotTheNumberOfAbStones_Throws(string text, int handicap, int stones)
    {
        // A compressed list counts its stones, not its values: aa:bb is four.
        Assert.Equal($"HA[{handicap}] is not the number of AB stones ({stones}).", AssertMappingError(text).Message);
    }

    [Theory]
    [InlineData("(;SZ[19]HA[x]AB[dp][pd])")]
    [InlineData("(;SZ[19]HA[2][3]AB[dp][pd])")]
    [InlineData("(;SZ[19]HA[-2]AB[dp][pd])")]
    public void ToRecord_HaNotOneNumber_Throws(string text)
    {
        AssertMappingError(text);
    }

    [Fact]
    public void ToRecord_ReversedRectangleInAb_Throws()
    {
        // dp:pd has its lower-left corner first: FF[4] wants the upper-left one (dd:pp would be the rectangle).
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
    public void SetupEqualToAFixedHandicap_StaysASetup()
    {
        RuleSet rules = RuleSet.Create(9);
        PositionSnapshot position = Handicap.CreatePosition(rules, 2);

        GameRecord record = new(rules, position, [new GameMove(Color.White, new Point(4, 4))]);

        Assert.Equal(0, record.Handicap);
        Assert.Equal(position, record.Setup);
        Assert.Equal("(;FF[4]GM[1]SZ[9]KM[7.5]AB[gc][cg]PL[W];W[ee])", SgfWriter.Write(SgfGameMapper.ToTree(record)));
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

    private static SgfMappingException AssertMappingError(string text)
    {
        SgfGameTree tree = Assert.Single(SgfParser.Parse(text).GameTrees);
        return Assert.Throws<SgfMappingException>(() => SgfGameMapper.ToRecord(tree));
    }
}
