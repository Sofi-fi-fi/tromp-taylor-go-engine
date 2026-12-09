using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Support;

// A10: wraps the engine under test in every contract suite and checks the IGoEngine contract after
// each Play, Pass and Undo, so every scenario also tests what it does not assert itself.
// Score() is only forwarded: Core scoring arrives in stage 8, and its checks come with it.
internal sealed class CheckingEngine : IGoEngine
{
    private readonly IGoEngine _inner;

    // Snapshots before each accepted Play or Pass: what Undo must restore.
    private readonly Stack<PositionSnapshot> _accepted = new();

    // PP3: sets this wrapper fetched itself after the last accepted Play, with their contents then.
    // Sets returned to the test are never tracked: the test may change them.
    private (IReadOnlySet<Point> Set, Point[] Contents)[] _kept = [];

    public CheckingEngine(IGoEngine inner)
    {
        _inner = inner;
    }

    public MoveResult Play(Point point)
    {
        Color color = _inner.Snapshot().ToMove;
        return CheckPlay(point, color, () => _inner.Play(point));
    }

    public MoveResult Play(Point point, Color color)
    {
        return CheckPlay(point, color, () => _inner.Play(point, color));
    }

    public MoveResult Pass()
    {
        Color color = _inner.Snapshot().ToMove;
        return CheckPass(color, _inner.Pass);
    }

    public MoveResult Pass(Color color)
    {
        return CheckPass(color, () => _inner.Pass(color));
    }

    public bool Undo()
    {
        State before = Capture();
        bool undone = _inner.Undo();
        if (undone)
        {
            Check(_accepted.Count > 0, "Undo returned true with no accepted Play or Pass to revert.");
            PositionSnapshot expected = _accepted.Pop();
            PositionSnapshot restored = _inner.Snapshot();
            if (restored != expected)
            {
                Fail($"Undo restored\n{restored}\ninstead of\n{expected}");
            }
        }
        else
        {
            Check(_accepted.Count == 0, $"Undo returned false after {_accepted.Count} accepted calls.");
            CheckUnchanged(before, "Undo returned false");
        }

        CheckKept();
        return undone;
    }

    public ScoreResult Score()
    {
        return _inner.Score();
    }

    public PositionSnapshot Snapshot()
    {
        return _inner.Snapshot();
    }

    public IReadOnlySet<Point> GetChain(Point point)
    {
        return _inner.GetChain(point);
    }

    public IReadOnlySet<Point> GetLiberties(Point point)
    {
        return _inner.GetLiberties(point);
    }

    private MoveResult CheckPlay(Point point, Color color, Func<MoveResult> play)
    {
        State before = Capture();
        MoveResult result = play();
        PositionSnapshot after = _inner.Snapshot();

        if (!result.IsOk)
        {
            CheckUnchanged(before, $"Rejected Play {point} {color} ({result.Status})");
            CheckKept();
            return result;
        }

        _accepted.Push(before.Snapshot);
        CheckTurn(after, color, "Play");
        Check(after.ConsecutivePasses == 0, $"Play left {after.ConsecutivePasses} consecutive passes.");

        // MV8: the board gains the placed stone and loses every removed one, and each removed stone is
        // counted for its own color.
        int expectedStones = Stones(before.Snapshot) + 1 - result.Captured - result.SelfCaptured;
        Check(Stones(after) == expectedStones, $"Play {point} {color} ({result}) left {Stones(after)} stones, expected {expectedStones}.");
        (int ownRemoved, int opponentRemoved) = (result.SelfCaptured, result.Captured);
        (int black, int white) = color == Color.Black ? (ownRemoved, opponentRemoved) : (opponentRemoved, ownRemoved);
        CheckCounters(before.Snapshot, after, black, white, $"Play {point} {color} ({result})");

        CheckKept();
        _kept = [Keep(_inner.GetChain(point)), Keep(_inner.GetLiberties(point))];
        return result;
    }

    private MoveResult CheckPass(Color color, Func<MoveResult> pass)
    {
        State before = Capture();
        MoveResult result = pass();
        PositionSnapshot after = _inner.Snapshot();

        if (!result.IsOk)
        {
            CheckUnchanged(before, $"Rejected Pass {color} ({result.Status})");
            CheckKept();
            return result;
        }

        _accepted.Push(before.Snapshot);
        Check(result == MoveResult.Success(0), $"Pass returned {result}.");
        CheckTurn(after, color, "Pass");
        Check(
            after.ConsecutivePasses == before.Snapshot.ConsecutivePasses + 1,
            $"Pass changed consecutive passes from {before.Snapshot.ConsecutivePasses} to {after.ConsecutivePasses}.");
        CheckCounters(before.Snapshot, after, 0, 0, $"Pass {color}");
        Check(SameColoring(before.Snapshot, after), "Pass changed the board.");
        CheckKept();
        return result;
    }

    private static void CheckTurn(PositionSnapshot after, Color color, string call)
    {
        Check(after.ToMove == color.Opposite(), $"{call} by {color} left {after.ToMove} to move.");
    }

    private static void CheckCounters(PositionSnapshot before, PositionSnapshot after, int black, int white, string call)
    {
        Check(
            after.BlackStonesRemoved == before.BlackStonesRemoved + black
                && after.WhiteStonesRemoved == before.WhiteStonesRemoved + white,
            $"{call} changed removed counters from B{before.BlackStonesRemoved} W{before.WhiteStonesRemoved} "
                + $"to B{after.BlackStonesRemoved} W{after.WhiteStonesRemoved}, expected +{black} / +{white}.");
    }

    private void CheckUnchanged(State before, string call)
    {
        State after = Capture();
        if (before.Snapshot != after.Snapshot)
        {
            Fail($"{call} changed the position:\n{before.Snapshot}\nto\n{after.Snapshot}");
        }

        for (int i = 0; i < before.Chains.Length; i++)
        {
            Check(before.Chains[i].SequenceEqual(after.Chains[i]), $"{call} changed GetChain at index {i}.");
            Check(before.Liberties[i].SequenceEqual(after.Liberties[i]), $"{call} changed GetLiberties at index {i}.");
        }
    }

    private void CheckKept()
    {
        foreach ((IReadOnlySet<Point> set, Point[] contents) in _kept)
        {
            Check(Sorted(set).SequenceEqual(contents), "A set returned earlier changed after a later call.");
        }
    }

    private State Capture()
    {
        PositionSnapshot snapshot = _inner.Snapshot();
        Point[] points = [.. Enumerable.Range(0, snapshot.Size * snapshot.Size)
            .Select(i => new Point(i % snapshot.Size, i / snapshot.Size))];
        return new State(
            snapshot,
            [.. points.Select(p => Sorted(_inner.GetChain(p)))],
            [.. points.Select(p => Sorted(_inner.GetLiberties(p)))]);
    }

    private static (IReadOnlySet<Point> Set, Point[] Contents) Keep(IReadOnlySet<Point> set)
    {
        return (set, Sorted(set));
    }

    private static int Stones(PositionSnapshot s)
    {
        return AllPoints(s).Count(p => s[p] != PointState.Empty);
    }

    private static bool SameColoring(PositionSnapshot a, PositionSnapshot b)
    {
        return AllPoints(a).All(p => a[p] == b[p]);
    }

    private static IEnumerable<Point> AllPoints(PositionSnapshot s)
    {
        return Enumerable.Range(0, s.Size * s.Size).Select(i => new Point(i % s.Size, i / s.Size));
    }

    private static Point[] Sorted(IEnumerable<Point> points)
    {
        return [.. points.OrderBy(p => p.Y).ThenBy(p => p.X)];
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            Fail(message);
        }
    }

    private static void Fail(string message)
    {
        Assert.Fail($"CheckingEngine: {message}");
    }

    private sealed record State(PositionSnapshot Snapshot, Point[][] Chains, Point[][] Liberties);
}
