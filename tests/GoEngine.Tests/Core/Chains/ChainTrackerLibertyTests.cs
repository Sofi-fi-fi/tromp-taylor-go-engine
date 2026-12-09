using GoEngine.Core;
using Xunit;
using static GoEngine.Tests.Core.Chains.TrackerHelpers;

namespace GoEngine.Tests.Core.Chains;

public class ChainTrackerLibertyTests
{
    [Fact]
    public void LibertyCount_CountsEachLibertyOfTheChainOnce()
    {
        //   . . . . .
        //   . X X . .
        //   . X O . .
        //   . . . . .
        //   . . . . .
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 1, 1);
        Place(tracker, Color.Black, 2, 1);
        Place(tracker, Color.Black, 1, 2);
        Place(tracker, Color.White, 2, 2);

        // (1, 0), (2, 0), (0, 1), (3, 1), (0, 2), (1, 3).
        Assert.Equal(6, LibertyCount(tracker, 2, 1));
        Assert.Equal(6, LibertyCount(tracker, 1, 2));
        Assert.Equal(2, LibertyCount(tracker, 2, 2));
    }

    [Fact]
    public void LibertyCount_OfCornerStone_IsTwo()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.White, 4, 4);

        Assert.Equal(2, LibertyCount(tracker, 4, 4));
    }

    [Fact]
    public void LibertyCount_OfSurroundedChain_IsZero()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.White, 0, 0);
        Place(tracker, Color.Black, 1, 0);
        Place(tracker, Color.Black, 0, 1);

        Assert.Equal(0, LibertyCount(tracker, 0, 0));
    }

    [Fact]
    public void LibertyCount_OfEmptyPoint_IsZero()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 1, 1);

        Assert.Equal(0, LibertyCount(tracker, 0, 0));
    }

    // Catches: Liberties returning the live set, which a later opponent stone shrinks.
    [Fact]
    public void KeptLiberties_UnchangedByLaterOpponentPlacement()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 2, 2);
        int[] expected = [.. Liberties(tracker, 2, 2).Order()];
        IReadOnlySet<int> kept = tracker.Liberties(Index(tracker, 2, 2));

        Place(tracker, Color.White, 3, 2);

        Assert.Equal(expected, kept.Order());
    }

    // Catches: the larger chain's live set, which a merge extends.
    [Fact]
    public void KeptLiberties_UnchangedByLaterMerge()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 1, 2);
        Place(tracker, Color.Black, 1, 3);
        Place(tracker, Color.Black, 3, 2);
        int[] expected = [.. Liberties(tracker, 1, 2).Order()];
        IReadOnlySet<int> kept = tracker.Liberties(Index(tracker, 1, 2));

        Place(tracker, Color.Black, 2, 2);

        Assert.Equal(expected, kept.Order());
    }

    // Catches: the live set of a neighbouring chain, which a removal gives the freed points.
    [Fact]
    public void KeptLiberties_UnchangedByLaterRemoval()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 2, 2);
        Place(tracker, Color.White, 3, 2);
        int[] expected = [.. Liberties(tracker, 2, 2).Order()];
        IReadOnlySet<int> kept = tracker.Liberties(Index(tracker, 2, 2));

        tracker.RemoveChain(Index(tracker, 3, 2));

        Assert.Equal(expected, kept.Order());
    }

    private static int LibertyCount(ChainTracker tracker, int x, int y)
    {
        return tracker.LibertyCount(Index(tracker, x, y));
    }
}
