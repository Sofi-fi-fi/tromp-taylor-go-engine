using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Support;

// A10: wraps the engine under test in every contract suite and checks the IGoEngine contract after
// each Play, Pass, Undo and Score, so every scenario also tests what it does not assert itself.
internal sealed class CheckingEngine : IGoEngine
{
    private readonly IGoEngine _inner;
    private readonly RuleSet _rules;

    // Full state before each accepted Play or Pass, chains and liberty sets included: what Undo must restore.
    private readonly Stack<State> _accepted = new();

    // PP3: sets this wrapper fetched itself after the last accepted Play, with their contents then.
    // Sets returned to the test are never tracked: the test may change them.
    private (IReadOnlySet<Point> Set, Point[] Contents)[] _kept = [];

    // The rules the engine was created with: the source of the komi a score must carry.
    public CheckingEngine(IGoEngine inner, RuleSet rules)
    {
        _inner = inner;
        _rules = rules;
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
            CheckSame(_accepted.Pop(), "Undo");
        }
        else
        {
            Check(_accepted.Count == 0, $"Undo returned false after {_accepted.Count} accepted calls.");
            CheckSame(before, "Undo returned false");
        }

        CheckKept();
        return undone;
    }

    public ScoreResult Score()
    {
        State before = Capture();
        ScoreResult score = _inner.Score();
        int points = before.Snapshot.Size * before.Snapshot.Size;
        Check(
            score.BlackArea + score.WhiteArea + score.NeutralPoints == points,
            $"Score {score} does not add up to the {points} points of the board.");
        Check(score.Komi == _rules.Komi, $"Score has komi {score.Komi}, the rules {_rules.Komi}.");
        CheckSame(before, "Score");
        CheckKept();
        return score;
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
            CheckSame(before, $"Rejected Play {point} {color} ({result.Status})");
            CheckKept();
            return result;
        }

        _accepted.Push(before);
        CheckTurn(after, color, "Play");
        Check(after.ConsecutivePasses == 0, $"Play left {after.ConsecutivePasses} consecutive passes.");

        // MV8: the board gains the placed stone and loses every removed one, and each removed stone is
        // counted for its own color.
        int expectedStones = Stones(before.Snapshot) + 1 - result.Captured - result.SelfCaptured;
        Check(Stones(after) == expectedStones, $"Play {point} {color} ({result}) left {Stones(after)} stones, expected {expectedStones}.");
        (int ownRemoved, int opponentRemoved) = (result.SelfCaptured, result.Captured);
        (int black, int white) = color == Color.Black ? (ownRemoved, opponentRemoved) : (opponentRemoved, ownRemoved);
        CheckCounters(before.Snapshot, after, black, white, $"Play {point} {color} ({result})");
        CheckAgainstFloodFill($"Play {point} {color} ({result})");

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
            CheckSame(before, $"Rejected Pass {color} ({result.Status})");
            CheckKept();
            return result;
        }

        _accepted.Push(before);
        Check(result == MoveResult.Success(0), $"Pass returned {result}.");
        CheckTurn(after, color, "Pass");
        Check(
            after.ConsecutivePasses == before.Snapshot.ConsecutivePasses + 1,
            $"Pass changed consecutive passes from {before.Snapshot.ConsecutivePasses} to {after.ConsecutivePasses}.");
        CheckCounters(before.Snapshot, after, 0, 0, $"Pass {color}");
        Check(SameColoring(before.Snapshot, after), "Pass changed the board.");
        CheckAgainstFloodFill($"Pass {color}");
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

    // The snapshot and every GetChain and GetLiberties result equal those of expected.
    private void CheckSame(State expected, string call)
    {
        State actual = Capture();
        if (expected.Snapshot != actual.Snapshot)
        {
            Fail($"{call} left the position\n{actual.Snapshot}\ninstead of\n{expected.Snapshot}");
        }

        for (int i = 0; i < expected.Chains.Length; i++)
        {
            Check(expected.Chains[i].SequenceEqual(actual.Chains[i]), $"{call} left a different GetChain at index {i}.");
            Check(expected.Liberties[i].SequenceEqual(actual.Liberties[i]), $"{call} left a different GetLiberties at index {i}.");
        }
    }

    // Chains and liberties recomputed from the snapshot alone, neighbours from coordinates, so a wrong or
    // stale engine set is caught even when the coloring is right.
    private void CheckAgainstFloodFill(string call)
    {
        State actual = Capture();
        PositionSnapshot s = actual.Snapshot;
        Point[] points = [.. AllPoints(s)];
        for (int i = 0; i < points.Length; i++)
        {
            Point[] chain = [];
            Point[] liberties = [];
            if (s[points[i]] != PointState.Empty)
            {
                HashSet<Point> members = FloodFill(s, points[i]);
                chain = Sorted(members);
                liberties = Sorted(members.SelectMany(p => Neighbours(s, p)).Where(n => s[n] == PointState.Empty).Distinct());
            }

            Check(actual.Chains[i].SequenceEqual(chain), $"After {call}, GetChain {points[i]} differs from a flood fill.");
            Check(actual.Liberties[i].SequenceEqual(liberties), $"After {call}, GetLiberties {points[i]} differs from a flood fill.");
        }
    }

    private static HashSet<Point> FloodFill(PositionSnapshot s, Point start)
    {
        HashSet<Point> chain = [start];
        Stack<Point> pending = new([start]);
        while (pending.Count > 0)
        {
            foreach (Point n in Neighbours(s, pending.Pop()))
            {
                if (s[n] == s[start] && chain.Add(n))
                {
                    pending.Push(n);
                }
            }
        }

        return chain;
    }

    private static IEnumerable<Point> Neighbours(PositionSnapshot s, Point p)
    {
        Point[] candidates = [new(p.X, p.Y - 1), new(p.X - 1, p.Y), new(p.X + 1, p.Y), new(p.X, p.Y + 1)];
        return candidates.Where(q => q.X >= 0 && q.X < s.Size && q.Y >= 0 && q.Y < s.Size);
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
