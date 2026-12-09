using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Core.Chains;

// ChainTracker calls by (x, y) instead of board index, shared by the chain and liberty tests.
internal static class TrackerHelpers
{
    public static int Index(ChainTracker tracker, int x, int y)
    {
        return tracker.Board.IndexOf(new Point(x, y));
    }

    public static void Place(ChainTracker tracker, Color color, int x, int y)
    {
        tracker.Place(tracker.Board.IndexOf(new Point(x, y)), color);
    }

    public static int Root(ChainTracker tracker, int x, int y)
    {
        return tracker.Root(tracker.Board.IndexOf(new Point(x, y)));
    }

    public static IEnumerable<int> Members(ChainTracker tracker, int x, int y)
    {
        return tracker.Members(tracker.Board.IndexOf(new Point(x, y)));
    }

    public static IEnumerable<int> Liberties(ChainTracker tracker, int x, int y)
    {
        return tracker.Liberties(tracker.Board.IndexOf(new Point(x, y)));
    }

    // Compares as sets and also checks there are no duplicates; at most PointCount + 1 indices
    // are read, so a cyclic enumeration that never ends still fails.
    public static void AssertPoints(ChainTracker tracker, IEnumerable<Point> expected, IEnumerable<int> actual)
    {
        Point[] points = [.. actual.Take(tracker.Board.PointCount + 1).Select(tracker.Board.PointAt)];
        Assert.Equal(points.Length, points.Distinct().Count());
        Assert.Equal(expected.ToHashSet(), points.ToHashSet());
    }

    // Catches: a call that throws only after it has changed a colour, a chain or a liberty set.
    public static void AssertThrowsAndChangesNothing<TException>(ChainTracker tracker, Action call)
        where TException : Exception
    {
        TrackerState before = CaptureState(tracker);

        Assert.Throws<TException>(call);

        TrackerState after = CaptureState(tracker);
        for (int i = 0; i < tracker.Board.PointCount; i++)
        {
            Point p = tracker.Board.PointAt(i);
            Assert.True(before.Coloring[i] == after.Coloring[i], $"Color of ({p.X}, {p.Y}) differs.");
            Assert.True(before.Members[i].SequenceEqual(after.Members[i]), $"Members of ({p.X}, {p.Y}) differ.");
            Assert.True(before.Liberties[i].SequenceEqual(after.Liberties[i]), $"Liberties of ({p.X}, {p.Y}) differ.");
        }
    }

    // Members are read with the same PointCount + 1 limit as AssertPoints, so a broken ring cannot hang.
    // Does not see the private _stoneCount array, so a wrong stone count is invisible here; the structural
    // checker planned for stage 5.1 covers it.
    private static TrackerState CaptureState(ChainTracker tracker)
    {
        int count = tracker.Board.PointCount;
        int[] points = [.. Enumerable.Range(0, count)];
        return new TrackerState(
            [.. points.Select(i => tracker.Board[i])],
            [.. points.Select(i => tracker.Members(i).Take(count + 1).Order().ToArray())],
            [.. points.Select(i => tracker.Liberties(i).Order().ToArray())]);
    }

    private sealed record TrackerState(PointState[] Coloring, int[][] Members, int[][] Liberties);
}
