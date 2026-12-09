using FsCheck;
using FsCheck.Fluent;
using GoEngine.Core;
using GoEngine.Tests.Support;
using Xunit;

namespace GoEngine.Tests.Core.Chains;

// Design §5: incremental liberties equal a full recount, and the hidden arrays pass the checker.
public class ChainTrackerRecountTests
{
    [SeededProperty]
    public Property RandomPlacementsAndRemovals_MatchFullRecountAfterEveryStep()
    {
        return Prop.ForAll(TrackerOperations.Scenarios(), scenario =>
        {
            (int size, TrackerOperation[] operations) = scenario;
            ChainTracker tracker = new(size);
            for (int step = 0; step < operations.Length; step++)
            {
                TrackerOperations.Apply(tracker, operations[step]);
                AssertMatchesRecount(tracker, step);
                IReadOnlyList<string> violations = ChainTrackerChecker.Validate(tracker.CaptureState());
                Assert.True(violations.Count == 0, $"After step {step}: {string.Join("; ", violations)}");
            }
        });
    }

    // The recount uses only the board colouring: a flood fill from each stone.
    private static void AssertMatchesRecount(ChainTracker tracker, int step)
    {
        BoardView board = tracker.Board;
        for (int i = 0; i < board.PointCount; i++)
        {
            if (board[i] == PointState.Empty)
            {
                Assert.Empty(tracker.Members(i));
                Assert.Empty(tracker.Liberties(i));
                continue;
            }

            HashSet<int> chain = [i];
            HashSet<int> liberties = [];
            Stack<int> pending = new([i]);
            while (pending.Count > 0)
            {
                foreach (int n in board.Neighbours(pending.Pop()))
                {
                    if (board[n] == PointState.Empty)
                    {
                        liberties.Add(n);
                    }
                    else if (board[n] == board[i] && chain.Add(n))
                    {
                        pending.Push(n);
                    }
                }
            }

            int[] members = [.. tracker.Members(i).Take(board.PointCount + 1)];
            Assert.True(chain.SetEquals(members) && members.Length == chain.Count, $"Chain differs at {board.PointAt(i)} after step {step}.");
            Assert.True(liberties.SetEquals(tracker.Liberties(i)), $"Liberties differ at {board.PointAt(i)} after step {step}.");
        }
    }
}
