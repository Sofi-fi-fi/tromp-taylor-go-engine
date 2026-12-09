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
        return Prop.ForAll(TrackerOperations.DenseScenarios(RuleSet.MaxSize), scenario =>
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

    // R4: the dense generator must reach what it exists for; sampled with the fixed property seed.
    [Fact]
    public void DenseGenerator_BuildsChainsOf50StonesOnLargeBoards()
    {
        (int Size, TrackerOperation[] Operations)[] samples =
            Gen.Sample(TrackerOperations.DenseGen(RuleSet.MaxSize), 100, new Rnd(SeededPropertyAttribute.Seed, SeededPropertyAttribute.Gamma), 100);

        int longest = 0;
        foreach ((int size, TrackerOperation[] operations) in samples.Where(s => s.Size >= 13))
        {
            ChainTracker tracker = new(size);
            foreach (TrackerOperation op in operations)
            {
                TrackerOperations.Apply(tracker, op);
                ChainTrackerState state = tracker.CaptureState();
                longest = Math.Max(longest, Enumerable.Range(0, state.Points.Length)
                    .Where(i => state.Points[i] != PointState.Empty && state.Parent[i] == i)
                    .Select(i => state.StoneCount[i])
                    .DefaultIfEmpty(0)
                    .Max());
            }
        }

        Assert.Contains(samples, s => s.Size == RuleSet.MinTestSize);
        Assert.Contains(samples, s => s.Size == RuleSet.MaxSize);
        Assert.True(longest >= 50, $"Longest chain {longest}.");
    }

    // The recount uses only the board coloring, with neighbours from coordinates (R1), not the production
    // table. One flood fill per chain: every stone of it must share one root, the members walked from
    // that root must be the fill, and the root's liberties the empty points the fill touches.
    private static void AssertMatchesRecount(ChainTracker tracker, int step)
    {
        BoardView board = tracker.Board;
        int size = board.Size;
        bool[] done = new bool[board.PointCount];
        for (int i = 0; i < board.PointCount; i++)
        {
            if (board[i] == PointState.Empty)
            {
                Assert.Empty(tracker.Members(i));
                Assert.Equal(0, tracker.LibertyCount(i));
                continue;
            }

            if (done[i])
            {
                continue;
            }

            HashSet<int> chain = [i];
            HashSet<int> liberties = [];
            Stack<int> pending = new([i]);
            while (pending.Count > 0)
            {
                foreach (int n in CoordinateNeighbours(size, pending.Pop()))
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

            int root = tracker.Root(i);
            foreach (int member in chain)
            {
                done[member] = true;
                Assert.True(tracker.Root(member) == root, $"Root differs at {board.PointAt(member)} after step {step}.");
            }

            int[] members = [.. tracker.Members(i).Take(board.PointCount + 1)];
            Assert.True(chain.SetEquals(members) && members.Length == chain.Count, $"Chain differs at {board.PointAt(i)} after step {step}.");
            Assert.True(liberties.SetEquals(tracker.Liberties(i)), $"Liberties differ at {board.PointAt(i)} after step {step}.");
            Assert.True(liberties.Count == tracker.LibertyCount(i), $"Liberty count differs at {board.PointAt(i)} after step {step}.");
        }
    }

    private static IEnumerable<int> CoordinateNeighbours(int size, int index)
    {
        int x = index % size;
        int y = index / size;
        (int X, int Y)[] candidates = [(x, y - 1), (x - 1, y), (x + 1, y), (x, y + 1)];
        return candidates
            .Where(c => c.X >= 0 && c.X < size && c.Y >= 0 && c.Y < size)
            .Select(c => (c.Y * size) + c.X);
    }
}
