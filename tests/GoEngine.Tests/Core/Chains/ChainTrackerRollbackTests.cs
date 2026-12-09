using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;
using static GoEngine.Tests.Core.Chains.TrackerHelpers;

namespace GoEngine.Tests.Core.Chains;

// Rolling the journal back to a mark restores CaptureState() exactly, stale entries included.
public class ChainTrackerRollbackTests
{
    [Fact]
    public void RollbackOfPlace_RestoresState()
    {
        (ChainTracker tracker, MoveJournal journal) = Create(5);
        Place(tracker, Color.Black, 1, 1);
        Place(tracker, Color.White, 2, 1);
        ChainTrackerState before = tracker.CaptureState();
        int mark = journal.Mark();

        Place(tracker, Color.Black, 1, 2);
        journal.RollbackTo(mark);

        Assert.Equal(before, tracker.CaptureState());
    }

    // Catches: a merge whose union, stone count, ring swap or liberty union is not recorded.
    // "existing chain": the root that grows already held a stone count before the move, so an unrecorded
    // count write survives rollback; with "new stone" the count was recorded when the stone was placed.
    [Theory]
    [InlineData("new stone")]
    [InlineData("existing chain")]
    public void RollbackOfMerge_RestoresState(string largerRoot)
    {
        (ChainTracker tracker, MoveJournal journal) = Create(5);
        Place(tracker, Color.Black, 0, 2);
        Place(tracker, Color.Black, 1, 2);
        Place(tracker, Color.White, 2, 3);
        if (largerRoot == "new stone")
        {
            Place(tracker, Color.Black, 3, 2);
            Place(tracker, Color.Black, 2, 1);
        }
        else
        {
            Place(tracker, Color.White, 2, 1);
            Place(tracker, Color.White, 3, 2);
        }

        ChainTrackerState before = tracker.CaptureState();
        int mark = journal.Mark();

        Place(tracker, Color.Black, 2, 2);
        journal.RollbackTo(mark);

        Assert.Equal(before, tracker.CaptureState());
    }

    [Fact]
    public void RollbackOfRemoval_RestoresState()
    {
        (ChainTracker tracker, MoveJournal journal) = Surrounded();
        ChainTrackerState before = tracker.CaptureState();
        int mark = journal.Mark();

        tracker.RemoveChain(Index(tracker, 2, 2));
        journal.RollbackTo(mark);

        Assert.Equal(before, tracker.CaptureState());
    }

    // Catches: Place overwriting a freed point's stale parent, stone count, next or set unrecorded.
    [Fact]
    public void RollbackOfPlaceOnFreedPoint_RestoresStaleEntries()
    {
        (ChainTracker tracker, MoveJournal journal) = Surrounded();
        tracker.RemoveChain(Index(tracker, 2, 2));
        ChainTrackerState before = tracker.CaptureState();
        int mark = journal.Mark();

        Place(tracker, Color.Black, 2, 2);
        Place(tracker, Color.Black, 3, 2);
        journal.RollbackTo(mark);

        Assert.Equal(before, tracker.CaptureState());
    }

    // A capture as a move makes it: place, then remove the opponent chain left without liberties.
    [Fact]
    public void RollbackOfPlaceAndRemoval_RestoresState()
    {
        (ChainTracker tracker, MoveJournal journal) = Create(3);
        Place(tracker, Color.White, 0, 0);
        Place(tracker, Color.Black, 1, 0);
        ChainTrackerState before = tracker.CaptureState();
        int mark = journal.Mark();

        Place(tracker, Color.Black, 0, 1);
        tracker.RemoveChain(0);
        journal.RollbackTo(mark);

        Assert.Equal(before, tracker.CaptureState());
    }

    [Fact]
    public void NestedMarks_RollBackOneLevelAtATime()
    {
        (ChainTracker tracker, MoveJournal journal) = Create(3);
        ChainTrackerState empty = tracker.CaptureState();
        int outer = journal.Mark();
        Place(tracker, Color.Black, 0, 0);
        ChainTrackerState middle = tracker.CaptureState();
        int inner = journal.Mark();
        Place(tracker, Color.Black, 1, 0);

        journal.RollbackTo(inner);
        Assert.Equal(middle, tracker.CaptureState());

        journal.RollbackTo(outer);
        Assert.Equal(empty, tracker.CaptureState());
    }

    [Fact]
    public void RollbackToCurrentMark_ChangesNothing()
    {
        (ChainTracker tracker, MoveJournal journal) = Surrounded();
        ChainTrackerState before = tracker.CaptureState();

        journal.RollbackTo(journal.Mark());

        Assert.Equal(before, tracker.CaptureState());
    }

    [Fact]
    public void OperationsAfterRollback_AreRecordedAgain()
    {
        (ChainTracker tracker, MoveJournal journal) = Create(3);
        int mark = journal.Mark();
        Place(tracker, Color.Black, 0, 0);
        journal.RollbackTo(mark);
        ChainTrackerState before = tracker.CaptureState();

        int again = journal.Mark();
        Place(tracker, Color.White, 1, 1);
        Assert.Empty(ChainTrackerChecker.Validate(tracker.CaptureState()));
        journal.RollbackTo(again);

        Assert.Equal(before, tracker.CaptureState());
    }

    // Catches: a mark from before a rollback that is still accepted and undoes nothing or too much.
    [Fact]
    public void RollbackToMarkBeyondJournal_Throws()
    {
        (ChainTracker tracker, MoveJournal journal) = Create(3);
        int start = journal.Mark();
        Place(tracker, Color.Black, 0, 0);
        int later = journal.Mark();
        journal.RollbackTo(start);

        ArgumentOutOfRangeException ex = Assert.Throws<ArgumentOutOfRangeException>(() => journal.RollbackTo(later));

        // Without the guard, List.RemoveRange throws the same type, naming "count".
        Assert.Equal("mark", ex.ParamName);
    }

    // Catches: a missing guard; the undo loop would undo every entry before List's indexer threw.
    [Fact]
    public void RollbackToNegativeMark_ThrowsAndChangesNothing()
    {
        (ChainTracker tracker, MoveJournal journal) = Create(3);
        Place(tracker, Color.Black, 0, 0);
        ChainTrackerState before = tracker.CaptureState();

        ArgumentOutOfRangeException ex = Assert.Throws<ArgumentOutOfRangeException>(() => journal.RollbackTo(-1));

        Assert.Equal("mark", ex.ParamName);
        Assert.Equal(before, tracker.CaptureState());
    }

    [SeededProperty]
    public Property RandomOperations_RollBackStepByStepToEveryMark()
    {
        return Prop.ForAll(TrackerOperations.DenseScenarios(9), scenario =>
        {
            (int size, TrackerOperation[] operations) = scenario;
            (ChainTracker tracker, MoveJournal journal) = Create(size);
            List<(int Mark, ChainTrackerState State)> saved = [];
            for (int step = 0; step < operations.Length; step++)
            {
                saved.Add((journal.Mark(), tracker.CaptureState()));
                TrackerOperations.Apply(tracker, operations[step]);
                AssertValid(tracker, $"after step {step}");
            }

            for (int step = saved.Count - 1; step >= 0; step--)
            {
                journal.RollbackTo(saved[step].Mark);
                Assert.True(saved[step].State.Equals(tracker.CaptureState()), $"State differs at mark {step}.");
                AssertValid(tracker, $"after rollback to mark {step}");
            }
        });
    }

    private static void AssertValid(ChainTracker tracker, string when)
    {
        IReadOnlyList<string> violations = ChainTrackerChecker.Validate(tracker.CaptureState());
        Assert.True(violations.Count == 0, $"{when}: {string.Join("; ", violations)}");
    }

    private static (ChainTracker Tracker, MoveJournal Journal) Create(int size)
    {
        MoveJournal journal = new();
        return (new ChainTracker(size, journal), journal);
    }

    // White chain (1, 2)-(3, 2) with Black above, left and below, as in ChainTrackerRemovalTests.
    private static (ChainTracker Tracker, MoveJournal Journal) Surrounded()
    {
        (ChainTracker tracker, MoveJournal journal) = Create(5);
        Place(tracker, Color.White, 1, 2);
        Place(tracker, Color.White, 2, 2);
        Place(tracker, Color.White, 3, 2);
        Place(tracker, Color.Black, 1, 1);
        Place(tracker, Color.Black, 2, 1);
        Place(tracker, Color.Black, 0, 2);
        Place(tracker, Color.Black, 3, 3);
        return (tracker, journal);
    }
}
