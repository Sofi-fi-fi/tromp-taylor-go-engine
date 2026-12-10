using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;
using static GoEngine.Tests.Core.Benson.BensonBoards;

namespace GoEngine.Tests.Core.Benson;

// Each position is checked for Black and, with the colors swapped, for White.
public class BensonAnalyzerTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(9)]
    [InlineData(19)]
    public void EmptyBoard_NothingIsPassAlive(int size)
    {
        AssertPassAlive(Padded(size, "."));
    }

    [Fact]
    public void NoStonesOfTheColor_NothingIsPassAlive()
    {
        AssertPassAlive(Diagram.Parse(
            ".O.",
            "OOO",
            "..."));
    }

    [Fact]
    public void TwoEyesInTheCorners_IsPassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            ".XXX.",
            "XXXXX",
            ".....",
            ".....",
            ".....");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoEyesOnTheEdge_IsPassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            "X.X.X",
            "XXXXX",
            ".....",
            ".....",
            ".....");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoEyesInTheCentre_IsPassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            ".........",
            ".........",
            "..XXXXX..",
            "..X.X.X..",
            "..XXXXX..",
            ".........",
            ".........",
            ".........",
            ".........");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoEyesOnTheLargestBoard_IsPassAlive()
    {
        PositionSnapshot position = Padded(19, ".X.X", "XXXX");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void TwoChainsSharingTwoEyes_BothArePassAlive()
    {
        PositionSnapshot position = Diagram.Parse(
            "X.",
            ".X");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void FiveChainsSharingFourEyes_AllArePassAlive()
    {
        // Each corner stone has two one-point regions, the centre stone has four.
        PositionSnapshot position = Diagram.Parse(
            "X.X",
            ".X.",
            "X.X");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void OneBigEye_IsNotPassAlive()
    {
        AssertPassAlive(Diagram.Parse(
            "...",
            "XXX",
            "XXX"));
    }

    [Fact]
    public void FalseEye_IsNotPassAlive()
    {
        // The corner region is not vital: (0, 0) touches no black stone, so it is not a liberty. Only (3, 0) is vital.
        AssertPassAlive(Diagram.Parse(
            "..X.X",
            "..XXX",
            "XXX..",
            ".....",
            "....."));
    }

    [Fact]
    public void VitalRegionWithAnOpponentStone_StaysVital()
    {
        // The region {(2, 0), (2, 1)} holds a white stone, but its only empty point is a liberty.
        PositionSnapshot position = Diagram.Parse(
            ".X.XX",
            "XXOXX",
            "XXXXX",
            ".....",
            ".....");

        AssertPassAlive(position, Stones(position, PointState.Black));
    }

    [Fact]
    public void Seki_IsNotPassAlive()
    {
        // One eye each and five shared liberties: neither side can approach, yet neither has two vital regions.
        AssertPassAlive(Diagram.Parse(
            ".X.O.",
            "XX.OO",
            "XX.OO",
            "XX.OO",
            "XX.OO"));
    }

    [Fact]
    public void ChainWhoseSecondEyeDependsOnADeadChain_IsNotPassAlive()
    {
        // Catches: a single pass. The right chain has one vital region, so it goes first; the region it
        // shares with the left chain then goes too, leaving the left chain only its corner eye.
        AssertPassAlive(Diagram.Parse(
            ".X.X.",
            "XXOX.",
            ".XX..",
            ".....",
            "....."));
    }

    [Fact]
    public void BothColorsPassAlive_EachCallReturnsOnlyItsColor()
    {
        PositionSnapshot position = Diagram.Parse(
            ".X.X",
            "XXXX",
            "OOOO",
            "O.O.");

        Assert.Equal(Sorted(Stones(position, PointState.Black)), Sorted(BensonAnalyzer.PassAliveStones(position, Color.Black)));
        Assert.Equal(Sorted(Stones(position, PointState.White)), Sorted(BensonAnalyzer.PassAliveStones(position, Color.White)));
    }

    [Theory]
    [InlineData(Color.Black)]
    [InlineData(Color.White)]
    public void ChainWithoutLiberties_Throws(Color color)
    {
        // Catches: a check limited to chains of the analysed color.
        PositionSnapshot position = Diagram.Parse(
            "XO",
            "O.");

        Assert.Throws<ArgumentException>(() => BensonAnalyzer.PassAliveStones(position, color));
    }

    [Fact]
    public void OrderMissingAChain_Throws()
    {
        PositionSnapshot position = Diagram.Parse(
            "X.",
            ".X");

        Assert.Throws<ArgumentException>("order", () => BensonAnalyzer.Analyze(position, Color.Black, roots => [roots[0]]));
    }

    [Fact]
    public void PassAliveChainBesideADeadChain_StaysPassAlive()
    {
        // Catches: step (2) removing the regions of the chains still present instead of the removed ones.
        PositionSnapshot position = BesideADeadStone();

        AssertPassAlive(position, [.. Stones(position, PointState.Black).Where(p => p != new Point(4, 4))]);
    }

    [Fact]
    public void Work_CountsEachChainAndRegionStillPresent()
    {
        PositionSnapshot position = BesideADeadStone();

        BensonAnalysis analysis = BensonAnalyzer.Analyze(position, Color.Black, roots => roots);

        // Iteration 1: 2 chains + 4 regions, the stone goes and so does the large region. Iteration 2: 1 chain + 3 eyes.
        Assert.Equal((2, 4, 2, 10), (analysis.Chains, analysis.Regions, analysis.Iterations, analysis.Examinations));
    }

    [Fact]
    public void NullArguments_Throw()
    {
        PositionSnapshot position = Diagram.Parse(
            "X.",
            ".X");

        Assert.Throws<ArgumentNullException>("position", () => BensonAnalyzer.Analyze(null!, Color.Black, roots => roots));
        Assert.Throws<ArgumentNullException>("order", () => BensonAnalyzer.Analyze(position, Color.Black, null!));
    }

    [Fact]
    public void OrderRepeatingAChain_Throws()
    {
        // Catches: a length check alone, which this order passes.
        PositionSnapshot position = Diagram.Parse(
            "X.",
            ".X");

        Assert.Throws<ArgumentException>("order", () => BensonAnalyzer.Analyze(position, Color.Black, roots => [roots[0], roots[0]]));
    }

    // A chain with three one-point eyes, and a single stone at (4, 4) in the large region below, which has no
    // vital region: removing it takes the large region with it in the same iteration.
    private static PositionSnapshot BesideADeadStone()
    {
        return Diagram.Parse(
            ".X.X.",
            "XXXXX",
            ".....",
            ".....",
            "....X");
    }

    private static void AssertPassAlive(PositionSnapshot position, params Point[] expectedBlack)
    {
        Point[] expected = Sorted(expectedBlack);
        Assert.Equal(expected, Sorted(BensonAnalyzer.PassAliveStones(position, Color.Black)));
        Assert.Equal(expected, Sorted(BensonAnalyzer.PassAliveStones(ColorSwap.Apply(position), Color.White)));
    }

    private static Point[] Stones(PositionSnapshot position, PointState state)
    {
        return [.. AllPoints(position.Size).Where(p => position[p] == state)];
    }

    // The given rows in the top-left corner of an otherwise empty board.
    private static PositionSnapshot Padded(int size, params string[] topLeft)
    {
        return Diagram.Parse([.. Enumerable.Range(0, size)
            .Select(y => (y < topLeft.Length ? topLeft[y] : string.Empty).PadRight(size, '.'))]);
    }
}
