using GoEngine.Core;
using Xunit;
using static GoEngine.Tests.Core.Chains.TrackerHelpers;

namespace GoEngine.Tests.Core.Chains;

// Design §5: union-find chains and liberties equal a full flood fill (expected sets by hand).
public class ChainTrackerPlacementTests
{
    [Theory]
    [InlineData(2, 2, new[] { 2, 1, 1, 2, 3, 2, 2, 3 })]
    [InlineData(2, 0, new[] { 1, 0, 3, 0, 2, 1 })]
    [InlineData(0, 0, new[] { 1, 0, 0, 1 })]
    public void SingleStone_LibertiesAreItsOnBoardNeighbours(int x, int y, int[] liberties)
    {
        ChainTracker tracker = new(5);

        Place(tracker, Color.Black, x, y);

        AssertPoints(tracker, [new(x, y)], Members(tracker, x, y));
        AssertPoints(tracker, Points(liberties), Liberties(tracker, x, y));
    }

    [Fact]
    public void EmptyPoint_HasNoMembersAndNoLiberties()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 1, 1);

        Assert.Empty(tracker.Members(tracker.Board.IndexOf(new Point(0, 0))));
        Assert.Empty(tracker.Liberties(tracker.Board.IndexOf(new Point(0, 0))));
    }

    [Fact]
    public void PlacingNextToOwnChain_MergesChainsAndLiberties()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 1, 2);

        Place(tracker, Color.Black, 2, 2);

        Assert.Equal(Root(tracker, 1, 2), Root(tracker, 2, 2));
        AssertPoints(tracker, [new(1, 2), new(2, 2)], Members(tracker, 2, 2));
        AssertPoints(
            tracker,
            [new(1, 1), new(0, 2), new(1, 3), new(2, 1), new(3, 2), new(2, 3)],
            Liberties(tracker, 1, 2));
    }

    // Catches: liberties kept as a list; (1, 1), (3, 1), (1, 3) and (3, 3) each touch two arms.
    [Fact]
    public void StoneJoiningChainsFromAllFourSides_MakesOneChain()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 2, 1);
        Place(tracker, Color.Black, 1, 2);
        Place(tracker, Color.Black, 3, 2);
        Place(tracker, Color.Black, 2, 3);

        Place(tracker, Color.Black, 2, 2);

        Point[] chain = [new(2, 1), new(1, 2), new(3, 2), new(2, 3), new(2, 2)];
        int root = Root(tracker, 2, 2);
        Assert.All(chain, p => Assert.Equal(root, tracker.Root(tracker.Board.IndexOf(p))));
        AssertPoints(tracker, chain, Members(tracker, 2, 1));
        AssertPoints(
            tracker,
            [new(2, 0), new(1, 1), new(3, 1), new(0, 2), new(4, 2), new(1, 3), new(3, 3), new(2, 4)],
            Liberties(tracker, 2, 2));
    }

    // Black chain around (2, 2) on three sides: (1, 1)-(3, 1), (1, 2) and (3, 2).
    private static ChainTracker ThreeSidedChain()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 1, 1);
        Place(tracker, Color.Black, 2, 1);
        Place(tracker, Color.Black, 3, 1);
        Place(tracker, Color.Black, 1, 2);
        Place(tracker, Color.Black, 3, 2);
        return tracker;
    }

    // Catches: a liberty counter decremented once per adjacency instead of a set.
    [Fact]
    public void OpponentStoneTouchingOneChainFromThreeSides_RemovesExactlyOneLiberty()
    {
        ChainTracker tracker = ThreeSidedChain();
        Point[] before =
            [new(1, 0), new(2, 0), new(3, 0), new(0, 1), new(4, 1), new(0, 2), new(2, 2), new(4, 2), new(1, 3), new(3, 3)];
        AssertPoints(tracker, before, Liberties(tracker, 2, 1));

        Place(tracker, Color.White, 2, 2);

        AssertPoints(tracker, before.Where(p => p != new Point(2, 2)), Liberties(tracker, 2, 1));
        AssertPoints(tracker, [new(2, 3)], Liberties(tracker, 2, 2));
        AssertPoints(tracker, [new(2, 2)], Members(tracker, 2, 2));
    }

    // Catches: a union of a chain with itself, which splits its member ring in two.
    [Fact]
    public void OwnStoneTouchingOneChainFromThreeSides_JoinsItOnce()
    {
        ChainTracker tracker = ThreeSidedChain();
        int root = Root(tracker, 1, 1);

        Place(tracker, Color.Black, 2, 2);

        Point[] chain = [new(1, 1), new(2, 1), new(3, 1), new(1, 2), new(3, 2), new(2, 2)];
        Assert.Equal(root, Root(tracker, 2, 2));
        foreach (Point start in chain)
        {
            AssertPoints(tracker, chain, tracker.Members(tracker.Board.IndexOf(start)));
        }

        AssertPoints(
            tracker,
            [new(1, 0), new(2, 0), new(3, 0), new(0, 1), new(4, 1), new(0, 2), new(4, 2), new(1, 3), new(3, 3), new(2, 3)],
            Liberties(tracker, 2, 2));
    }

    [Fact]
    public void PlacingNextToOpponentChain_RemovesThatLibertyFromIt()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 2, 2);

        Place(tracker, Color.White, 3, 2);

        Assert.NotEqual(Root(tracker, 2, 2), Root(tracker, 3, 2));
        AssertPoints(tracker, [new(2, 2)], Members(tracker, 2, 2));
        AssertPoints(tracker, [new(2, 1), new(1, 2), new(2, 3)], Liberties(tracker, 2, 2));
        AssertPoints(tracker, [new(3, 1), new(4, 2), new(3, 3)], Liberties(tracker, 3, 2));
    }

    // Design §4: captures and suicide are decided by MoveResolver, not by placement.
    [Fact]
    public void OpponentChain_MayReachZeroLiberties()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.White, 0, 0);
        Place(tracker, Color.Black, 1, 0);

        Place(tracker, Color.Black, 0, 1);

        Assert.Equal(PointState.White, tracker.Board[tracker.Board.IndexOf(new Point(0, 0))]);
        AssertPoints(tracker, [new(0, 0)], Members(tracker, 0, 0));
        Assert.Empty(Liberties(tracker, 0, 0));
        AssertPoints(tracker, [new(2, 0), new(1, 1)], Liberties(tracker, 1, 0));
        AssertPoints(tracker, [new(1, 1), new(0, 2)], Liberties(tracker, 0, 1));
    }

    [Fact]
    public void OwnChain_MayReachZeroLiberties()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.White, 1, 0);
        Place(tracker, Color.White, 0, 1);

        Place(tracker, Color.Black, 0, 0);

        Assert.Equal(PointState.Black, tracker.Board[tracker.Board.IndexOf(new Point(0, 0))]);
        Assert.Empty(Liberties(tracker, 0, 0));
        AssertPoints(tracker, [new(2, 0), new(1, 1)], Liberties(tracker, 1, 0));
        AssertPoints(tracker, [new(1, 1), new(0, 2)], Liberties(tracker, 0, 1));
    }

    [Fact]
    public void FullBoardOfOneColor_IsOneChainWithoutLiberties()
    {
        ChainTracker tracker = new(2);
        Place(tracker, Color.Black, 0, 0);
        Place(tracker, Color.Black, 1, 1);
        Place(tracker, Color.Black, 1, 0);
        Place(tracker, Color.Black, 0, 1);

        AssertPoints(tracker, [new(0, 0), new(1, 0), new(0, 1), new(1, 1)], Members(tracker, 1, 1));
        Assert.Empty(Liberties(tracker, 0, 0));
    }

    [Fact]
    public void MergedChain_MembersAreWalkedFromEveryStone()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 0, 2);
        Place(tracker, Color.Black, 1, 2);
        Place(tracker, Color.Black, 3, 2);
        Place(tracker, Color.Black, 4, 2);
        Place(tracker, Color.Black, 4, 1);

        Place(tracker, Color.Black, 2, 2);

        Point[] chain = [new(0, 2), new(1, 2), new(2, 2), new(3, 2), new(4, 2), new(4, 1)];
        foreach (Point start in chain)
        {
            AssertPoints(tracker, chain, tracker.Members(tracker.Board.IndexOf(start)));
        }
    }

    // The larger chain is on a different side in each case, so scan order or index cannot win by luck.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Merge_RootIsTheLargerChainsRoot(bool largerAbove)
    {
        ChainTracker tracker = new(5);
        Point[] large = largerAbove ? [new(1, 0), new(2, 0), new(2, 1)] : [new(2, 3), new(2, 4), new(3, 4)];
        Point small = largerAbove ? new(2, 3) : new(2, 1);
        foreach (Point p in large)
        {
            Place(tracker, Color.Black, p.X, p.Y);
        }

        Place(tracker, Color.Black, small.X, small.Y);
        int largeRoot = tracker.Root(tracker.Board.IndexOf(large[0]));

        Place(tracker, Color.Black, 2, 2);

        Assert.Equal(largeRoot, Root(tracker, 2, 2));
        Assert.Equal(largeRoot, tracker.Root(tracker.Board.IndexOf(small)));
    }

    // Chain A is 3 + 3 + 1 = 7 stones; the stone at (3, 3) completes chain C (5 + 1 = 6) and then joins A.
    // Catches: Union adding 1 instead of the smaller chain's size, which records A as 5.
    [Fact]
    public void Merge_RootIsTheLargerChainsRoot_WhenItsSizeCameFromEarlierMerges()
    {
        //   . . . . . . .
        //   C . . . . . .
        //   C . . . . . .
        //   C C C ? A A A
        //   . . . . A . .
        //   . . . . A A A
        //   . . . . . . .
        ChainTracker tracker = new(7);
        foreach ((int x, int y) in new[] { (4, 3), (5, 3), (6, 3), (4, 5), (5, 5), (6, 5), (4, 4) })
        {
            Place(tracker, Color.Black, x, y);
        }

        foreach ((int x, int y) in new[] { (0, 1), (0, 2), (0, 3), (1, 3), (2, 3) })
        {
            Place(tracker, Color.Black, x, y);
        }

        int rootA = Root(tracker, 4, 3);

        // (3, 3) meets C on its left before A on its right, so C (6) and A (7) are compared last.
        Place(tracker, Color.Black, 3, 3);

        Assert.Equal(rootA, Root(tracker, 3, 3));
        Assert.Equal(rootA, Root(tracker, 0, 1));
    }

    // (1, 0) is the root of the two-stone chain, (0, 0) is not.
    [Theory]
    [InlineData(0, 0, Color.White)]
    [InlineData(0, 0, Color.Black)]
    [InlineData(1, 0, Color.White)]
    [InlineData(2, 1, Color.Black)]
    public void PlacingOnOccupiedPoint_Throws_AndLeavesTrackerUnchanged(int x, int y, Color color)
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 0, 0);
        Place(tracker, Color.Black, 1, 0);
        Place(tracker, Color.White, 2, 1);

        AssertThrowsAndChangesNothing<InvalidOperationException>(tracker, () => Place(tracker, color, x, y));
    }

    [Fact]
    public void Root_OfEmptyPoint_Throws()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 0, 0);

        Assert.Throws<InvalidOperationException>(() => Root(tracker, 1, 1));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public void Constructor_SizeOutOfRange_Throws(int size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChainTracker(size));
    }

    // Catches: a larger position loaded only in part, without any error.
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Load_OfAnotherSize_Throws_AndLeavesTrackerUnchanged(int size)
    {
        ChainTracker tracker = new(3);
        ChainTrackerState before = tracker.CaptureState();
        PointState[] coloring = new PointState[size * size];
        coloring[0] = PointState.Black;
        var position = new PositionSnapshot(size, coloring, Color.White, 0, 0, 0);

        var exception = Assert.Throws<ArgumentException>(() => tracker.Load(position));

        Assert.Equal("position", exception.ParamName);
        Assert.Equal(before, tracker.CaptureState());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void PlacingUndefinedColor_Throws_AndLeavesTrackerUnchanged(int color)
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 0, 0);

        AssertThrowsAndChangesNothing<ArgumentOutOfRangeException>(tracker, () => Place(tracker, (Color)color, 1, 0));
    }

    private static Point[] Points(int[] xy)
    {
        if (xy.Length % 2 != 0)
        {
            throw new ArgumentException($"Coordinates come in x, y pairs; got {xy.Length} numbers.", nameof(xy));
        }

        return [.. Enumerable.Range(0, xy.Length / 2).Select(i => new Point(xy[2 * i], xy[2 * i + 1]))];
    }
}
