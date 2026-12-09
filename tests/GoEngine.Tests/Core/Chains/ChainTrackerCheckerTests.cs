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

        AssertReported(state with { Parent = parent });
    }

    [Fact]
    public void ParentCycle_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] parent = [.. state.Parent];
        parent[black.First] = black.Second;
        parent[black.Second] = black.First;

        AssertReported(state with { Parent = parent });
    }

    [Fact]
    public void RootWithoutLibertySet_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.Root] = null;

        AssertReported(state with { Liberties = liberties });
    }

    [Fact]
    public void LibertySetAtNonRoot_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.First] = [.. state.Liberties[black.Root]!];

        AssertReported(state with { Liberties = liberties });
    }

    // Catches: a checker that looks at liberty sets of stones only.
    [Fact]
    public void LibertySetAtEmptyPoint_IsReported()
    {
        (ChainTrackerState state, _, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[24] = [];

        AssertReported(state with { Liberties = liberties });
    }

    [Fact]
    public void StoneCountDifferentFromRing_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[] count = [.. state.StoneCount];
        count[black.Root]++;

        AssertReported(state with { StoneCount = count });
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

        AssertReported(state with { Next = next, StoneCount = count });
    }

    [Fact]
    public void MissingLiberty_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.Root] = [.. state.Liberties[black.Root]!.Skip(1)];

        AssertReported(state with { Liberties = liberties });
    }

    // (4, 4) is empty but touches no black stone.
    [Fact]
    public void ExtraLiberty_IsReported()
    {
        (ChainTrackerState state, Chain black, _) = Sample();
        int[]?[] liberties = [.. state.Liberties];
        liberties[black.Root] = [.. state.Liberties[black.Root]!.Append(24).Order()];

        AssertReported(state with { Liberties = liberties });
    }

    private static void AssertReported(ChainTrackerState corrupted)
    {
        Assert.NotEmpty(ChainTrackerChecker.Validate(corrupted));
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
