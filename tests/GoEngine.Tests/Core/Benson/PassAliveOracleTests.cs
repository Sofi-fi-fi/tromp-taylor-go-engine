using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Benson;

public class PassAliveOracleTests
{
    // Rows joined by '/', the owner, a stone of the owner and the expected verdict for its chain.
    public static TheoryData<string, Color, int, int, OracleVerdict> HandMadePositions => new()
    {
        { "X./..", Color.Black, 0, 0, OracleVerdict.Capturable },
        { "X./.X", Color.Black, 0, 0, OracleVerdict.NotCapturable },
        { "X./.X", Color.Black, 1, 1, OracleVerdict.NotCapturable },
        { "XO/..", Color.Black, 0, 0, OracleVerdict.Capturable },
        { "XO/..", Color.White, 1, 0, OracleVerdict.Capturable },
        { "O./.O", Color.White, 0, 0, OracleVerdict.NotCapturable },

        // White (2, 0), (0, 2), (2, 1), (1, 2) as two chains that both breathe at (2, 2), then (0, 0) captures.
        { ".X./XX./...", Color.Black, 1, 1, OracleVerdict.Capturable },
        { ".X./XXX/...", Color.Black, 1, 1, OracleVerdict.NotCapturable },
        { ".O./OOO/...", Color.White, 0, 1, OracleVerdict.NotCapturable },
        { ".../XXX/XXX", Color.Black, 0, 2, OracleVerdict.Capturable },

        { "..../XXXX/XXXX/XXXX", Color.Black, 0, 3, OracleVerdict.Capturable },
        { ".X.X/XXXX/OOOO/....", Color.Black, 1, 1, OracleVerdict.NotCapturable },
        { ".X.X/XXXX/OOOO/....", Color.White, 0, 2, OracleVerdict.Capturable },
    };

    [Fact]
    public void SingleStoneWithOneLiberty_IsCapturable()
    {
        PositionSnapshot position = Diagram.Parse(
            "X..",
            "O..",
            "...");

        Assert.Equal(OracleVerdict.Capturable, PassAliveOracle.Analyze(position, Color.Black).Verdict(new Point(0, 0)));
    }

    [Fact]
    public void ChainWithTwoOnePointEyes_IsNotCapturable()
    {
        PassAliveOracle oracle = PassAliveOracle.Analyze(TwoEyes(), Color.Black);

        Assert.False(oracle.BudgetHit);
        Assert.Equal(OracleVerdict.NotCapturable, oracle.Verdict(new Point(1, 0)));
    }

    [Fact]
    public void ChainWithOneThreePointEye_IsCapturable()
    {
        // The opponent fills the edge row one stone at a time; the third stone takes the last liberty.
        PositionSnapshot position = Diagram.Parse(
            "...",
            "XXX",
            "XXX");

        Assert.Equal(OracleVerdict.Capturable, PassAliveOracle.Analyze(position, Color.Black).Verdict(new Point(1, 1)));
    }

    [Fact]
    public void BudgetHit_IsUnknownNotAlive()
    {
        PassAliveOracle oracle = PassAliveOracle.Analyze(TwoEyes(), Color.Black, stateBudget: 1);

        Assert.True(oracle.BudgetHit);
        Assert.Equal(OracleVerdict.Unknown, oracle.Verdict(new Point(1, 0)));
    }

    [Theory]
    [MemberData(nameof(HandMadePositions))]
    public void HandMadePosition_MatchesExpectedVerdict(string rows, Color owner, int x, int y, OracleVerdict expected)
    {
        PassAliveOracle oracle = PassAliveOracle.Analyze(Diagram.Parse(rows.Split('/')), owner);

        Assert.Equal(expected, oracle.Verdict(new Point(x, y)));
    }

    private static PositionSnapshot TwoEyes()
    {
        return Diagram.Parse(
            ".X.X",
            "XXXX",
            "....",
            "....");
    }
}
