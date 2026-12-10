using GoEngine.Core;
using Xunit;

namespace GoEngine.Tests.Support;

// Shared by the contract scenarios: each engine under test supplies its factory, and every engine
// the scenarios get is wrapped in CheckingEngine.
public abstract class EngineContractTests
{
    protected abstract IGoEngineFactory Factory { get; }

    protected IGoEngine CreateEngine(RuleSet rules)
    {
        return new CheckingEngine(Factory.NewGame(rules), rules);
    }

    protected IGoEngine CreateEngine(RuleSet rules, PositionSnapshot position)
    {
        return new CheckingEngine(Factory.Load(rules, position), rules);
    }

    protected IGoEngine Load(params string[] rows)
    {
        return Load(rows, Color.Black);
    }

    protected IGoEngine Load(
        string[] rows,
        Color toMove = Color.Black,
        int consecutivePasses = 0,
        int blackStonesRemoved = 0,
        int whiteStonesRemoved = 0,
        bool allowSuicide = false,
        decimal komi = 7.5m)
    {
        PositionSnapshot position = Diagram.Parse(rows, toMove, consecutivePasses, blackStonesRemoved, whiteStonesRemoved);
        return CreateEngine(RuleSet.CreateForTests(position.Size, komi, allowSuicide), position);
    }

    protected static bool SameColoring(PositionSnapshot a, PositionSnapshot b)
    {
        if (a.Size != b.Size)
        {
            return false;
        }

        for (int y = 0; y < a.Size; y++)
        {
            for (int x = 0; x < a.Size; x++)
            {
                if (a[new Point(x, y)] != b[new Point(x, y)])
                {
                    return false;
                }
            }
        }

        return true;
    }

    protected static void AssertBoard(PositionSnapshot actual, params string[] rows)
    {
        PositionSnapshot expected = Diagram.Parse(rows);
        Assert.Equal(expected.Size, actual.Size);
        for (int y = 0; y < expected.Size; y++)
        {
            for (int x = 0; x < expected.Size; x++)
            {
                Assert.True(
                    expected[new Point(x, y)] == actual[new Point(x, y)],
                    $"Point ({x}, {y}): expected {expected[new Point(x, y)]}, actual {actual[new Point(x, y)]}.");
            }
        }
    }

    // The expected set is the '*' points. X, O and '.' only show the position for the reader and are not
    // checked: AssertBoard checks boards.
    protected static void AssertMarked(IReadOnlySet<Point> actual, params string[] rows)
    {
        List<Point> expected = [];
        for (int y = 0; y < rows.Length; y++)
        {
            if (rows[y].Length != rows.Length)
            {
                throw new ArgumentException($"Row {y} has {rows[y].Length} points, expected {rows.Length}.", nameof(rows));
            }

            for (int x = 0; x < rows.Length; x++)
            {
                switch (rows[y][x])
                {
                    case '*':
                        expected.Add(new Point(x, y));
                        break;
                    case '.' or 'X' or 'O':
                        break;
                    default:
                        throw new ArgumentException($"Unknown point '{rows[y][x]}' at ({x}, {y}).", nameof(rows));
                }
            }
        }

        AssertPoints(expected, actual);
    }

    protected static void AssertPoints(IEnumerable<Point> expected, IReadOnlySet<Point> actual)
    {
        Assert.Equal(Sorted(expected), Sorted(actual));
    }

    protected static Point[] Points(int[] xy)
    {
        if (xy.Length % 2 != 0)
        {
            throw new ArgumentException($"Coordinates come in x, y pairs; got {xy.Length} numbers.", nameof(xy));
        }

        return [.. Enumerable.Range(0, xy.Length / 2).Select(i => new Point(xy[2 * i], xy[2 * i + 1]))];
    }

    // Catches: an undo or rejected move that restores the coloring but not chains or liberties.
    protected static EngineState CaptureState(IGoEngine engine)
    {
        PositionSnapshot snapshot = engine.Snapshot();
        Point[] points = [.. Enumerable.Range(0, snapshot.Size * snapshot.Size)
            .Select(i => new Point(i % snapshot.Size, i / snapshot.Size))];
        return new EngineState(
            snapshot,
            [.. points.Select(p => Sorted(engine.GetChain(p)))],
            [.. points.Select(p => Sorted(engine.GetLiberties(p)))]);
    }

    protected static void AssertSameState(EngineState before, IGoEngine engine)
    {
        EngineState after = CaptureState(engine);
        Assert.True(
            before.Snapshot == after.Snapshot,
            $"Snapshot differs.\nExpected: {Describe(before.Snapshot)}\nActual:   {Describe(after.Snapshot)}");
        for (int i = 0; i < before.Chains.Count; i++)
        {
            Point p = new(i % before.Snapshot.Size, i / before.Snapshot.Size);
            Assert.True(before.Chains[i].SequenceEqual(after.Chains[i]), $"GetChain({p.X}, {p.Y}) differs.");
            Assert.True(before.Liberties[i].SequenceEqual(after.Liberties[i]), $"GetLiberties({p.X}, {p.Y}) differs.");
        }
    }

    // undoTo: the state one Undo must restore afterwards; null skips that check.
    protected static void AssertRejected(
        IGoEngine engine, Func<MoveResult> action, MoveStatus status, EngineState? undoTo = null)
    {
        AssertChangesNothing(engine, () => Assert.Equal(MoveResult.Rejected(status), action()), undoTo);
    }

    protected static void AssertThrowsAndChangesNothing<TException>(
        IGoEngine engine, Action action, EngineState? undoTo = null)
        where TException : Exception
    {
        AssertChangesNothing(engine, () => Assert.Throws<TException>(action), undoTo);
    }

    protected static void AssertRejected(IGoEngine engine, Point point, MoveStatus status)
    {
        AssertRejected(engine, () => engine.Play(point), status);
    }

    protected static void AssertRejected(
        IGoEngine engine, Point point, Color color, MoveStatus status, EngineState? undoTo = null)
    {
        AssertRejected(engine, () => engine.Play(point, color), status, undoTo);
    }

    // Catches: a call that changes the state; an extra undo entry is caught only when undoTo is given.
    private static void AssertChangesNothing(IGoEngine engine, Action call, EngineState? undoTo)
    {
        EngineState before = CaptureState(engine);

        call();
        AssertSameState(before, engine);

        if (undoTo is not null)
        {
            Assert.True(engine.Undo());
            AssertSameState(undoTo, engine);
        }
    }

    // Rows joined by '/', then the non-board fields, so a failure shows which part differs.
    private static string Describe(PositionSnapshot s)
    {
        return $"{Diagram.Format(s)}, to move {s.ToMove}, passes {s.ConsecutivePasses}, removed B{s.BlackStonesRemoved} W{s.WhiteStonesRemoved}";
    }

    private static List<Point> Sorted(IEnumerable<Point> points)
    {
        return [.. points.OrderBy(p => p.Y).ThenBy(p => p.X)];
    }

    protected sealed record EngineState(
        PositionSnapshot Snapshot,
        IReadOnlyList<List<Point>> Chains,
        IReadOnlyList<List<Point>> Liberties);
}
