using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;
using static GoEngine.Tests.Core.Chains.TrackerHelpers;

namespace GoEngine.Tests.Core.Chains;

// Each corrupted state is a valid one with a single change, so it breaks exactly one invariant.
public class ChainTrackerCheckerTests
{
    [SeededProperty]
    public Property RandomPlacementsAndRemovals_HaveNoViolations()
    {
        return Prop.ForAll(TrackerOperations.Scenarios(), scenario =>
        {
            (int size, TrackerOperation[] operations) = scenario;
            ChainTracker tracker = new(size);
            Assert.Empty(ChainTrackerChecker.Validate(tracker.CaptureState()));
            for (int step = 0; step < operations.Length; step++)
            {
                TrackerOperations.Apply(tracker, operations[step]);
                IReadOnlyList<string> violations = ChainTrackerChecker.Validate(tracker.CaptureState());
                Assert.True(violations.Count == 0, $"After step {step}: {string.Join("; ", violations)}");
            }
        });
    }

    [Fact]
    public void SampleState_HasNoViolations()
    {
        Assert.Empty(ChainTrackerChecker.Validate(Sample().State));
    }

    [Fact]
    public void ParentPointingToOtherColor_IsReported()
    {
        (ChainTrackerState state, Chain black, int white) = Sample();
        int[] parent = [.. state.Parent];
        parent[black.First] = white;

        AssertReported(
            state with { Parent = parent },
            $"Parent link from {black.First} (chain of {black.First}) leaves its color.",
            $"Stone {black.First} is connected to root {black.Root} but its parent links lead to -1.");
    }

    [Fact]
    public void ParentCycle_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] parent = [.. state.Parent];
        parent[black.First] = black.Second;
        parent[black.Second] = black.First;

        AssertReported(
            state with { Parent = parent },
            $"Parent links from {black.First} reach no root.",
            $"Parent links from {black.Second} reach no root.",
            $"Stone {black.First} is connected to root {black.Root} but its parent links lead to -1.",
            $"Stone {black.Second} is connected to root {black.Root} but its parent links lead to -1.");
    }

    // Second hangs under First instead of the root: 3 stones deep, the limit for 3 stones is 2.
    [Fact]
    public void TreeDeeperThanUnionBySizeAllows_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] parent = [.. state.Parent];
        parent[black.Second] = black.First;

        AssertReported(
            state with { Parent = parent },
            $"Tree of root {black.Root} is 3 stones deep, limit for 3 stones is 2.");
    }

    // Catches: an unchecked parent index, which would throw instead of being reported.
    [Theory]
    [InlineData(-1)]
    [InlineData(25)]
    public void ParentOffTheBoard_IsReported(int parentIndex)
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] parent = [.. state.Parent];
        parent[black.First] = parentIndex;

        AssertReported(
            state with { Parent = parent },
            $"Parent link from {black.First} (chain of {black.First}) leaves its color.",
            $"Stone {black.First} is connected to root {black.Root} but its parent links lead to -1.");
    }

    [Fact]
    public void RootWithoutLibertySet_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.Root] = null;

        AssertReported(state with { Liberties = liberties }, $"Root {black.Root} has no liberty set.");
    }

    [Fact]
    public void LibertySetAtNonRoot_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.First] = [.. state.Liberties[black.Root]!];

        AssertReported(state with { Liberties = liberties }, $"Non-root {black.First} has a liberty set.");
    }

    // Catches: a checker that looks at liberty sets of stones only.
    [Fact]
    public void LibertySetAtEmptyPoint_IsReported()
    {
        (ChainTrackerState state, _, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[24] = [];

        AssertReported(state with { Liberties = liberties }, "Empty point 24 has a liberty set.");
    }

    [Fact]
    public void StoneCountDifferentFromRing_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] count = [.. state.StoneCount];
        count[black.Root]++;

        AssertReported(
            state with { StoneCount = count },
            $"Ring from root {black.Root} has 3 members, stone count is 4.");
    }

    // Ring and stone count agree (root and First only), but the flood fill has Second too.
    [Fact]
    public void RingDifferentFromFloodFill_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] next = [.. state.Next];
        int[] count = [.. state.StoneCount];
        next[black.First] = black.Root;
        count[black.Root] = 2;

        AssertReported(
            state with { Next = next, StoneCount = count },
            $"Ring from root {black.Root} differs from its flood fill.");
    }

    // Catches: an unchecked next index, which would throw instead of being reported.
    [Theory]
    [InlineData(-1)]
    [InlineData(25)]
    public void RingLeavingTheBoard_IsReported(int nextIndex)
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] next = [.. state.Next];
        next[black.First] = nextIndex;

        AssertReported(
            state with { Next = next },
            $"Ring from root {black.Root} does not return to it.",
            $"Ring from root {black.Root} has 2 members, stone count is 3.",
            $"Ring from root {black.Root} differs from its flood fill.");
    }

    // First and Second loop without the root: the walk stops after PointCount + 1 = 26 members. Their set
    // equals the flood fill, so only the member count tells the ring apart from it.
    [Fact]
    public void RingLoopingWithoutTheRoot_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] next = [.. state.Next];
        next[black.Second] = black.First;

        AssertReported(
            state with { Next = next },
            $"Ring from root {black.Root} does not return to it.",
            $"Ring from root {black.Root} has 26 members, stone count is 3.",
            $"Ring from root {black.Root} differs from its flood fill.");
    }

    [Fact]
    public void MissingLiberty_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.Root] = [.. state.Liberties[black.Root]!.Skip(1)];

        AssertReported(state with { Liberties = liberties }, $"Liberties of root {black.Root} differ from a recount.");
    }

    // (4, 4) is empty but touches no black stone.
    [Fact]
    public void ExtraLiberty_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.Root] = [.. state.Liberties[black.Root]!.Append(24).Order()];

        AssertReported(state with { Liberties = liberties }, $"Liberties of root {black.Root} differ from a recount.");
    }

    // The same set with one liberty twice.
    [Fact]
    public void DuplicateLiberty_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        int[] own = state.Liberties[black.Root]!;
        liberties[black.Root] = [.. own.Append(own[0]).Order()];

        AssertReported(state with { Liberties = liberties }, $"Liberties of root {black.Root} differ from a recount.");
    }

    // Exactly these violations, in any order: a corruption reported only through a side effect does not count.
    private static void AssertReported(ChainTrackerState corrupted, params string[] expected)
    {
        Assert.Equal(expected.Order(StringComparer.Ordinal), ChainTrackerChecker.Validate(corrupted).Order(StringComparer.Ordinal));
    }

    // Black chain of three in ring order Root -> First -> Second; White (2, 1)-(2, 2); (4, 4) was
    // played and removed, so it has stale entries.
    //   . X X . .
    //   . X O . .
    //   . . O . .
    //   X . . . .
    //   . . . . .
    private static (ChainTrackerState State, Chain Black, int White) Sample()
    {
        ChainTracker tracker = new(5);
        Place(tracker, Color.Black, 1, 0);
        Place(tracker, Color.Black, 2, 0);
        Place(tracker, Color.Black, 1, 1);
        Place(tracker, Color.White, 2, 1);
        Place(tracker, Color.White, 2, 2);
        Place(tracker, Color.Black, 0, 3);
        Place(tracker, Color.White, 4, 4);
        tracker.RemoveChain(24);

        ChainTrackerState state = tracker.CaptureState();
        int root = Root(tracker, 1, 0);
        int first = state.Next[root];
        Chain black = new(root, first, state.Next[first]);
        return (state, black, Index(tracker, 2, 1));
    }

    private readonly record struct Chain(int Root, int First, int Second);
}
