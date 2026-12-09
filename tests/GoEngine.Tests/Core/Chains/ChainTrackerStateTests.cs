using GoEngine.Core;
using Xunit;
using static GoEngine.Tests.Core.Chains.TrackerHelpers;

namespace GoEngine.Tests.Core.Chains;

public class ChainTrackerStateTests
{
    [Fact]
    public void CaptureState_OfNewTracker_IsEmptyWithoutLibertySets()
    {
        ChainTrackerState state = new ChainTracker(3).CaptureState();

        Assert.Equal(3, state.Size);
        Assert.All(state.Points, p => Assert.Equal(PointState.Empty, p));
        Assert.All(state.Liberties, Assert.Null);
        Assert.Equal(9, state.Parent.Length);
        Assert.Equal(9, state.StoneCount.Length);
        Assert.Equal(9, state.Next.Length);
    }

    [Fact]
    public void CaptureState_OfSingleStone_HoldsItsOwnRoot()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.White, 1, 0);

        ChainTrackerState state = tracker.CaptureState();

        Assert.Equal(PointState.White, state.Points[1]);
        Assert.Equal(1, state.Parent[1]);
        Assert.Equal(1, state.StoneCount[1]);
        Assert.Equal(1, state.Next[1]);
        Assert.Equal([0, 2, 4], state.Liberties[1]!);
    }

    // Catches: a capture that resets freed points instead of copying the tracker's stale entries.
    [Fact]
    public void CaptureState_KeepsStaleEntriesOfFreedPoints()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 0, 0);
        Place(tracker, Color.Black, 1, 0);
        ChainTrackerState before = tracker.CaptureState();

        tracker.RemoveChain(0);
        ChainTrackerState after = tracker.CaptureState();

        Assert.Equal(PointState.Empty, after.Points[0]);
        Assert.Equal(PointState.Empty, after.Points[1]);
        Assert.Equal(before.Parent, after.Parent);
        Assert.Equal(before.StoneCount, after.StoneCount);
        Assert.Equal(before.Next, after.Next);
        Assert.All(after.Liberties, Assert.Null);
    }

    [Fact]
    public void CaptureState_IsNotChangedByLaterOperations()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 0, 0);
        ChainTrackerState kept = tracker.CaptureState();
        ChainTracker twin = new(3);
        Place(twin, Color.Black, 0, 0);

        Place(tracker, Color.Black, 1, 0);
        Place(tracker, Color.White, 0, 1);
        tracker.RemoveChain(0);

        Assert.Equal(twin.CaptureState(), kept);
    }

    [Fact]
    public void Equals_SameOperationsOnTwoTrackers_IsEqual()
    {
        ChainTrackerState a = Sample().CaptureState();
        ChainTrackerState b = Sample().CaptureState();

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentStaleEntry_IsNotEqual()
    {
        ChainTrackerState state = Sample().CaptureState();
        int[] parent = [.. state.Parent];
        parent[8] = 7;

        Assert.NotEqual(state, state with { Parent = parent });
    }

    [Fact]
    public void Equals_DifferentLibertySet_IsNotEqual()
    {
        ChainTrackerState state = Sample().CaptureState();
        int[]?[] liberties = [.. state.Liberties];
        int root = Array.FindIndex(liberties, set => set is not null);
        liberties[root] = [.. liberties[root]!.Skip(1)];

        Assert.NotEqual(state, state with { Liberties = liberties });
    }

    [Fact]
    public void Equals_EachArrayCompared()
    {
        ChainTrackerState state = Sample().CaptureState();
        PointState[] points = [.. state.Points];
        points[4] = PointState.White;
        int[] count = [.. state.StoneCount];
        count[8]++;
        int[] next = [.. state.Next];
        next[8]++;

        Assert.NotEqual(state, state with { Points = points });
        Assert.NotEqual(state, state with { StoneCount = count });
        Assert.NotEqual(state, state with { Next = next });
        Assert.NotEqual(state, state with { Size = 4 });
        Assert.False(state.Equals(null));
    }

    // Black (0, 0)-(1, 0), White (2, 2) placed and removed, so (2, 2) has stale entries.
    private static ChainTracker Sample()
    {
        ChainTracker tracker = new(3);
        Place(tracker, Color.Black, 0, 0);
        Place(tracker, Color.Black, 1, 0);
        Place(tracker, Color.White, 2, 2);
        tracker.RemoveChain(8);
        return tracker;
    }
}
